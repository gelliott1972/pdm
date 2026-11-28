// SwInterf (29 Nov 2026, D and roof-plate proofs): read-only. Opens an assembly (or copy) in one configuration, resolves and
// rebuilds it, then writes: rebuild errors, part counts by file and configuration, and every interference (the components
// involved and the overlap volume). Fastener-to-fastener overlaps (FAST-* with FAST-*) are counted separately, since bolt
// threads in nuts are modelled as overlaps.
// Usage: SwInterf <asm> <config> <out.txt> [--only <name part> ...]  (--only: keep interferences where a component name contains one)
// Build: csc /platform:x64 /r:bin\SolidWorks.Interop.sldworks.dll /r:bin\SolidWorks.Interop.swconst.dll /out:bin\SwInterf.exe SwInterf.cs

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

static class SwInterf
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string S(Func<string> f) { try { return f() ?? ""; } catch { return ""; } }

    static int Main(string[] a)
    {
        if (a.Length < 3) { Console.Error.WriteLine("Usage: SwInterf <asm> <config> <out.txt> [--only <name part> ...]"); return 2; }
        string file = Path.GetFullPath(a[0]), cfg = a[1], outp = Path.GetFullPath(a[2]);
        var only = new List<string>(); int oi = Array.IndexOf(a, "--only"); if (oi >= 0) only.AddRange(a.Skip(oi + 1));
        if (file.StartsWith(@"M:\", StringComparison.OrdinalIgnoreCase) || file.IndexOf("Dropbox", StringComparison.OrdinalIgnoreCase) >= 0 || file.IndexOf(@"\.pdm", StringComparison.OrdinalIgnoreCase) >= 0)
        { Console.Error.WriteLine("REFUSED: never Dropbox or .pdm"); return 2; }
        if (!outp.StartsWith(@"C:\PDM-work\", StringComparison.OrdinalIgnoreCase)) { Console.Error.WriteLine("REFUSED: output only under C:\\PDM-work"); return 2; }
        var sw = (ISldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application.34"));
        if (!sw.RevisionNumber().StartsWith("34.")) { Console.Error.WriteLine("Not SOLIDWORKS 2026"); return 2; }
        int e = 0, w = 0;
        var t0 = DateTime.Now;
        var doc = sw.OpenDoc6(file, (int)swDocumentTypes_e.swDocASSEMBLY, (int)(swOpenDocOptions_e.swOpenDocOptions_Silent | swOpenDocOptions_e.swOpenDocOptions_ReadOnly | swOpenDocOptions_e.swOpenDocOptions_OverrideDefaultLoadLightweight), cfg, ref e, ref w);
        if (doc == null) { Console.WriteLine("FAILED\topen " + e); return 3; }
        var lines = new List<string>();
        int rc = 0;
        try
        {
            doc.ShowConfiguration2(cfg);
            var asm = (AssemblyDoc)doc;
            asm.ResolveAllLightWeightComponents(false);
            doc.ForceRebuild3(false);
            lines.Add("OPENED\t" + file + "\t" + ((Configuration)doc.GetActiveConfiguration()).Name);
            object ff, cc, ww; doc.Extension.GetWhatsWrong(out ff, out cc, out ww);
            var ef = ff as object[] ?? new object[0]; var wf = ww as bool[];
            int errs = 0, warns = 0;
            for (int i = 0; i < ef.Length; i++) { bool warn = wf != null && i < wf.Length && wf[i]; if (warn) warns++; else { errs++; lines.Add("ERROR\t" + S(() => ((Feature)ef[i]).Name)); } }
            lines.Add("REBUILD\terrors " + errs + "\twarnings " + warns);
            var comps = ((object[])asm.GetComponents(false) ?? new object[0]).Cast<Component2>().Where(c => c.GetSuppression2() != (int)swComponentSuppressionState_e.swComponentSuppressed).ToList();
            foreach (var g in comps.Where(c => c.GetPathName().EndsWith(".SLDPRT", StringComparison.OrdinalIgnoreCase)).GroupBy(c => Path.GetFileName(c.GetPathName()) + "\t<" + c.ReferencedConfiguration + ">").OrderBy(g => g.Key))
                lines.Add("COUNT\t" + g.Count() + "\t" + g.Key);
            lines.Add("PARTS\t" + comps.Count(c => c.GetPathName().EndsWith(".SLDPRT", StringComparison.OrdinalIgnoreCase)));
            var idm = asm.InterferenceDetectionManager;
            idm.TreatCoincidenceAsInterference = false; idm.TreatSubAssembliesAsComponents = false; idm.IncludeMultibodyPartInterferences = true;
            idm.MakeInterferingPartsTransparent = false; idm.CreateFastenersFolder = false; idm.IgnoreHiddenBodies = true; idm.ShowIgnoredInterferences = false; idm.UseTransform = true;
            var ints = idm.GetInterferences() as object[] ?? new object[0];
            int fastOnly = 0, kept = 0;
            foreach (Interference it in ints)
            {
                var ic = ((object[])it.Components ?? new object[0]).Cast<Component2>().ToList();
                bool allFast = ic.All(k => Path.GetFileName(k.GetPathName()).StartsWith("FAST-", StringComparison.OrdinalIgnoreCase));
                if (allFast) { fastOnly++; continue; }
                if (only.Count > 0 && !ic.Any(k => only.Any(o => k.Name2.IndexOf(o, StringComparison.OrdinalIgnoreCase) >= 0))) continue;
                kept++;
                lines.Add("INTERF\t" + (it.Volume * 1e9).ToString("0.0", Inv) + " mm3\t" + string.Join(" | ", ic.Select(k => k.Name2 + " <" + k.ReferencedConfiguration + ">")));
            }
            idm.Done();
            lines.Add("INTERFERENCES\t" + ints.Length + " in all\t" + fastOnly + " fastener-only\t" + kept + " listed");
            lines.Add("DONE\t" + (int)(DateTime.Now - t0).TotalSeconds + " s");
            Console.WriteLine(string.Join("\n", lines.Where(l => !l.StartsWith("COUNT") && !l.StartsWith("INTERF\t")).ToArray()));
        }
        catch (Exception ex) { lines.Add("FAILED\t" + ex.Message); Console.WriteLine("FAILED\t" + ex.Message); rc = 3; }
        finally { sw.CloseDoc(doc.GetTitle()); File.WriteAllLines(outp, lines); }
        return rc;
    }
}
