using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;

namespace ClickLens
{
    /// <summary>
    /// 화면을 멈추고 그 위에 그리기(펜/형광펜/도형/화살표/글자/번호/모자이크) 또는 영역 선택(캡처)하는 전체화면 창
    /// </summary>
    internal class ScreenForm : Form
    {
        public enum Mode { Draw, Select }
        enum Tool { Pen, Highlighter, Rect, Ellipse, Arrow, Text, Number, Mosaic }

        // ------------------------------------------------------------- 도형
        abstract class Shape
        {
            public Color Color; public float Width;
            public abstract void Draw(Graphics g, ScreenForm f);
            public abstract RectangleF Bounds { get; }
        }

        class Stroke : Shape
        {
            public List<PointF> Pts = new List<PointF>();
            public bool Highlighter;
            public override void Draw(Graphics g, ScreenForm f)
            {
                Color c = Highlighter ? Color.FromArgb(105, Color) : Color;
                float w = Highlighter ? Math.Max(12, Width * 4) : Width;
                using (var p = new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    if (Pts.Count == 1) using (var b = new SolidBrush(c)) g.FillEllipse(b, Pts[0].X - w / 2, Pts[0].Y - w / 2, w, w);
                    else if (Pts.Count > 1) g.DrawLines(p, Pts.ToArray());
                }
            }
            public override RectangleF Bounds
            {
                get
                {
                    if (Pts.Count == 0) return RectangleF.Empty;
                    float l = Pts.Min(p => p.X), t = Pts.Min(p => p.Y), r = Pts.Max(p => p.X), b = Pts.Max(p => p.Y);
                    float w = (Highlighter ? Math.Max(12, Width * 4) : Width) + 4;
                    return RectangleF.FromLTRB(l - w, t - w, r + w, b + w);
                }
            }
        }

        class Box : Shape
        {
            public PointF A, B; public Tool Kind;
            Bitmap mosaicCache; RectangleF cacheRect;
            public RectangleF R { get { return RectangleF.FromLTRB(Math.Min(A.X, B.X), Math.Min(A.Y, B.Y), Math.Max(A.X, B.X), Math.Max(A.Y, B.Y)); } }
            public override void Draw(Graphics g, ScreenForm f)
            {
                var r = R;
                if (r.Width < 1 || r.Height < 1) return;
                if (Kind == Tool.Mosaic) { DrawMosaic(g, f, r); return; }
                using (var p = new Pen(Color, Width) { LineJoin = LineJoin.Round })
                {
                    if (Kind == Tool.Rect) g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
                    else g.DrawEllipse(p, r);
                }
            }
            void DrawMosaic(Graphics g, ScreenForm f, RectangleF rf)
            {
                Rectangle r = Rectangle.Intersect(Rectangle.Round(rf), new Rectangle(0, 0, f.screen.Width, f.screen.Height));
                if (r.Width < 2 || r.Height < 2) return;
                if (mosaicCache == null || cacheRect != r)
                {
                    if (mosaicCache != null) mosaicCache.Dispose();
                    int block = Math.Max(6, (int)(11 * f.sc));
                    int sw = Math.Max(1, r.Width / block), sh = Math.Max(1, r.Height / block);
                    mosaicCache = new Bitmap(sw, sh, PixelFormat.Format32bppArgb);
                    using (var sg = Graphics.FromImage(mosaicCache))
                    {
                        sg.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        sg.DrawImage(f.screen, new Rectangle(0, 0, sw, sh), r, GraphicsUnit.Pixel);
                    }
                    cacheRect = r;
                }
                var st = g.Save();
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(mosaicCache, r);
                g.Restore(st);
            }
            public override RectangleF Bounds { get { var r = R; r.Inflate(Width + 4, Width + 4); return r; } }
        }

        class Arrow : Shape
        {
            public PointF A, B;
            public override void Draw(Graphics g, ScreenForm f)
            {
                if (Math.Abs(A.X - B.X) + Math.Abs(A.Y - B.Y) < 3) return;
                using (var p = new Pen(Color, Width) { StartCap = LineCap.Round })
                {
                    float cap = Width >= 6 ? 3f : Width >= 3 ? 4f : 6f;
                    p.CustomEndCap = new AdjustableArrowCap(cap, cap, true);
                    g.DrawLine(p, A, B);
                }
            }
            public override RectangleF Bounds
            {
                get
                {
                    var r = RectangleF.FromLTRB(Math.Min(A.X, B.X), Math.Min(A.Y, B.Y), Math.Max(A.X, B.X), Math.Max(A.Y, B.Y));
                    float m = Width * 7 + 6; r.Inflate(m, m); return r;
                }
            }
        }

        class TextShape : Shape
        {
            public PointF Pt; public string Text; public float FontPx;
            public override void Draw(Graphics g, ScreenForm f)
            {
                using (var font = new Font("맑은 고딕", FontPx, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    bool dark = Color.GetBrightness() < 0.5f;
                    using (var sh = new SolidBrush(dark ? Color.FromArgb(170, 255, 255, 255) : Color.FromArgb(170, 0, 0, 0)))
                        foreach (var o in new[] { new PointF(-1, 0), new PointF(1, 0), new PointF(0, -1), new PointF(0, 1), new PointF(1, 1) })
                            g.DrawString(Text, font, sh, Pt.X + o.X * 1.5f, Pt.Y + o.Y * 1.5f);
                    using (var b = new SolidBrush(Color)) g.DrawString(Text, font, b, Pt);
                }
            }
            public override RectangleF Bounds
            {
                get
                {
                    using (var bmp = new Bitmap(1, 1)) using (var g = Graphics.FromImage(bmp))
                    using (var font = new Font("맑은 고딕", FontPx, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        var sz = g.MeasureString(Text, font);
                        return new RectangleF(Pt.X - 4, Pt.Y - 4, sz.Width + 8, sz.Height + 8);
                    }
                }
            }
        }

        class Number : Shape
        {
            public PointF Pt; public int N; public float Radius;
            public override void Draw(Graphics g, ScreenForm f)
            {
                var r = new RectangleF(Pt.X - Radius, Pt.Y - Radius, Radius * 2, Radius * 2);
                using (var sh = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillEllipse(sh, r.X + 2, r.Y + 3, r.Width, r.Height);
                using (var b = new SolidBrush(Color)) g.FillEllipse(b, r);
                using (var p = new Pen(Color.White, Math.Max(2, Radius / 8))) g.DrawEllipse(p, r);
                bool light = Color.GetBrightness() > 0.75f;
                using (var font = new Font("맑은 고딕", Radius * (N >= 10 ? 0.95f : 1.15f), FontStyle.Bold, GraphicsUnit.Pixel))
                using (var tb = new SolidBrush(light ? Color.Black : Color.White))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(N.ToString(), font, tb, new RectangleF(r.X, r.Y + Radius * 0.06f, r.Width, r.Height), sf);
            }
            public override RectangleF Bounds { get { return new RectangleF(Pt.X - Radius - 6, Pt.Y - Radius - 6, Radius * 2 + 14, Radius * 2 + 14); } }
        }

        class Btn
        {
            public RectangleF R; public string Text; public Action Act; public Func<bool> Active; public Color? Swatch; public bool Label;
        }

        // ------------------------------------------------------------- 상태
        readonly Settings S;
        readonly Bitmap screen;          // 원본 화면
        readonly Rectangle vs;           // 가상 화면 영역(전체 모니터)
        readonly List<Rectangle> windows; // 창 영역 (클라이언트 좌표)
        Bitmap committed, dimmed;
        readonly List<Shape> shapes = new List<Shape>();
        readonly List<Shape> redoShapes = new List<Shape>();
        Shape current;
        Mode mode;
        readonly bool startedInSelect;
        Tool tool = Tool.Pen;
        Color color;
        float width;
        int bgMode;                      // 0=화면, 1=흰 바탕, 2=검은 바탕
        float sc = 1f;
        Rectangle monitor;               // 커서가 있던 모니터 (클라이언트 좌표)
        bool toolbarVisible = true;

        readonly List<Btn> buttons = new List<Btn>();
        RectangleF toolbarRect;
        Font tbFont;
        int hoverBtn = -1;
        TextBox textBox;
        PointF textPt;

        // 영역 선택
        bool selecting;
        Point selStart, mousePt;
        Rectangle sel, hoverWin;

        static readonly Color[] palette =
        {
            Color.FromArgb(255, 59, 48), Color.FromArgb(255, 204, 0), Color.FromArgb(52, 199, 89),
            Color.FromArgb(10, 132, 255), Color.FromArgb(20, 20, 20), Color.White
        };

        /// <summary>영역 캡처(또는 그림 저장)가 끝나면 호출. 비트맵 소유권은 받는 쪽에.</summary>
        public Action<Bitmap> Captured;

        public ScreenForm(Settings s, Bitmap snapshot, Rectangle virtualScreen, Mode startMode, List<Rectangle> windowRects)
        {
            S = s;
            screen = snapshot;
            vs = virtualScreen;
            mode = startMode;
            startedInSelect = startMode == Mode.Select;
            color = s.DrawColor;
            width = Math.Max(1, s.DrawWidth);
            windows = (windowRects ?? new List<Rectangle>()).Select(r => { r.Offset(-vs.X, -vs.Y); return r; }).ToList();

            Text = AppInfo.Name;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = Color.Black;
            Cursor = Cursors.Cross;
            Bounds = vs;

            Point cur = Native.CursorPos();
            sc = Native.ScaleAt(cur);
            monitor = Screen.FromPoint(cur).Bounds;
            monitor.Offset(-vs.X, -vs.Y);
            width = (float)Math.Round(width * sc);

            RebuildCommitted();
            if (mode == Mode.Select) EnterSelect();
            LayoutToolbar();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Bounds = vs;
            Activate();
            Native.SetForegroundWindow(Handle);
            mousePt = PointToClient(Cursor.Position);
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW; return cp; }
        }

        // ------------------------------------------------------------- 렌더링
        void RebuildCommitted()
        {
            if (committed != null) committed.Dispose();
            committed = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(committed))
            {
                if (bgMode == 0) g.DrawImageUnscaled(screen, 0, 0);
                else g.Clear(bgMode == 1 ? Color.White : Color.FromArgb(24, 24, 28));
                Prep(g);
                foreach (var s in shapes) s.Draw(g, this);
            }
        }

        static void Prep(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        }

        void Commit(Shape s)
        {
            redoShapes.Clear();
            shapes.Add(s);
            using (var g = Graphics.FromImage(committed)) { Prep(g); s.Draw(g, this); }
            InvalidateF(s.Bounds);
        }

        void InvalidateF(RectangleF r)
        {
            if (r.IsEmpty) return;
            var rr = Rectangle.Round(r); rr.Inflate(4, 4);
            Invalidate(rr);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var clip = e.ClipRectangle;
            g.CompositingMode = CompositingMode.SourceCopy;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;

            if (mode == Mode.Draw)
            {
                g.DrawImage(committed, clip, clip, GraphicsUnit.Pixel);
                g.CompositingMode = CompositingMode.SourceOver;
                Prep(g);
                if (current != null) current.Draw(g, this);
                if (toolbarVisible && toolbarRect.IntersectsWith(clip)) DrawToolbar(g);
            }
            else
            {
                g.DrawImage(dimmed, clip, clip, GraphicsUnit.Pixel);
                Rectangle r = selecting ? sel : hoverWin;
                if (r.Width > 0 && r.Height > 0)
                {
                    var inter = Rectangle.Intersect(r, clip);
                    if (!inter.IsEmpty) g.DrawImage(committed, inter, inter, GraphicsUnit.Pixel);
                }
                g.CompositingMode = CompositingMode.SourceOver;
                Prep(g);
                if (r.Width > 0 && r.Height > 0)
                {
                    using (var p = new Pen(Color.FromArgb(255, 61, 123, 255), Math.Max(2, 2 * sc))) g.DrawRectangle(p, r);
                    DrawSizeLabel(g, r);
                }
                if (!selecting) DrawCrosshair(g);
                DrawHint(g, "드래그: 영역 선택   ·   클릭: 창/화면 선택   ·   Esc / 우클릭: 취소");
            }
        }

        void DrawCrosshair(Graphics g)
        {
            using (var p1 = new Pen(Color.FromArgb(150, 0, 0, 0), 1))
            using (var p2 = new Pen(Color.FromArgb(220, 255, 255, 255), 1) { DashStyle = DashStyle.Dash })
            {
                g.DrawLine(p1, 0, mousePt.Y, ClientSize.Width, mousePt.Y);
                g.DrawLine(p1, mousePt.X, 0, mousePt.X, ClientSize.Height);
                g.DrawLine(p2, 0, mousePt.Y, ClientSize.Width, mousePt.Y);
                g.DrawLine(p2, mousePt.X, 0, mousePt.X, ClientSize.Height);
            }
        }

        RectangleF SizeLabelRect(Rectangle r, out string text)
        {
            text = r.Width + " × " + r.Height;
            float h = 24 * sc, w = (text.Length * 8 + 16) * sc;
            float y = r.Y - h - 4 * sc;
            if (y < monitor.Top) y = r.Y + 4 * sc;
            return new RectangleF(r.X, y, w, h);
        }

        void DrawSizeLabel(Graphics g, Rectangle r)
        {
            string t;
            var lr = SizeLabelRect(r, out t);
            using (var path = LayeredWindow.RoundRect(lr, 5 * sc))
            using (var b = new SolidBrush(Color.FromArgb(220, 20, 20, 25))) g.FillPath(b, path);
            using (var font = new Font("맑은 고딕", 12 * sc, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(t, font, Brushes.White, lr, sf);
        }

        RectangleF HintRect()
        {
            float w = 620 * sc, h = 34 * sc;
            return new RectangleF(monitor.X + (monitor.Width - w) / 2, monitor.Y + 16 * sc, w, h);
        }

        void DrawHint(Graphics g, string text)
        {
            var r = HintRect();
            using (var path = LayeredWindow.RoundRect(r, r.Height / 2))
            using (var b = new SolidBrush(Color.FromArgb(225, 25, 25, 32))) g.FillPath(b, path);
            using (var font = new Font("맑은 고딕", 13 * sc, GraphicsUnit.Pixel))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(text, font, Brushes.White, r, sf);
        }

        // ------------------------------------------------------------- 도구 막대
        void LayoutToolbar()
        {
            buttons.Clear();
            Action<string, Tool> addTool = (t, tl) => buttons.Add(new Btn { Text = t, Act = () => SetTool(tl), Active = () => tool == tl });
            addTool("펜", Tool.Pen); addTool("형광펜", Tool.Highlighter); addTool("사각형", Tool.Rect); addTool("원", Tool.Ellipse);
            addTool("화살표", Tool.Arrow); addTool("글자", Tool.Text); addTool("번호", Tool.Number); addTool("모자이크", Tool.Mosaic);
            buttons.Add(null);
            foreach (var c in palette) { var cc = c; buttons.Add(new Btn { Swatch = cc, Act = () => SetColor(cc), Active = () => color.ToArgb() == cc.ToArgb() }); }
            buttons.Add(null);
            buttons.Add(new Btn { Text = "－", Act = () => ChangeWidth(-1) });
            buttons.Add(new Btn { Text = "굵기 00", Label = true });
            buttons.Add(new Btn { Text = "＋", Act = () => ChangeWidth(1) });
            buttons.Add(null);
            buttons.Add(new Btn { Text = "되돌리기", Act = Undo });
            buttons.Add(new Btn { Text = "모두 지우기", Act = ClearAll });
            buttons.Add(new Btn { Text = "화이트보드", Act = () => SetBg(bgMode == 1 ? 0 : 1), Active = () => bgMode == 1 });
            buttons.Add(null);
            buttons.Add(new Btn { Text = "영역 캡처", Act = EnterSelect });
            buttons.Add(new Btn { Text = "화면 저장", Act = SaveMonitor });
            buttons.Add(new Btn { Text = "닫기", Act = Close });

            float fontScale = 1f;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                if (tbFont != null) tbFont.Dispose();
                tbFont = new Font("맑은 고딕", 12.5f * sc * fontScale, GraphicsUnit.Pixel);
                float h = 34 * sc * fontScale, pad = 6 * sc * fontScale, x = pad;
                using (var bmp = new Bitmap(1, 1)) using (var g = Graphics.FromImage(bmp))
                {
                    foreach (var b in buttons)
                    {
                        if (b == null) { x += 10 * sc * fontScale; continue; }
                        float w = b.Swatch.HasValue ? h - pad : g.MeasureString(b.Text, tbFont).Width + 14 * sc * fontScale;
                        b.R = new RectangleF(x, pad, w, h - pad * 2 + pad);
                        x += w + 2 * sc;
                    }
                }
                float total = x + pad;
                if (total <= monitor.Width - 20 || attempt == 5)
                {
                    float left = monitor.X + (monitor.Width - total) / 2, top = monitor.Y + 12 * sc;
                    foreach (var b in buttons) if (b != null) b.R.Offset(left, top);
                    toolbarRect = new RectangleF(left, top, total, h + pad);
                    break;
                }
                fontScale *= 0.85f;
            }
        }

        void DrawToolbar(Graphics g)
        {
            using (var path = LayeredWindow.RoundRect(toolbarRect, 10 * sc))
            using (var bg = new SolidBrush(Color.FromArgb(238, 28, 28, 34)))
            using (var bd = new Pen(Color.FromArgb(70, 255, 255, 255), 1))
            {
                g.FillPath(bg, path); g.DrawPath(bd, path);
            }
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                for (int i = 0; i < buttons.Count; i++)
                {
                    var b = buttons[i];
                    if (b == null) continue;
                    bool active = b.Active != null && b.Active();
                    if (b.Swatch.HasValue)
                    {
                        var r = b.R; r.Inflate(-3 * sc, -3 * sc);
                        float d = Math.Min(r.Width, r.Height);
                        var cr = new RectangleF(r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
                        using (var br = new SolidBrush(b.Swatch.Value)) g.FillEllipse(br, cr);
                        using (var p = new Pen(active ? Color.FromArgb(61, 123, 255) : (i == hoverBtn ? Color.White : Color.FromArgb(90, 255, 255, 255)), active ? 3 * sc : 1.5f * sc))
                            g.DrawEllipse(p, cr);
                        continue;
                    }
                    if (!b.Label && (active || i == hoverBtn))
                        using (var path = LayeredWindow.RoundRect(b.R, 6 * sc))
                        using (var hb = new SolidBrush(active ? Color.FromArgb(61, 123, 255) : Color.FromArgb(60, 255, 255, 255)))
                            g.FillPath(hb, path);
                    string text = b.Label ? "굵기 " + (int)width : b.Text;
                    using (var tb = new SolidBrush(b.Label ? Color.FromArgb(180, 255, 255, 255) : Color.White))
                        g.DrawString(text, tbFont, tb, b.R, sf);
                }
            }
        }

        int HitButton(Point p)
        {
            if (!toolbarVisible || mode != Mode.Draw || !toolbarRect.Contains(p)) return -1;
            for (int i = 0; i < buttons.Count; i++)
                if (buttons[i] != null && !buttons[i].Label && buttons[i].R.Contains(p)) return i;
            return -1;
        }

        void InvalidateToolbar() { InvalidateF(toolbarRect); }

        // ------------------------------------------------------------- 동작
        void SetTool(Tool t) { CommitText(); tool = t; InvalidateToolbar(); }
        void SetColor(Color c) { color = c; S.DrawColor = c; InvalidateToolbar(); }
        void ChangeWidth(int d)
        {
            width = Math.Max(1, Math.Min(40, width + d));
            S.DrawWidth = Math.Max(1, (int)Math.Round(width / sc));
            InvalidateToolbar();
        }
        void SetBg(int m) { bgMode = m; RebuildCommitted(); Invalidate(); }

        void Undo()
        {
            if (textBox != null) { CancelText(); return; }
            if (shapes.Count == 0) return;
            var s = shapes[shapes.Count - 1];
            shapes.RemoveAt(shapes.Count - 1);
            redoShapes.Add(s);
            RebuildCommitted();
            InvalidateF(s.Bounds);
        }

        void Redo()
        {
            if (redoShapes.Count == 0) return;
            var s = redoShapes[redoShapes.Count - 1];
            redoShapes.RemoveAt(redoShapes.Count - 1);
            shapes.Add(s);
            using (var g = Graphics.FromImage(committed)) { Prep(g); s.Draw(g, this); }
            InvalidateF(s.Bounds);
        }

        void ClearAll()
        {
            CancelText();
            shapes.Clear();
            redoShapes.Clear();
            RebuildCommitted();
            Invalidate();
        }

        int NextNumber() { return shapes.OfType<Number>().Count() + 1; }

        void EnterSelect()
        {
            CommitText();
            mode = Mode.Select;
            if (dimmed != null) dimmed.Dispose();
            dimmed = new Bitmap(committed.Width, committed.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(dimmed))
            {
                g.DrawImageUnscaled(committed, 0, 0);
                using (var b = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) g.FillRectangle(b, 0, 0, dimmed.Width, dimmed.Height);
            }
            selecting = false; sel = Rectangle.Empty; hoverWin = Rectangle.Empty;
            Cursor = Cursors.Cross;
            Invalidate();
        }

        void LeaveSelect()
        {
            if (startedInSelect) { Close(); return; }
            mode = Mode.Draw;
            selecting = false; sel = hoverWin = Rectangle.Empty;
            Invalidate();
        }

        Bitmap Crop(Rectangle r)
        {
            r = Rectangle.Intersect(r, new Rectangle(0, 0, committed.Width, committed.Height));
            if (r.Width < 1 || r.Height < 1) return null;
            var bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(committed, new Rectangle(0, 0, r.Width, r.Height), r, GraphicsUnit.Pixel);
            }
            return bmp;
        }

        void FinishSelect(Rectangle r)
        {
            var bmp = Crop(r);
            if (bmp == null) return;
            var cb = Captured;
            Close();
            if (cb != null) BeginInvokeSafe(() => cb(bmp));
        }

        void SaveMonitor()
        {
            CommitText();
            var bmp = Crop(monitor);
            if (bmp != null && Captured != null) Captured(bmp);
        }

        void CopyMonitor()
        {
            CommitText();
            using (var bmp = Crop(monitor)) if (bmp != null) { try { Clipboard.SetImage(bmp); } catch { } }
        }

        static void BeginInvokeSafe(Action a)
        {
            // 폼이 닫힌 뒤 실행되도록 메시지 루프에 넘김
            var t = new Timer { Interval = 1 };
            t.Tick += (s, e) => { t.Stop(); t.Dispose(); a(); };
            t.Start();
        }

        // ------------------------------------------------------------- 글자 도구
        void StartText(PointF pt)
        {
            CommitText();
            textPt = pt;
            float px = Math.Max(14, (12 + width * 3) * 1f);
            textBox = new TextBox
            {
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("맑은 고딕", px, FontStyle.Bold, GraphicsUnit.Pixel),
                ForeColor = color,
                BackColor = color.GetBrightness() > 0.6f ? Color.FromArgb(60, 60, 60) : Color.White,
                Location = Point.Round(pt),
                Width = (int)(px * 8),
                Tag = px
            };
            textBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; CommitText(); }
                else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; CancelText(); }
            };
            textBox.TextChanged += (s, e) =>
            {
                var sz = TextRenderer.MeasureText(textBox.Text + "WW", textBox.Font);
                textBox.Width = Math.Max((int)((float)textBox.Tag * 8), sz.Width);
            };
            Controls.Add(textBox);
            textBox.Focus();
        }

        void CommitText()
        {
            if (textBox == null) return;
            var tb = textBox; textBox = null;
            string t = tb.Text;
            float px = (float)tb.Tag;
            Controls.Remove(tb); tb.Dispose();
            Focus();
            if (!string.IsNullOrWhiteSpace(t))
                Commit(new TextShape { Pt = new PointF(textPt.X + 2, textPt.Y + 1), Text = t, FontPx = px, Color = color, Width = width });
        }

        void CancelText()
        {
            if (textBox == null) return;
            var tb = textBox; textBox = null;
            Controls.Remove(tb); tb.Dispose();
            Focus();
        }

        // ------------------------------------------------------------- 마우스
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (mode == Mode.Select)
            {
                if (e.Button == MouseButtons.Right) { LeaveSelect(); return; }
                if (e.Button != MouseButtons.Left) return;
                selecting = true; selStart = e.Location; sel = Rectangle.Empty;
                Invalidate();
                return;
            }

            if (e.Button != MouseButtons.Left) return;
            int hb = HitButton(e.Location);
            if (hb >= 0) { buttons[hb].Act(); return; }

            PointF p = e.Location;
            switch (tool)
            {
                case Tool.Pen:
                case Tool.Highlighter:
                    var st = new Stroke { Color = color, Width = width, Highlighter = tool == Tool.Highlighter };
                    st.Pts.Add(p); current = st; break;
                case Tool.Rect:
                case Tool.Ellipse:
                case Tool.Mosaic:
                    current = new Box { Color = color, Width = width, A = p, B = p, Kind = tool }; break;
                case Tool.Arrow:
                    current = new Arrow { Color = color, Width = width, A = p, B = p }; break;
                case Tool.Text:
                    StartText(p); break;
                case Tool.Number:
                    CommitText();
                    Commit(new Number { Pt = p, N = NextNumber(), Radius = (13 + width * 1.5f) * Math.Max(1f, sc * 0.8f), Color = color, Width = width });
                    break;
            }
            if (current != null) Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (mode == Mode.Select)
            {
                var oldMouse = mousePt;
                mousePt = e.Location;
                if (selecting)
                {
                    var old = sel;
                    sel = Rectangle.FromLTRB(Math.Min(selStart.X, e.X), Math.Min(selStart.Y, e.Y), Math.Max(selStart.X, e.X) + 1, Math.Max(selStart.Y, e.Y) + 1);
                    InvalidateSel(old); InvalidateSel(sel);
                    // 크로스헤어 지우기
                    Invalidate(new Rectangle(0, oldMouse.Y - 1, ClientSize.Width, 3));
                    Invalidate(new Rectangle(oldMouse.X - 1, 0, 3, ClientSize.Height));
                }
                else
                {
                    Invalidate(new Rectangle(0, oldMouse.Y - 1, ClientSize.Width, 3));
                    Invalidate(new Rectangle(oldMouse.X - 1, 0, 3, ClientSize.Height));
                    Invalidate(new Rectangle(0, mousePt.Y - 1, ClientSize.Width, 3));
                    Invalidate(new Rectangle(mousePt.X - 1, 0, 3, ClientSize.Height));
                    var hw = Rectangle.Empty;
                    foreach (var r in windows) if (r.Contains(e.Location)) { hw = r; break; }
                    if (hw.IsEmpty) hw = monitor.Contains(e.Location) ? monitor : Screen.FromPoint(new Point(e.X + vs.X, e.Y + vs.Y)).Bounds.OffsetBy(-vs.X, -vs.Y);
                    if (hw != hoverWin) { var old = hoverWin; hoverWin = hw; InvalidateSel(old); InvalidateSel(hw); }
                }
                Invalidate(Rectangle.Round(HintRect()));
                return;
            }

            int hb = HitButton(e.Location);
            if (hb != hoverBtn) { hoverBtn = hb; InvalidateToolbar(); }
            var wantCursor = hb >= 0 ? Cursors.Hand : (tool == Tool.Text ? Cursors.IBeam : Cursors.Cross);
            if (Cursor != wantCursor) Cursor = wantCursor;

            if (current == null) return;
            PointF p = e.Location;
            var oldBounds = current.Bounds;
            bool shift = (ModifierKeys & Keys.Shift) != 0;
            if (current is Stroke)
            {
                var st = (Stroke)current;
                var last = st.Pts[st.Pts.Count - 1];
                if (Math.Abs(last.X - p.X) + Math.Abs(last.Y - p.Y) < 1.5f) return;
                st.Pts.Add(p);
                float w = (st.Highlighter ? Math.Max(12, width * 4) : width) + 6;
                var seg = RectangleF.FromLTRB(Math.Min(last.X, p.X) - w, Math.Min(last.Y, p.Y) - w, Math.Max(last.X, p.X) + w, Math.Max(last.Y, p.Y) + w);
                InvalidateF(st.Highlighter ? st.Bounds : seg);
                return;
            }
            if (current is Box)
            {
                var b = (Box)current;
                if (shift && b.Kind != Tool.Mosaic)
                {
                    float d = Math.Max(Math.Abs(p.X - b.A.X), Math.Abs(p.Y - b.A.Y));
                    p = new PointF(b.A.X + Math.Sign(p.X - b.A.X) * d, b.A.Y + Math.Sign(p.Y - b.A.Y) * d);
                }
                b.B = p;
            }
            else if (current is Arrow) ((Arrow)current).B = p;
            InvalidateF(RectangleF.Union(oldBounds, current.Bounds));
        }

        void InvalidateSel(Rectangle r)
        {
            if (r.IsEmpty) return;
            var rr = r; rr.Inflate(6, 6); Invalidate(rr);
            string t;
            var lr = Rectangle.Round(SizeLabelRect(r, out t)); lr.Inflate(4, 4); Invalidate(lr);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (mode == Mode.Select)
            {
                if (!selecting || e.Button != MouseButtons.Left) return;
                selecting = false;
                if (sel.Width >= 4 && sel.Height >= 4) FinishSelect(sel);
                else if (!hoverWin.IsEmpty) FinishSelect(hoverWin);
                else Invalidate();
                return;
            }
            if (current != null && e.Button == MouseButtons.Left)
            {
                var c = current; current = null;
                Capture = false;
                bool tiny = false;
                if (c is Box) { var r = ((Box)c).R; tiny = r.Width < 3 && r.Height < 3; }
                if (c is Arrow) { var a = (Arrow)c; tiny = Math.Abs(a.A.X - a.B.X) + Math.Abs(a.A.Y - a.B.Y) < 4; }
                if (!tiny) Commit(c); else InvalidateF(c.Bounds);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (mode == Mode.Draw) ChangeWidth(e.Delta > 0 ? 1 : -1);
        }

        // ------------------------------------------------------------- 키보드
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (textBox != null && textBox.Focused) return;
            e.Handled = true;

            if (e.KeyCode == Keys.Escape)
            {
                if (mode == Mode.Select) LeaveSelect(); else Close();
                return;
            }
            if (mode == Mode.Select) return;

            if (e.Control)
            {
                switch (e.KeyCode)
                {
                    case Keys.Z: Undo(); break;
                    case Keys.Y: Redo(); break;
                    case Keys.S: SaveMonitor(); break;
                    case Keys.C: CopyMonitor(); break;
                }
                return;
            }

            switch (e.KeyCode)
            {
                case Keys.P: SetTool(Tool.Pen); break;
                case Keys.H: SetTool(Tool.Highlighter); break;
                case Keys.R: SetTool(Tool.Rect); break;
                case Keys.E: SetTool(Tool.Ellipse); break;
                case Keys.A: SetTool(Tool.Arrow); break;
                case Keys.T: SetTool(Tool.Text); break;
                case Keys.N: SetTool(Tool.Number); break;
                case Keys.M: SetTool(Tool.Mosaic); break;
                case Keys.D1: case Keys.D2: case Keys.D3: case Keys.D4: case Keys.D5: case Keys.D6:
                    SetColor(palette[e.KeyCode - Keys.D1]); break;
                case Keys.OemOpenBrackets: case Keys.OemMinus: case Keys.Subtract: ChangeWidth(-1); break;
                case Keys.OemCloseBrackets: case Keys.Oemplus: case Keys.Add: ChangeWidth(1); break;
                case Keys.Delete: case Keys.Back: ClearAll(); break;
                case Keys.W: SetBg(bgMode == 1 ? 0 : 1); break;
                case Keys.K: SetBg(bgMode == 2 ? 0 : 2); break;
                case Keys.S: case Keys.Space: EnterSelect(); break;
                case Keys.Tab: toolbarVisible = !toolbarVisible; InvalidateToolbar(); break;
            }
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            // Tab 키가 포커스 이동에 쓰이지 않도록
            if ((keyData & Keys.KeyCode) == Keys.Tab && textBox == null) { OnKeyDown(new KeyEventArgs(keyData)); return true; }
            return base.ProcessDialogKey(keyData);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (committed != null) committed.Dispose();
            if (dimmed != null) dimmed.Dispose();
            if (tbFont != null) tbFont.Dispose();
            screen.Dispose();
        }
    }

    internal static class RectExt
    {
        public static Rectangle OffsetBy(this Rectangle r, int dx, int dy) { r.Offset(dx, dy); return r; }
    }
}
