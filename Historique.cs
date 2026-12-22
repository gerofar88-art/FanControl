// Graphique des 10 dernieres minutes : temperatures a gauche, ventilos a droite (deux unites = deux graphiques).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

class HistoryGraph : FlatControl
{
    const int Capacity = 600; // un point par seconde
    // couleurs verifiees sur fond #111111 (contraste et daltonisme)
    static readonly Color CpuColor = Color.FromArgb(154, 98, 240);
    static readonly Color GpuColor = Color.FromArgb(201, 133, 0);

    struct Sample { public int TempCpu, TempGpu, FanCpu, FanGpu; } // -1 = pas de donnee
    readonly Sample[] ring = new Sample[Capacity];
    int count, next;
    int hoverX = -1;

    public HistoryGraph(int x, int y, int w, int h) : base(false)
    {
        Location = new Point(x, y);
        Size = new Size(w, h);
    }

    public void Add(int tempCpu, int tempGpu, int fanCpu, int fanGpu)
    {
        ring[next] = new Sample { TempCpu = tempCpu, TempGpu = tempGpu, FanCpu = fanCpu, FanGpu = fanGpu };
        next = (next + 1) % Capacity;
        if (count < Capacity) count++;
        if (Visible) Invalidate();
    }

    // coupure visible dans les courbes (veille)
    public void AddGap() { Add(-1, -1, -1, -1); }

    // age en secondes : 0 = maintenant
    Sample At(int age) { return ring[((next - 1 - age) % Capacity + Capacity) % Capacity]; }

    RectangleF Plot(bool right)
    {
        float half = Width / 2f;
        return new RectangleF((right ? half : 0f) + 34f, 30f, half - 48f, Height - 30f - 20f);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        hoverX = e.X;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hoverX = -1;
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Bg);
        using (var path = Theme.Chamfer(Theme.Inset(Width, Height), 14f))
        {
            using (var fill = new SolidBrush(Theme.Panel)) g.FillPath(fill, path);
            using (var pen = new Pen(Theme.Border, 1f)) g.DrawPath(pen, path);
        }

        // le meme instant est pointe dans les deux graphiques
        int age = -1;
        if (hoverX >= 0 && count > 0)
        {
            RectangleF p = Plot(hoverX >= Width / 2);
            float t = Math.Max(0f, Math.Min(1f, (p.Right - hoverX) / p.Width));
            age = Math.Min(count - 1, (int)Math.Round(t * (Capacity - 1)));
        }
        Sample s = count > 0 ? At(Math.Max(0, age)) : new Sample { TempCpu = -1, TempGpu = -1, FanCpu = -1, FanGpu = -1 };
        Panel(g, false, "°C", 30, 100, new int[] { 40, 70, 100 }, age, s.TempCpu, s.TempGpu,
            delegate(Sample q) { return q.TempCpu; }, delegate(Sample q) { return q.TempGpu; });
        Panel(g, true, Loc.T("FAN %", "VENT. %"), 0, 100, new int[] { 0, 50, 100 }, age, s.FanCpu, s.FanGpu,
            delegate(Sample q) { return q.FanCpu; }, delegate(Sample q) { return q.FanGpu; });
    }

    void Panel(Graphics g, bool right, string title, int min, int max, int[] ticks, int age, int cpu, int gpu, Func<Sample, int> getCpu, Func<Sample, int> getGpu)
    {
        RectangleF p = Plot(right);
        const TextFormatFlags Mid = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

        int x = (int)p.Left - 18;
        TextRenderer.DrawText(g, title, Theme.FontMicroBold, new Rectangle(x, 8, 60, 14), Theme.TextSecondary, Mid);
        Legend(g, (int)p.Right - 98, CpuColor, "CPU " + (cpu < 0 ? "--" : cpu.ToString()));
        Legend(g, (int)p.Right - 46, GpuColor, "GPU " + (gpu < 0 ? "--" : gpu.ToString()));

        using (var gp = new Pen(Theme.Grid, 1f))
            foreach (int v in ticks)
            {
                float y = Y(p, v, min, max);
                g.DrawLine(gp, p.Left, y, p.Right, y);
                TextRenderer.DrawText(g, v.ToString(), Theme.FontMicro, new Rectangle((int)p.Left - 30, (int)y - 7, 24, 14), Theme.TextMuted, TextFormatFlags.Right | Mid);
            }

        int fy = (int)p.Bottom + 4;
        string left = age >= 0 ? "−" + age / 60 + ":" + (age % 60).ToString("00") : "−10 min";
        TextRenderer.DrawText(g, left, Theme.FontMicro, new Rectangle((int)p.Left, fy, 60, 12), age >= 0 ? Theme.TextPrimary : Theme.TextMuted, Mid);
        TextRenderer.DrawText(g, Loc.T("now", "maint."), Theme.FontMicro, new Rectangle((int)p.Right - 60, fy, 60, 12), Theme.TextMuted, TextFormatFlags.Right | Mid);

        Series(g, p, min, max, CpuColor, getCpu);
        Series(g, p, min, max, GpuColor, getGpu);

        if (age >= 0)
        {
            float cx = X(p, age);
            using (var pen = new Pen(Theme.DimLine, 1f)) g.DrawLine(pen, cx, p.Top, cx, p.Bottom);
            Dot(g, p, cx, cpu, min, max, CpuColor);
            Dot(g, p, cx, gpu, min, max, GpuColor);
        }
    }

    static void Legend(Graphics g, int x, Color c, string text)
    {
        using (var b = new SolidBrush(c)) g.FillRectangle(b, x, 13, 6, 5);
        TextRenderer.DrawText(g, text, Theme.FontMicro, new Rectangle(x + 9, 8, 44, 14), Theme.TextPrimary, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    static float X(RectangleF p, int age) { return p.Right - age * p.Width / (Capacity - 1); }
    static float Y(RectangleF p, int v, int min, int max) { return p.Bottom - (Math.Max(min, Math.Min(max, v)) - min) * p.Height / (max - min); }

    void Series(Graphics g, RectangleF p, int min, int max, Color color, Func<Sample, int> get)
    {
        var pts = new List<PointF>();
        using (var pen = new Pen(color, 1.6f) { LineJoin = LineJoin.Round })
        {
            for (int age = count - 1; age >= 0; age--)
            {
                int v = get(At(age));
                if (v >= 0) pts.Add(new PointF(X(p, age), Y(p, v, min, max)));
                if ((v < 0 || age == 0) && pts.Count > 0)
                {
                    if (pts.Count > 1) g.DrawLines(pen, pts.ToArray());
                    pts.Clear();
                }
            }
        }
    }

    static void Dot(Graphics g, RectangleF p, float x, int v, int min, int max, Color color)
    {
        if (v < 0) return;
        float y = Y(p, v, min, max);
        using (var ring = new SolidBrush(Theme.Panel)) g.FillEllipse(ring, x - 5f, y - 5f, 10f, 10f);
        using (var b = new SolidBrush(color)) g.FillEllipse(b, x - 3.5f, y - 3.5f, 7f, 7f);
    }
}
