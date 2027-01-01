using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ClickLens
{
    /// <summary>화면 캡처 / 그리기 모드 시작 / 저장 / 최근 캡처 목록 처리</summary>
    internal class CaptureService : IDisposable
    {
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

        readonly Settings S;
        readonly TrayApp app;
        public readonly CaptureHistory History;
        CaptureResultForm resultForm;
        bool resultWasVisible;
        ScreenForm openForm;
        Timer delayTimer;

        public CaptureService(Settings s, TrayApp a) { S = s; app = a; History = new CaptureHistory(s); }

        public bool Busy { get { return openForm != null || delayTimer != null; } }

        public string LastSavedPath { get; private set; }

        public void OpenResultWindow(CaptureItem select = null)
        {
            if (resultForm == null || resultForm.IsDisposed)
                resultForm = new CaptureResultForm(app, this);
            if (!resultForm.Visible) resultForm.Show();
            if (resultForm.WindowState == FormWindowState.Minimized) resultForm.WindowState = FormWindowState.Normal;
            if (select != null) resultForm.SelectItem(select);
            resultForm.Activate();
            Native.SetForegroundWindow(resultForm.Handle);
        }

        // ------------------------------------------------------------------ 진입점
        public void StartDraw() { if (!Busy) OpenScreenForm(ScreenForm.Mode.Draw); }
        public void StartRegion() { if (!Busy) WithDelay(() => OpenScreenForm(ScreenForm.Mode.Select)); }

        public void CaptureActiveWindow()
        {
            if (Busy) return;
            IntPtr hwnd = Native.GetForegroundWindow();
            WithDelay(() =>
            {
                IntPtr target = S.CaptureDelay > 0 ? Native.GetForegroundWindow() : hwnd;
                Rectangle vs;
                var shot = Snapshot(out vs);
                var r = Native.WindowBounds(target);
                r.Offset(-vs.X, -vs.Y);
                r.Intersect(new Rectangle(0, 0, shot.Width, shot.Height));
                Bitmap crop = r.Width > 0 && r.Height > 0 ? shot.Clone(r, PixelFormat.Format32bppArgb) : null;
                shot.Dispose();
                app.ResumeOverlays();
                if (crop != null) Deliver(crop);
            });
        }

        public void CaptureFullScreen()
        {
            if (Busy) return;
            WithDelay(() =>
            {
                Rectangle vs;
                var shot = Snapshot(out vs);
                var mon = Screen.FromPoint(Native.CursorPos()).Bounds;
                mon.Offset(-vs.X, -vs.Y);
                mon.Intersect(new Rectangle(0, 0, shot.Width, shot.Height));
                var crop = shot.Clone(mon, PixelFormat.Format32bppArgb);
                shot.Dispose();
                app.ResumeOverlays();
                Deliver(crop);
            });
        }

        void WithDelay(Action a)
        {
            int sec = Math.Max(0, Math.Min(10, S.CaptureDelay));
            if (sec == 0) { a(); return; }
            int left = sec;
            app.Osd.ShowText("캡처까지 " + left + "초", 900);
            delayTimer = new Timer { Interval = 1000 };
            delayTimer.Tick += (s, e) =>
            {
                left--;
                if (left > 0) { app.Osd.ShowText("캡처까지 " + left + "초", 900); return; }
                delayTimer.Stop(); delayTimer.Dispose(); delayTimer = null;
                a();
            };
            delayTimer.Start();
        }

        void OpenScreenForm(ScreenForm.Mode mode)
        {
            var wins = mode == ScreenForm.Mode.Select ? EnumWindowRects() : null;
            Rectangle vs;
            var shot = Snapshot(out vs, mode == ScreenForm.Mode.Select);
            openForm = new ScreenForm(S, shot, vs, mode, wins);
            bool delivered = false;
            openForm.Captured = bmp => { delivered = true; Deliver(bmp); };
            openForm.FormClosed += (s, e) =>
            {
                openForm = null;
                app.ResumeOverlays();
                if (!delivered && resultWasVisible && resultForm != null && !resultForm.IsDisposed)
                {
                    resultForm.Show();
                    resultForm.Activate();
                }
                resultWasVisible = false;
                S.Save();
            };
            openForm.Show();
        }

        // ------------------------------------------------------------------ 화면 찍기
        /// <summary>오버레이들을 숨기고 전체 화면(모든 모니터)을 찍음. 호출 뒤 ResumeOverlays 필요.</summary>
        Bitmap Snapshot(out Rectangle vs, bool forCapture = true)
        {
            Point curPos = Native.CursorPos();
            if (resultForm != null && resultForm.Visible)
            {
                resultWasVisible = true;
                resultForm.Hide();
            }
            app.SuspendOverlays();
            try { DwmFlush(); DwmFlush(); } catch { System.Threading.Thread.Sleep(40); }

            vs = SystemInformation.VirtualScreen;
            var bmp = new Bitmap(vs.Width, vs.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                try { g.CopyFromScreen(vs.X, vs.Y, 0, 0, vs.Size, CopyPixelOperation.SourceCopy); }
                catch { g.Clear(Color.Black); }
                if (forCapture && S.CaptureHighlight) app.DrawCursorEffectsForCapture(g, vs, curPos);
                if (forCapture && S.CaptureCursor) DrawCursor(g, vs);
            }
            return bmp;
        }

        static void DrawCursor(Graphics g, Rectangle vs)
        {
            try
            {
                var ci = new Native.CURSORINFO { cbSize = Marshal.SizeOf(typeof(Native.CURSORINFO)) };
                if (!Native.GetCursorInfo(ref ci) || (ci.flags & 1) == 0) return;
                Native.ICONINFO ii;
                int hx = 0, hy = 0;
                if (Native.GetIconInfo(ci.hCursor, out ii))
                {
                    hx = ii.xHotspot; hy = ii.yHotspot;
                    if (ii.hbmMask != IntPtr.Zero) Native.DeleteObject(ii.hbmMask);
                    if (ii.hbmColor != IntPtr.Zero) Native.DeleteObject(ii.hbmColor);
                }
                IntPtr hdc = g.GetHdc();
                try { Native.DrawIconEx(hdc, ci.ptScreenPos.X - hx - vs.X, ci.ptScreenPos.Y - hy - vs.Y, ci.hCursor, 0, 0, 0, IntPtr.Zero, 3 /*DI_NORMAL*/); }
                finally { g.ReleaseHdc(hdc); }
            }
            catch { }
        }

        /// <summary>보이는 창들의 영역 (위에 있는 창부터)</summary>
        static List<Rectangle> EnumWindowRects()
        {
            var list = new List<Rectangle>();
            var vs = SystemInformation.VirtualScreen;
            uint myPid = (uint)Process.GetCurrentProcess().Id;
            Native.EnumWindows((h, l) =>
            {
                try
                {
                    if (!Native.IsWindowVisible(h) || Native.IsIconic(h) || Native.IsCloaked(h)) return true;
                    uint pid; GetWindowThreadProcessId(h, out pid);
                    if (pid == myPid) return true;
                    int ex = Native.GetWindowLong(h, -20);
                    if ((ex & Native.WS_EX_TRANSPARENT) != 0 && (ex & Native.WS_EX_LAYERED) != 0) return true; // 클릭 통과 오버레이
                    var r = Native.WindowBounds(h);
                    if (r.Width < 40 || r.Height < 30) return true;
                    if (r.Contains(vs)) return true; // 바탕화면
                    list.Add(r);
                }
                catch { }
                return true;
            }, IntPtr.Zero);
            return list;
        }

        // ------------------------------------------------------------------ 저장 / 목록
        /// <summary>캡처를 최근 목록(메모리)에 담고 설정에 따라 결과창 열기 또는 바로 저장/복사</summary>
        public void Deliver(Bitmap rawBmp)
        {
            try
            {
                var item = History.Add(rawBmp);

                if (S.CaptureAfterAction == 0)
                {
                    bool copied = false;
                    Size sz = new Size(item.Width, item.Height);
                    if (S.CaptureClipboard) copied = CopyItem(item, out sz);
                    string savedPath = S.CaptureResultAutoSave ? SaveItem(item) : null;
                    resultWasVisible = false;
                    OpenResultWindow(item);
                    if (savedPath != null)
                        resultForm.SetStatus("저장됨: " + Path.GetFileName(savedPath) + (copied ? " · 클립보드에 복사됨" : "") + "  (" + sz.Width + "×" + sz.Height + ")");
                    else if (copied)
                        resultForm.SetStatus("클립보드에 복사됨 (" + sz.Width + "×" + sz.Height + ") · 오른쪽 목록에서 재편집/복사 가능");
                    else
                        resultForm.SetStatus("캡처 완료 (" + sz.Width + "×" + sz.Height + ") · 오른쪽 목록에 보관됨");
                }
                else
                {
                    string savedPath = SaveItem(item);
                    bool copied = false;
                    Size sz = new Size(item.Width, item.Height);
                    if (S.CaptureClipboard) copied = CopyItem(item, out sz);
                    if (resultWasVisible && resultForm != null && !resultForm.IsDisposed)
                    {
                        resultForm.Show();
                        resultForm.SelectItem(item);
                    }
                    resultWasVisible = false;
                    if (savedPath != null)
                        app.Notify("캡처 저장됨" + (copied ? " · 복사됨" : "") + "  (목록 " + History.Items.Count + "장)");
                    else
                        app.Notify("캡처 저장 실패");
                }
            }
            catch (Exception ex)
            {
                Program.LogError(ex);
                app.Notify("캡처 처리 실패: " + ex.Message);
            }
        }

        /// <summary>가로 크기 조절 + 워터마크를 적용한 출력용 비트맵 생성 (호출자가 Dispose)</summary>
        public Bitmap PrepareForOutput(Bitmap src)
        {
            Bitmap bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(src, 0, 0);
            }

            if (S.CaptureMaxWidth > 0 && bmp.Width > S.CaptureMaxWidth)
            {
                int w = S.CaptureMaxWidth, h = Math.Max(1, (int)Math.Round(bmp.Height * (double)w / bmp.Width));
                var resized = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(resized))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.DrawImage(bmp, 0, 0, w, h);
                }
                bmp.Dispose();
                bmp = resized;
            }

            if (S.WatermarkEnabled && !string.IsNullOrWhiteSpace(S.WatermarkText))
                DrawWatermark(bmp);

            return bmp;
        }

        public bool CopyItem(CaptureItem item, out Size outSize)
        {
            outSize = Size.Empty;
            if (item == null) return false;
            using (var raw = item.RenderFinal())
            using (var bmp = PrepareForOutput(raw))
            {
                outSize = bmp.Size;
                for (int i = 0; i < 3; i++)
                {
                    try { Clipboard.SetImage(bmp); return true; }
                    catch { System.Threading.Thread.Sleep(50); }
                }
                return false;
            }
        }

        public string SaveItem(CaptureItem item, string explicitPath = null)
        {
            if (item == null) return null;
            try
            {
                using (var raw = item.RenderFinal())
                using (var bmp = PrepareForOutput(raw))
                {
                    string path = explicitPath;
                    bool isJpg;
                    if (string.IsNullOrEmpty(path))
                    {
                        string folder = S.EffectiveCaptureFolder;
                        Directory.CreateDirectory(folder);
                        isJpg = S.CaptureFormat == 1;
                        string ext = isJpg ? ".jpg" : ".png";
                        string baseName = AppInfo.Name + "_" + item.CapturedAt.ToString("yyyyMMdd_HHmmss");
                        path = Path.Combine(folder, baseName + ext);
                        for (int i = 2; File.Exists(path); i++) path = Path.Combine(folder, baseName + "_" + i + ext);
                    }
                    else
                    {
                        string dir = Path.GetDirectoryName(path);
                        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                        isJpg = path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase);
                    }

                    if (isJpg)
                    {
                        var enc = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
                        using (var ep = new EncoderParameters(1))
                        {
                            ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);
                            bmp.Save(path, enc, ep);
                        }
                    }
                    else bmp.Save(path, ImageFormat.Png);
                    LastSavedPath = path;
                    return path;
                }
            }
            catch (Exception ex)
            {
                Program.LogError(ex);
                return null;
            }
        }

        public int SaveAllItems()
        {
            int saved = 0;
            for (int i = History.Items.Count - 1; i >= 0; i--)
                if (SaveItem(History.Items[i]) != null) saved++;
            return saved;
        }

        public void Dispose()
        {
            try
            {
                if (delayTimer != null) { delayTimer.Stop(); delayTimer.Dispose(); delayTimer = null; }
                if (resultForm != null && !resultForm.IsDisposed) { resultForm.Close(); resultForm.Dispose(); }
                History.Dispose();
            }
            catch { }
        }

        void DrawWatermark(Bitmap bmp)
        {
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                float px = Math.Max(13, Math.Min(bmp.Width, bmp.Height) / 30f);
                using (var font = new Font("맑은 고딕", px, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    var sz = g.MeasureString(S.WatermarkText, font);
                    float m = px * 0.8f;
                    float x = (S.WatermarkPos == 1 || S.WatermarkPos == 3) ? bmp.Width - sz.Width - m : m;
                    float y = (S.WatermarkPos >= 2) ? bmp.Height - sz.Height - m : m;
                    int a = Math.Max(10, Math.Min(100, S.WatermarkOpacity)) * 255 / 100;
                    using (var sh = new SolidBrush(Color.FromArgb(a * 2 / 3, 0, 0, 0)))
                        g.DrawString(S.WatermarkText, font, sh, x + Math.Max(1, px / 14), y + Math.Max(1, px / 14));
                    using (var b = new SolidBrush(Color.FromArgb(a, 255, 255, 255)))
                        g.DrawString(S.WatermarkText, font, b, x, y);
                }
            }
        }

        public void OpenFolder()
        {
            try
            {
                string folder = S.EffectiveCaptureFolder;
                Directory.CreateDirectory(folder);
                if (LastSavedPath != null && File.Exists(LastSavedPath))
                    Process.Start("explorer.exe", "/select,\"" + LastSavedPath + "\"");
                else Process.Start("explorer.exe", "\"" + folder + "\"");
            }
            catch { }
        }
    }
}
