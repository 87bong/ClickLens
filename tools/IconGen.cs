// 아이콘(app.ico) 생성기 - build.ps1 이 자동으로 실행합니다.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static class IconGen
{
    static Bitmap Render(int s)
    {
        var b = new Bitmap(s, s, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            float f = s / 256f;
            // 둥근 사각형 배경 (파랑→보라 그라데이션)
            var r = new RectangleF(8 * f, 8 * f, 240 * f, 240 * f);
            using (var path = Round(r, 56 * f))
            using (var br = new LinearGradientBrush(r, Color.FromArgb(61, 123, 255), Color.FromArgb(140, 82, 255), 45f))
                g.FillPath(br, path);
            // 노란 강조 원
            using (var br = new SolidBrush(Color.FromArgb(200, 255, 216, 0)))
                g.FillEllipse(br, 52 * f, 46 * f, 112 * f, 112 * f);
            using (var p = new Pen(Color.FromArgb(255, 255, 255, 255), Math.Max(1, 9 * f)))
                g.DrawEllipse(p, 36 * f, 30 * f, 144 * f, 144 * f);
            // 마우스 커서 화살표
            var pts = new[]
            {
                new PointF(104, 96), new PointF(104, 214), new PointF(132, 186), new PointF(152, 230),
                new PointF(172, 221), new PointF(152, 178), new PointF(192, 178)
            };
            for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(pts[i].X * f, pts[i].Y * f);
            using (var path = new GraphicsPath())
            {
                path.AddPolygon(pts);
                using (var br = new SolidBrush(Color.White)) g.FillPath(br, path);
                using (var p = new Pen(Color.FromArgb(30, 30, 40), Math.Max(1, 9 * f)) { LineJoin = LineJoin.Round }) g.DrawPath(p, path);
            }
        }
        return b;
    }

    static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath(); float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    // 작은 크기는 BMP(DIB), 256은 PNG 로 저장
    static byte[] Dib(Bitmap b)
    {
        int s = b.Width;
        using (var ms = new MemoryStream())
        using (var w = new BinaryWriter(ms))
        {
            w.Write(40); w.Write(s); w.Write(s * 2); w.Write((short)1); w.Write((short)32);
            w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            for (int y = s - 1; y >= 0; y--)
                for (int x = 0; x < s; x++) { var c = b.GetPixel(x, y); w.Write(c.B); w.Write(c.G); w.Write(c.R); w.Write(c.A); }
            int maskRow = ((s + 31) / 32) * 4;
            for (int y = 0; y < s; y++) w.Write(new byte[maskRow]);
            return ms.ToArray();
        }
    }

    static void Main(string[] args)
    {
        string outPath = args.Length > 0 ? args[0] : "app.ico";
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
        var data = new List<byte[]>();
        foreach (int s in sizes)
            using (var b = Render(s))
            {
                if (s == 256) using (var ms = new MemoryStream()) { b.Save(ms, ImageFormat.Png); data.Add(ms.ToArray()); }
                else data.Add(Dib(b));
            }
        using (var fs = File.Create(outPath))
        using (var w = new BinaryWriter(fs))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                int s = sizes[i];
                w.Write((byte)(s >= 256 ? 0 : s)); w.Write((byte)(s >= 256 ? 0 : s)); w.Write((byte)0); w.Write((byte)0);
                w.Write((short)1); w.Write((short)32); w.Write(data[i].Length); w.Write(offset);
                offset += data[i].Length;
            }
            foreach (var d in data) w.Write(d);
        }
        using (var b = Render(256)) b.Save(Path.ChangeExtension(outPath, ".png"), ImageFormat.Png);
        Console.WriteLine("icon: " + outPath);
    }
}
