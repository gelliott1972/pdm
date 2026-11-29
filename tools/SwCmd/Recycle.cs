// recycle (Admin 29 Nov, Grant OK via apex-admin; from the 77 GB SOLIDWORKS leak that killed an export):
//   SwCmd recycle --as <holder> [--limit-gb 20] [--force]
// Only the holder of the round lock may run it. If SOLIDWORKS's private memory is over the limit (or --force), and NO
// document is open, SOLIDWORKS is asked to exit, ended after 30 s if it hasn't (as close-all --exit does), and a fresh
// SOLIDWORKS 2026 (SldWorks.Application.34, never the generic name: this PC also has 2024) is started. Any open document:
// refused (2). lock.json gets "lastRecycle" {at, fromGB, oldPid, newPid}; a line goes to desk\sw\recycle.log.
// Test mode (SWCMD_GATE_TEST=1): SOLIDWORKS is never touched; SWCMD_FAKE_GB and SWCMD_FAKE_DOCS stand in for its
// memory and open documents, and the "new" process is reported as 0.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;

static partial class SwCmd
{
    static string RecycleLog { get { return Path.Combine(DeskSw, "recycle.log"); } }
    static bool GateTest { get { return System.Environment.GetEnvironmentVariable("SWCMD_GATE_TEST") == "1"; } }

    // SOLIDWORKS processes with their private memory (GB); in test mode, one fake process.
    static List<Tuple<int, double>> SwProcesses()
    {
        if (GateTest)
        {
            var fake = System.Environment.GetEnvironmentVariable("SWCMD_FAKE_GB");
            double gb;
            if (fake == null || !double.TryParse(fake, NumberStyles.Float, CultureInfo.InvariantCulture, out gb)) return new List<Tuple<int, double>>();
            return new List<Tuple<int, double>> { Tuple.Create(4242, gb) };
        }
        var r = new List<Tuple<int, double>>();
        foreach (var p in System.Diagnostics.Process.GetProcessesByName("SLDWORKS"))
        {
            try { r.Add(Tuple.Create(p.Id, p.PrivateMemorySize64 / 1073741824.0)); } catch { r.Add(Tuple.Create(p.Id, double.NaN)); }
        }
        return r;
    }

    static string Gb(double v) { return double.IsNaN(v) ? "?" : v.ToString("0.0", CultureInfo.InvariantCulture); }

    static void PrintSwMemory()
    {
        var ps = SwProcesses();
        if (ps.Count > 0)
            Console.WriteLine("SOLIDWORKS process: " + string.Join("; ", ps.Select(p => "pid " + p.Item1 + ", private memory " + Gb(p.Item2) + " GB")));
    }

    static int Recycle(string role, Dictionary<string, string> opts)
    {
        double limit = 20;
        if (opts.ContainsKey("limit-gb") && (!double.TryParse(opts["limit-gb"], NumberStyles.Float, CultureInfo.InvariantCulture, out limit) || limit <= 0))
        { Console.Error.WriteLine("--limit-gb <GB, more than 0>"); return 2; }
        bool force = opts.ContainsKey("force");
        var l = ReadLock();
        if (l == null || l.Unreadable || l.Kind != "round" || l.Holder != role)
        { Console.Error.WriteLine("REFUSED: only the holder of the SOLIDWORKS round may recycle it" + (l != null && !l.Unreadable ? " (held by " + Describe(l) + ")" : " (no round is held)") + ". Nothing was done."); return 5; }
        var ps = SwProcesses();
        if (ps.Count == 0) { Console.WriteLine("SOLIDWORKS is not running: nothing to recycle."); return 0; }
        if (ps.Count > 1) { Console.Error.WriteLine("REFUSED: " + ps.Count + " SOLIDWORKS processes are running (" + string.Join(", ", ps.Select(p => p.Item1)) + "); recycle handles one. Nothing was done."); return 2; }
        var old = ps[0];
        Console.WriteLine("SOLIDWORKS pid " + old.Item1 + ", private memory " + Gb(old.Item2) + " GB (limit " + Gb(limit) + " GB)" + (force ? ", --force" : ""));
        if (!force && !(old.Item2 > limit)) { Console.WriteLine("Under the limit: not recycled."); return 0; }

        int newPid = 0;
        if (GateTest)
        {
            int docs; int.TryParse(System.Environment.GetEnvironmentVariable("SWCMD_FAKE_DOCS") ?? "0", out docs);
            if (docs > 0) { Console.Error.WriteLine("REFUSED: " + docs + " documents are open (test). Close them at a safe point first. Nothing was done."); return 2; }
            Console.WriteLine("Test: would exit SOLIDWORKS " + old.Item1 + " and start a fresh SldWorks.Application.34 (SOLIDWORKS not touched).");
        }
        else
        {
            ISldWorks sw;
            try { sw = Attach(); } catch (Exception ex) { Console.Error.WriteLine("Could not reach SOLIDWORKS: " + ex.Message); return 3; }
            var docs = OpenDocs(sw);
            if (docs.Count > 0)
            {
                Console.Error.WriteLine("REFUSED: " + docs.Count + " documents are open (" + string.Join(", ", docs.Take(5).Select(d => d.GetTitle())) + (docs.Count > 5 ? ", ..." : "")
                    + "). Close them at a safe point first. Nothing was done.");
                return 2;
            }
            var procs = System.Diagnostics.Process.GetProcessesByName("SLDWORKS").ToList();
            sw.ExitApp();
            Console.WriteLine("SOLIDWORKS asked to exit.");
            var deadline = DateTime.Now.AddSeconds(30);
            while (DateTime.Now < deadline && procs.Any(pr => { try { return !pr.HasExited; } catch { return false; } })) System.Threading.Thread.Sleep(1000);
            foreach (var pr in procs)
            {
                try { if (!pr.HasExited) { pr.Kill(); pr.WaitForExit(10000); Console.WriteLine("It hadn't exited after 30 s with nothing open: ended process " + pr.Id + "."); } }
                catch (Exception ex) { Console.Error.WriteLine("Could not end SOLIDWORKS process " + pr.Id + ": " + ex.Message); return 3; }
            }
            if (System.Diagnostics.Process.GetProcessesByName("SLDWORKS").Length > 0) { Console.Error.WriteLine("SOLIDWORKS is STILL running; not starting another."); return 3; }
            try
            {
                var t = Type.GetTypeFromProgID("SldWorks.Application.34");
                if (t == null) { Console.Error.WriteLine("SldWorks.Application.34 is not registered."); return 3; }
                var fresh = (ISldWorks)Activator.CreateInstance(t);
                if (!fresh.RevisionNumber().StartsWith("34.")) { Console.Error.WriteLine("The SOLIDWORKS started is not 2026 (" + fresh.RevisionNumber() + ")."); return 3; }
                fresh.Visible = true;
            }
            catch (Exception ex) { Console.Error.WriteLine("Could not start SOLIDWORKS 2026: " + ex.Message); return 3; }
            var now = System.Diagnostics.Process.GetProcessesByName("SLDWORKS").Select(p => p.Id).ToList();
            newPid = now.Count == 1 ? now[0] : 0;
            Console.WriteLine("Started a fresh SOLIDWORKS 2026 (pid " + (newPid > 0 ? newPid.ToString() : string.Join(", ", now)) + ").");
        }
        string at = NowIso();
        l.LastRecycle = "{\"at\":" + J(at) + ",\"fromGB\":" + Gb(old.Item2) + ",\"oldPid\":" + old.Item1 + ",\"newPid\":" + newPid + "}";
        ReplaceLock(LockJson(l));
        try { File.AppendAllText(RecycleLog, at + "\t" + role + "\t" + Gb(old.Item2) + " GB\tpid " + old.Item1 + " -> " + newPid + "\t" + (force ? "--force" : "over " + Gb(limit) + " GB") + (GateTest ? "\t(test)" : "") + System.Environment.NewLine); } catch { }
        Console.WriteLine("Recycled: was " + Gb(old.Item2) + " GB (pid " + old.Item1 + " -> " + newPid + ").");
        return 0;
    }
}
