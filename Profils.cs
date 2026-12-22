// Profils automatiques : un reglage par jeu/logiciel, ECO sur batterie. Et l'affichage bref lors d'un raccourci clavier.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// cible : "mode:eco", "mode:max" ou "preset:<nom>"
class AutoRule
{
    public const string Eco = "mode:eco", Max = "mode:max", PresetPrefix = "preset:";
    public string Exe, Target;

    public static string Label(string target)
    {
        if (target == Eco) return Loc.T("ECO mode", "Mode ÉCO");
        if (target == Max) return Loc.T("MAX mode", "Mode MAX");
        return Loc.T("Preset: ", "Preset : ") + target.Substring(PresetPrefix.Length);
    }
}

class AutoRules
{
    public readonly List<AutoRule> Items = new List<AutoRule>();
    public bool BatteryEco = Settings.GetBool("EcoSurBatterie", false);
    static string FilePath { get { return AppPaths.Of("profils.txt"); } }

    // programmes en cours (sans ".exe"), releves en arriere-plan
    volatile HashSet<string> running = new HashSet<string>();
    int scanning;

    // regle active. Priorite : la premiere regle dont le programme tourne, puis la batterie. null = aucune
    public AutoRule Pick(ICollection<string> programs, bool onBattery)
    {
        foreach (AutoRule r in Items)
            if (programs.Contains(Path.GetFileNameWithoutExtension(r.Exe).ToLowerInvariant())) return r;
        if (BatteryEco && onBattery) return new AutoRule { Exe = "", Target = AutoRule.Eco };
        return null;
    }

    public AutoRule PickNow() { return Pick(running, Power.OnBattery); }

    public void Scan()
    {
        if (Items.Count == 0) { running = new HashSet<string>(); return; }
        if (Interlocked.Exchange(ref scanning, 1) != 0) return;
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                var set = new HashSet<string>();
                foreach (Process p in Process.GetProcesses())
                {
                    try { set.Add(p.ProcessName.ToLowerInvariant()); } catch { } // termine entre-temps
                    p.Dispose();
                }
                running = set;
            }
            catch (Exception ex) { Log.Write("liste des programmes", ex); }
            finally { Interlocked.Exchange(ref scanning, 0); }
        });
    }

    public void Load()
    {
        Items.Clear();
        try
        {
            if (!File.Exists(FilePath)) return;
            foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
            {
                string[] p = line.Split('\t');
                if (p.Length == 2 && p[0].Length > 0 && (p[1] == AutoRule.Eco || p[1] == AutoRule.Max || p[1].StartsWith(AutoRule.PresetPrefix)))
                    Items.Add(new AutoRule { Exe = p[0], Target = p[1] });
            }
        }
        catch (Exception ex) { Log.Write("lecture des profils", ex); }
    }

    public void Save()
    {
        try
        {
            var sb = new StringBuilder();
            foreach (AutoRule r in Items) sb.AppendLine(r.Exe + "\t" + r.Target);
            AppPaths.WriteAtomic(FilePath, sb.ToString());
        }
        catch (Exception ex) { Log.Write("sauvegarde des profils", ex); }
    }
}

// fenetre "profils automatiques"
class AutoForm : Form
{
    readonly AutoRules rules;
    readonly List<string> targets = new List<string>();
    readonly ListBox list;
    readonly PresetSelector pickApp, pickTarget;
    string app = "", target;

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public AutoForm(AutoRules rules, List<string> presets, bool hotkeys, string hotkeyProblem, Action<bool> hotkeysChanged)
    {
        this.rules = rules;
        targets.Add(AutoRule.Eco);
        targets.Add(AutoRule.Max);
        foreach (string p in presets) targets.Add(AutoRule.PresetPrefix + p);
        target = targets[Math.Min(2, targets.Count - 1)];

        Text = Loc.T("Automatic profiles", "Profils automatiques");
        ClientSize = new Size(440, 424);
        BackColor = Theme.Bg;
        ForeColor = Theme.TextPrimary;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;
        KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };

        Caption(Loc.T("WHEN THIS PROGRAM IS RUNNING", "QUAND CE PROGRAMME TOURNE"), 16);
        pickApp = new PresetSelector(24, 38, 272, 34);
        pickApp.Picked = delegate(string n) { SetApp(n); };
        var browse = new ModeButton(Loc.T("BROWSE…", "PARCOURIR…"), 304, 38, 112, 34);
        browse.Click += delegate { Browse(); };

        Caption(Loc.T("USE", "UTILISER"), 80);
        pickTarget = new PresetSelector(24, 102, 272, 34);
        pickTarget.Picked = delegate(string n) { target = targets[TargetLabels().IndexOf(n)]; ShowChoices(); };
        var add = new ModeButton(Loc.T("ADD", "AJOUTER"), 304, 102, 112, 34) { Active = true };
        add.Click += delegate { AddRule(); };

        list = new ListBox
        {
            DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 26, BorderStyle = BorderStyle.None, IntegralHeight = false,
            BackColor = Theme.Panel, ForeColor = Theme.TextPrimary, Font = Theme.FontMenu,
            Location = new Point(24, 150), Size = new Size(392, 130)
        };
        list.DrawItem += DrawRule;
        list.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Delete) RemoveRule(); };
        var remove = new ModeButton(Loc.T("REMOVE SELECTED", "RETIRER LA SÉLECTION"), 224, 288, 192, 30);
        remove.Click += delegate { RemoveRule(); };

        var battery = new Toggle(24, 332, 392, 24) { Text = Loc.T("ECO MODE ON BATTERY", "MODE ÉCO SUR BATTERIE"), On = rules.BatteryEco };
        battery.Toggled = delegate(bool on) { rules.BatteryEco = on; Settings.SetBool("EcoSurBatterie", on); };

        var keys = new Toggle(24, 364, 392, 24) { Text = Loc.T("KEYBOARD SHORTCUTS", "RACCOURCIS CLAVIER"), On = hotkeys };
        keys.Toggled = delegate(bool on) { hotkeysChanged(on); };
        var hint = new Label
        {
            Font = Theme.FontMicro, AutoSize = false, Location = new Point(68, 390), Size = new Size(348, 26),
            ForeColor = hotkeyProblem == null ? Theme.TextSecondary : Theme.Amber, BackColor = Theme.Bg,
            Text = hotkeyProblem ?? "Ctrl+Alt+F9 " + Loc.T("ECO", "ÉCO") + "  ·  Ctrl+Alt+F10 " + Loc.T("CUSTOM", "PERSO") + "  ·  Ctrl+Alt+F11 MAX"
        };

        Controls.AddRange(new Control[] { pickApp, browse, pickTarget, add, list, remove, battery, keys, hint });
        FillList();
        ShowChoices();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int on = 1;
        DwmSetWindowAttribute(Handle, 20, ref on, 4);
    }

    void Caption(string text, int y)
    {
        Controls.Add(new Label { Text = text, Font = Theme.FontLabel, ForeColor = Theme.TextSecondary, BackColor = Theme.Bg, AutoSize = true, Location = new Point(22, y) });
    }

    List<string> TargetLabels() { return targets.ConvertAll<string>(AutoRule.Label); }

    // programmes ouverts qui ont une fenetre
    static List<string> OpenPrograms()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        int me = Process.GetCurrentProcess().Id;
        foreach (Process p in Process.GetProcesses())
        {
            try { if (p.Id != me && p.MainWindowHandle != IntPtr.Zero) names.Add(p.ProcessName + ".exe"); } catch { }
            p.Dispose();
        }
        return new List<string>(names);
    }

    void SetApp(string exe) { app = exe; ShowChoices(); }

    void ShowChoices()
    {
        List<string> open = OpenPrograms();
        if (app.Length > 0 && !open.Contains(app)) open.Insert(0, app);
        pickApp.SetPresets(open, app.Length > 0 ? app : Loc.T("Choose a program…", "Choisir un programme…"));
        pickTarget.SetPresets(TargetLabels(), AutoRule.Label(target));
    }

    void Browse()
    {
        using (var d = new OpenFileDialog { Filter = Loc.T("Programs", "Programmes") + " (*.exe)|*.exe" })
            if (d.ShowDialog(this) == DialogResult.OK) SetApp(Path.GetFileName(d.FileName));
    }

    void AddRule()
    {
        if (app.Length == 0) { pickApp.Focus(); return; }
        // un seul reglage par programme : le nouveau remplace l'ancien
        rules.Items.RemoveAll(delegate(AutoRule r) { return string.Equals(r.Exe, app, StringComparison.OrdinalIgnoreCase); });
        rules.Items.Add(new AutoRule { Exe = app, Target = target });
        rules.Save();
        app = "";
        FillList();
        ShowChoices();
    }

    void RemoveRule()
    {
        int i = list.SelectedIndex;
        if (i < 0 || i >= rules.Items.Count) return;
        rules.Items.RemoveAt(i);
        rules.Save();
        FillList();
    }

    void FillList()
    {
        list.Items.Clear();
        foreach (AutoRule r in rules.Items) list.Items.Add(r.Exe);
        if (list.Items.Count == 0) list.Items.Add(""); // ligne d'aide
    }

    void DrawRule(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        var b = e.Bounds;
        bool empty = rules.Items.Count == 0;
        bool sel = !empty && (e.State & DrawItemState.Selected) != 0;
        using (var bg = new SolidBrush(sel ? Theme.Accent : Theme.Panel)) e.Graphics.FillRectangle(bg, b);
        const TextFormatFlags F = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        if (empty)
        {
            TextRenderer.DrawText(e.Graphics, Loc.T("No profile yet", "Aucun profil pour l'instant"), Theme.FontMenu, new Rectangle(b.X + 10, b.Y, b.Width - 20, b.Height), Theme.TextMuted, F);
            return;
        }
        if (e.Index >= rules.Items.Count) return;
        AutoRule r = rules.Items[e.Index];
        TextRenderer.DrawText(e.Graphics, r.Exe, Theme.FontMenu, new Rectangle(b.X + 10, b.Y, 180, b.Height), Color.White, F);
        TextRenderer.DrawText(e.Graphics, AutoRule.Label(r.Target), Theme.FontMenu, new Rectangle(b.X + 196, b.Y, b.Width - 206, b.Height), sel ? Color.White : Theme.TextSecondary, F);
    }
}

// petit bandeau affiche une seconde et demie apres un raccourci ; ne prend jamais le focus au jeu
class Osd : Form
{
    static Osd current;
    readonly string text;

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    Osd(string text)
    {
        this.text = text;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        BackColor = Theme.Bg;
        Size = new Size(240, 54);
        Rectangle s = Screen.FromHandle(GetForegroundWindow()).Bounds;
        Location = new Point(s.X + (s.Width - Width) / 2, s.Y + 60);
        var t = new System.Windows.Forms.Timer { Interval = 1500 };
        t.Tick += delegate { t.Dispose(); Close(); };
        t.Start();
        FormClosed += delegate { t.Dispose(); if (current == this) current = null; };
    }

    public static void Flash(string text)
    {
        if (current != null) current.Close();
        current = new Osd(text);
        current.Show();
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x00000080 | 0x00000008; // NOACTIVATE, TOOLWINDOW, TOPMOST
            return cp;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var pen = new Pen(Theme.Accent, 2f)) e.Graphics.DrawRectangle(pen, 1, 1, Width - 2, Height - 2);
        TextRenderer.DrawText(e.Graphics, text, Theme.FontTitle, ClientRectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
