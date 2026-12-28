using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace ClickLens
{
    /// <summary>
    /// 클릭이 통과되는 투명 오버레이 창 (픽셀 단위 투명도).
    /// 커서 강조, 키 표시, 돋보기, 알림 등에 사용.
    /// </summary>
    internal class LayeredWindow : NativeWindow, IDisposable
    {
        public bool Visible { get; private set; }
        public Rectangle Bounds { get; private set; }

        public LayeredWindow()
        {
            var cp = new CreateParams
            {
                Caption = AppInfo.Name + " Overlay",
                Style = Native.WS_POPUP,
                ExStyle = Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW |
                          Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE,
                X = -32000, Y = -32000, Width = 1, Height = 1
            };
            CreateHandle(cp);
        }

        /// <summary>비트맵(32bpp ARGB) 내용을 창에 그리고 지정 위치로 옮김</summary>
        public void SetBitmap(Bitmap bmp, int x, int y, byte opacity = 255)
        {
            if (Handle == IntPtr.Zero) return;
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr hBmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                old = Native.SelectObject(memDc, hBmp);
                var size = new Native.SIZE(bmp.Width, bmp.Height);
                var src = new Native.POINT(0, 0);
                var dst = new Native.POINT(x, y);
                var blend = new Native.BLENDFUNCTION
                {
                    BlendOp = Native.AC_SRC_OVER, BlendFlags = 0,
                    SourceConstantAlpha = opacity, AlphaFormat = Native.AC_SRC_ALPHA
                };
                Native.UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, Native.ULW_ALPHA);
                Bounds = new Rectangle(x, y, bmp.Width, bmp.Height);
            }
            finally
            {
                if (old != IntPtr.Zero) Native.SelectObject(memDc, old);
                if (hBmp != IntPtr.Zero) Native.DeleteObject(hBmp);
                Native.DeleteDC(memDc);
                Native.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        public void MoveTo(int x, int y)
        {
            if (Handle == IntPtr.Zero) return;
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            Bounds = new Rectangle(x, y, Bounds.Width, Bounds.Height);
        }

        public void Show()
        {
            if (Handle == IntPtr.Zero) return;
            Native.ShowWindow(Handle, Native.SW_SHOWNOACTIVATE);
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            Visible = true;
        }

        public void Hide()
        {
            if (Handle == IntPtr.Zero || !Visible) return;
            Native.ShowWindow(Handle, Native.SW_HIDE);
            Visible = false;
        }

        public void BringToTop()
        {
            if (Visible) Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        public virtual void Dispose()
        {
            if (Handle != IntPtr.Zero) DestroyHandle();
        }

        // ---- 그리기 도우미 ----
        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Graphics NewGraphics(Bitmap b)
        {
            var g = Graphics.FromImage(b);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);
            return g;
        }
    }
}
