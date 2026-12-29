using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;

namespace ClickLens
{
    internal enum EditorTool { Pen, Highlighter, Line, Arrow, Rect, Ellipse, Number, Text, Mosaic, Crop, Eraser }
    internal enum EditOpKind { AddShape, EraseShape, Crop, ClearAll, Reset }

    // =====================================================================
    // 편집 도형 (작업 이미지 픽셀 좌표계)
    // =====================================================================
    internal abstract class EditorShape
    {
        public Color Color;
        public float Width;
        public abstract void Draw(Graphics g, Bitmap baseImg);
        public abstract bool HitTest(PointF pt, float tol);

        protected static float DistToSegment(PointF p, PointF a, PointF b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float lenSq = dx * dx + dy * dy;
            if (lenSq < 0.001f)
            {
                float ex = p.X - a.X, ey = p.Y - a.Y;
                return (float)Math.Sqrt(ex * ex + ey * ey);
            }
            float t = ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lenSq;
            t = Math.Max(0f, Math.Min(1f, t));
            float px = a.X + t * dx, py = a.Y + t * dy;
            float fx = p.X - px, fy = p.Y - py;
            return (float)Math.Sqrt(fx * fx + fy * fy);
        }
    }

    internal class StrokeShape : EditorShape
    {
        public List<PointF> Pts = new List<PointF>();
        public bool Highlighter;

        public override void Draw(Graphics g, Bitmap baseImg)
        {
            if (Pts.Count == 0) return;
            Color c = Highlighter ? Color.FromArgb(105, Color) : Color;
            float w = Highlighter ? Math.Max(12f, Width * 4f) : Width;
            using (var p = new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (Pts.Count == 1)
                    using (var b = new SolidBrush(c)) g.FillEllipse(b, Pts[0].X - w / 2f, Pts[0].Y - w / 2f, w, w);
                else
                    g.DrawLines(p, Pts.ToArray());
            }
        }

        public override bool HitTest(PointF pt, float tol)
        {
            float w = Highlighter ? Math.Max(12f, Width * 4f) : Width;
            float r = Math.Max(tol, w * 0.55f + 3f);
            if (Pts.Count == 1)
            {
                float dx = pt.X - Pts[0].X, dy = pt.Y - Pts[0].Y;
                return dx * dx + dy * dy <= r * r;
            }
            for (int i = 1; i < Pts.Count; i++)
                if (DistToSegment(pt, Pts[i - 1], Pts[i]) <= r) return true;
            return false;
        }
    }

    internal class LineShape : EditorShape
    {
        public PointF A, B;
        public bool Arrow;

        public override void Draw(Graphics g, Bitmap baseImg)
        {
            if (Math.Abs(A.X - B.X) + Math.Abs(A.Y - B.Y) < 2f) return;
            using (var p = new Pen(Color, Width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (Arrow)
                {
                    float cap = Width >= 6 ? 3.2f : Width >= 3 ? 4.2f : 6f;
                    p.CustomEndCap = new AdjustableArrowCap(cap, cap, true);
                }
                g.DrawLine(p, A, B);
            }
        }

        public override bool HitTest(PointF pt, float tol)
        {
            return DistToSegment(pt, A, B) <= Math.Max(tol, Width * 0.7f + 4f);
        }
    }

    internal class BoxShape : EditorShape
    {
        public PointF A, B;
        public EditorTool Kind; // Rect, Ellipse, Mosaic

        public RectangleF Rect
        {
            get
            {
                return RectangleF.FromLTRB(
                    Math.Min(A.X, B.X), Math.Min(A.Y, B.Y),
                    Math.Max(A.X, B.X), Math.Max(A.Y, B.Y));
            }
        }

        public override void Draw(Graphics g, Bitmap baseImg)
        {
            var r = Rect;
            if (r.Width < 1f || r.Height < 1f) return;
            if (Kind == EditorTool.Mosaic) { DrawMosaic(g, baseImg, r); return; }
            using (var p = new Pen(Color, Width) { LineJoin = LineJoin.Round })
            {
                if (Kind == EditorTool.Rect) g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
                else g.DrawEllipse(p, r.X, r.Y, r.Width, r.Height);
            }
        }

        static void DrawMosaic(Graphics g, Bitmap baseImg, RectangleF rf)
        {
            if (baseImg == null) return;
            Rectangle r = Rectangle.Intersect(Rectangle.Round(rf), new Rectangle(0, 0, baseImg.Width, baseImg.Height));
            if (r.Width < 2 || r.Height < 2) return;
            int block = 10;
            int sw = Math.Max(1, r.Width / block), sh = Math.Max(1, r.Height / block);
            using (var small = new Bitmap(sw, sh, PixelFormat.Format32bppArgb))
            {
                using (var sg = Graphics.FromImage(small))
                {
                    sg.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    sg.DrawImage(baseImg, new Rectangle(0, 0, sw, sh), r, GraphicsUnit.Pixel);
                }
                var st = g.Save();
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(small, r);
                g.Restore(st);
            }
        }

        public override bool HitTest(PointF pt, float tol)
        {
            var r = Rect;
            float t = Math.Max(tol, Width * 0.7f + 4f);
            if (Kind == EditorTool.Mosaic)
            {
                var expanded = r; expanded.Inflate(4f, 4f);
                return expanded.Contains(pt);
            }
            if (Kind == EditorTool.Rect)
            {
                var outer = r; outer.Inflate(t, t);
                if (!outer.Contains(pt)) return false;
                var inner = r; inner.Inflate(-t, -t);
                return inner.Width <= 0 || inner.Height <= 0 || !inner.Contains(pt);
            }
            // Ellipse border proximity
            float rx = r.Width / 2f, ry = r.Height / 2f;
            if (rx < 1f || ry < 1f) return false;
            float cx = r.X + rx, cy = r.Y + ry;
            float dx = pt.X - cx, dy = pt.Y - cy;
            float nx = dx / rx, ny = dy / ry;
            float d = (float)Math.Sqrt(nx * nx + ny * ny);
            float avg = (rx + ry) / 2f;
            return Math.Abs(d - 1f) * avg <= t;
        }
    }

    internal class EditorTextShape : EditorShape
    {
        public PointF Pt;
        public string Text;
        public float FontPx;

        public override void Draw(Graphics g, Bitmap baseImg)
        {
            if (string.IsNullOrEmpty(Text)) return;
            using (var font = new Font("맑은 고딕", FontPx, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                bool dark = Color.GetBrightness() < 0.5f;
                using (var sh = new SolidBrush(dark ? Color.FromArgb(175, 255, 255, 255) : Color.FromArgb(175, 0, 0, 0)))
                {
                    g.DrawString(Text, font, sh, Pt.X - 1.5f, Pt.Y);
                    g.DrawString(Text, font, sh, Pt.X + 1.5f, Pt.Y);
                    g.DrawString(Text, font, sh, Pt.X, Pt.Y - 1.5f);
                    g.DrawString(Text, font, sh, Pt.X, Pt.Y + 1.5f);
                    g.DrawString(Text, font, sh, Pt.X + 1.5f, Pt.Y + 1.5f);
                }
                using (var b = new SolidBrush(Color)) g.DrawString(Text, font, b, Pt);
            }
        }

        public override bool HitTest(PointF pt, float tol)
        {
            using (var bmp = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(bmp))
            using (var font = new Font("맑은 고딕", FontPx, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                var sz = g.MeasureString(Text, font);
                var r = new RectangleF(Pt.X - tol, Pt.Y - tol, sz.Width + tol * 2f, sz.Height + tol * 2f);
                return r.Contains(pt);
            }
        }
    }

    internal class NumberShape : EditorShape
    {
        public PointF Pt;
        public int N;
        public float Radius;

        public override void Draw(Graphics g, Bitmap baseImg)
        {
            var r = new RectangleF(Pt.X - Radius, Pt.Y - Radius, Radius * 2f, Radius * 2f);
            using (var sh = new SolidBrush(Color.FromArgb(75, 0, 0, 0))) g.FillEllipse(sh, r.X + 2f, r.Y + 3f, r.Width, r.Height);
            using (var b = new SolidBrush(Color)) g.FillEllipse(b, r);
            using (var p = new Pen(Color.White, Math.Max(2f, Radius / 8f))) g.DrawEllipse(p, r);
            bool light = Color.GetBrightness() > 0.75f;
            using (var font = new Font("맑은 고딕", Radius * (N >= 10 ? 0.95f : 1.15f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var tb = new SolidBrush(light ? Color.Black : Color.White))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(N.ToString(), font, tb, new RectangleF(r.X, r.Y + Radius * 0.06f, r.Width, r.Height), sf);
        }

        public override bool HitTest(PointF pt, float tol)
        {
            float r = Radius + Math.Max(4f, tol * 0.5f);
            float dx = pt.X - Pt.X, dy = pt.Y - Pt.Y;
            return dx * dx + dy * dy <= r * r;
        }
    }

    internal class EditOp
    {
        public EditOpKind Kind;
        public EditorShape Shape;
        public Rectangle CropRect;
    }

    // =====================================================================
    // 개별 캡처 항목 (독립된 Undo / Redo / Reset 스택 보유)
    // =====================================================================
    internal class CaptureItem : IDisposable
    {
        public const int ThumbW = 176, ThumbH = 96;

        public int Id { get; private set; }
        public DateTime CapturedAt { get; private set; }
        public Bitmap Original { get; private set; }
        public Bitmap WorkingBase { get; private set; }
        public List<EditorShape> Shapes { get; private set; }
        public Bitmap Preview { get; private set; }
        public Bitmap Thumbnail { get; private set; }
        public bool HasEffectiveChanges { get; private set; }

        readonly List<EditOp> history = new List<EditOp>();
        readonly List<EditOp> redo = new List<EditOp>();

        public bool CanUndo { get { return history.Count > 0; } }
        public bool CanRedo { get { return redo.Count > 0; } }
        public int Width { get { return Preview != null ? Preview.Width : 0; } }
        public int Height { get { return Preview != null ? Preview.Height : 0; } }

        public CaptureItem(int id, Bitmap rawBmp)
        {
            Id = id;
            CapturedAt = DateTime.Now;
            Original = CloneArgb(rawBmp);
            rawBmp.Dispose();
            Shapes = new List<EditorShape>();
            Rebuild();
        }

        static Bitmap CloneArgb(Bitmap src)
        {
            var dst = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(dst))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(src, 0, 0);
            }
            return dst;
        }

        static Bitmap Composite(Bitmap baseImg, List<EditorShape> shapes, PixelFormat fmt)
        {
            var bmp = new Bitmap(baseImg.Width, baseImg.Height, fmt);
            using (var g = Graphics.FromImage(bmp))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(baseImg, 0, 0);
                g.CompositingMode = CompositingMode.SourceOver;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                foreach (var s in shapes) s.Draw(g, baseImg);
            }
            return bmp;
        }

        public void Apply(EditOp op)
        {
            history.Add(op);
            redo.Clear();
            Rebuild();
        }

        public bool Undo()
        {
            if (history.Count == 0) return false;
            var op = history[history.Count - 1];
            history.RemoveAt(history.Count - 1);
            redo.Add(op);
            Rebuild();
            return true;
        }

        public bool Redo()
        {
            if (redo.Count == 0) return false;
            var op = redo[redo.Count - 1];
            redo.RemoveAt(redo.Count - 1);
            history.Add(op);
            Rebuild();
            return true;
        }

        public bool ResetToOriginal()
        {
            if (!HasEffectiveChanges) return false;
            Apply(new EditOp { Kind = EditOpKind.Reset });
            return true;
        }

        public bool ClearShapes()
        {
            if (Shapes.Count == 0) return false;
            Apply(new EditOp { Kind = EditOpKind.ClearAll });
            return true;
        }

        public int NextNumber()
        {
            return Shapes.OfType<NumberShape>().Select(n => n.N).DefaultIfEmpty(0).Max() + 1;
        }

        public EditorShape HitTestTopShape(PointF imgPt, float tol)
        {
            for (int i = Shapes.Count - 1; i >= 0; i--)
                if (Shapes[i].HitTest(imgPt, tol)) return Shapes[i];
            return null;
        }

        public Bitmap RenderFinal()
        {
            return CloneArgb(Preview);
        }

        void Rebuild()
        {
            if (WorkingBase != null) WorkingBase.Dispose();
            WorkingBase = CloneArgb(Original);
            Shapes.Clear();

            foreach (var op in history)
            {
                switch (op.Kind)
                {
                    case EditOpKind.AddShape:
                        if (op.Shape != null) Shapes.Add(op.Shape);
                        break;
                    case EditOpKind.EraseShape:
                        if (op.Shape != null) Shapes.Remove(op.Shape);
                        break;
                    case EditOpKind.ClearAll:
                        Shapes.Clear();
                        break;
                    case EditOpKind.Reset:
                        WorkingBase.Dispose();
                        WorkingBase = CloneArgb(Original);
                        Shapes.Clear();
                        break;
                    case EditOpKind.Crop:
                        var r = Rectangle.Intersect(op.CropRect, new Rectangle(0, 0, WorkingBase.Width, WorkingBase.Height));
                        if (r.Width >= 2 && r.Height >= 2)
                        {
                            using (var merged = Composite(WorkingBase, Shapes, PixelFormat.Format32bppArgb))
                            {
                                var cropped = merged.Clone(r, PixelFormat.Format32bppArgb);
                                WorkingBase.Dispose();
                                WorkingBase = cropped;
                            }
                            Shapes.Clear();
                        }
                        break;
                }
            }

            if (Preview != null) Preview.Dispose();
            Preview = Composite(WorkingBase, Shapes, PixelFormat.Format32bppPArgb);
            HasEffectiveChanges = Shapes.Count > 0 || WorkingBase.Size != Original.Size;

            if (Thumbnail != null) Thumbnail.Dispose();
            Thumbnail = BuildThumbnail(Preview);
        }

        static Bitmap BuildThumbnail(Bitmap src)
        {
            var th = new Bitmap(ThumbW, ThumbH, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(th))
            {
                g.Clear(Color.FromArgb(245, 247, 251));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float scale = Math.Min((float)ThumbW / src.Width, (float)ThumbH / src.Height);
                int dw = Math.Max(1, (int)Math.Round(src.Width * scale));
                int dh = Math.Max(1, (int)Math.Round(src.Height * scale));
                int dx = (ThumbW - dw) / 2, dy = (ThumbH - dh) / 2;
                g.DrawImage(src, new Rectangle(dx, dy, dw, dh));
            }
            return th;
        }

        public void Dispose()
        {
            if (Original != null) { Original.Dispose(); Original = null; }
            if (WorkingBase != null) { WorkingBase.Dispose(); WorkingBase = null; }
            if (Preview != null) { Preview.Dispose(); Preview = null; }
            if (Thumbnail != null) { Thumbnail.Dispose(); Thumbnail = null; }
        }
    }

    // =====================================================================
    // 최근 캡처 목록 (메모리 전용 보관 — 종료/재부팅 시 자동 초기화)
    // =====================================================================
    internal class CaptureHistory : IDisposable
    {
        readonly Settings S;
        readonly List<CaptureItem> items = new List<CaptureItem>();
        int nextId = 1;

        public IList<CaptureItem> Items { get { return items; } }
        public int MaxCount { get { return Math.Max(10, Math.Min(100, S.CaptureHistoryMax)); } }
        public event Action Changed;

        public CaptureHistory(Settings s) { S = s; }

        void Raise() { if (Changed != null) Changed(); }

        public CaptureItem Add(Bitmap rawBmp)
        {
            var item = new CaptureItem(nextId++, rawBmp);
            items.Insert(0, item); // 최신순
            TrimInternal();
            Raise();
            return item;
        }

        public void Remove(CaptureItem item)
        {
            if (item == null || !items.Remove(item)) return;
            item.Dispose();
            Raise();
        }

        public void Clear()
        {
            if (items.Count == 0) return;
            foreach (var it in items) it.Dispose();
            items.Clear();
            Raise();
        }

        public void TrimToMax()
        {
            if (TrimInternal()) Raise();
        }

        bool TrimInternal()
        {
            bool changed = false;
            int max = MaxCount;
            while (items.Count > max)
            {
                var last = items[items.Count - 1];
                items.RemoveAt(items.Count - 1);
                last.Dispose();
                changed = true;
            }
            return changed;
        }

        public void Dispose()
        {
            foreach (var it in items) it.Dispose();
            items.Clear();
        }
    }
}
