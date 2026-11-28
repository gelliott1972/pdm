// SwSkPat (28 Nov 2026, D): sketch-driven component patterns in an assembly.
//   read:  SwSkPat <asm>                       every LocalSketchPattern: its reference point setting and seeds
//   write: SwSkPat <asm> <feature> <refpoint> --checked-out   set ILocalSketchPatternFeatureData.ReferencePoint, rebuild,
//          save only with 0 rebuild errors. Writes only a P:\ file that is checked out here (writable) or a copy under C:\PDM-work\.
// Build: csc /platform:x64 /r:bin\SolidWorks.Interop.sldworks.dll /r:bin\SolidWorks.Interop.swconst.dll /out:bin\SwSkPat.exe SwSkPat.cs

using System;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

static class SwSkPat
{
    static string S(Func<string> f) { try { return f() ?? ""; } catch (Exception ex) { return "?" + ex.Message; } }

    static int Main(string[] a)
    {
        if (a.Length < 1) { Console.Error.WriteLine("Usage: SwSkPat <asm> [<feature> <refpoint> --checked-out]"); return 2; }
        bool co = a.Contains("--checked-out"); a = a.Where(x => x != "--checked-out").ToArray();
        string file = Path.GetFullPath(a[0]);
        bool write = a.Length >= 3;
        if (file.StartsWith(@"M:\", StringComparison.OrdinalIgnoreCase) || file.IndexOf("Dropbox", StringComparison.OrdinalIgnoreCase) >= 0 || file.IndexOf(@"\.pdm", StringComparison.OrdinalIgnoreCase) >= 0)
        { Console.Error.WriteLine("REFUSED: never Dropbox or .pdm"); return 2; }
        if (write)
        {
            bool vault = file.StartsWith(@"P:\", StringComparison.OrdinalIgnoreCase);
            if (vault && (!co || (File.GetAttributes(file) & FileAttributes.ReadOnly) != 0)) { Console.Error.WriteLine("REFUSED: a vault file only with --checked-out and when writable"); return 2; }
            if (!vault && !file.StartsWith(@"C:\PDM-work\", StringComparison.OrdinalIgnoreCase)) { Console.Error.WriteLine("REFUSED: only P:\\ (checked out) or C:\\PDM-work copies"); return 2; }
        }
        var sw = (ISldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application.34"));
        if (!sw.RevisionNumber().StartsWith("34.")) { Console.Error.WriteLine("Not SOLIDWORKS 2026"); return 2; }
        int e = 0, w = 0;
        var doc = sw.OpenDoc6(file, (int)swDocumentTypes_e.swDocASSEMBLY, (int)(swOpenDocOptions_e.swOpenDocOptions_Silent | swOpenDocOptions_e.swOpenDocOptions_OverrideDefaultLoadLightweight) | (write ? 0 : (int)swOpenDocOptions_e.swOpenDocOptions_ReadOnly), "", ref e, ref w);
        if (doc == null) { Console.WriteLine("FAILED\topen " + e); return 3; }
        int rc = 0;
        try
        {
            ((AssemblyDoc)doc).ResolveAllLightWeightComponents(false);
            Console.WriteLine("OPENED\t" + file);
            for (var f = (Feature)doc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature())
            {
                if (f.GetTypeName2() != "LocalSketchPattern") continue;
                var d = (LocalSketchPatternFeatureData)f.GetDefinition();
                d.AccessSelections(doc, null);
                Console.WriteLine("PATTERN\t" + f.Name + "\treference point " + S(() => d.ReferencePoint.ToString()) + "\ttype " + S(() => d.GetReferencePointType().ToString()));
                if (write && f.Name == a[1])
                {
                    d.ReferencePoint = int.Parse(a[2]);
                    bool ok = f.ModifyDefinition(d, doc, null);
                    doc.ForceRebuild3(false);
                    var d2 = (LocalSketchPatternFeatureData)f.GetDefinition();
                    Console.WriteLine("SET\t" + f.Name + "\treference point -> " + a[2] + "\tModifyDefinition " + ok + "\tnow " + S(() => d2.ReferencePoint.ToString()));
                    object ff, cc, ww; doc.Extension.GetWhatsWrong(out ff, out cc, out ww);
                    var ef = ff as object[] ?? new object[0]; var wf = ww as bool[]; int errs = 0;
                    for (int i = 0; i < ef.Length; i++) if (!(wf != null && i < wf.Length && wf[i])) errs++;
                    Console.WriteLine("COUNT\terrors " + errs);
                    if (!ok || errs > 0) { rc = 1; d.ReleaseSelectionAccess(); Console.WriteLine("NOT SAVED"); break; }
                    int se = 0, swn = 0; bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref se, ref swn);
                    Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + se); if (!sv) rc = 1;
                    break;
                }
                d.ReleaseSelectionAccess();
            }
        }
        finally { sw.CloseDoc(doc.GetTitle()); }
        return rc;
    }
}
