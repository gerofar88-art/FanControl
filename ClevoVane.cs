using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// identite de l'appli (anciennement "FanControl", nom deja pris par un autre logiciel tres connu)
static class App
{
#if !SIMU
    public const string Name = "ClevoVane";
    // inchange depuis FanControl, expres : l'ancienne et la nouvelle version ne peuvent pas piloter les ventilos en meme temps
    public const string MutexName = "FanControlSingleInstance";
#else
    public const string Name = "ClevoVaneSimu";
    public const string MutexName = "ClevoVaneSimuSingleInstance";
#endif

    // reprend les donnees de FanControl au premier lancement
    public static void MigrateFromFanControl()
    {
#if !SIMU
        try
        {
            string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FanControl");
            string oldPresets = Path.Combine(old, "presets.txt"), presets = AppPaths.Of("presets.txt");
            if (File.Exists(oldPresets) && !File.Exists(presets)) File.Copy(oldPresets, presets);
            Turbo.RepairOldVersion(Path.Combine(old, "turbo-origine.txt"));

            using (var src = Registry.CurrentUser.OpenSubKey(@"Software\FanControl"))
            using (var dst = Registry.CurrentUser.CreateSubKey(@"Software\ClevoVane"))
                if (src != null)
                    foreach (string n in new string[] { "Langue", "VentilosLies" })
                        if (src.GetValue(n) is int && dst.GetValue(n) == null) dst.SetValue(n, src.GetValue(n));

            // demarrage auto : seulement notre ancienne entree (l'autre logiciel "FanControl" n'utilise pas --tray)
            using (var run = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                string v = run == null ? null : run.GetValue("FanControl") as string;
                if (v != null && v.EndsWith("\\FanControl.exe\" --tray", StringComparison.OrdinalIgnoreCase))
                {
                    run.SetValue(Name, "\"" + Application.ExecutablePath + "\" --tray");
                    run.DeleteValue("FanControl", false);
                }
            }
        }
        catch (Exception ex) { Log.Write("reprise des donnees de FanControl", ex); }
#endif
    }
}

// ---------- fichiers de l'appli : %AppData%\ClevoVane (inscriptible meme si l'exe est dans Program Files) ----------
static class AppPaths
{
    static string dir;

    public static string Dir
    {
        get
        {
            if (dir == null)
            {
                dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), App.Name);
                try { Directory.CreateDirectory(dir); } catch { }
            }
            return dir;
        }
    }

    public static string Of(string name) { return Path.Combine(Dir, name); }

    // fichier temporaire puis remplacement : une coupure ne laisse jamais un fichier a moitie ecrit
    public static void WriteAtomic(string path, string text)
    {
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, text, new UTF8Encoding(false));
        if (File.Exists(path)) File.Replace(tmp, path, null);
        else File.Move(tmp, path);
    }
}

// journal des erreurs (au lieu de catch { } muets)
static class Log
{
    static readonly object gate = new object();
    public static string FilePath { get { return AppPaths.Of("erreurs.log"); } }

    public static void Write(string what, Exception ex)
    {
        try
        {
            lock (gate)
            {
                var fi = new FileInfo(FilePath);
                if (fi.Exists && fi.Length > 256 * 1024) fi.Delete(); // pas de fichier qui grossit sans fin
                File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + what
                    + (ex != null ? " : " + ex : "") + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch { }
    }
}

// petits reglages persistants (HKCU\Software\ClevoVane)
static class Settings
{
    const string KeyPath = @"Software\" + App.Name;

    public static bool GetBool(string name, bool def)
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(KeyPath))
            {
                object v = k == null ? null : k.GetValue(name);
                return v is int ? (int)v != 0 : def;
            }
        }
        catch { return def; }
    }

    public static void SetBool(string name, bool value)
    {
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(KeyPath))
                k.SetValue(name, value ? 1 : 0, RegistryValueKind.DWord);
        }
        catch (Exception ex) { Log.Write("registre " + name, ex); }
    }

    public static int GetInt(string name, int def)
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(KeyPath))
            {
                object v = k == null ? null : k.GetValue(name);
                return v is int ? (int)v : def;
            }
        }
        catch { return def; }
    }

    public static void SetInt(string name, int value)
    {
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(KeyPath))
                k.SetValue(name, value, RegistryValueKind.DWord);
        }
        catch (Exception ex) { Log.Write("registre " + name, ex); }
    }
}

// langue de l'interface : anglais par defaut, francais au choix
static class Loc
{
    public static bool Fr;
    public static void Load() { Fr = Settings.GetInt("Langue", 0) == 1; }
    public static string T(string en, string fr) { return Fr ? fr : en; }
}

static class Theme
{
    public static readonly Color Bg = Color.FromArgb(10, 10, 10);
    public static readonly Color Panel = Color.FromArgb(17, 17, 17);
    public static readonly Color PanelHover = Color.FromArgb(26, 26, 26);
    public static readonly Color Border = Color.FromArgb(40, 40, 40);
    public static readonly Color Grid = Color.FromArgb(29, 29, 29);
    public static readonly Color TextPrimary = Color.FromArgb(240, 240, 240);
    public static readonly Color TextSecondary = Color.FromArgb(158, 158, 158);
    public static readonly Color TextMuted = Color.FromArgb(104, 104, 104);
    public static readonly Color Accent = Color.FromArgb(116, 39, 216);        // violet #7427D8
    public static readonly Color AccentBright = Color.FromArgb(170, 118, 255);
    public static readonly Color OnAccent = Color.White;
    public static readonly Color TempOk = Color.FromArgb(68, 214, 44);         // vert "temperature OK" (statut, pas l'accent)
    public static readonly Color Track = Color.FromArgb(32, 32, 32);
    public static readonly Color DimLine = Color.FromArgb(84, 84, 84);
    public static readonly Color Amber = Color.FromArgb(255, 166, 32);
    public static readonly Color Red = Color.FromArgb(255, 68, 68);

    public static readonly Font FontTitle = new Font("Bahnschrift", 15F, FontStyle.Bold);
    public static readonly Font FontLabel = new Font("Consolas", 8.5F, FontStyle.Bold);
    public static readonly Font FontTemp = new Font("Consolas", 25F, FontStyle.Bold);
    public static readonly Font FontUnit = new Font("Consolas", 10F, FontStyle.Regular);
    public static readonly Font FontSmall = new Font("Consolas", 8F, FontStyle.Regular);
    public static readonly Font FontSmallBold = new Font("Consolas", 8.5F, FontStyle.Bold);
    public static readonly Font FontMicro = new Font("Consolas", 7.25F, FontStyle.Regular);
    public static readonly Font FontMicroBold = new Font("Consolas", 7.5F, FontStyle.Bold);
    public static readonly Font FontBtn = new Font("Bahnschrift", 9.5F, FontStyle.Bold);
    public static readonly Font FontMenu = new Font("Bahnschrift", 9F, FontStyle.Regular);

    public static Color TempColor(int temp)
    {
        return temp >= 85 ? Red : temp >= 70 ? Amber : TempOk;
    }

    // rectangle chanfreine : coin bas-droit coupe a 45 degres
    public static GraphicsPath Chamfer(RectangleF r, float c)
    {
        var p = new GraphicsPath();
        p.AddPolygon(new PointF[] {
            new PointF(r.Left, r.Top),
            new PointF(r.Right, r.Top),
            new PointF(r.Right, r.Bottom - c),
            new PointF(r.Right - c, r.Bottom),
            new PointF(r.Left, r.Bottom)
        });
        return p;
    }

    public static RectangleF Inset(int w, int h)
    {
        return new RectangleF(0.5f, 0.5f, w - 1.5f, h - 1.5f);
    }

    public static void Diamond(Graphics g, float cx, float cy, float r, Color color)
    {
        using (var b = new SolidBrush(color))
            g.FillPolygon(b, new PointF[] { new PointF(cx, cy - r), new PointF(cx + r, cy), new PointF(cx, cy + r), new PointF(cx - r, cy) });
    }
}

// base commune des controles dessines a la main : double buffer, survol, focus clavier (Tab + Espace/Entree)
class FlatControl : Control
{
    protected bool hover;

    public FlatControl(bool interactive)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, interactive);
        TabStop = interactive;
        if (interactive) Cursor = Cursors.Hand;
    }

    // contour de focus seulement quand on navigue au clavier (comme les controles Windows)
    protected bool KeyboardFocus { get { return Focused && ShowFocusCues; } }

    protected virtual void Press() { }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || !TabStop) return;
        if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            Press();
        }
    }
}

class TempCard : FlatControl
{
    public string Caption;
    public int Temp, Duty;
    public bool Fault, Stalled;
    public int Rpm = -1;

    public TempCard(string caption, int x, int y) : base(false)
    {
        Caption = caption;
        Location = new Point(x, y);
        Size = new Size(190, 116);
    }

    public void Set(FanChannel f)
    {
        int rpm = f.Rpm < 0 ? -1 : (f.Rpm + 5) / 10 * 10; // a la dizaine : pas de chiffres qui dansent
        if (Temp == f.Temp && Duty == f.DutyPercent && Fault == f.Faulty && Rpm == rpm && Stalled == f.Stalled) return;
        Temp = f.Temp; Duty = f.DutyPercent; Fault = f.Faulty; Rpm = rpm; Stalled = f.Stalled;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Bg);

        using (var path = Theme.Chamfer(Theme.Inset(Width, Height), 14f))
        {
            using (var fill = new SolidBrush(Theme.Panel)) g.FillPath(fill, path);
            using (var pen = new Pen(Stalled ? Theme.Red : Fault ? Theme.Amber : Theme.Border, 1f)) g.DrawPath(pen, path);
        }

        TextRenderer.DrawText(g, Caption, Theme.FontLabel, new Rectangle(16, 10, Width - 32, 18), Theme.Accent, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        if (Stalled)
            TextRenderer.DrawText(g, Loc.T("FAN STOPPED", "VENTILO ARRÊTÉ"), Theme.FontMicroBold, new Rectangle(16, 10, Width - 32, 18), Theme.Red, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        else if (Fault)
            TextRenderer.DrawText(g, Loc.T("SENSOR ?", "CAPTEUR ?"), Theme.FontMicroBold, new Rectangle(16, 10, Width - 32, 18), Theme.Amber, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

        Color tc = Fault ? Theme.DimLine : Theme.TempColor(Temp);
        string big = Fault ? "--" : Temp.ToString();
        TextRenderer.DrawText(g, big, Theme.FontTemp, new Rectangle(14, 24, Width - 28, 48), Fault ? Theme.TextMuted : Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        Size bigSize = TextRenderer.MeasureText(g, big, Theme.FontTemp, new Size(400, 100), TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, "°C", Theme.FontUnit, new Rectangle(14 + bigSize.Width + 4, 50, 30, 20), Theme.TextSecondary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        string dutyCap = Rpm >= 0 ? "" : Loc.T("FAN ", "VENTILO "); // avec les tr/min, la place manque et le sens est evident
        TextRenderer.DrawText(g, dutyCap, Theme.FontSmall, new Rectangle(16, 78, 80, 16), Theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        Size capSize = TextRenderer.MeasureText(g, dutyCap, Theme.FontSmall, new Size(200, 50), TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Duty + " %" + (Rpm < 0 ? "" : " · " + Rpm + Loc.T(" RPM", " tr/min")), Theme.FontSmallBold, new Rectangle(16 + capSize.Width, 78, Width - 24 - capSize.Width, 16), Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        var bar = new RectangleF(16f, Height - 17f, Width - 32f, 3f);
        using (var bg = new SolidBrush(Theme.Track)) g.FillRectangle(bg, bar);
        float frac = Fault ? 0f : Math.Max(0f, Math.Min(1f, Temp / 100f));
        if (frac > 0.01f)
        {
            var fillRect = new RectangleF(bar.X, bar.Y, Math.Max(3f, bar.Width * frac), bar.Height);
            using (var fb = new SolidBrush(tc)) g.FillRectangle(fb, fillRect);
        }
    }
}

class ModeButton : FlatControl
{
    public bool Active;

    public ModeButton(string text, int x, int y, int w, int h) : base(true)
    {
        Text = text;
        Location = new Point(x, y);
        Size = new Size(w, h);
        SetStyle(ControlStyles.StandardClick, true);
    }

    public void SetActive(bool active)
    {
        if (Active == active) return;
        Active = active;
        Invalidate();
    }

    protected override void Press() { OnClick(EventArgs.Empty); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Bg);

        Color bg = Active ? Theme.Accent : (hover ? Theme.PanelHover : Theme.Panel);
        Color bd = KeyboardFocus ? Color.White : Active ? Theme.AccentBright : (hover ? Theme.Accent : Theme.Border);
        Color fg = Active ? Theme.OnAccent : (hover || KeyboardFocus ? Color.White : Theme.TextSecondary);

        using (var path = Theme.Chamfer(Theme.Inset(Width, Height), 10f))
        {
            using (var fill = new SolidBrush(bg)) g.FillPath(fill, path);
            using (var pen = new Pen(bd, 1f)) g.DrawPath(pen, path);
        }
        TextRenderer.DrawText(g, Text, Theme.FontBtn, ClientRectangle, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

// temoin TURBO ON / TURBO OFF
class Badge : FlatControl
{
    public bool On = true;

    public Badge(int x, int y) : base(false)
    {
        Location = new Point(x, y);
        Size = new Size(110, 28);
    }

    public void Set(bool on)
    {
        if (On == on) return;
        On = on;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Bg);

        Color bd = On ? Color.FromArgb(96, 44, 172) : Color.FromArgb(120, 86, 24);
        Color fg = On ? Theme.AccentBright : Theme.Amber;

        using (var path = Theme.Chamfer(Theme.Inset(Width, Height), 8f))
        {
            using (var fill = new SolidBrush(Theme.Panel)) g.FillPath(fill, path);
            using (var pen = new Pen(bd, 1f)) g.DrawPath(pen, path);
        }
        using (var db = new SolidBrush(fg)) g.FillRectangle(db, 12, Height / 2 - 2, 5, 5);
        TextRenderer.DrawText(g, On ? "TURBO ON" : "TURBO OFF", Theme.FontSmallBold, new Rectangle(24, 0, Width - 26, Height), fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
    }
}

// interrupteur
class Toggle : FlatControl
{
    public bool On;
    public Action<bool> Toggled;

    public Toggle(int x, int y, int w, int h) : base(true)
    {
        Location = new Point(x, y);
        Size = new Size(w, h);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) Press();
    }

    protected override void Press()
    {
        On = !On;
        Invalidate();
        if (Toggled != null) Toggled(On);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Bg);

        var track = new RectangleF(0.5f, Height / 2f - 8f, 36f, 16f);
        using (var path = Theme.Chamfer(track, 4f))
        {
            using (var fill = new SolidBrush(On ? Theme.Accent : Theme.Panel)) g.FillPath(fill, path);
            Color bd = KeyboardFocus ? Color.White : (On || hover ? Theme.Accent : Theme.Border);
            using (var pen = new Pen(bd, 1f)) g.DrawPath(pen, path);
        }
        float kx = On ? track.Right - 13f : track.Left + 3f;
        using (var kb = new SolidBrush(On ? Theme.OnAccent : Color.FromArgb(130, 130, 130))) g.FillRectangle(kb, kx, track.Y + 3f, 10f, 10f);

        Color fg = On ? Theme.TextPrimary : (hover || KeyboardFocus ? Color.White : Theme.TextSecondary);
        TextRenderer.DrawText(g, Text, Theme.FontBtn, new Rectangle(46, 0, Width - 46, Height), fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

// selecteur de langue FR | EN (en haut a droite)
class LangSwitch : FlatControl
{
    public bool Fr;
    public Action<bool> Changed;
    bool hoverFr, hoverEn;

    public LangSwitch(int x, int y, int w, int h) : base(true)
    {
        Location = new Point(x, y);
        Size = new Size(w, h);
    }

    RectangleF LeftRect() { return new RectangleF(2f, 2f, Width / 2f - 3f, Height - 4f); }
    RectangleF RightRect() { return new RectangleF(Width / 2f + 1f, 2f, Width / 2f - 3f, Height - 4f); }

    void Pick(bool fr)
    {
        if (Fr == fr) return;
        Fr = fr;
        Invalidate();
        if (Changed != null) Changed(fr);
    }

    protected override void Press() { Pick(!Fr); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) Pick(e.X < Width / 2);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool l = e.X < Width / 2, r = !l;
        if (l != hoverFr || r != hoverEn) { hoverFr = l; hoverEn = r; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hoverFr = hoverEn = false;
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Bg);

        using (var path = Theme.Chamfer(Theme.Inset(Width, Height), 8f))
        {
            using (var fill = new SolidBrush(Theme.Panel)) g.FillPath(fill, path);
            using (var pen = new Pen(KeyboardFocus ? Color.White : Theme.Border, 1f)) g.DrawPath(pen, path);
        }
        PaintSide(g, LeftRect(), "FR", Fr, hoverFr);
        PaintSide(g, RightRect(), "EN", !Fr, hoverEn);
    }

    void PaintSide(Graphics g, RectangleF r, string label, bool active, bool hot)
    {
        using (var path = Theme.Chamfer(r, 6f))
        {
            using (var fill = new SolidBrush(active ? Theme.Accent : (hot ? Theme.PanelHover : Theme.Panel))) g.FillPath(fill, path);
            if (!active && hot) using (var pen = new Pen(Theme.Accent, 1f)) g.DrawPath(pen, path);
        }
        Color fg = active ? Theme.OnAccent : (hot ? Color.White : Theme.TextSecondary);
        TextRenderer.DrawText(g, label, Theme.FontBtn, Rectangle.Round(r), fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

// liste deroulante sombre : affiche le preset actif, ouvre une popup au clic
class PresetSelector : FlatControl
{
    List<string> names = new List<string>();
    string current = "";
    public Action<string> Picked;
    PresetPopup popup;
    int lastClosed = Environment.TickCount - 10000;

    public PresetSelector(int x, int y, int w, int h) : base(true)
    {
        Location = new Point(x, y);
        Size = new Size(w, h);
    }

    public void SetPresets(List<string> presetNames, string currentName)
    {
        names = new List<string>(presetNames);
        current = currentName ?? "";
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) Press();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F4 || (e.Alt && e.KeyCode == Keys.Down)) { e.Handled = true; Press(); return; }
        base.OnKeyDown(e);
    }

    protected override void Press()
    {
        if (names.Count == 0) return;
        if (popup != null && !popup.IsDisposed) { popup.Close(); return; }
        // un clic sur le selecteur quand la liste est ouverte la ferme (Deactivate) : ne pas la rouvrir aussitot
        if (unchecked(Environment.TickCount - lastClosed) < 250) return;

        var p = new PresetPopup(names, current, Width);
        // reste dans l'ecran : au-dessus du selecteur s'il n'y a pas la place en dessous
        Rectangle wa = Screen.FromControl(this).WorkingArea;
        Point pt = PointToScreen(new Point(0, Height + 4));
        if (pt.Y + p.Height > wa.Bottom) pt.Y = PointToScreen(Point.Empty).Y - 4 - p.Height;
        pt.X = Math.Max(wa.Left, Math.Min(pt.X, wa.Right - p.Width));
        p.Location = pt;

        p.Picked = delegate(string name) { if (Picked != null) Picked(name); };
        popup = p;
        p.FormClosed += delegate { popup = null; lastClosed = Environment.TickCount; };
        p.Show(FindForm());
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Bg);

        using (var path = Theme.Chamfer(Theme.Inset(Width, Height), 8f))
        {
            using (var fill = new SolidBrush(hover ? Theme.PanelHover : Theme.Panel)) g.FillPath(fill, path);
            using (var pen = new Pen(KeyboardFocus ? Color.White : hover ? Theme.Accent : Theme.Border, 1f)) g.DrawPath(pen, path);
        }

        TextRenderer.DrawText(g, current, Theme.FontBtn, new Rectangle(14, 0, Width - 44, Height), Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        float cx = Width - 20f, cy = Height / 2f;
        using (var cp = new Pen(Theme.Accent, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            g.DrawLines(cp, new PointF[] { new PointF(cx - 4.5f, cy - 2f), new PointF(cx, cy + 2.5f), new PointF(cx + 4.5f, cy - 2f) });
    }
}

class PresetPopup : Form
{
    public Action<string> Picked;
    bool picked;

    public PresetPopup(List<string> names, string current, int width)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Theme.Panel;
        DoubleBuffered = true;

        const int rowH = 28, maxRows = 8;
        int rows = Math.Min(names.Count, maxRows);
        int listH = rows * rowH;
        ClientSize = new Size(width, listH + 8);

        var list = new ListBox
        {
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = rowH,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Panel,
            ForeColor = Theme.TextPrimary,
            IntegralHeight = false,
            Font = Theme.FontMenu,
            Location = new Point(2, 4),
            Size = new Size(width - 4, listH)
        };
        foreach (string n in names) list.Items.Add(n);
        int curIdx = names.IndexOf(current);
        if (curIdx >= 0) list.SelectedIndex = curIdx; // les fleches partent du preset actif
        if (curIdx >= 0 && curIdx >= rows) list.TopIndex = curIdx - rows + 1;

        list.DrawItem += delegate(object s, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= names.Count) return;
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool isCur = e.Index == curIdx;
            using (var b = new SolidBrush(sel ? Theme.PanelHover : Theme.Panel)) e.Graphics.FillRectangle(b, e.Bounds);
            if (isCur) using (var bar = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(bar, e.Bounds.X + 4, e.Bounds.Y + 6, 2, e.Bounds.Height - 12);
            Color fg = isCur ? Theme.AccentBright : (sel ? Color.White : Theme.TextPrimary);
            TextRenderer.DrawText(e.Graphics, names[e.Index], Theme.FontMenu, new Rectangle(e.Bounds.X + 14, e.Bounds.Y, e.Bounds.Width - 18, e.Bounds.Height), fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };

        Action pick = delegate
        {
            if (picked) return;
            int i = list.SelectedIndex;
            if (i < 0 || i >= names.Count) return;
            picked = true;
            string pickedName = names[i];
            Close();
            if (Picked != null) Picked(pickedName);
        };
        list.Click += delegate { pick(); };
        list.KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); }
            else if (e.KeyCode == Keys.Enter) { e.Handled = true; e.SuppressKeyPress = true; pick(); }
        };

        Controls.Add(list);
        Shown += delegate { list.Focus(); };
        Deactivate += delegate { Close(); };
        Paint += delegate(object s, PaintEventArgs e)
        {
            using (var pen = new Pen(Theme.Border, 1f)) e.Graphics.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        };
    }
}

// boite de dialogue sombre pour saisir un nom de preset
class NameDialog : Form
{
    public const int MaxLength = 32;
    TextBox box;

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public NameDialog(string title, string initial)
    {
        Text = title;
        ClientSize = new Size(320, 132);
        BackColor = Theme.Bg;
        ForeColor = Theme.TextPrimary;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;

        var lbl = new Label { Text = Loc.T("PRESET NAME", "NOM DU PRESET"), Font = Theme.FontLabel, ForeColor = Theme.TextSecondary, BackColor = Color.Transparent, AutoSize = true, Location = new Point(20, 18) };
        box = new TextBox { Location = new Point(20, 42), Size = new Size(280, 26), BackColor = Theme.Panel, ForeColor = Theme.TextPrimary, BorderStyle = BorderStyle.FixedSingle, Font = Theme.FontBtn, Text = initial, MaxLength = MaxLength };
        var ok = new ModeButton(Loc.T("CREATE", "CRÉER"), 208, 86, 92, 34);
        ok.Active = true;
        ok.Click += delegate { DialogResult = DialogResult.OK; Close(); };
        var cancel = new ModeButton(Loc.T("CANCEL", "ANNULER"), 104, 86, 96, 34);
        cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

        Controls.AddRange(new Control[] { lbl, box, cancel, ok });
        Shown += delegate { box.Focus(); box.SelectAll(); };
        KeyDown += delegate(object s, KeyEventArgs e)
        {
            // Entree sur un bouton qui a le focus : c'est le bouton qui decide
            if (e.KeyCode == Keys.Enter && !(ActiveControl is ModeButton)) { e.SuppressKeyPress = true; DialogResult = DialogResult.OK; Close(); }
            else if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int on = 1;
        DwmSetWindowAttribute(Handle, 20, ref on, 4);
    }

    public static string Ask(IWin32Window owner, string title, string initial)
    {
        using (var d = new NameDialog(title, initial))
        {
            if (d.ShowDialog(owner) != DialogResult.OK) return null;
            return d.box.Text;
        }
    }
}

class CurveEditor : FlatControl
{
    public readonly int[] Temps = { 30, 40, 50, 60, 70, 80, 90, 100 };
    public int[] Duties = { 20, 20, 30, 40, 55, 80, 100, 100 };
    public event EventHandler Edited;
    public event EventHandler EditCommitted;

    public bool Dimmed;
    public int CpuTemp = 50, GpuTemp = 50;
    bool markers = true;
    string status;
    int dragIndex = -1, kbIndex;
    bool kbActive;
    float grabOffset;
    const int MinDuty = 20, MaxDuty = 100;
    const float HitRadius = 12f;

    public CurveEditor(int x, int y, int w, int h) : base(true)
    {
        Location = new Point(x, y);
        Size = new Size(w, h);
        Cursor = Cursors.Default; // la main n'apparait qu'au-dessus d'un point
    }

    public void SetState(bool dimmed, bool showMarkers, int cpuTemp, int gpuTemp, string statusText)
    {
        if (Dimmed == dimmed && markers == showMarkers && CpuTemp == cpuTemp && GpuTemp == gpuTemp && status == statusText) return;
        Dimmed = dimmed; markers = showMarkers; CpuTemp = cpuTemp; GpuTemp = gpuTemp; status = statusText;
        Invalidate();
    }

    public void LoadDuties(int[] values)
    {
        if (values == null || values.Length != Duties.Length) return;
        for (int i = 0; i < Duties.Length; i++)
            Duties[i] = values[i] < MinDuty ? MinDuty : values[i] > MaxDuty ? MaxDuty : values[i];
        Invalidate();
    }

    // interpolation lineaire entre les points de la courbe
    public int ValueAt(int temp)
    {
        if (temp <= Temps[0]) return Duties[0];
        for (int i = 1; i < Temps.Length; i++)
            if (temp <= Temps[i])
                return Duties[i - 1] + (Duties[i] - Duties[i - 1]) * (temp - Temps[i - 1]) / (Temps[i] - Temps[i - 1]);
        return Duties[Duties.Length - 1];
    }

    RectangleF Plot() { return new RectangleF(40f, 36f, Width - 40f - 16f, Height - 36f - 28f); }
    float XFor(int temp) { var p = Plot(); return p.X + (temp - Temps[0]) * p.Width / (Temps[Temps.Length - 1] - Temps[0]); }
    float YFor(int duty) { var p = Plot(); return p.Bottom - (duty - MinDuty) * p.Height / (MaxDuty - MinDuty); }

    bool KbVisible { get { return Focused && (ShowFocusCues || kbActive); } }

    // point sous la souris (rayon HitRadius), -1 si aucun : un clic dans le vide ne modifie plus la courbe
    int PointAt(Point pt)
    {
        int best = -1;
        float bestD = HitRadius * HitRadius;
        for (int i = 0; i < Temps.Length; i++)
        {
            float dx = XFor(Temps[i]) - pt.X, dy = YFor(Duties[i]) - pt.Y;
            float d = dx * dx + dy * dy;
            if (d <= bestD) { bestD = d; best = i; }
        }
        return best;
    }

    void SetDuty(int index, int d)
    {
        if (d < MinDuty) d = MinDuty;
        if (d > MaxDuty) d = MaxDuty;
        if (Duties[index] == d) return;
        Duties[index] = d;
        Invalidate();
        if (Edited != null) Edited(this, EventArgs.Empty);
    }

    void SetDutyFromY(float y)
    {
        var p = Plot();
        float t = (p.Bottom - y) / p.Height;
        SetDuty(dragIndex, MinDuty + (int)Math.Round(t * (MaxDuty - MinDuty)));
    }

    void Commit()
    {
        if (EditCommitted != null) EditCommitted(this, EventArgs.Empty);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        kbActive = false;
        int i = PointAt(e.Location);
        if (i < 0) { Invalidate(); return; }
        dragIndex = i;
        kbIndex = i;
        grabOffset = e.Y - YFor(Duties[i]); // pas de saut du point au moment du clic
        Capture = true;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragIndex >= 0) SetDutyFromY(e.Y - grabOffset);
        else Cursor = PointAt(e.Location) >= 0 ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        EndDrag();
    }

    // capture perdue (Alt-Tab, popup...) pendant un glisser : on termine proprement
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        EndDrag();
    }

    void EndDrag()
    {
        if (dragIndex < 0) return;
        dragIndex = -1;
        Capture = false;
        Invalidate();
        Commit();
    }

    protected override bool IsInputKey(Keys keyData)
    {
        Keys k = keyData & Keys.KeyCode;
        if (k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down) return true;
        return base.IsInputKey(keyData);
    }

    // clavier : gauche/droite = choisir le point, haut/bas = +/-1 % (Maj : 5 %)
    protected override void OnKeyDown(KeyEventArgs e)
    {
        int step = e.Shift ? 5 : 1;
        switch (e.KeyCode)
        {
            case Keys.Left: kbActive = true; kbIndex = Math.Max(0, kbIndex - 1); Invalidate(); e.Handled = true; break;
            case Keys.Right: kbActive = true; kbIndex = Math.Min(Temps.Length - 1, kbIndex + 1); Invalidate(); e.Handled = true; break;
            case Keys.Up: kbActive = true; SetDuty(kbIndex, Duties[kbIndex] + step); Invalidate(); e.Handled = true; break;
            case Keys.Down: kbActive = true; SetDuty(kbIndex, Duties[kbIndex] - step); Invalidate(); e.Handled = true; break;
        }
        base.OnKeyDown(e);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down) Commit();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Bg);

        using (var path = Theme.Chamfer(Theme.Inset(Width, Height), 14f))
        {
            using (var fill = new SolidBrush(Theme.Panel)) g.FillPath(fill, path);
            using (var pen = new Pen(KeyboardFocus ? Theme.Accent : Theme.Border, 1f)) g.DrawPath(pen, path);
        }

        var p = Plot();
        Color lineColor = Dimmed ? Theme.DimLine : Theme.Accent;
        bool kb = KbVisible;

        TextRenderer.DrawText(g, Loc.T("CURVE", "COURBE"), Theme.FontLabel, new Rectangle(16, 10, 120, 18), Dimmed ? Theme.TextMuted : Theme.Accent, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        string hint = status ?? (Dimmed ? Loc.T("INACTIVE", "INACTIVE") : kb ? Loc.T("← → POINT · ↑ ↓ VALUE", "← → POINT · ↑ ↓ VALEUR") : Loc.T("DRAG THE POINTS", "GLISSE LES POINTS"));
        TextRenderer.DrawText(g, hint, status != null ? Theme.FontMicroBold : Theme.FontMicro, new Rectangle(Width - 216, 10, 200, 18), status != null ? Theme.Amber : Theme.TextMuted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

        // grille
        using (var gp = new Pen(Theme.Grid, 1f))
        {
            for (int d = MinDuty; d <= MaxDuty; d += 20)
            {
                float y = YFor(d);
                g.DrawLine(gp, p.Left, y, p.Right, y);
                TextRenderer.DrawText(g, d.ToString(), Theme.FontMicro, new Rectangle(6, (int)y - 8, 28, 16), Theme.TextMuted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }
            for (int t = 40; t <= 100; t += 20)
            {
                float x = XFor(t);
                g.DrawLine(gp, x, p.Top, x, p.Bottom);
                TextRenderer.DrawText(g, t.ToString(), Theme.FontMicro, new Rectangle((int)x - 16, (int)p.Bottom + 4, 32, 14), Theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top);
            }
        }

        var cpts = new PointF[Temps.Length];
        for (int i = 0; i < Temps.Length; i++) cpts[i] = new PointF(XFor(Temps[i]), YFor(Duties[i]));

        // aire sous la courbe (degrade violet)
        using (var area = new GraphicsPath())
        {
            area.AddLine(cpts[0].X, cpts[0].Y, cpts[0].X, p.Bottom);
            area.AddLines(cpts);
            area.AddLine(cpts[cpts.Length - 1].X, p.Bottom, cpts[0].X, p.Bottom);
            area.CloseFigure();
            Color top = Dimmed ? Color.FromArgb(26, 90, 90, 90) : Color.FromArgb(70, Theme.Accent);
            Color bottom = Dimmed ? Color.FromArgb(0, 90, 90, 90) : Color.FromArgb(4, Theme.Accent);
            using (var lgb = new LinearGradientBrush(new PointF(0, p.Top - 6), new PointF(0, p.Bottom), top, bottom)) g.FillPath(lgb, area);
        }

        // halo + courbe
        if (!Dimmed)
            using (var glow = new Pen(Color.FromArgb(42, Theme.Accent), 7f) { LineJoin = LineJoin.Round })
                g.DrawLines(glow, cpts);
        using (var cp = new Pen(lineColor, 2.4f) { LineJoin = LineJoin.Round })
            g.DrawLines(cp, cpts);

        // points de controle en losange
        int highlight = dragIndex >= 0 ? dragIndex : (kb ? kbIndex : -1);
        for (int i = 0; i < Temps.Length; i++)
        {
            if (i == highlight)
            {
                Theme.Diamond(g, cpts[i].X, cpts[i].Y, 7.5f, Theme.Accent);
                Theme.Diamond(g, cpts[i].X, cpts[i].Y, 5.5f, Color.White);
            }
            else
            {
                Theme.Diamond(g, cpts[i].X, cpts[i].Y, 4.5f, lineColor);
            }
        }

        // valeur du point en cours de modification
        if (highlight >= 0)
        {
            string txt = Duties[highlight] + " %";
            var lp = cpts[highlight];
            int lx = (int)Math.Max(p.Left, Math.Min(p.Right - 46, lp.X - 23));
            int ly = (int)Math.Max(28, lp.Y - 28);
            using (var pill = Theme.Chamfer(new RectangleF(lx, ly, 46f, 19f), 5f))
            {
                using (var fill = new SolidBrush(Color.FromArgb(12, 12, 12))) g.FillPath(fill, pill);
                using (var pen = new Pen(Theme.Accent, 1f)) g.DrawPath(pen, pill);
            }
            TextRenderer.DrawText(g, txt, Theme.FontMicroBold, new Rectangle(lx, ly, 46, 19), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        // marqueurs temperatures live (uniquement en mode Perso actif, capteurs valides)
        if (!Dimmed && markers)
        {
            DrawMarker(g, CpuTemp);
            DrawMarker(g, GpuTemp);
        }
    }

    void DrawMarker(Graphics g, int temp)
    {
        int t = Math.Max(Temps[0], Math.Min(Temps[Temps.Length - 1], temp));
        float x = XFor(t), y = YFor(ValueAt(t));
        using (var outer = new SolidBrush(Color.FromArgb(240, 240, 240)))
            g.FillEllipse(outer, x - 5.5f, y - 5.5f, 11f, 11f);
        using (var inner = new SolidBrush(Theme.TempColor(temp)))
            g.FillEllipse(inner, x - 3.5f, y - 3.5f, 7f, 7f);
    }
}

class DarkColors : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground { get { return Theme.Panel; } }
    public override Color MenuBorder { get { return Theme.Border; } }
    public override Color MenuItemBorder { get { return Theme.PanelHover; } }
    public override Color MenuItemSelected { get { return Theme.PanelHover; } }
    public override Color MenuItemSelectedGradientBegin { get { return Theme.PanelHover; } }
    public override Color MenuItemSelectedGradientEnd { get { return Theme.PanelHover; } }
    public override Color ImageMarginGradientBegin { get { return Theme.Panel; } }
    public override Color ImageMarginGradientMiddle { get { return Theme.Panel; } }
    public override Color ImageMarginGradientEnd { get { return Theme.Panel; } }
}

class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() : base(new DarkColors()) { RoundedEdges = false; }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using (var b = new SolidBrush(e.ToolStrip is ToolStripDropDown ? Theme.Panel : Theme.Bg)) e.Graphics.FillRectangle(b, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        if (!(e.ToolStrip is ToolStripDropDown)) return;
        using (var p = new Pen(Theme.Border)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var r = new Rectangle(0, 0, e.Item.Width, e.Item.Height);
        using (var b = new SolidBrush(e.Item.Selected ? Theme.PanelHover : Theme.Panel)) e.Graphics.FillRectangle(b, r);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        if (e.Item.Selected) e.TextColor = Color.White;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 10, e.Item.Height / 2, e.Item.Width - 10, e.Item.Height / 2);
    }
}

class MainForm : Form
{
    // Eco = ventilos geres par l'EC + turbo coupe ; Perso = courbe ; Max = 100 %
    enum Mode { Eco, Perso, Max }
    class Preset { public string Name; public int[] Duties; }

    const int CriticalOn = 90, CriticalOff = 85; // securite : 100 % des 90 °C, jusqu'a redescendre sous 85 °C
    const string SettingLinked = "VentilosLies";

    public static MainForm Current;

    Mode mode;
    TempCard cardCpu, cardGpu;
    ModeButton btnEco, btnPerso, btnMax, btnNewPreset, btnDelPreset;
    Badge badge;
    LangSwitch langSwitch;
    Toggle toggleStartup, toggleLinked;
    PresetSelector selector;
    CurveEditor curve;
    HistoryGraph history;
    ModeButton btnAuto;
    System.Windows.Forms.Timer timer;

    readonly FanChannel fanCpu = new FanChannel(1), fanGpu = new FanChannel(2);
    bool critical, linkedFans, suspended, faultNotified, restored;
    int suspendedTicks;

    List<Preset> presets = new List<Preset>();
    string activePreset;            // preset affiche et applique

    // choix de l'utilisateur, memorise et retrouve quand aucun profil automatique n'est actif
    Mode baseMode;
    string basePreset;
    readonly AutoRules auto = new AutoRules();
    AutoRule activeRule;            // null = aucun profil automatique en cours
    bool ruleOverridden;            // l'utilisateur a change de mode a la main pendant le profil
    bool hotkeys = Settings.GetBool("Raccourcis", true);
    string hotkeyProblem;
    bool stallNotified;
    int tickCount;

    NotifyIcon tray;
    ContextMenuStrip trayMenu;
    ToolStripMenuItem miOpen, miEco, miPerso, miMax, miLinked, miStartup, miQuit;
    bool exiting, balloonShown, startHidden, startWithWindows;
    string lastTip; // pour ne pas rafraichir le tooltip a chaque tick

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int RegisterWindowMessage(string msg);
    [DllImport("user32.dll")]
    static extern bool ChangeWindowMessageFilterEx(IntPtr hwnd, int msg, int action, IntPtr changeInfo);
    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    public static readonly int WM_SHOWME = RegisterWindowMessage(App.MutexName == "FanControlSingleInstance" ? "FanControlShowWindow" : App.Name + "ShowWindow");

    public MainForm()
    {
        Current = this;
        startHidden = Array.IndexOf(Environment.GetCommandLineArgs(), "--tray") >= 0;
        linkedFans = Settings.GetBool(SettingLinked, false);

        Text = App.Name;
        ClientSize = new Size(440, 640);
        BackColor = Theme.Bg;
        ForeColor = Theme.TextPrimary;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        Icon = LoadAppIcon();

        var accent = new Label { BackColor = Theme.Accent, Location = new Point(20, 16), Size = new Size(5, 22) };
        var lblTitle = new Label { Text = "CLEVO VANE", Font = Theme.FontTitle, ForeColor = Theme.TextPrimary, BackColor = Color.Transparent, AutoSize = true, Location = new Point(34, 13) };
        badge = new Badge(228, 14);
        langSwitch = new LangSwitch(346, 14, 70, 28);
        langSwitch.Fr = Loc.Fr;
        langSwitch.Changed = delegate(bool fr) { SetLanguage(fr); };

        cardCpu = new TempCard("CPU", 24, 64);
        cardGpu = new TempCard("GPU", 226, 64);

        btnEco = new ModeButton(Loc.T("ECO", "ÉCO"), 24, 194, 126, 44);
        btnPerso = new ModeButton(Loc.T("CUSTOM", "PERSO"), 157, 194, 126, 44);
        btnMax = new ModeButton("MAX", 290, 194, 126, 44);
        btnEco.Click += delegate { UserMode(Mode.Eco); };
        btnPerso.Click += delegate { UserMode(Mode.Perso); };
        btnMax.Click += delegate { UserMode(Mode.Max); };

        selector = new PresetSelector(24, 250, 224, 34);
        btnNewPreset = new ModeButton(Loc.T("NEW", "NOUVEAU"), 256, 250, 84, 34);
        btnDelPreset = new ModeButton(Loc.T("DELETE", "SUPPR."), 348, 250, 68, 34);
        btnNewPreset.Click += delegate { NewPreset(); };
        btnDelPreset.Click += delegate { DeletePreset(); };

        curve = new CurveEditor(24, 296, 392, 150);
        LoadPresets();
        auto.Load();
        history = new HistoryGraph(24, 454, 392, 104);
        selector.Picked = delegate(string name) { ApplyPreset(name); };
        curve.Edited += delegate
        {
            Preset cur = FindPreset(activePreset);
            if (cur != null) cur.Duties = (int[])curve.Duties.Clone();
            if (mode != Mode.Perso) { basePreset = activePreset; UserMode(Mode.Perso); }
            else ApplyDuty(true); // retour immediat pendant le reglage
        };
        curve.EditCommitted += delegate { SavePresets(); };

        startWithWindows = ReadStartWithWindows();
        toggleStartup = new Toggle(24, 566, 226, 24);
        toggleStartup.Text = Loc.T("START WITH WINDOWS", "DÉMARRER AVEC WINDOWS");
        toggleStartup.On = startWithWindows;
        toggleStartup.Toggled = delegate(bool on) { SetStartWithWindows(on); };
        // l'exe a ete deplace depuis l'activation : on remet le bon chemin dans le registre
        if (startWithWindows && !string.Equals(ReadRunValue(), RunCommand(), StringComparison.OrdinalIgnoreCase)) SetStartWithWindows(true);

        toggleLinked = new Toggle(262, 566, 154, 24);
        toggleLinked.Text = Loc.T("LINKED FANS", "VENTILOS LIÉS");
        toggleLinked.On = linkedFans;
        toggleLinked.Toggled = delegate(bool on) { SetLinkedFans(on); };

        btnAuto = new ModeButton("", 24, 598, 392, 30);
        btnAuto.Click += delegate { ShowAutoForm(); };

        Controls.AddRange(new Control[] { accent, lblTitle, badge, langSwitch, cardCpu, cardGpu, btnEco, btnPerso, btnMax, selector, btnNewPreset, btnDelPreset, curve, history, toggleStartup, toggleLinked, btnAuto });

        InitTray();
        UpdateTrayMenu();

        FormClosing += delegate(object s, FormClosingEventArgs e)
        {
            // la croix ne quitte pas : on continue en arriere-plan dans la zone de notification.
            // Ferment reellement : le menu QUITTER, l'arret de Windows, Application.Exit et le gestionnaire des taches
            // (qui tuerait sinon le processus sans que les ventilos soient rendus a l'EC).
            bool realExit = exiting
                || e.CloseReason == CloseReason.WindowsShutDown
                || e.CloseReason == CloseReason.ApplicationExitCall
                || e.CloseReason == CloseReason.TaskManagerClosing;
            if (!realExit)
            {
                e.Cancel = true;
                Hide();
                if (!balloonShown)
                {
                    balloonShown = true;
                    tray.ShowBalloonTip(2500, App.Name, Loc.T("Running in the background. Right-click the icon to quit.", "Tourne en arrière-plan. Clic droit sur l'icône pour quitter."), ToolTipIcon.None);
                }
                return;
            }
            Restore();
            tray.Visible = false;
        };

        SystemEvents.PowerModeChanged += OnPowerModeChanged;

        timer = new System.Windows.Forms.Timer { Interval = 500 };
        timer.Tick += delegate { Tick(); };
        fanCpu.Read();
        fanGpu.Read();
        UpdateSafetyState();
        int last = Settings.GetInt("Mode", (int)Mode.Perso);
        baseMode = last >= 0 && last <= 2 ? (Mode)last : Mode.Perso;
        SetMode(baseMode);
        auto.Scan();
        UpdateAutoButton();
        timer.Start();
    }

    // icone multi-tailles embarquee dans l'exe (16 px nette dans la zone de notification, 256 px pour l'explorateur)
    public static Icon LoadAppIcon()
    {
        try
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ClevoVane.fan.ico"))
                if (s != null) return new Icon(s);
        }
        catch (Exception ex) { Log.Write("icone embarquee", ex); }
        try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        return SystemIcons.Application;
    }

    protected override void SetVisibleCore(bool value)
    {
        if (startHidden)
        {
            startHidden = false;
            if (!IsHandleCreated) CreateHandle();
            value = false;
        }
        base.SetVisibleCore(value);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_SHOWME) { ShowFromTray(); return; }
        if (m.Msg == 0x0312) // WM_HOTKEY
        {
            int id = (int)m.WParam;
            if (id >= 1 && id <= 3 && !restored)
            {
                UserMode((Mode)(id - 1));
                Osd.Flash(ModeName(mode));
            }
            return;
        }
        base.WndProc(ref m);
    }

    // barre de titre sombre (Win10 2004+ / Win11) : doit être appliquée une fois la fenêtre affichée
    void ApplyDarkTitle()
    {
        int on = 1;
        DwmSetWindowAttribute(Handle, 20, ref on, 4);
        DwmSetWindowAttribute(Handle, 19, ref on, 4);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyDarkTitle();
        // laisse passer le message "affiche-toi" meme si cette instance tourne en admin et l'autre non (UIPI)
        try { ChangeWindowMessageFilterEx(Handle, WM_SHOWME, 1, IntPtr.Zero); } catch { }
        RegisterHotkeys();
    }

    // Ctrl+Alt+F9/F10/F11 (et pas Ctrl+Alt+chiffre : c'est AltGr+chiffre sur un clavier francais)
    void RegisterHotkeys()
    {
        hotkeyProblem = null;
        for (int i = 1; i <= 3; i++)
        {
            UnregisterHotKey(Handle, i);
            if (hotkeys && !RegisterHotKey(Handle, i, 0x4000 | 0x0002 | 0x0001, (uint)(Keys.F8 + i))) // NOREPEAT | CONTROL | ALT
                hotkeyProblem = (hotkeyProblem == null ? "" : hotkeyProblem + ", ") + "Ctrl+Alt+F" + (8 + i);
        }
        if (hotkeyProblem != null)
        {
            hotkeyProblem = Loc.T("Already used by another program: ", "Déjà pris par un autre logiciel : ") + hotkeyProblem;
            Log.Write(hotkeyProblem, null);
        }
    }

    static string ModeName(Mode m)
    {
        return m == Mode.Eco ? Loc.T("ECO", "ÉCO") : m == Mode.Perso ? Loc.T("CUSTOM", "PERSO") : "MAX";
    }

    // ---------- profils automatiques ----------
    void ShowAutoForm()
    {
        using (var f = new AutoForm(auto, Names(), hotkeys, hotkeyProblem, delegate(bool on)
        {
            hotkeys = on;
            Settings.SetBool("Raccourcis", on);
            RegisterHotkeys();
        })) f.ShowDialog(this);
        auto.Scan();
    }

    static bool SameRule(AutoRule a, AutoRule b)
    {
        if (a == null || b == null) return a == b;
        return a.Exe == b.Exe && a.Target == b.Target;
    }

    // n'agit que lorsque la situation change : un choix fait a la main reste jusqu'au prochain changement
    void EvaluateAuto()
    {
        AutoRule r = auto.PickNow();
        if (SameRule(r, activeRule)) return;
        activeRule = r;
        ruleOverridden = false;
        if (r == null) { ActivatePreset(FindPreset(basePreset)); SetMode(baseMode); }
        else if (r.Target == AutoRule.Eco) SetMode(Mode.Eco);
        else if (r.Target == AutoRule.Max) SetMode(Mode.Max);
        else
        {
            ActivatePreset(FindPreset(r.Target.Substring(AutoRule.PresetPrefix.Length)));
            SetMode(Mode.Perso);
        }
        UpdateAutoButton();
    }

    void UpdateAutoButton()
    {
        string t = Loc.T("AUTO PROFILES", "PROFILS AUTO");
        if (activeRule != null)
            t += " · " + (activeRule.Exe.Length > 0 ? activeRule.Exe : Loc.T("battery", "batterie")) + " → "
                + (ruleOverridden ? Loc.T("manual", "manuel") : AutoRule.Label(activeRule.Target));
        btnAuto.Text = t;
        btnAuto.SetActive(activeRule != null && !ruleOverridden);
        btnAuto.Invalidate();
    }

    // changement demande par l'utilisateur (bouton, menu, raccourci) : memorise
    void UserMode(Mode m)
    {
        baseMode = m;
        Settings.SetInt("Mode", (int)m);
        if (activeRule != null) { ruleOverridden = true; UpdateAutoButton(); }
        SetMode(m);
    }

    void ActivatePreset(Preset p)
    {
        if (p == null) return;
        activePreset = p.Name;
        curve.LoadDuties((int[])p.Duties.Clone());
        selector.SetPresets(Names(), activePreset);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ApplyDarkTitle();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) ApplyDarkTitle();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Theme.Bg);
        using (var p = new Pen(Color.FromArgb(30, 30, 30))) e.Graphics.DrawLine(p, 0, 55, ClientSize.Width, 55);
        using (var p = new Pen(Theme.Accent, 2f)) e.Graphics.DrawLine(p, 20, 55, 78, 55);
    }

    // ---------- zone de notification ----------
    void InitTray()
    {
        tray = new NotifyIcon();
        tray.Icon = Icon ?? SystemIcons.Application;
        tray.Text = App.Name;
        tray.Visible = true;
        tray.DoubleClick += delegate { ShowFromTray(); };

        trayMenu = new ContextMenuStrip();
        trayMenu.Renderer = new DarkMenuRenderer();
        trayMenu.ShowImageMargin = false;
        trayMenu.ShowCheckMargin = false;
        trayMenu.Font = Theme.FontMenu;
        trayMenu.BackColor = Theme.Panel;
        trayMenu.ForeColor = Theme.TextPrimary;

        miOpen = MakeTrayItem(Loc.T("OPEN CLEVOVANE", "OUVRIR CLEVOVANE"), delegate { ShowFromTray(); });
        miEco = MakeTrayItem(Loc.T("ECO", "ÉCO"), delegate { UserMode(Mode.Eco); });
        miPerso = MakeTrayItem(Loc.T("CUSTOM", "PERSO"), delegate { UserMode(Mode.Perso); });
        miMax = MakeTrayItem("MAX", delegate { UserMode(Mode.Max); });
        miLinked = MakeTrayItem(Loc.T("LINKED FANS", "VENTILOS LIÉS"), delegate { SetLinkedFans(!linkedFans); });
        miStartup = MakeTrayItem(Loc.T("START WITH WINDOWS", "DÉMARRER AVEC WINDOWS"), delegate { SetStartWithWindows(!startWithWindows); });
        miQuit = MakeTrayItem(Loc.T("QUIT", "QUITTER"), delegate { exiting = true; Close(); });

        trayMenu.Items.AddRange(new ToolStripItem[] {
            miOpen, new ToolStripSeparator(),
            miEco, miPerso, miMax, new ToolStripSeparator(),
            miLinked, miStartup, new ToolStripSeparator(),
            miQuit
        });
        tray.ContextMenuStrip = trayMenu;
    }

    public void HideTrayIcon()
    {
        if (tray != null) tray.Visible = false;
    }

    ToolStripMenuItem MakeTrayItem(string text, EventHandler onClick)
    {
        var mi = new ToolStripMenuItem(text);
        mi.ForeColor = Theme.TextPrimary;
        mi.Padding = new Padding(4, 3, 4, 3);
        mi.Click += onClick;
        return mi;
    }

    void UpdateTrayMenu()
    {
        if (trayMenu == null) return;
        miEco.ForeColor = mode == Mode.Eco ? Theme.Accent : Theme.TextPrimary;
        miPerso.ForeColor = mode == Mode.Perso ? Theme.Accent : Theme.TextPrimary;
        miMax.ForeColor = mode == Mode.Max ? Theme.Accent : Theme.TextPrimary;
        miLinked.ForeColor = linkedFans ? Theme.Accent : Theme.TextPrimary;
        miStartup.ForeColor = startWithWindows ? Theme.Accent : Theme.TextPrimary;
    }

    void ShowFromTray()
    {
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
    }

    void UpdateTrayTip()
    {
        if (tray == null) return;
        string tip = App.Name + " · " + (mode == Mode.Eco ? Loc.T("Eco", "Éco") : mode == Mode.Perso ? Loc.T("Custom", "Perso") : "MAX")
            + " · CPU " + (fanCpu.Faulty ? "?" : fanCpu.Temp + "°C")
            + " · GPU " + (fanGpu.Faulty ? "?" : fanGpu.Temp + "°C")
            + (fanCpu.Stalled || fanGpu.Stalled ? Loc.T(" · FAN!", " · VENTILO!") : mode == Mode.Perso && critical && !SensorFault ? Loc.T(" · SAFE", " · SÉCU") : "");
        if (tip.Length > 63) tip = tip.Substring(0, 63);
        if (tip == lastTip) return;
        lastTip = tip;
        tray.Text = tip;
    }

    // ---------- demarrage avec Windows ----------
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    static string RunCommand() { return "\"" + Application.ExecutablePath + "\" --tray"; }

    static string ReadRunValue()
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k == null ? null : k.GetValue(App.Name) as string;
        }
        catch { return null; }
    }

    static bool ReadStartWithWindows() { return ReadRunValue() != null; }

    void SetStartWithWindows(bool on)
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k == null) return;
                if (on) k.SetValue(App.Name, RunCommand());
                else k.DeleteValue(App.Name, false);
            }
            startWithWindows = on;
        }
        catch (Exception ex)
        {
            Log.Write("demarrage auto", ex);
            MessageBox.Show(this, Loc.T("Unable to change the startup setting: ", "Impossible de modifier le démarrage automatique : ") + ex.Message, App.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            startWithWindows = ReadStartWithWindows();
        }
        toggleStartup.On = startWithWindows;
        toggleStartup.Invalidate();
        UpdateTrayMenu();
    }

    // les deux ventilos suivent la plus chaude des deux temperatures (caloducs partages)
    void SetLinkedFans(bool on)
    {
        linkedFans = on;
        Settings.SetBool(SettingLinked, on);
        toggleLinked.On = on;
        toggleLinked.Invalidate();
        UpdateTrayMenu();
        ApplyDuty(false);
    }

    // ---------- langue ----------
    void SetLanguage(bool fr)
    {
        Loc.Fr = fr;
        Settings.SetInt("Langue", fr ? 1 : 0);
        ApplyLanguage();
    }

    void ApplyLanguage()
    {
        btnEco.Text = Loc.T("ECO", "ÉCO");
        btnPerso.Text = Loc.T("CUSTOM", "PERSO");
        btnNewPreset.Text = Loc.T("NEW", "NOUVEAU");
        btnDelPreset.Text = Loc.T("DELETE", "SUPPR.");
        toggleStartup.Text = Loc.T("START WITH WINDOWS", "DÉMARRER AVEC WINDOWS");
        toggleLinked.Text = Loc.T("LINKED FANS", "VENTILOS LIÉS");
        miOpen.Text = Loc.T("OPEN CLEVOVANE", "OUVRIR CLEVOVANE");
        miEco.Text = Loc.T("ECO", "ÉCO");
        miPerso.Text = Loc.T("CUSTOM", "PERSO");
        miLinked.Text = Loc.T("LINKED FANS", "VENTILOS LIÉS");
        miStartup.Text = Loc.T("START WITH WINDOWS", "DÉMARRER AVEC WINDOWS");
        miQuit.Text = Loc.T("QUIT", "QUITTER");
        langSwitch.Invalidate();
        btnEco.Invalidate(); btnPerso.Invalidate(); btnMax.Invalidate(); btnNewPreset.Invalidate(); btnDelPreset.Invalidate();
        toggleStartup.Invalidate(); toggleLinked.Invalidate();
        cardCpu.Invalidate(); cardGpu.Invalidate(); curve.Invalidate();
        history.Invalidate();
        RegisterHotkeys(); // le message d'erreur eventuel depend de la langue
        UpdateAutoButton();
        lastTip = null;
        UpdateTrayMenu();
        UpdateDisplay();
    }

    // ---------- presets ----------
    static string PresetsPath() { return AppPaths.Of("presets.txt"); }
    static string OldPresetsPath() { return Path.Combine(Application.StartupPath, "presets.txt"); } // ancien emplacement (a cote de l'exe)
    static string LegacyCurvePath() { return Path.Combine(Application.StartupPath, "curve.txt"); }

    static bool TryParseDuties(string[] parts, int expected, out int[] duties)
    {
        duties = null;
        if (parts.Length != expected) return false;
        var values = new int[expected];
        for (int i = 0; i < expected; i++)
        {
            int v;
            if (!int.TryParse(parts[i].Trim(), out v)) return false;
            values[i] = v < 20 ? 20 : v > 100 ? 100 : v;
        }
        duties = values;
        return true;
    }

    void LoadPresets()
    {
        presets.Clear();
        activePreset = null;
        int n = curve.Duties.Length;
        bool migrated = false;
        try
        {
            string src = File.Exists(PresetsPath()) ? PresetsPath() : File.Exists(OldPresetsPath()) ? OldPresetsPath() : null;
            if (src != null)
            {
                migrated = src != PresetsPath();
                foreach (string raw in File.ReadAllLines(src, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0) continue;
                    bool isActive = line.StartsWith("*");
                    if (isActive) line = line.Substring(1);
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string name = line.Substring(0, eq).Trim();
                    if (name.Length == 0 || FindPreset(name) != null) continue;
                    int[] duties;
                    if (!TryParseDuties(line.Substring(eq + 1).Split(','), n, out duties)) continue;
                    presets.Add(new Preset { Name = name, Duties = duties });
                    if (isActive) activePreset = name;
                }
            }
            else if (File.Exists(LegacyCurvePath()))
            {
                // reprise de l'ancienne courbe unique (curve.txt) comme premier preset
                int[] duties;
                if (TryParseDuties(File.ReadAllText(LegacyCurvePath()).Trim().Split(','), n, out duties))
                {
                    presets.Add(new Preset { Name = "Mon preset", Duties = duties });
                    activePreset = "Mon preset";
                    migrated = true;
                }
            }
        }
        catch (Exception ex) { Log.Write("lecture des presets", ex); }

        if (presets.Count == 0)
        {
            // noms par defaut dans la langue courante
            presets.Add(new Preset { Name = Loc.T("Balanced", "Équilibré"), Duties = new int[] { 20, 20, 30, 40, 55, 80, 100, 100 } });
            presets.Add(new Preset { Name = Loc.T("Quiet", "Silencieux"), Duties = new int[] { 20, 20, 20, 25, 35, 55, 80, 100 } });
            presets.Add(new Preset { Name = Loc.T("Performance", "Performant"), Duties = new int[] { 30, 35, 45, 60, 80, 100, 100, 100 } });
            activePreset = presets[0].Name;
        }
        if (FindPreset(activePreset) == null) activePreset = presets[0].Name;

        basePreset = activePreset;
        Preset active = FindPreset(activePreset);
        curve.LoadDuties((int[])active.Duties.Clone());
        selector.SetPresets(Names(), activePreset);
        if (migrated) SavePresets(); // recopie vers %AppData%
    }

    void SavePresets()
    {
        try
        {
            Preset cur = FindPreset(activePreset);
            if (cur != null) cur.Duties = (int[])curve.Duties.Clone();
            var sb = new StringBuilder();
            Preset chosen = FindPreset(basePreset); // et non celui qu'un profil automatique a active
            foreach (Preset p in presets)
                sb.AppendLine((p == chosen ? "*" : "") + p.Name + "=" + string.Join(",", Array.ConvertAll(p.Duties, d => d.ToString())));

            AppPaths.WriteAtomic(PresetsPath(), sb.ToString());
        }
        catch (Exception ex) { Log.Write("sauvegarde des presets", ex); }
    }

    Preset FindPreset(string name)
    {
        if (name == null) return null;
        foreach (Preset p in presets) if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p;
        return null;
    }

    List<string> Names()
    {
        var names = new List<string>();
        foreach (Preset p in presets) names.Add(p.Name);
        return names;
    }

    // "=" et "*" en tete ont un sens dans presets.txt : un tel nom serait mal relu au prochain lancement
    string NameProblem(string name)
    {
        if (name.IndexOf('=') >= 0) return Loc.T("The name cannot contain the character “=”.", "Le nom ne peut pas contenir le caractère « = ».");
        if (name.StartsWith("*")) return Loc.T("The name cannot start with “*”.", "Le nom ne peut pas commencer par « * ».");
        foreach (char ch in name) if (char.IsControl(ch)) return Loc.T("The name contains an invalid character.", "Le nom contient un caractère invalide.");
        if (name.Length > NameDialog.MaxLength) return Loc.T("The name must not exceed " + NameDialog.MaxLength + " characters.", "Le nom ne doit pas dépasser " + NameDialog.MaxLength + " caractères.");
        if (FindPreset(name) != null) return Loc.T("A preset already has this name.", "Un preset porte déjà ce nom.");
        return null;
    }

    void ApplyPreset(string name)
    {
        Preset p = FindPreset(name);
        if (p == null) return;
        ActivatePreset(p);
        basePreset = activePreset;
        UserMode(Mode.Perso);
        SavePresets();
    }

    void NewPreset()
    {
        string name = "";
        while (true)
        {
            name = NameDialog.Ask(this, Loc.T("New preset", "Nouveau preset"), name);
            if (name == null) return;
            name = name.Trim();
            if (name.Length == 0) return;
            string problem = NameProblem(name);
            if (problem == null) break;
            MessageBox.Show(this, problem, App.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        presets.Add(new Preset { Name = name, Duties = (int[])curve.Duties.Clone() });
        activePreset = basePreset = name;
        selector.SetPresets(Names(), activePreset);
        UserMode(Mode.Perso);
        SavePresets();
    }

    void DeletePreset()
    {
        if (presets.Count <= 1)
        {
            MessageBox.Show(this, Loc.T("At least one preset is required.", "Il faut au moins un preset."), App.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        Preset cur = FindPreset(activePreset);
        if (cur == null) return;
        string target = AutoRule.PresetPrefix + cur.Name;
        int used = auto.Items.FindAll(delegate(AutoRule a) { return a.Target == target; }).Count;
        string warn = used == 0 ? "" : Loc.T("\n\nAutomatic profiles using it will be removed too: ", "\n\nProfils automatiques qui l'utilisent, retirés aussi : ") + used;
        if (MessageBox.Show(this, Loc.T("Delete preset “" + cur.Name + "”?", "Supprimer le preset « " + cur.Name + " » ?") + warn, App.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        int idx = presets.IndexOf(cur);
        presets.Remove(cur);
        Preset next = presets[Math.Min(idx, presets.Count - 1)];
        if (used > 0) { auto.Items.RemoveAll(delegate(AutoRule a) { return a.Target == target; }); auto.Save(); }
        ActivatePreset(next);
        basePreset = activePreset;
        UserMode(Mode.Perso);
        SavePresets();
    }

    // ---------- modes / ventilateurs ----------
    bool SensorFault { get { return fanCpu.Faulty || fanGpu.Faulty; } }

    void SetMode(Mode m)
    {
        mode = m;
        Turbo.Set(m != Mode.Eco);
        ApplyDuty(false);

        btnEco.SetActive(m == Mode.Eco);
        btnPerso.SetActive(m == Mode.Perso);
        btnMax.SetActive(m == Mode.Max);
        UpdateTrayMenu();
        lastTip = null;
        UpdateDisplay();
    }

    // immediate = pas de descente progressive (retour direct pendant qu'on regle la courbe)
    void ApplyDuty(bool immediate)
    {
        if (suspended || restored) return;
        if (mode == Mode.Eco)
        {
            fanCpu.SetAuto();
            fanGpu.SetAuto();
            return;
        }
        if (mode == Mode.Max || (mode == Mode.Perso && critical && !SensorFault))
        {
            fanCpu.SetPercent(100, false);
            fanGpu.SetPercent(100, false);
            return;
        }
        if (SensorFault)
        {
            // temperatures inconnues : la courbe n'a plus de sens, l'EC reprend la main (il a ses propres securites)
            fanCpu.SetAuto();
            fanGpu.SetAuto();
            return;
        }
        int a = curve.ValueAt(fanCpu.Temp), b = curve.ValueAt(fanGpu.Temp);
        if (linkedFans) a = b = Math.Max(a, b);
        fanCpu.SetPercent(a, !immediate);
        fanGpu.SetPercent(b, !immediate);
    }

    void UpdateSafetyState()
    {
        int hottest = Math.Max(fanCpu.Faulty ? 0 : fanCpu.Temp, fanGpu.Faulty ? 0 : fanGpu.Temp);
        if (!critical && hottest >= CriticalOn) critical = true;
        else if (critical && hottest < CriticalOff) critical = false;

        if (!SensorFault) faultNotified = false;
        else if (!faultNotified && mode == Mode.Perso && tray != null)
        {
            faultNotified = true;
            Log.Write("lecture des temperatures impossible : retour au controle automatique", null);
            tray.ShowBalloonTip(4000, App.Name, Loc.T("Temperatures unreadable: fans handed back to automatic control.", "Températures illisibles : les ventilateurs sont rendus au contrôle automatique."), ToolTipIcon.Warning);
        }
    }

    string CurveStatus()
    {
        if (mode != Mode.Perso) return null;
        if (SensorFault) return Loc.T("SENSOR ERR · EC AUTO", "CAPTEUR KO · AUTO EC");
        if (critical) return Loc.T("SAFETY " + CriticalOn + "°C · 100 %", "SÉCURITÉ " + CriticalOn + "°C · 100 %");
        return null;
    }

    void UpdateDisplay()
    {
        cardCpu.Set(fanCpu);
        cardGpu.Set(fanGpu);
        badge.Set(Turbo.IsOn); // etat reel lu dans Windows
        curve.SetState(mode != Mode.Perso, mode == Mode.Perso && !SensorFault, fanCpu.Temp, fanGpu.Temp, CurveStatus());
        UpdateTrayTip();
    }

    void Tick()
    {
        if (restored) return;
        fanCpu.Read();
        fanGpu.Read();
        UpdateSafetyState();
        // filet de securite si l'evenement "reveil" n'est jamais arrive
        if (suspended && ++suspendedTicks > 120) { suspended = false; fanCpu.Reset(); fanGpu.Reset(); }
        tickCount++;
        if (tickCount % 2 == 0) // toutes les secondes
        {
            fanCpu.ReadRpm();
            fanGpu.ReadRpm();
            CheckStall();
            history.Add(fanCpu.Faulty ? -1 : fanCpu.Temp, fanGpu.Faulty ? -1 : fanGpu.Temp, fanCpu.DutyPercent, fanGpu.DutyPercent);
        }
        if (tickCount % 6 == 0) { EvaluateAuto(); auto.Scan(); } // toutes les 3 s
        if (tickCount % 20 == 0) { Turbo.Refresh(); Watchdog.Check(); } // toutes les 10 s
        ApplyDuty(false);
        UpdateDisplay();
    }

    void CheckStall()
    {
        bool stalled = fanCpu.Stalled || fanGpu.Stalled;
        if (stalled && !stallNotified)
        {
            string which = fanCpu.Stalled && fanGpu.Stalled ? "CPU + GPU" : fanCpu.Stalled ? "CPU" : "GPU";
            Log.Write("ventilateur arrete alors qu'il devrait tourner : " + which, null);
            tray.ShowBalloonTip(10000, App.Name, Loc.T(
                which + " fan is not spinning! Stop heavy use and check it.",
                "Le ventilateur " + which + " ne tourne pas ! Arrête les jeux et vérifie-le."), ToolTipIcon.Error);
        }
        stallNotified = stalled;
    }

    // veille : l'EC garde la main pendant la mise en veille et le reveil, puis on reecrit tout
    void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode != PowerModes.Suspend && e.Mode != PowerModes.Resume) return;
        if (!InvokeRequired) { OnPower(e.Mode); return; }
        try { BeginInvoke(new Action<PowerModes>(OnPower), e.Mode); } catch (InvalidOperationException) { }
    }

    void OnPower(PowerModes m)
    {
        if (restored) return;
        if (m == PowerModes.Suspend)
        {
            suspended = true;
            suspendedTicks = 0;
            Ec.SetFanDutyAuto(1);
            Ec.SetFanDutyAuto(2);
            fanCpu.Reset();
            fanGpu.Reset();
        }
        else
        {
            suspended = false;
            fanCpu.Reset();
            fanGpu.Reset();
            history.AddGap();
            ApplyDuty(true);
        }
    }

    void Restore()
    {
        if (restored) return;
        SavePresets();
        timer.Stop();
        restored = true; // un Tick déjà en attente ne doit pas réappliquer le PWM manuel après la remise en auto
        mode = Mode.Eco;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        Ec.SetFanDutyAuto(1);
        Ec.SetFanDutyAuto(2);
        Turbo.RestoreOriginal();
        Watchdog.SignalClean(); // tout est remis : le chien de garde n'a rien a faire
    }
}

static class Program
{
    public static bool EcReady;
    static int crashing;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    [STAThread]
    static void Main(string[] args)
    {
        if (Watchdog.HandleArgs(args)) return;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        // toute erreur imprevue passe par Crash() : ventilos rendus a l'EC avant de quitter
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Crash(e.Exception); };
        AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Crash(e.ExceptionObject as Exception); };

        bool createdNew;
        using (var mutex = new Mutex(true, App.MutexName, out createdNew))
        {
            if (!createdNew)
            {
                // deja lance (souvent minimise dans la zone de notification) : on demande a l'instance existante de s'afficher
                PostMessage((IntPtr)0xFFFF, MainForm.WM_SHOWME, IntPtr.Zero, IntPtr.Zero);
                return;
            }
            App.MigrateFromFanControl();
            Loc.Load();
            if (!Ec.InitIo())
            {
                MessageBox.Show(Loc.T("Cannot initialize EC access (ClevoEcInfo.dll / zntport driver).", "Impossible d'initialiser l'accès EC (ClevoEcInfo.dll / pilote zntport)."), App.Name);
                return;
            }
            EcReady = true;
            Watchdog.Start();
            Application.Run(new MainForm());
        }
    }

    static void Crash(Exception ex)
    {
        if (Interlocked.Exchange(ref crashing, 1) != 0) return;
        if (EcReady)
        {
            try { Ec.SetFanDutyAuto(1); Ec.SetFanDutyAuto(2); } catch { }
        }
        try { Turbo.RestoreOriginal(); Watchdog.SignalClean(); } catch { }
        Log.Write("PLANTAGE", ex);
        try { if (MainForm.Current != null) MainForm.Current.HideTrayIcon(); } catch { }
        try
        {
            MessageBox.Show(Loc.T(
                    App.Name + " encountered an error and stopped.\n\nFans have been handed back to automatic control and turbo restored.\n\nDetails: " + Log.FilePath,
                    App.Name + " a rencontré une erreur et s'est arrêté.\n\nLes ventilateurs ont été rendus au contrôle automatique et le turbo remis comme avant.\n\nDétails : " + Log.FilePath),
                App.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch { }
        Environment.Exit(1);
    }
}
