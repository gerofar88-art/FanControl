// Chien de garde : un second processus (le meme exe) attend la fin de l'appli. Si elle disparait sans s'etre fermee
// proprement (tuee dans le Gestionnaire des taches, plantage dans la DLL...), il rend les ventilos a l'EC et remet le turbo.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

static class Watchdog
{
    static EventWaitHandle clean;

    static string CleanName(int pid) { return App.Name + "FermeturePropre_" + pid; }
    static string AliveName(int pid) { return App.Name + "ChienDeGarde_" + pid; }

    // ---------- cote appli ----------
    public static void Start()
    {
        clean = new EventWaitHandle(false, EventResetMode.ManualReset, CleanName(Process.GetCurrentProcess().Id));
        Spawn();
    }

    // passe par un processus intermediaire : "terminer l'arborescence" sur l'appli n'emporte pas le chien de garde
    static void Spawn()
    {
        try
        {
            using (var me = Process.GetCurrentProcess()) Run("--watchdog-launch " + me.Id + " " + me.StartTime.Ticks);
        }
        catch (Exception ex) { Log.Write("lancement du chien de garde", ex); }
    }

    static void Run(string args)
    {
        using (Process.Start(new ProcessStartInfo(Application.ExecutablePath, args) { UseShellExecute = false })) { }
    }

    // appele toutes les ~10 s : relance le chien de garde s'il a ete tue
    public static void Check()
    {
        Mutex m;
        using (var me = Process.GetCurrentProcess())
            if (Mutex.TryOpenExisting(AliveName(me.Id), out m)) { m.Dispose(); return; }
        Spawn();
    }

    public static void SignalClean()
    {
        if (clean != null) clean.Set();
    }

    // ---------- cote chien de garde ----------
    // vrai si la ligne de commande concernait le chien de garde
    public static bool HandleArgs(string[] args)
    {
        if (args.Length != 3 || !args[0].StartsWith("--watchdog")) return false;
        int pid;
        long ticks;
        if (!int.TryParse(args[1], out pid) || !long.TryParse(args[2], out ticks)) return true;
        if (args[0] == "--watchdog-launch") Run("--watchdog " + pid + " " + ticks);
        else if (args[0] == "--watchdog") Guard(pid, ticks);
        return true;
    }

    static void Guard(int pid, long ticks)
    {
        bool first;
        using (new Mutex(false, AliveName(pid), out first))
        {
            if (!first) return; // un chien de garde surveille deja cette instance
            EventWaitHandle ev;
            EventWaitHandle.TryOpenExisting(CleanName(pid), out ev);
            try
            {
                using (var p = Process.GetProcessById(pid))
                    if (p.StartTime.Ticks == ticks) p.WaitForExit(); // sinon le numero a ete reutilise : l'appli n'existe plus
            }
            catch (ArgumentException) { }          // deja terminee
            catch (InvalidOperationException) { }  // terminee entre-temps
            if (ev != null && ev.WaitOne(0)) return; // fermeture propre : tout est deja remis
        }
        if (Recover()) Notify();
    }

    static bool Recover()
    {
        // meme verrou que l'appli : si une nouvelle instance tourne deja, c'est elle qui gere les ventilos
        using (var m = new Mutex(false, App.MutexName))
        {
            bool got;
            try { got = m.WaitOne(2000); } catch (AbandonedMutexException) { got = true; }
            if (!got) return false;
            try
            {
                if (Ec.InitIo())
                {
                    // deux fois : l'appli a pu mourir au milieu d'un echange avec l'EC, qui avalerait la premiere commande
                    for (int i = 0; i < 2; i++)
                    {
                        Ec.SetFanDutyAuto(1);
                        Ec.SetFanDutyAuto(2);
                        Thread.Sleep(200);
                    }
                }
                Turbo.RestoreOriginal();
                Log.Write("appli arretee brutalement : ventilos et turbo remis par le chien de garde", null);
            }
            catch (Exception ex) { Log.Write("chien de garde", ex); }
            finally { m.ReleaseMutex(); }
        }
        return true;
    }

    static void Notify()
    {
        Loc.Load();
        using (var icon = new NotifyIcon { Icon = MainForm.LoadAppIcon(), Visible = true, Text = App.Name })
        using (var t = new System.Windows.Forms.Timer { Interval = 6000 })
        {
            icon.ShowBalloonTip(5000, App.Name, Loc.T(
                App.Name + " stopped unexpectedly. Fans are back under automatic control.",
                App.Name + " s'est arrêté brutalement. Les ventilateurs sont repassés en automatique."), ToolTipIcon.Warning);
            t.Tick += delegate { Application.ExitThread(); };
            t.Start();
            Application.Run();
        }
    }
}
