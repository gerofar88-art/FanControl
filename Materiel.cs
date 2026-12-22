// Acces au materiel : EC Clevo (ventilos, temperatures, tr/min) et turbo du processeur.
// Compile avec /define:SIMU, tout est simule : aucun acces a l'EC ni au plan d'alimentation (voir compiler.bat simu).
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

static class Ec
{
    [StructLayout(LayoutKind.Sequential)]
    public struct EcData { public byte Remote, Local, FanDuty, Reserve; }

#if !SIMU
    [DllImport("ClevoEcInfo.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern bool InitIo();
    [DllImport("ClevoEcInfo.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern EcData GetTempFanDuty(int fanNr);
    [DllImport("ClevoEcInfo.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern void SetFanDuty(int fanNr, int duty);
    [DllImport("ClevoEcInfo.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern void SetFanDutyAuto(int fanNr);
    // periode brute du tachymetre (registres EC D0-D1 et D2-D3), pas des tr/min : voir FanChannel.ReadRpm
    [DllImport("ClevoEcInfo.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int GetCpuFanRpm();
    [DllImport("ClevoEcInfo.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int GetGpuFanRpm();
#else
    // simulation : temperatures lues dans simu.txt ("cpu gpu ventiloBloque"), commandes notees dans simu-ec.log
    static readonly int[] duty = { 0, 60, 60 };
    static int[] Input()
    {
        try
        {
            string[] p = File.ReadAllText(AppPaths.Of("simu.txt")).Trim().Split(' ');
            return new int[] { int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2]) };
        }
        catch { return new int[] { 57, 74, 0 }; }
    }
    static void Note(string s)
    {
        try { File.AppendAllText(AppPaths.Of("simu-ec.log"), System.Diagnostics.Process.GetCurrentProcess().Id + " " + s + Environment.NewLine); } catch { }
    }
    public static bool InitIo() { Note("InitIo"); return true; }
    public static EcData GetTempFanDuty(int n) { return new EcData { Remote = (byte)Input()[n - 1], FanDuty = (byte)duty[n] }; }
    public static void SetFanDuty(int n, int d) { duty[n] = d; Note("Set " + n + " " + d); }
    public static void SetFanDutyAuto(int n) { duty[n] = 60; Note("Auto " + n); }
    static int Raw(int n) { return Input()[2] == n ? 0 : 2156220 / (800 + duty[n] * 16); }
    public static int GetCpuFanRpm() { return Raw(1); }
    public static int GetGpuFanRpm() { return Raw(2); }
#endif
}

// Turbo du processeur = "mode d'amelioration des performances" (PERFBOOSTMODE) du plan d'alimentation ; 0 = desactive.
// L'ancien reglage (etat maximal du processeur a 99 %) est ignore par les processeurs Intel recents :
// mesure sur i5-12450H en charge, coeurs P a 3,46 GHz avec 99 % comme avec 100 %, contre 1,88 GHz avec le boost a 0.
//
// Les valeurs d'origine sont ecrites sur disque AVANT toute modification, plan par plan : si l'appli est tuee,
// le chien de garde ou le lancement suivant les remet (sinon le turbo resterait coupe pour toujours).
static class Turbo
{
    class Saved { public Guid Scheme; public uint Ac, Dc; }

    static string StatePath { get { return AppPaths.Of("turbo-origine.txt"); } }
    static readonly object gate = new object();
    static volatile bool wantOff;
    static volatile bool isOn = true;

    // etat reel, relu dans Windows (et non l'etat demande)
    public static bool IsOn { get { return isOn; } }

    public static void Set(bool on)
    {
        wantOff = !on;
        Refresh();
    }

    // reapplique l'etat voulu hors du thread de l'interface ; appele aussi periodiquement,
    // car l'utilisateur peut changer de plan d'alimentation en cours de route
    public static void Refresh()
    {
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                lock (gate)
                {
                    if (wantOff) Disable(); else Restore();
                    ReadState();
                }
            }
            catch (Exception ex) { Log.Write("turbo", ex); }
        });
    }

    // synchrone : fermeture, plantage, chien de garde
    public static void RestoreOriginal()
    {
        wantOff = false;
        if (!Monitor.TryEnter(gate, 8000)) return;
        try { Restore(); }
        finally { Monitor.Exit(gate); }
    }

    static void ReadState()
    {
        Guid scheme;
        uint ac, dc;
        if (!Power.Active(out scheme) || !Power.Read(scheme, Power.Boost, out ac, out dc)) return;
        isOn = (Power.OnBattery ? dc : ac) != 0;
    }

    static void Disable()
    {
        Guid scheme;
        uint ac, dc;
        if (!Power.Active(out scheme) || !Power.Read(scheme, Power.Boost, out ac, out dc)) { Log.Write("turbo : plan d'alimentation illisible", null); return; }
        if (ac == 0 && dc == 0) return; // deja coupe

        List<Saved> saved = Load();
        if (!saved.Exists(delegate(Saved s) { return s.Scheme == scheme; }))
        {
            saved.Add(new Saved { Scheme = scheme, Ac = ac, Dc = dc });
            Store(saved); // leve une exception si l'ecriture echoue : dans ce cas on ne modifie rien
        }
        if (Power.Write(scheme, Power.Boost, 0, 0) != 0) Log.Write("turbo : ecriture refusee par Windows", null);
        Power.Activate(scheme);
    }

    static void Restore()
    {
        if (!File.Exists(StatePath)) return; // jamais modifie
        List<Saved> left = new List<Saved>();
        foreach (Saved s in Load())
        {
            uint err = Power.Write(s.Scheme, Power.Boost, s.Ac, s.Dc);
            if (err != 0 && err != 2) left.Add(s); // 2 = plan supprime entre-temps : rien a remettre
        }
        Guid active;
        if (Power.Active(out active)) Power.Activate(active);
        if (left.Count == 0) File.Delete(StatePath);
        else { Store(left); Log.Write("turbo : restauration incomplete, nouvel essai plus tard", null); }
    }

    static List<Saved> Load()
    {
        var list = new List<Saved>();
        if (!File.Exists(StatePath)) return list;
        foreach (string line in File.ReadAllLines(StatePath))
        {
            string[] p = line.Split(',');
            Guid g; uint ac, dc;
            if (p.Length == 3 && Guid.TryParse(p[0], out g) && uint.TryParse(p[1], out ac) && uint.TryParse(p[2], out dc))
                list.Add(new Saved { Scheme = g, Ac = ac, Dc = dc });
        }
        return list;
    }

    static void Store(List<Saved> list)
    {
        AppPaths.WriteAtomic(StatePath, string.Join(Environment.NewLine,
            list.ConvertAll(delegate(Saved s) { return s.Scheme + "," + s.Ac + "," + s.Dc; }).ToArray()));
    }

    // l'ancienne version (FanControl) a pu etre tuee en laissant l'etat maximal du processeur a 99 %
    public static void RepairOldVersion(string oldStatePath)
    {
        if (!File.Exists(oldStatePath)) return;
        string[] p = File.ReadAllText(oldStatePath).Trim().Split(',');
        uint ac, dc;
        Guid scheme;
        if (p.Length == 2 && uint.TryParse(p[0], out ac) && uint.TryParse(p[1], out dc) && ac <= 100 && dc <= 100 && Power.Active(out scheme))
        {
            if (Power.Write(scheme, Power.MaxState, ac, dc) != 0) return;
            Power.Activate(scheme);
        }
        File.Delete(oldStatePath);
    }
}

// API Windows des plans d'alimentation (remplace les appels a powercfg.exe)
static class Power
{
    public static readonly Guid Boost = new Guid("be337238-0d82-4146-a960-4f3749d470c7");
    public static readonly Guid MaxState = new Guid("bc5038f7-23e0-4960-96da-33abaf5935ec");

    public static bool OnBattery
    {
        get { return System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline; }
    }

#if !SIMU
    static Guid sub = new Guid("54533251-82be-4824-96c1-47b60b740d00"); // gestion de l'alimentation du processeur

    [DllImport("powrprof.dll")]
    static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
    [DllImport("powrprof.dll")]
    static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
    [DllImport("powrprof.dll")]
    static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
    [DllImport("powrprof.dll")]
    static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
    [DllImport("powrprof.dll")]
    static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
    [DllImport("powrprof.dll")]
    static extern uint PowerWriteDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
    [DllImport("kernel32.dll")]
    static extern IntPtr LocalFree(IntPtr p);

    public static bool Active(out Guid scheme)
    {
        IntPtr p;
        scheme = Guid.Empty;
        if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return false;
        scheme = (Guid)Marshal.PtrToStructure(p, typeof(Guid));
        LocalFree(p);
        return true;
    }

    public static void Activate(Guid scheme) { PowerSetActiveScheme(IntPtr.Zero, ref scheme); }

    public static bool Read(Guid scheme, Guid setting, out uint ac, out uint dc)
    {
        dc = 0;
        return PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out ac) == 0
            && PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out dc) == 0;
    }

    // 0 = reussi, sinon code d'erreur Windows
    public static uint Write(Guid scheme, Guid setting, uint ac, uint dc)
    {
        uint a = PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, ac);
        uint d = PowerWriteDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, dc);
        return a != 0 ? a : d;
    }
#else
    static string F { get { return AppPaths.Of("simu-boost.txt"); } }
    public static bool Active(out Guid scheme) { scheme = new Guid("11111111-1111-1111-1111-111111111111"); return true; }
    public static void Activate(Guid scheme) { }
    public static bool Read(Guid scheme, Guid setting, out uint ac, out uint dc)
    {
        ac = dc = 2;
        if (File.Exists(F)) ac = dc = uint.Parse(File.ReadAllText(F));
        return true;
    }
    public static uint Write(Guid scheme, Guid setting, uint ac, uint dc) { File.WriteAllText(F, ac.ToString()); return 0; }
#endif
}

// un ventilateur + son capteur : lecture filtree, lissage, ecritures EC limitees au necessaire
class FanChannel
{
    const int FaultReads = 6;        // 6 lectures aberrantes de suite (3 s) = capteur considere en panne
    const int RampDownPerTick = 2;   // descente max 2 % par tick (4 %/s) ; la montee reste immediate
    const int RefreshTicks = 10;     // reecrit la meme valeur toutes les ~5 s au cas ou l'EC reprendrait la main
    const int StallReads = 10;       // 10 lectures (10 s) a 0 tr/min alors qu'on demande au moins 30 % = ventilo bloque
    const int StallMinDuty = 77;     // 30 % de 255
    const int TachClock = 2156220;   // tr/min = TachClock / periode brute (constante connue des EC Clevo)

    public readonly int Index;
    public int Temp, RawDuty;
    public int Rpm = -1;             // -1 = inconnu
    int invalidReads;
    int current = -1, lastWritten = -1, ticksSinceWrite;
    bool auto, autoKnown;

    readonly int[] rpmLast = new int[3];
    int rpmCount, stallCount, spinCount;
    bool rpmMissing, rpmTrusted;

    public FanChannel(int index)
    {
        Index = index;
        rpmTrusted = Settings.GetBool("TachymetreOk" + index, false);
    }

    public bool Faulty { get { return invalidReads >= FaultReads; } }
    public bool Stalled { get { return stallCount >= StallReads; } }
    public int DutyPercent { get { return (RawDuty * 100 + 127) / 255; } }

    public void Read()
    {
        var d = Ec.GetTempFanDuty(Index);
        // ignore les lectures EC aberrantes (146 °C...) qui sortent juste apres une bascule auto/manuel
        if (d.Remote > 0 && d.Remote <= 120) { Temp = d.Remote; invalidReads = 0; }
        else if (invalidReads < FaultReads) invalidReads++;
        RawDuty = d.FanDuty;
    }

    // une fois par seconde
    public void ReadRpm()
    {
        if (rpmMissing) return;
        int raw;
        try { raw = Index == 1 ? Ec.GetCpuFanRpm() : Ec.GetGpuFanRpm(); }
        catch (EntryPointNotFoundException) { rpmMissing = true; return; } // DLL plus ancienne sans tachymetre
        AddRpm(raw);
    }

    public void AddRpm(int raw)
    {
        int rpm = raw <= 0 || raw >= 0xFFFF ? 0 : TachClock / raw;
        if (rpm > 12000) return;      // les deux octets sont lus l'un apres l'autre : valeur incoherente possible
        if (rpm < 200) rpm = 0;
        rpmLast[rpmCount % 3] = rpm;
        if (++rpmCount < 3) return;
        int a = rpmLast[0], b = rpmLast[1], c = rpmLast[2];
        Rpm = Math.Max(Math.Min(a, b), Math.Min(Math.Max(a, b), c)); // mediane

        // pas d'alerte tant que le tachymetre n'a jamais donne de vitesse credible sur ce PC (fausse alerte sinon)
        if (!rpmTrusted)
        {
            spinCount = Rpm >= 500 ? spinCount + 1 : 0;
            if (spinCount >= 5) { rpmTrusted = true; Settings.SetBool("TachymetreOk" + Index, true); }
        }
        if (rpmTrusted && Rpm == 0 && RawDuty >= StallMinDuty) { if (stallCount < StallReads) stallCount++; }
        else stallCount = 0;
    }

    public void SetAuto()
    {
        current = -1;
        lastWritten = -1;
        if (autoKnown && auto) return;
        Ec.SetFanDutyAuto(Index);
        auto = true;
        autoKnown = true;
    }

    public void SetPercent(int target, bool smooth)
    {
        if (smooth && current >= 0 && target < current) target = Math.Max(target, current - RampDownPerTick);
        current = target;
        int raw = target * 255 / 100;
        ticksSinceWrite++;
        if (autoKnown && !auto && raw == lastWritten && ticksSinceWrite < RefreshTicks) return;
        Ec.SetFanDuty(Index, raw);
        lastWritten = raw;
        ticksSinceWrite = 0;
        auto = false;
        autoKnown = true;
    }

    // apres un reveil : l'etat reel de l'EC est inconnu, tout sera reecrit
    public void Reset()
    {
        autoKnown = false;
        current = -1;
        lastWritten = -1;
        invalidReads = 0;
        stallCount = 0;
        rpmCount = 0;
    }
}
