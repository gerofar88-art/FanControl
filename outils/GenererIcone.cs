// Genere fan.ico (16 a 256 px) dans la DA de FanControl.
// Compilation : csc /nologo /r:System.Drawing.dll /out:GenererIcone.exe GenererIcone.cs
// Usage       : GenererIcone.exe <sortie.ico> [apercu.png]
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static class GenererIcone
{
    static readonly Color BgTop = Color.FromArgb(26, 26, 26);
    static readonly Color BgBottom = Color.FromArgb(10, 10, 10);
    static readonly Color Border = Color.FromArgb(44, 44, 44);
    static readonly Color Accent = Color.FromArgb(116, 39, 216);       // #7427D8
    static readonly Color AccentBright = Color.FromArgb(170, 118, 255); // #AA76FF

    static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };

    static PointF Pol(float cx, float cy, float R, float r, float deg)
    {
        double a = deg * Math.PI / 180.0;
        return new PointF(cx + (float)(R * r * Math.Sin(a)), cy - (float)(R * r * Math.Cos(a)));
    }

    static GraphicsPath Chamfer(RectangleF r, float c)
    {
        var p = new GraphicsPath();
        p.AddPolygon(new PointF[] {
            new PointF(r.Left, r.Top), new PointF(r.Right, r.Top),
            new PointF(r.Right, r.Bottom - c), new PointF(r.Right - c, r.Bottom),
            new PointF(r.Left, r.Bottom) });
        return p;
    }

    // une pale incurvee, pointe vers le haut puis tournee de "rot" degres
    static void AddBlade(GraphicsPath path, float cx, float cy, float R, float rot, bool small)
    {
        float w = small ? 1.3f : 1f; // pales plus larges en petite taille
        // bord d'attaque bombe, bord de fuite creuse : pale de turbine balayee
        PointF[] pts = {
            Pol(cx, cy, R, 0.22f, rot - 14 * w),
            Pol(cx, cy, R, 0.62f, rot - 20 * w), Pol(cx, cy, R, 0.97f, rot + 8),  Pol(cx, cy, R, 1.00f, rot + 40),
            Pol(cx, cy, R, 1.02f, rot + 47),     Pol(cx, cy, R, 0.98f, rot + 52), Pol(cx, cy, R, 0.91f, rot + 52),
            Pol(cx, cy, R, 0.70f, rot + 40 + 4 * w), Pol(cx, cy, R, 0.44f, rot + 22 + 6 * w), Pol(cx, cy, R, 0.22f, rot + 30 + 6 * w),
        };
        var b = new GraphicsPath();
        b.AddBeziers(pts);
        b.CloseFigure();
        path.AddPath(b, false);
    }

    static Bitmap Render(int s)
    {
        var bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            bool small = s <= 24;
            float m = small ? 0f : s * 0.035f;
            float c = s * 0.24f;
            var r = new RectangleF(m, m, s - 2 * m, s - 2 * m);

            // tuile chanfreinee (comme les cartes de l'appli)
            using (var tile = Chamfer(r, c))
            {
                using (var b = new LinearGradientBrush(new PointF(0, r.Top), new PointF(0, r.Bottom), BgTop, BgBottom)) g.FillPath(b, tile);
                if (!small) using (var p = new Pen(Border, Math.Max(1f, s / 96f))) g.DrawPath(p, tile);
            }

            float cx = r.Left + r.Width * 0.47f, cy = r.Top + r.Height * 0.47f;
            float R = r.Width * (small ? 0.44f : 0.37f);

            // halo violet (comme le halo de la courbe)
            if (!small)
                using (var gp = new GraphicsPath())
                {
                    float hr = R * 1.25f;
                    gp.AddEllipse(cx - hr, cy - hr, 2 * hr, 2 * hr);
                    using (var pgb = new PathGradientBrush(gp))
                    {
                        pgb.CenterColor = Color.FromArgb(95, Accent);
                        pgb.SurroundColors = new[] { Color.FromArgb(0, Accent) };
                        g.FillPath(pgb, gp);
                    }
                }

            // pales
            int n = small ? 4 : 5;
            using (var blades = new GraphicsPath())
            {
                blades.FillMode = FillMode.Winding;
                for (int i = 0; i < n; i++) AddBlade(blades, cx, cy, R, i * 360f / n, small);
                using (var bb = new LinearGradientBrush(new PointF(cx - R, cy - R), new PointF(cx + R, cy + R), AccentBright, Accent)) g.FillPath(bb, blades);
            }

            // moyeu
            float hub = R * (small ? 0.34f : 0.30f);
            using (var hb = new SolidBrush(BgBottom)) g.FillEllipse(hb, cx - hub, cy - hub, 2 * hub, 2 * hub);
            using (var hp = new Pen(AccentBright, Math.Max(1f, s / 32f))) g.DrawEllipse(hp, cx - hub, cy - hub, 2 * hub, 2 * hub);
            if (!small)
            {
                float d = hub * 0.38f;
                using (var db = new SolidBrush(AccentBright)) g.FillEllipse(db, cx - d, cy - d, 2 * d, 2 * d);
            }

            // lisere violet sur le chanfrein (comme le soulignement du titre dans l'appli)
            if (s >= 24)
                using (var ap = new Pen(Accent, Math.Max(1.5f, s / 40f)) { StartCap = LineCap.Flat, EndCap = LineCap.Flat })
                    g.DrawLine(ap, r.Right, r.Bottom - c, r.Right - c, r.Bottom);
        }
        return bmp;
    }

    // image 32 bits au format DIB d'icone (BITMAPINFOHEADER + pixels de bas en haut + masque AND)
    static byte[] ToDib(Bitmap bmp)
    {
        int s = bmp.Width;
        int maskStride = ((s + 31) / 32) * 4;
        var ms = new MemoryStream();
        var w = new BinaryWriter(ms);
        w.Write(40); w.Write(s); w.Write(s * 2); w.Write((short)1); w.Write((short)32);
        w.Write(0); w.Write(s * s * 4 + maskStride * s); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
        var data = bmp.LockBits(new Rectangle(0, 0, s, s), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var px = new byte[data.Stride * s];
        System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
        bmp.UnlockBits(data);
        for (int y = s - 1; y >= 0; y--) w.Write(px, y * data.Stride, s * 4);
        for (int y = s - 1; y >= 0; y--)
        {
            var row = new byte[maskStride];
            for (int x = 0; x < s; x++)
                if (px[y * data.Stride + x * 4 + 3] == 0) row[x / 8] |= (byte)(0x80 >> (x % 8));
            w.Write(row);
        }
        return ms.ToArray();
    }

    static void Main(string[] args)
    {
        string outIco = args.Length > 0 ? args[0] : "fan.ico";
        var images = new List<byte[]>();
        var bitmaps = new List<Bitmap>();
        foreach (int s in Sizes)
        {
            Bitmap b = Render(s);
            bitmaps.Add(b);
            if (s == 256) { var ms = new MemoryStream(); b.Save(ms, ImageFormat.Png); images.Add(ms.ToArray()); }
            else images.Add(ToDib(b));
        }

        using (var w = new BinaryWriter(File.Create(outIco)))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)Sizes.Length);
            int offset = 6 + 16 * Sizes.Length;
            for (int i = 0; i < Sizes.Length; i++)
            {
                w.Write((byte)(Sizes[i] >= 256 ? 0 : Sizes[i])); w.Write((byte)(Sizes[i] >= 256 ? 0 : Sizes[i]));
                w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
                w.Write(images[i].Length); w.Write(offset);
                offset += images[i].Length;
            }
            foreach (byte[] img in images) w.Write(img);
        }

        if (args.Length > 1)
        {
            // planche d'apercu : chaque taille agrandie x4 (pixels nets) + la 256 en vrai, sur fond clair et fond sombre
            int W = 1400, H = 700;
            using (var sheet = new Bitmap(W, H))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(32, 32, 32));
                using (var light = new SolidBrush(Color.FromArgb(232, 232, 236))) g.FillRectangle(light, 0, H / 2, W, H / 2);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                for (int pass = 0; pass < 2; pass++)
                {
                    int x = 20, y0 = pass * H / 2 + 20;
                    for (int i = 0; i < Sizes.Length - 1; i++)
                    {
                        int z = Sizes[i] * 4 > 256 ? 2 * Sizes[i] : 4 * Sizes[i];
                        g.DrawImage(bitmaps[i], new Rectangle(x, y0, z, z));
                        g.DrawImage(bitmaps[i], new Rectangle(x, y0 + z + 8, Sizes[i], Sizes[i]));
                        x += z + 16;
                    }
                    g.DrawImage(bitmaps[Sizes.Length - 1], new Rectangle(W - 276, y0, 256, 256));
                }
                sheet.Save(args[1], ImageFormat.Png);
            }
        }
        Console.WriteLine("OK " + outIco);
    }
}
