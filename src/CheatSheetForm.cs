using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace ClickLens
{
    /// <summary>치트시트에 표시할 수 있는 단축키 항목 정의</summary>
    internal class CheatSheetItem
    {
        public readonly string Key;
        public readonly string Label;
        public readonly Func<Settings, string> GetHotkey;
        public readonly Func<TrayApp, bool> IsActive;
        public readonly Action<TrayApp> Trigger;
        public readonly bool DelayedTrigger;

        public CheatSheetItem(string key, string label, Func<Settings, string> getHotkey,
            Func<TrayApp, bool> isActive, Action<TrayApp> trigger, bool delayedTrigger = false)
        {
            Key = key;
            Label = label;
            GetHotkey = getHotkey;
            IsActive = isActive;
            Trigger = trigger;
            DelayedTrigger = delayedTrigger;
        }
    }

    internal static class CheatSheetCatalog
    {
        public static readonly CheatSheetItem[] All =
        {
            new CheatSheetItem("highlight",  "커서 강조",       s => s.HkHighlight,  a => a.S.HighlightEnabled,  a => a.ToggleHighlight()),
            new CheatSheetItem("click",      "클릭 효과",       s => s.HkClick,      a => a.S.ClickEnabled,      a => a.ToggleClick()),
            new CheatSheetItem("spotlight",  "스포트라이트",    s => s.HkSpotlight,  a => a.SpotlightOn,         a => a.ToggleSpotlight()),
            new CheatSheetItem("keys",       "키 입력 표시",    s => s.HkKeys,       a => a.S.KeysEnabled,       a => a.ToggleKeys()),
            new CheatSheetItem("magnifier",  "돋보기",          s => s.HkMagnifier,  a => a.MagnifierOn,         a => a.ToggleMagnifier()),
            new CheatSheetItem("draw",       "화면에 그리기",   s => s.HkDraw,       a => false,                 a => a.Capture.StartDraw(), true),
            new CheatSheetItem("cap_region", "영역 캡처",       s => s.HkCapRegion,  a => false,                 a => a.Capture.StartRegion(), true),
            new CheatSheetItem("cap_window", "현재 창 캡처",    s => s.HkCapWindow,  a => false,                 a => a.Capture.CaptureActiveWindow(), true),
            new CheatSheetItem("cap_full",   "전체 화면 캡처",  s => s.HkCapFull,    a => false,                 a => a.Capture.CaptureFullScreen(), true),
            new CheatSheetItem("cap_result", "캡처 결과창",     s => s.HkCapResult,  a => false,                 a => a.Capture.OpenResultWindow(), false),
            new CheatSheetItem("autoclick",  "자동 클릭",       s => s.HkAutoClick,  a => a.AutoClicker.Running, a => a.ToggleAutoClick()),
            new CheatSheetItem("macro_rec",  "매크로 기록",     s => s.HkMacroRec,   a => a.Macro.Recording,     a => a.ToggleMacroRecord()),
            new CheatSheetItem("macro_play", "매크로 재생",     s => s.HkMacroPlay,  a => a.Macro.Playing,       a => a.ToggleMacroPlay()),
            new CheatSheetItem("cheatsheet", "치트시트",        s => s.HkCheatSheet, a => a.CheatSheetVisible,   a => a.ToggleCheatSheet()),
        };

        public static List<CheatSheetItem> GetOrdered(Settings s)
        {
            var byKey = All.ToDictionary(x => x.Key, StringComparer.OrdinalIgnoreCase);
            var list = new List<CheatSheetItem>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(s.CheatSheetOrder))
            {
                foreach (var raw in s.CheatSheetOrder.Split(','))
                {
                    string k = raw.Trim();
                    CheatSheetItem item;
                    if (k.Length > 0 && seen.Add(k) && byKey.TryGetValue(k, out item))
                        list.Add(item);
                }
            }
            foreach (var item in All)
                if (seen.Add(item.Key)) list.Add(item);
            return list;
        }

        public static HashSet<string> GetHidden(Settings s)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(s.CheatSheetHidden))
            {
                foreach (var raw in s.CheatSheetHidden.Split(','))
                {
                    string k = raw.Trim();
                    if (k.Length > 0) set.Add(k);
                }
            }
            return set;
        }

        public static void SaveOrder(Settings s, IEnumerable<CheatSheetItem> items)
        {
            s.CheatSheetOrder = string.Join(",", items.Select(x => x.Key));
        }

        public static void SaveHidden(Settings s, HashSet<string> hidden)
        {
            s.CheatSheetHidden = string.Join(",", All.Where(x => hidden.Contains(x.Key)).Select(x => x.Key));
        }

        public static List<CheatSheetItem> GetVisibleRows(Settings s)
        {
            var hidden = GetHidden(s);
            var rows = new List<CheatSheetItem>();
            foreach (var it in GetOrdered(s))
            {
                if (hidden.Contains(it.Key)) continue;
                if (s.CheatSheetHideEmpty && (HotkeyText.Parse(it.GetHotkey(s)) & Keys.KeyCode) == Keys.None) continue;
                rows.Add(it);
            }
            return rows;
        }
    }

    /// <summary>항상 위 · 포커스를 빼앗지 않는 반투명 단축키 치트시트 창</summary>
    internal class CheatSheetForm : Form
    {
        const int WM_MOUSEACTIVATE = 0x0021;
        const int MA_NOACTIVATE = 3;
        const int GWL_EXSTYLE = -20;

        readonly TrayApp app;
        readonly Settings S;
        readonly ContextMenuStrip ctx;
        readonly ToolTip tip;

        List<CheatSheetItem> visibleRows = new List<CheatSheetItem>();
        float sc = 1f;
        int headerH = 34, rowH = 26, padBottom = 8, cornerRad = 12;
        RectangleF[] btnRects = new RectangleF[3]; // 0=설정, 1=접기/펼치기, 2=닫기
        RectangleF[] rowRects = new RectangleF[0];

        Font fontTitle, fontRow, fontKey, fontEmpty;
        float fontScaleCached = -1f;

        int hoverBtn = -1, hoverRow = -1;
        string lastTipText = "";
        bool mouseDown, dragging;
        Point dragStartScreen, dragStartForm;

        public CheatSheetForm(TrayApp app)
        {
            this.app = app;
            S = app.S;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            StartPosition = FormStartPosition.Manual;
            Text = AppInfo.Name + " 치트시트";
            Icon = app.AppIcon;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);

            tip = new ToolTip { InitialDelay = 350, ReshowDelay = 200, AutoPopDelay = 3000 };

            ctx = new ContextMenuStrip { Font = new Font("맑은 고딕", 9.5f) };
            ctx.Opening += (s, e) => BuildContextMenu();
            ContextMenuStrip = ctx;

            FormClosing += (s, e) =>
            {
                if (app.IsExiting || e.CloseReason != CloseReason.UserClosing) return;
                e.Cancel = true;
                app.SetCheatSheetEnabled(false);
            };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE;
                if (S != null && S.CheatSheetClickThrough) cp.ExStyle |= Native.WS_EX_TRANSPARENT;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_MOUSEACTIVATE) { m.Result = (IntPtr)MA_NOACTIVATE; return; }
            base.WndProc(ref m);
        }

        void BuildContextMenu()
        {
            ctx.Items.Clear();
            ctx.Items.Add("치트시트 설정...", null, (s, e) => app.ShowSettings("치트시트"));
            ctx.Items.Add(S.CheatSheetCollapsed ? "펼치기" : "접기", null, (s, e) =>
            {
                S.CheatSheetCollapsed = !S.CheatSheetCollapsed;
                S.Save();
                RefreshContent();
            });
            var ct = new ToolStripMenuItem("클릭 통과 (작업 방해 안 함)") { Checked = S.CheatSheetClickThrough };
            ct.Click += (s, e) =>
            {
                S.CheatSheetClickThrough = !S.CheatSheetClickThrough;
                S.Save();
                app.RefreshCheatSheet();
                app.Notify("치트시트 클릭 통과 " + (S.CheatSheetClickThrough ? "켬" : "끔"));
            };
            ctx.Items.Add(ct);
            ctx.Items.Add("기본 위치로 옮기기", null, (s, e) => app.ResetCheatSheetPosition());
            ctx.Items.Add(new ToolStripSeparator());
            ctx.Items.Add("숨기기", null, (s, e) =>
            {
                app.SetCheatSheetEnabled(false);
                app.Notify("치트시트 숨김 · " + HotkeyText.Pretty(S.HkCheatSheet) + "로 다시 표시", 2200);
            });
        }

        public void ShowInactive()
        {
            RefreshContent();
            if (!Visible)
            {
                Show();
                ApplyWindowStyle();
                Native.SetWindowPos(Handle, Native.HWND_TOPMOST, Left, Top, Width, Height,
                    Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
            }
        }

        void EnsureFonts(float scale)
        {
            if (Math.Abs(scale - fontScaleCached) < 0.01f && fontTitle != null) return;
            DisposeFonts();
            fontScaleCached = scale;
            fontTitle = new Font("맑은 고딕", 9.0f * scale, FontStyle.Bold);
            fontRow = new Font("맑은 고딕", 8.8f * scale, FontStyle.Regular);
            fontKey = new Font("Consolas", 8.3f * scale, FontStyle.Bold);
            fontEmpty = new Font("맑은 고딕", 8.4f * scale, FontStyle.Regular);
        }

        void DisposeFonts()
        {
            if (fontTitle != null) { fontTitle.Dispose(); fontTitle = null; }
            if (fontRow != null) { fontRow.Dispose(); fontRow = null; }
            if (fontKey != null) { fontKey.Dispose(); fontKey = null; }
            if (fontEmpty != null) { fontEmpty.Dispose(); fontEmpty = null; }
        }

        public void RefreshContent()
        {
            if (IsDisposed) return;

            bool hasSaved = S.CheatSheetX != int.MinValue && S.CheatSheetY != int.MinValue;
            Point refPt = hasSaved ? new Point(S.CheatSheetX, S.CheatSheetY) : Screen.PrimaryScreen.WorkingArea.Location;
            sc = Math.Max(1f, Native.ScaleAt(refPt));
            EnsureFonts(sc);

            visibleRows = CheatSheetCatalog.GetVisibleRows(S);
            headerH = (int)Math.Round(34 * sc);
            rowH = (int)Math.Round(26 * sc);
            padBottom = (int)Math.Round(8 * sc);
            cornerRad = (int)Math.Round(12 * sc);

            int padX = (int)Math.Round(12 * sc);
            int maxLabelW = TextRenderer.MeasureText("ClickLens 단축키", fontTitle).Width;
            int maxKeyW = 0;

            foreach (var it in visibleRows)
            {
                int lw = TextRenderer.MeasureText(it.Label, fontRow).Width;
                string hk = HotkeyText.Pretty(it.GetHotkey(S));
                int kw = TextRenderer.MeasureText(hk, fontKey).Width + (int)Math.Round(14 * sc);
                if (lw > maxLabelW) maxLabelW = lw;
                if (kw > maxKeyW) maxKeyW = kw;
            }

            int headerNeed = TextRenderer.MeasureText("ClickLens 단축키", fontTitle).Width + (int)Math.Round(108 * sc);
            int rowsNeed = maxLabelW + maxKeyW + (int)Math.Round(54 * sc);
            int targetW = Math.Max((int)Math.Round(246 * sc), Math.Max(headerNeed, rowsNeed));

            int bodyH;
            if (S.CheatSheetCollapsed) bodyH = 0;
            else if (visibleRows.Count == 0) bodyH = (int)Math.Round(38 * sc);
            else bodyH = visibleRows.Count * rowH + padBottom;

            int targetH = headerH + bodyH;
            Size = new Size(targetW, targetH);

            // Header buttons (right-aligned: 0=설정, 1=접기/펼치기, 2=닫기)
            float bs = 22f * sc, by = (headerH - bs) / 2f, bgap = 3f * sc;
            float rx = targetW - 8f * sc;
            btnRects[2] = new RectangleF(rx - bs, by, bs, bs);
            btnRects[1] = new RectangleF(btnRects[2].Left - bgap - bs, by, bs, bs);
            btnRects[0] = new RectangleF(btnRects[1].Left - bgap - bs, by, bs, bs);

            rowRects = new RectangleF[visibleRows.Count];
            int ry = headerH + (int)Math.Round(4 * sc);
            for (int i = 0; i < visibleRows.Count; i++)
            {
                rowRects[i] = new RectangleF(padX - 6 * sc, ry, targetW - (padX - 6 * sc) * 2, rowH);
                ry += rowH;
            }

            // Position & clamp to working area
            Rectangle wa;
            int px, py;
            if (!hasSaved)
            {
                wa = Screen.PrimaryScreen.WorkingArea;
                int margin = (int)Math.Round(18 * sc);
                px = wa.Right - targetW - margin;
                py = wa.Bottom - targetH - margin;
            }
            else
            {
                wa = Screen.FromPoint(refPt).WorkingArea;
                px = Math.Max(wa.Left, Math.Min(wa.Right - targetW, S.CheatSheetX));
                py = Math.Max(wa.Top, Math.Min(wa.Bottom - targetH, S.CheatSheetY));
            }
            Location = new Point(px, py);

            ApplyWindowStyle();
            Invalidate();
        }

        void ApplyWindowStyle()
        {
            double op = Math.Max(30, Math.Min(98, S.CheatSheetOpacity)) / 100.0;
            if (Math.Abs(Opacity - op) > 0.005) Opacity = op;

            var oldRgn = Region;
            IntPtr hrgn = Native.CreateRoundRectRgn(0, 0, Width + 1, Height + 1, cornerRad * 2, cornerRad * 2);
            try { Region = Region.FromHrgn(hrgn); }
            finally { Native.DeleteObject(hrgn); }
            if (oldRgn != null) oldRgn.Dispose();

            if (IsHandleCreated)
            {
                int ex = Native.GetWindowLong(Handle, GWL_EXSTYLE);
                int desired = ex | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE;
                if (S.CheatSheetClickThrough) desired |= Native.WS_EX_TRANSPARENT;
                else desired &= ~Native.WS_EX_TRANSPARENT;
                if (desired != ex)
                {
                    Native.SetWindowLong(Handle, GWL_EXSTYLE, desired);
                    Native.SetWindowPos(Handle, Native.HWND_TOPMOST, Left, Top, Width, Height,
                        Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                }
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            bool dark = S.CheatSheetTheme == 0;
            Color colBg = dark ? Color.FromArgb(24, 28, 36) : Color.FromArgb(250, 252, 255);
            Color colHdr = dark ? Color.FromArgb(32, 38, 51) : Color.FromArgb(236, 241, 249);
            Color colBorder = dark ? Color.FromArgb(62, 72, 92) : Color.FromArgb(196, 206, 224);
            Color colDivider = dark ? Color.FromArgb(48, 56, 72) : Color.FromArgb(218, 226, 238);
            Color colText = dark ? Color.FromArgb(241, 245, 249) : Color.FromArgb(30, 41, 59);
            Color colMuted = dark ? Color.FromArgb(148, 163, 184) : Color.FromArgb(100, 116, 139);
            Color colHover = dark ? Color.FromArgb(41, 49, 66) : Color.FromArgb(228, 238, 254);
            Color colKeyBg = dark ? Color.FromArgb(43, 51, 68) : Color.FromArgb(235, 243, 255);
            Color colKeyBd = dark ? Color.FromArgb(72, 84, 110) : Color.FromArgb(182, 206, 246);
            Color colKeyTxt = dark ? Color.FromArgb(147, 197, 253) : Color.FromArgb(29, 78, 216);
            Color colAccent = Color.FromArgb(61, 123, 255);
            Color colOn = Color.FromArgb(52, 199, 89);
            Color colOffDot = dark ? Color.FromArgb(74, 84, 102) : Color.FromArgb(203, 213, 225);

            g.Clear(colBg);

            // Header bar
            using (var hb = new SolidBrush(colHdr)) g.FillRectangle(hb, 0, 0, Width, headerH);
            if (!S.CheatSheetCollapsed)
                using (var dp = new Pen(colDivider, 1f)) g.DrawLine(dp, 0, headerH - 1, Width, headerH - 1);

            float dotSz = 8f * sc;
            using (var ab = new SolidBrush(colAccent))
                g.FillEllipse(ab, 12f * sc, (headerH - dotSz) / 2f, dotSz, dotSz);

            var titleRect = new Rectangle((int)Math.Round(25 * sc), 0, (int)Math.Round(btnRects[0].Left - 28 * sc), headerH);
            TextRenderer.DrawText(g, "ClickLens 단축키", fontTitle, titleRect, colText,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Header icon buttons
            DrawHeaderButton(g, 0, btnRects[0], colMuted, colText, colHover, dark);
            DrawHeaderButton(g, 1, btnRects[1], colMuted, colText, colHover, dark);
            DrawHeaderButton(g, 2, btnRects[2], colMuted, Color.White, Color.FromArgb(232, 72, 72), dark);

            // Body rows
            if (!S.CheatSheetCollapsed)
            {
                if (visibleRows.Count == 0)
                {
                    var er = new Rectangle(8, headerH, Width - 16, Height - headerH);
                    TextRenderer.DrawText(g, "표시할 항목이 없습니다 (⚙ 설정)", fontEmpty, er, colMuted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
                else
                {
                    float sDot = 6f * sc;
                    float padL = 12f * sc;
                    float padR = 10f * sc;
                    for (int i = 0; i < visibleRows.Count; i++)
                    {
                        var it = visibleRows[i];
                        var rr = rowRects[i];
                        if (i == hoverRow)
                        {
                            using (var hp = LayeredWindow.RoundRect(rr, 5f * sc))
                            using (var hb = new SolidBrush(colHover))
                                g.FillPath(hb, hp);
                        }

                        bool active = false;
                        try { active = it.IsActive(app); } catch { }
                        using (var db = new SolidBrush(active ? colOn : colOffDot))
                            g.FillEllipse(db, padL, rr.Y + (rr.Height - sDot) / 2f, sDot, sDot);

                        string hk = HotkeyText.Pretty(it.GetHotkey(S));
                        int kw = TextRenderer.MeasureText(hk, fontKey).Width + (int)Math.Round(12 * sc);
                        int kh = (int)Math.Round(18 * sc);
                        var kr = new RectangleF(Width - padR - kw, rr.Y + (rr.Height - kh) / 2f, kw, kh);

                        using (var kp = LayeredWindow.RoundRect(kr, 4.5f * sc))
                        using (var kb = new SolidBrush(colKeyBg))
                        using (var kbd = new Pen(colKeyBd, 1f))
                        {
                            g.FillPath(kb, kp);
                            g.DrawPath(kbd, kp);
                        }

                        TextRenderer.DrawText(g, hk, fontKey, Rectangle.Round(kr), colKeyTxt,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                        var lr = new Rectangle((int)Math.Round(padL + sDot + 8 * sc), (int)Math.Round(rr.Y),
                            Math.Max(10, (int)Math.Round(kr.Left - (padL + sDot + 12 * sc))), (int)Math.Round(rr.Height));
                        TextRenderer.DrawText(g, it.Label, fontRow, lr, active ? colText : (dark ? Color.FromArgb(224, 230, 240) : colText),
                            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    }
                }
            }

            // Crisp rounded outer border
            using (var bp = LayeredWindow.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), cornerRad))
            using (var pen = new Pen(colBorder, 1.2f))
                g.DrawPath(pen, bp);
        }

        void DrawHeaderButton(Graphics g, int idx, RectangleF r, Color normCol, Color hoverCol, Color hoverBg, bool dark)
        {
            bool hv = hoverBtn == idx;
            if (hv)
            {
                using (var bp = LayeredWindow.RoundRect(r, 5f * sc))
                using (var bb = new SolidBrush(hoverBg))
                    g.FillPath(bb, bp);
            }
            Color c = hv ? hoverCol : normCol;
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            float s = 4.2f * sc;
            using (var p = new Pen(c, Math.Max(1.3f, 1.5f * sc)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (idx == 0) // Settings gear (minimal crisp icon)
                {
                    float ro = 4.6f * sc, ri = 2.0f * sc;
                    g.DrawEllipse(p, cx - ri, cy - ri, ri * 2, ri * 2);
                    for (int k = 0; k < 6; k++)
                    {
                        double ang = k * Math.PI / 3.0;
                        float x1 = cx + (float)(Math.Cos(ang) * (ro - 1.5 * sc));
                        float y1 = cy + (float)(Math.Sin(ang) * (ro - 1.5 * sc));
                        float x2 = cx + (float)(Math.Cos(ang) * (ro + 0.6 * sc));
                        float y2 = cy + (float)(Math.Sin(ang) * (ro + 0.6 * sc));
                        g.DrawLine(p, x1, y1, x2, y2);
                    }
                    g.DrawEllipse(p, cx - ro + 1.2f * sc, cy - ro + 1.2f * sc, (ro - 1.2f * sc) * 2, (ro - 1.2f * sc) * 2);
                }
                else if (idx == 1) // Collapse ▾ / Expand ▸
                {
                    if (S.CheatSheetCollapsed)
                        g.DrawLines(p, new[] { new PointF(cx - s * 0.45f, cy - s * 0.85f), new PointF(cx + s * 0.45f, cy), new PointF(cx - s * 0.45f, cy + s * 0.85f) });
                    else
                        g.DrawLines(p, new[] { new PointF(cx - s * 0.85f, cy - s * 0.35f), new PointF(cx, cy + s * 0.55f), new PointF(cx + s * 0.85f, cy - s * 0.35f) });
                }
                else // Close ×
                {
                    g.DrawLine(p, cx - s * 0.8f, cy - s * 0.8f, cx + s * 0.8f, cy + s * 0.8f);
                    g.DrawLine(p, cx + s * 0.8f, cy - s * 0.8f, cx - s * 0.8f, cy + s * 0.8f);
                }
            }
        }

        // =====================================================================
        // 마우스 조작 (드래그 이동 / 클릭 실행 / 헤더 버튼)
        // =====================================================================
        void UpdateHover(Point pt)
        {
            int nb = -1, nr = -1;
            for (int i = 0; i < btnRects.Length; i++)
                if (btnRects[i].Contains(pt)) { nb = i; break; }

            if (nb < 0 && !S.CheatSheetCollapsed)
            {
                for (int i = 0; i < rowRects.Length; i++)
                    if (rowRects[i].Contains(pt)) { nr = i; break; }
            }

            if (nb != hoverBtn || nr != hoverRow)
            {
                hoverBtn = nb;
                hoverRow = nr;
                Cursor = (nb >= 0 || nr >= 0) ? Cursors.Hand : Cursors.SizeAll;
                string newTip = nb == 0 ? "치트시트 설정" :
                                nb == 1 ? (S.CheatSheetCollapsed ? "펼치기" : "접기") :
                                nb == 2 ? "치트시트 숨기기" :
                                nr >= 0 ? "클릭하여 실행 · 제목 줄 드래그로 이동" : "";
                if (newTip != lastTipText) { lastTipText = newTip; tip.SetToolTip(this, newTip); }
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            mouseDown = true;
            dragging = false;
            dragStartScreen = Cursor.Position;
            dragStartForm = Location;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (mouseDown)
            {
                Point cur = Cursor.Position;
                int dx = cur.X - dragStartScreen.X, dy = cur.Y - dragStartScreen.Y;
                if (!dragging && (Math.Abs(dx) > 4 || Math.Abs(dy) > 4)) dragging = true;
                if (dragging) Location = new Point(dragStartForm.X + dx, dragStartForm.Y + dy);
                return;
            }
            UpdateHover(e.Location);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !mouseDown) return;
            mouseDown = false;
            Capture = false;

            if (dragging)
            {
                dragging = false;
                var wa = Screen.FromPoint(new Point(Left + Width / 2, Top + Height / 2)).WorkingArea;
                int nx = Math.Max(wa.Left, Math.Min(wa.Right - Width, Left));
                int ny = Math.Max(wa.Top, Math.Min(wa.Bottom - Height, Top));
                Location = new Point(nx, ny);
                S.CheatSheetX = nx;
                S.CheatSheetY = ny;
                S.Save();
                return;
            }

            // Click on header button
            for (int i = 0; i < btnRects.Length; i++)
            {
                if (!btnRects[i].Contains(e.Location)) continue;
                if (i == 0) app.ShowSettings("치트시트");
                else if (i == 1)
                {
                    S.CheatSheetCollapsed = !S.CheatSheetCollapsed;
                    S.Save();
                    RefreshContent();
                }
                else if (i == 2)
                {
                    app.SetCheatSheetEnabled(false);
                    app.Notify("치트시트 숨김 · " + HotkeyText.Pretty(S.HkCheatSheet) + "로 다시 표시", 2200);
                }
                return;
            }

            // Click on row -> trigger feature
            if (!S.CheatSheetCollapsed)
            {
                for (int i = 0; i < rowRects.Length; i++)
                {
                    if (!rowRects[i].Contains(e.Location)) continue;
                    var item = visibleRows[i];
                    if (item.DelayedTrigger)
                    {
                        var t = new Timer { Interval = 120 };
                        t.Tick += (s2, e2) => { t.Stop(); t.Dispose(); try { item.Trigger(app); } catch (Exception ex) { Program.LogError(ex); } };
                        t.Start();
                    }
                    else
                    {
                        try { item.Trigger(app); } catch (Exception ex) { Program.LogError(ex); }
                    }
                    Invalidate();
                    return;
                }
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!mouseDown && (hoverBtn != -1 || hoverRow != -1))
            {
                hoverBtn = -1; hoverRow = -1;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeFonts();
                if (tip != null) tip.Dispose();
                if (ctx != null) ctx.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
