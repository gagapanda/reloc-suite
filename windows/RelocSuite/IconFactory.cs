using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace RelocSuite;

/// <summary>Draws the application icon in code so the repo needs no binary assets.</summary>
public static class IconFactory
{
    public static string WriteIcoFile(string path)
    {
        var sizes = new[] { 16, 24, 32, 48, 64, 128, 256 };
        var pngs = sizes.Select(DrawPng).ToList();
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);
        bw.Write((short)0); bw.Write((short)1); bw.Write((short)sizes.Length);
        var offset = 6 + 16 * sizes.Length;
        for (var i = 0; i < sizes.Length; i++)
        {
            var s = sizes[i] >= 256 ? (byte)0 : (byte)sizes[i];
            bw.Write(s); bw.Write(s); bw.Write((byte)0); bw.Write((byte)0);
            bw.Write((short)1); bw.Write((short)32);
            bw.Write(pngs[i].Length); bw.Write(offset);
            offset += pngs[i].Length;
        }
        foreach (var p in pngs) bw.Write(p);
        return path;
    }

    public static Icon BuildIcon()
    {
        using var bmp = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var bg = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 64, 64),
                Color.FromArgb(255, 37, 99, 235), Color.FromArgb(255, 14, 165, 233), 45f);
            using var path = RoundedRect(new RectangleF(0, 0, 63, 63), 14f);
            g.FillPath(bg, path);
            var pinR = 12.8f; var cx = 32f; var cy = 27.5f;
            using var white = new SolidBrush(Color.White);
            g.FillEllipse(white, cx - pinR, cy - pinR, pinR * 2, pinR * 2);
            g.FillPolygon(white, new[]
            {
                new PointF(cx - pinR * 0.72f, cy + pinR * 0.45f),
                new PointF(cx + pinR * 0.72f, cy + pinR * 0.45f),
                new PointF(cx, cy + pinR * 2.05f)
            });
            using var inner = new SolidBrush(Color.FromArgb(255, 37, 99, 235));
            g.FillEllipse(inner, cx - pinR * 0.42f, cy - pinR * 0.42f, pinR * 0.84f, pinR * 0.84f);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    private static byte[] DrawPng(int size)
    {
        using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var bg = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, size, size),
                Color.FromArgb(255, 37, 99, 235), Color.FromArgb(255, 14, 165, 233), 45f);
            using var path = RoundedRect(new RectangleF(0, 0, size - 1, size - 1), size * 0.22f);
            g.FillPath(bg, path);
            // Location pin: a circle with a pointed tail.
            var pinR = size * 0.20f;
            var cx = size * 0.5f;
            var cy = size * 0.43f;
            using var white = new SolidBrush(Color.White);
            g.FillEllipse(white, cx - pinR, cy - pinR, pinR * 2, pinR * 2);
            var tail = new PointF[]
            {
                new(cx - pinR * 0.72f, cy + pinR * 0.45f),
                new(cx + pinR * 0.72f, cy + pinR * 0.45f),
                new(cx, cy + pinR * 2.05f)
            };
            g.FillPolygon(white, tail);
            using var inner = new SolidBrush(Color.FromArgb(255, 37, 99, 235));
            g.FillEllipse(inner, cx - pinR * 0.42f, cy - pinR * 0.42f, pinR * 0.84f, pinR * 0.84f);
        }
        using var outMs = new MemoryStream();
        bmp.Save(outMs, ImageFormat.Png);
        return outMs.ToArray();
    }

    private static System.Drawing.Drawing2D.GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var d = radius * 2f;
        var p = new System.Drawing.Drawing2D.GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
