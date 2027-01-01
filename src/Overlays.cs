using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ClickLens
{
    // =====================================================================
    // 커서 강조 + 클릭 효과
    // =====================================================================
    internal class CursorOverlay : LayeredWindow
    {
        class Ripple { public Point Pt; public Color Color; public long Start; }

        readonly Settings S;
        readonly List<Ripple> ripples = new List<Ripple>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        MouseBtn pressed = MouseBtn.None;
        bool dirty = true, cursorHidden;
        int size;
        float scale = 1f;
        public bool Suspended; // 그리기/캡처 중 잠시 숨김

        public CursorOverlay(Settings s) { S = s; }

        public bool Animating { get { return ripples.Count > 0; } }

        bool Active
        {
            get
            {
                if (Suspended || cursorHidden) return false;
                return S.HighlightEnabled || ripples.Count > 0 || (S.ClickEnabled && pressed != MouseBtn.None);
            }
        }

        public void Invalidate() { dirty = true; }

        Color ClickColor(MouseBtn b)
        {
            switch (b)
            {
                case MouseBtn.Right: return S.ClickRightColor;
                case MouseBtn.Middle: return S.ClickMiddleColor;
                default: return S.ClickLeftColor;
            }
        }

        public void OnMouse(MouseEvt e)
        {
            switch (e.Kind)
            {
                case MouseKind.Move:
                    if (Visible && !Animating && !dirty) MoveTo(e.Pt.X - size / 2, e.Pt.Y - size / 2);
                    break;
                case MouseKind.Down:
                    if (e.Button == MouseBtn.X1 || e.Button == MouseBtn.X2) break;
                    pressed = e.Button;
                    if (S.ClickEnabled)
                        ripples.Add(new Ripple { Pt = e.Pt, Color = ClickColor(e.Button), Start = clock.ElapsedMilliseconds });
                    dirty = true;
                    break;
                case MouseKind.Up:
                    if (e.Button == pressed) { pressed = MouseBtn.None; dirty = true; }
                    break;
            }
        }

        /// <summary>프레임마다 호출 (약 60fps)</summary>
        public void Tick(Point cursor)
        {
            // 커서가 숨겨진 상태(동영상 전체화면 등)면 강조도 숨김
            var ci = new Native.CURSORINFO { cbSize = Marshal.SizeOf(typeof(Native.CURSORINFO)) };
            bool hidden = Native.GetCursorInfo(ref ci) && (ci.flags & 1) == 0;
            if (hidden != cursorHidden) { cursorHidden = hidden; dirty = true; }

            long now = clock.ElapsedMilliseconds;
            ripples.RemoveAll(r => now - r.Start > Math.Max(50, S.ClickDuration));

            if (!Active) { Hide(); return; }

            float sc = Native.ScaleAt(cursor);
            if (Math.Abs(sc - scale) > 0.01f) { scale = sc; dirty = true; }

            if (dirty || Animating || !Visible)
            {
                Render(cursor, now);
                dirty = false;
                if (!Visible) Show();
            }
            else if (Bounds.X != cursor.X - size / 2 || Bounds.Y != cursor.Y - size / 2)
            {
                MoveTo(cursor.X - size / 2, cursor.Y - size / 2);
            }
        }

        void Render(Point cursor, long now)
        {
            float hr = S.HighlightRadius * scale;
            float ring = Math.Max(1, S.HighlightRingWidth * scale);
            float cr = S.ClickRadius * scale;
            int half = (int)Math.Ceiling(Math.Max(hr + ring, cr) + 6 * scale);
            size = half * 2;

            using (var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var g = NewGraphics(bmp))
                {
                    float c = half;

                    // 1) 커서 강조
                    if (S.HighlightEnabled)
                    {
                        Color col = S.HighlightColor;
                        if (pressed != MouseBtn.None && S.HighlightPressColor && S.ClickEnabled) col = ClickColor(pressed);
                        col = Settings.WithOpacity(col, S.HighlightOpacity);
                        if (S.HighlightStyle == 0)
                            using (var b = new SolidBrush(col)) g.FillEllipse(b, c - hr, c - hr, hr * 2, hr * 2);
                        else
                        {
                            Color strong = Color.FromArgb(Math.Min(255, col.A + 90), col);
                            using (var p = new Pen(strong, ring)) g.DrawEllipse(p, c - hr, c - hr, hr * 2, hr * 2);
                        }
                    }
                    else if (pressed != MouseBtn.None && S.ClickEnabled)
                    {
                        // 강조는 꺼져 있어도 누르는 동안 작은 점 표시
                        float dr = 9 * scale;
                        using (var b = new SolidBrush(Color.FromArgb(150, ClickColor(pressed)))) g.FillEllipse(b, c - dr, c - dr, dr * 2, dr * 2);
                    }

                    // 2) 클릭 파동
                    foreach (var r in ripples)
                    {
                        float t = Math.Min(1f, (now - r.Start) / (float)Math.Max(50, S.ClickDuration));
                        float ease = 1 - (1 - t) * (1 - t) * (1 - t);
                        float rad = 6 * scale + (cr - 6 * scale) * ease;
                        int a = (int)(230 * (1 - t));
                        float ox = c + (r.Pt.X - cursor.X), oy = c + (r.Pt.Y - cursor.Y);
                        using (var b = new SolidBrush(Color.FromArgb(a / 4, r.Color))) g.FillEllipse(b, ox - rad, oy - rad, rad * 2, rad * 2);
                        using (var p = new Pen(Color.FromArgb(a, r.Color), Math.Max(2, 3.5f * scale))) g.DrawEllipse(p, ox - rad, oy - rad, rad * 2, rad * 2);
                    }
                }
                SetBitmap(bmp, cursor.X - half, cursor.Y - half);
            }
        }

        /// <summary>캡처 비트맵 위에 현재 커서 강조 및 클릭 효과를 직접 그림</summary>
        public void DrawForCapture(Graphics g, Rectangle vs, Point cursor)
        {
            var ci = new Native.CURSORINFO { cbSize = Marshal.SizeOf(typeof(Native.CURSORINFO)) };
            if (Native.GetCursorInfo(ref ci) && (ci.flags & 1) == 0) return;

            long now = clock.ElapsedMilliseconds;
            ripples.RemoveAll(r => now - r.Start > Math.Max(50, S.ClickDuration));

            if (!S.HighlightEnabled && !(S.ClickEnabled && (ripples.Count > 0 || pressed != MouseBtn.None)))
                return;

            float sc = Native.ScaleAt(cursor);
            float hr = S.HighlightRadius * sc;
            float ring = Math.Max(1, S.HighlightRingWidth * sc);
            float cr = S.ClickRadius * sc;
            float cx = cursor.X - vs.X, cy = cursor.Y - vs.Y;

            var st = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                // 1) 커서 강조
                if (S.HighlightEnabled)
                {
                    Color col = S.HighlightColor;
                    if (pressed != MouseBtn.None && S.HighlightPressColor && S.ClickEnabled) col = ClickColor(pressed);
                    col = Settings.WithOpacity(col, S.HighlightOpacity);
                    if (S.HighlightStyle == 0)
                        using (var b = new SolidBrush(col)) g.FillEllipse(b, cx - hr, cy - hr, hr * 2, hr * 2);
                    else
                    {
                        Color strong = Color.FromArgb(Math.Min(255, col.A + 90), col);
                        using (var p = new Pen(strong, ring)) g.DrawEllipse(p, cx - hr, cy - hr, hr * 2, hr * 2);
                    }
                }
                else if (pressed != MouseBtn.None && S.ClickEnabled)
                {
                    float dr = 9 * sc;
                    using (var b = new SolidBrush(Color.FromArgb(150, ClickColor(pressed)))) g.FillEllipse(b, cx - dr, cy - dr, dr * 2, dr * 2);
                }

                // 2) 클릭 파동
                if (S.ClickEnabled)
                {
                    foreach (var r in ripples)
                    {
                        float t = Math.Min(1f, (now - r.Start) / (float)Math.Max(50, S.ClickDuration));
                        float ease = 1 - (1 - t) * (1 - t) * (1 - t);
                        float rad = 6 * sc + (cr - 6 * sc) * ease;
                        int a = (int)(230 * (1 - t));
                        float ox = r.Pt.X - vs.X, oy = r.Pt.Y - vs.Y;
                        using (var b = new SolidBrush(Color.FromArgb(a / 4, r.Color))) g.FillEllipse(b, ox - rad, oy - rad, rad * 2, rad * 2);
                        using (var p = new Pen(Color.FromArgb(a, r.Color), Math.Max(2, 3.5f * sc))) g.DrawEllipse(p, ox - rad, oy - rad, rad * 2, rad * 2);
                    }
                }
            }
            finally { g.Restore(st); }
        }
    }

    // =====================================================================
    // 스포트라이트: 화면을 어둡게 하고 커서 주변만 밝게
    // =====================================================================
    internal class Spotlight : NativeWindow, IDisposable
    {
        [DllImport("gdi32.dll")] static extern IntPtr GetStockObject(int i);

        readonly Settings S;
        Rectangle vs;
        Point lastPt = new Point(int.MinValue, 0);
        int lastR = -1;
        public bool Visible { get; private set; }

        public Spotlight(Settings s)
        {
            S = s;
            var cp = new CreateParams
            {
                Caption = AppInfo.Name + " Spotlight",
                Style = Native.WS_POPUP,
                ExStyle = Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW |
                          Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE,
                X = -32000, Y = -32000, Width = 1, Height = 1
            };
            CreateHandle(cp);
        }

        public void Show()
        {
            vs = SystemInformation.VirtualScreen;
            ApplyOpacity();
            lastR = -1;
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, vs.X, vs.Y, vs.Width, vs.Height, Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
            Visible = true;
            Update(Native.CursorPos());
        }

        public void Hide()
        {
            if (!Visible) return;
            Native.ShowWindow(Handle, Native.SW_HIDE);
            Visible = false;
        }

        public void ApplyOpacity()
        {
            Native.SetLayeredWindowAttributes(Handle, 0, (byte)(Math.Max(10, Math.Min(95, S.SpotlightDarkness)) * 255 / 100), Native.LWA_ALPHA);
        }

        public void Update(Point pt)
        {
            if (!Visible) return;
            int r = (int)(S.SpotlightRadius * Native.ScaleAt(pt));
            if (pt == lastPt && r == lastR) return;
            lastPt = pt; lastR = r;
            int cx = pt.X - vs.X, cy = pt.Y - vs.Y;
            IntPtr full = Native.CreateRectRgn(0, 0, vs.Width, vs.Height);
            IntPtr hole = Native.CreateEllipticRgn(cx - r, cy - r, cx + r, cy + r);
            Native.CombineRgn(full, full, hole, Native.RGN_DIFF);
            Native.DeleteObject(hole);
            Native.SetWindowRgn(Handle, full, true); // full 은 시스템이 소유
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_PAINT)
            {
                Native.PAINTSTRUCT ps;
                IntPtr hdc = Native.BeginPaint(m.HWnd, out ps);
                var rc = new Native.RECT { Left = 0, Top = 0, Right = vs.Width, Bottom = vs.Height };
                Native.FillRect(hdc, ref rc, GetStockObject(4 /*BLACK_BRUSH*/));
                Native.EndPaint(m.HWnd, ref ps);
                return;
            }
            if (m.Msg == Native.WM_ERASEBKGND) { m.Result = new IntPtr(1); return; }
            base.WndProc(ref m);
        }

        public void Dispose() { if (Handle != IntPtr.Zero) DestroyHandle(); }
    }

    // =====================================================================
    // 누른 키 화면 표시
    // =====================================================================
    internal class KeyDisplay : LayeredWindow
    {
        class Entry { public string Text; public long Time; public bool IsText; public int Count = 1; }

        readonly Settings S;
        readonly List<Entry> entries = new List<Entry>();
        readonly HashSet<int> held = new HashSet<int>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        bool dirty;

        public KeyDisplay(Settings s) { S = s; }

        public bool Busy { get { return entries.Count > 0; } }

        static readonly HashSet<Keys> special = new HashSet<Keys>
        {
            Keys.Return, Keys.Escape, Keys.Tab, Keys.Back, Keys.Delete, Keys.Insert, Keys.Home, Keys.End,
            Keys.PageUp, Keys.PageDown, Keys.Up, Keys.Down, Keys.Left, Keys.Right, Keys.PrintScreen,
            Keys.F1, Keys.F2, Keys.F3, Keys.F4, Keys.F5, Keys.F6, Keys.F7, Keys.F8, Keys.F9, Keys.F10, Keys.F11, Keys.F12
        };

        string Mods(bool includeShift)
        {
            string s = "";
            if (GlobalHooks.CtrlDown) s += "Ctrl + ";
            if (GlobalHooks.AltDown) s += "Alt + ";
            if (GlobalHooks.WinDown) s += "Win + ";
            if (includeShift && GlobalHooks.ShiftDown) s += "Shift + ";
            return s;
        }

        public void OnKey(KeyEvt e)
        {
            if (e.Ours) return;
            if (!e.Down) { held.Remove(e.Vk); return; }
            if (held.Contains(e.Vk)) return; // 길게 누름 반복 무시
            held.Add(e.Vk);

            Keys code = (Keys)e.Vk;
            if (HotkeyText.IsModifier(code)) return;
            bool combo = GlobalHooks.CtrlDown || GlobalHooks.AltDown || GlobalHooks.WinDown;
            long now = clock.ElapsedMilliseconds;

            if (!combo)
            {
                string ch = KeyNames.CharOf(code, GlobalHooks.ShiftDown);
                if (ch != null)
                {
                    if (S.KeysMode == 1) return; // 조합키만
                    var last = entries.Count > 0 ? entries[entries.Count - 1] : null;
                    if (last != null && last.IsText && now - last.Time < 1500 && last.Text.Length < 32)
                    {
                        last.Text += ch; last.Time = now;
                    }
                    else Add(new Entry { Text = ch, IsText = true, Time = now });
                    dirty = true;
                    return;
                }
                if (S.KeysMode == 1 && !special.Contains(code) && !GlobalHooks.ShiftDown) return;
            }
            AddOrCount(Mods(true) + KeyNames.Name(code), now);
        }

        public void OnMouse(MouseEvt e)
        {
            if (!S.KeysShowMouse || e.Ours || e.Kind != MouseKind.Down) return;
            string name;
            switch (e.Button)
            {
                case MouseBtn.Left: name = "좌클릭"; break;
                case MouseBtn.Right: name = "우클릭"; break;
                case MouseBtn.Middle: name = "휠클릭"; break;
                default: return;
            }
            AddOrCount(Mods(true) + name, clock.ElapsedMilliseconds);
        }

        void AddOrCount(string text, long now)
        {
            var last = entries.Count > 0 ? entries[entries.Count - 1] : null;
            if (last != null && !last.IsText && last.Text == text && now - last.Time < S.KeysDuration)
            {
                last.Count++; last.Time = now;
            }
            else Add(new Entry { Text = text, Time = now });
            dirty = true;
        }

        void Add(Entry e)
        {
            entries.Add(e);
            while (entries.Count > 3) entries.RemoveAt(0);
        }

        public void Clear() { entries.Clear(); held.Clear(); Hide(); }

        public void Tick()
        {
            if (!S.KeysEnabled) { if (entries.Count > 0) Clear(); return; }
            long now = clock.ElapsedMilliseconds;
            const int fade = 350;
            int removed = entries.RemoveAll(en => now - en.Time > S.KeysDuration + fade);
            bool fading = entries.Exists(en => now - en.Time > S.KeysDuration);
            if (entries.Count == 0) { Hide(); return; }
            if (dirty || fading || removed > 0) { Render(now, fade); dirty = false; if (!Visible) Show(); }
        }

        void Render(long now, int fade)
        {
            Point cur = Native.CursorPos();
            var scr = Screen.FromPoint(cur);
            float sc = Native.ScaleAt(cur);
            float pad = 14 * sc, gap = 6 * sc;

            using (var font = new Font("맑은 고딕", Math.Max(8, S.KeysFontSize) * sc, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var measure = new Bitmap(1, 1))
            using (var mg = Graphics.FromImage(measure))
            {
                var texts = new List<string>();
                var sizes = new List<SizeF>();
                float w = 0, h = 0;
                foreach (var en in entries)
                {
                    string t = en.IsText ? en.Text.Replace(" ", "␣") : en.Text;
                    if (en.Count > 1) t += "  ×" + en.Count;
                    var sz = mg.MeasureString(t, font);
                    texts.Add(t); sizes.Add(sz);
                    w = Math.Max(w, sz.Width + pad * 2);
                    h += sz.Height + pad + gap;
                }
                int W = (int)Math.Ceiling(w) + 4, H = (int)Math.Ceiling(h) + 4;

                using (var bmp = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    using (var g = NewGraphics(bmp))
                    {
                        float y = 2;
                        for (int i = 0; i < entries.Count; i++)
                        {
                            long age = now - entries[i].Time;
                            float alpha = age <= S.KeysDuration ? 1f : Math.Max(0, 1f - (age - S.KeysDuration) / (float)fade);
                            var sz = sizes[i];
                            float bw = sz.Width + pad * 2, bh = sz.Height + pad;
                            float x = S.KeysPosition == 1 ? 2 : S.KeysPosition == 2 ? W - bw - 2 : (W - bw) / 2;
                            var r = new RectangleF(x, y, bw, bh);
                            using (var path = RoundRect(r, 10 * sc))
                            using (var b = new SolidBrush(Color.FromArgb((int)(205 * alpha), 25, 25, 30)))
                            using (var p = new Pen(Color.FromArgb((int)(90 * alpha), 255, 255, 255), 1.5f * sc))
                            {
                                g.FillPath(b, path); g.DrawPath(p, path);
                            }
                            using (var tb = new SolidBrush(Color.FromArgb((int)(255 * alpha), 255, 255, 255)))
                                g.DrawString(texts[i], font, tb, x + pad, y + pad / 2);
                            y += bh + gap;
                        }
                    }
                    var wa = scr.WorkingArea;
                    int margin = (int)(40 * sc);
                    int px, py;
                    switch (S.KeysPosition)
                    {
                        case 1: px = wa.Left + margin; py = wa.Bottom - H - margin; break;
                        case 2: px = wa.Right - W - margin; py = wa.Bottom - H - margin; break;
                        case 3: px = wa.Left + (wa.Width - W) / 2; py = wa.Top + margin; break;
                        default: px = wa.Left + (wa.Width - W) / 2; py = wa.Bottom - H - margin; break;
                    }
                    SetBitmap(bmp, px, py);
                }
            }
        }
    }

    // =====================================================================
    // 상태 알림 (화면 위쪽에 잠깐 표시)
    // =====================================================================
    internal class Osd : LayeredWindow
    {
        string text;
        readonly Stopwatch clock = new Stopwatch();
        int duration;
        bool dirty;

        public bool Busy { get { return text != null; } }

        public void Cancel() { text = null; Hide(); }

        public void ShowText(string t, int ms = 1400)
        {
            text = t; duration = ms; clock.Restart(); dirty = true;
            Tick();
        }

        public void Tick()
        {
            if (text == null) return;
            long age = clock.ElapsedMilliseconds;
            const int fade = 300;
            if (age > duration + fade) { text = null; Hide(); return; }
            if (!dirty && age <= duration) return;
            dirty = false;
            float alpha = age <= duration ? 1f : 1f - (age - duration) / (float)fade;

            Point cur = Native.CursorPos();
            var wa = Screen.FromPoint(cur).WorkingArea;
            float sc = Native.ScaleAt(cur);
            using (var font = new Font("맑은 고딕", 17 * sc, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var mb = new Bitmap(1, 1))
            using (var mg = Graphics.FromImage(mb))
            {
                var sz = mg.MeasureString(text, font);
                float padX = 22 * sc, padY = 10 * sc;
                int W = (int)(sz.Width + padX * 2) + 2, H = (int)(sz.Height + padY * 2) + 2;
                using (var bmp = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    using (var g = NewGraphics(bmp))
                    using (var path = RoundRect(new RectangleF(1, 1, W - 2, H - 2), H / 2f))
                    using (var b = new SolidBrush(Color.FromArgb(225, 30, 32, 40)))
                    using (var p = new Pen(Color.FromArgb(120, 120, 170, 255), 1.5f * sc))
                    using (var tb = new SolidBrush(Color.White))
                    {
                        g.FillPath(b, path); g.DrawPath(p, path);
                        g.DrawString(text, font, tb, padX, padY);
                    }
                    SetBitmap(bmp, wa.Left + (wa.Width - W) / 2, wa.Top + (int)(30 * sc), (byte)(255 * Math.Max(0, alpha)));
                }
            }
            if (!Visible) Show();
        }
    }

    // =====================================================================
    // 돋보기 (Windows 확대 API 사용 → 화면 녹화에도 그대로 보임)
    // =====================================================================
    internal class Magnifier : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct MAGTRANSFORM { [MarshalAs(UnmanagedType.ByValArray, SizeConst = 9)] public float[] v; }

        [DllImport("Magnification.dll")] static extern bool MagInitialize();
        [DllImport("Magnification.dll")] static extern bool MagUninitialize();
        [DllImport("Magnification.dll")] static extern bool MagSetWindowSource(IntPtr hwnd, Native.RECT rect);
        [DllImport("Magnification.dll")] static extern bool MagSetWindowTransform(IntPtr hwnd, ref MAGTRANSFORM t);
        [DllImport("Magnification.dll")] static extern bool MagSetWindowFilterList(IntPtr hwnd, int mode, int count, IntPtr[] list);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateWindowEx(int ex, string cls, string name, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hh, bool repaint);

        class Host : NativeWindow
        {
            public Host()
            {
                CreateHandle(new CreateParams
                {
                    Caption = AppInfo.Name + " Magnifier",
                    Style = Native.WS_POPUP,
                    ExStyle = Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE,
                    X = -32000, Y = -32000, Width = 10, Height = 10
                });
                Native.SetLayeredWindowAttributes(Handle, 0, 255, Native.LWA_ALPHA);
            }
        }

        readonly Settings S;
        Host host;
        IntPtr mag = IntPtr.Zero;
        LayeredWindow ring;
        bool inited, failed;
        int curSize = -1;
        double curZoom = -1;
        public bool Visible { get; private set; }
        public Func<IntPtr[]> ExtraExclude; // 확대 화면에서 뺄 창들 (커서 강조 등)

        public Magnifier(Settings s) { S = s; }

        bool Init()
        {
            if (inited) return !failed;
            inited = true;
            try
            {
                if (!MagInitialize()) { failed = true; return false; }
                host = new Host();
                mag = CreateWindowEx(0, "Magnifier", "MagnifierWindow", 0x40000000 /*WS_CHILD*/ | 0x10000000 /*WS_VISIBLE*/,
                    0, 0, 10, 10, host.Handle, IntPtr.Zero, Native.GetModuleHandle(null), IntPtr.Zero);
                if (mag == IntPtr.Zero) { failed = true; return false; }
                ring = new LayeredWindow();
            }
            catch { failed = true; }
            return !failed;
        }

        public bool Show()
        {
            if (!Init()) return false;
            curSize = -1;
            Visible = true;
            Tick(Native.CursorPos());
            Native.ShowWindow(host.Handle, Native.SW_SHOWNOACTIVATE);
            ring.Show();
            UpdateFilter();
            return true;
        }

        public void Hide()
        {
            if (!Visible) return;
            Visible = false;
            Native.ShowWindow(host.Handle, Native.SW_HIDE);
            ring.Hide();
        }

        void UpdateFilter()
        {
            var list = new List<IntPtr> { host.Handle, ring.Handle };
            if (ExtraExclude != null) list.AddRange(ExtraExclude());
            MagSetWindowFilterList(mag, 0 /*MW_FILTERMODE_EXCLUDE*/, list.Count, list.ToArray());
        }

        public void ChangeZoom(int wheelDelta)
        {
            double z = S.MagZoom + (wheelDelta > 0 ? 0.25 : -0.25);
            S.MagZoom = Math.Max(1.25, Math.Min(8, z));
        }

        public void Tick(Point cur)
        {
            if (!Visible) return;
            float sc = Native.ScaleAt(cur);
            int size = Math.Max(80, (int)(S.MagSize * sc));
            double zoom = Math.Max(1.1, S.MagZoom);

            if (size != curSize || Math.Abs(zoom - curZoom) > 0.001)
            {
                curSize = size; curZoom = zoom;
                MoveWindow(mag, 0, 0, size, size, false);
                Native.SetWindowPos(host.Handle, Native.HWND_TOPMOST, 0, 0, size, size, Native.SWP_NOMOVE | Native.SWP_NOACTIVATE);
                IntPtr rgn = Native.CreateEllipticRgn(0, 0, size + 1, size + 1);
                Native.SetWindowRgn(host.Handle, rgn, true);
                var t = new MAGTRANSFORM { v = new float[] { (float)zoom, 0, 0, 0, (float)zoom, 0, 0, 0, 1 } };
                MagSetWindowTransform(mag, ref t);
                RenderRing(size, sc);
            }

            int x = cur.X - size / 2, y = cur.Y - size / 2;
            Native.SetWindowPos(host.Handle, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            int border = (ring.Bounds.Width - size) / 2;
            ring.MoveTo(x - border, y - border);

            int src = (int)Math.Ceiling(size / zoom);
            var rc = new Native.RECT { Left = cur.X - src / 2, Top = cur.Y - src / 2 };
            rc.Right = rc.Left + src; rc.Bottom = rc.Top + src;
            MagSetWindowSource(mag, rc);
            Native.InvalidateRect(mag, IntPtr.Zero, true);
        }

        void RenderRing(int size, float sc)
        {
            int b = (int)Math.Ceiling(4 * sc);
            int W = size + b * 2;
            using (var bmp = new Bitmap(W, W, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var g = LayeredWindow.NewGraphics(bmp))
                {
                    using (var p = new Pen(Color.FromArgb(200, 20, 20, 30), b)) g.DrawEllipse(p, b / 2f, b / 2f, W - b, W - b);
                    using (var p = new Pen(Color.FromArgb(255, 255, 255, 255), Math.Max(1.5f, b / 2f))) g.DrawEllipse(p, b, b, W - b * 2, W - b * 2);
                }
                ring.SetBitmap(bmp, ring.Bounds.X, ring.Bounds.Y);
            }
        }

        public void Dispose()
        {
            try
            {
                if (mag != IntPtr.Zero) DestroyWindow(mag);
                if (host != null) host.DestroyHandle();
                if (ring != null) ring.Dispose();
                if (inited && !failed) MagUninitialize();
            }
            catch { }
        }
    }
}
