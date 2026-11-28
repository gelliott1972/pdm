// SwSkPlane (28 Nov 2026, D, C-06's packer and bolt-kit pattern sketch): move an assembly sketch onto another plane of the
// same assembly (Edit Sketch Plane), rebuild, print the sketch's points in assembly axes before and after, save only with
// 0 rebuild errors and every point unchanged in the two in-plane axes (0.001 mm). Writes only a checked-out P:\ file or a
// C:\PDM-work copy.
// Usage: SwSkPlane <asm> <sketch> <plane> [--new-plane <mm from Top Plane, negative = below>] [--checked-out]
// Build: csc /platform:x64 /r:bin\SolidWorks.Interop.sldworks.dll /r:bin\SolidWorks.Interop.swconst.dll /out:bin\SwSkPlane.exe SwSkPlane.cs

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

static class SwSkPlane
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    static List<double[]> Points(ISldWorks sw, Feature f)
    {
        var sk = (Sketch)f.GetSpecificFeature2();
        var mu = (MathUtility)sw.GetMathUtility();
        var toModel = (MathTransform)sk.ModelToSketchTransform.Inverse();
        var l = new List<double[]>();
        foreach (SketchPoint p in (object[])sk.GetSketchPoints2() ?? new object[0])
            l.Add((double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { p.X, p.Y, p.Z })).MultiplyTransform(toModel)).ArrayData);
        return l;
    }

    static int Main(string[] a)
    {
        bool co = a.Contains("--checked-out"); a = a.Where(x => x != "--checked-out").ToArray();
        if (a.Length < 3) { Console.Error.WriteLine("Usage: SwSkPlane <asm> <sketch> <plane> [--checked-out]"); return 2; }
        string file = Path.GetFullPath(a[0]);
        if (file.StartsWith(@"M:\", StringComparison.OrdinalIgnoreCase) || file.IndexOf("Dropbox", StringComparison.OrdinalIgnoreCase) >= 0 || file.IndexOf(@"\.pdm", StringComparison.OrdinalIgnoreCase) >= 0)
        { Console.Error.WriteLine("REFUSED: never Dropbox or .pdm"); return 2; }
        bool vault = file.StartsWith(@"P:\", StringComparison.OrdinalIgnoreCase);
        if (vault && (!co || (File.GetAttributes(file) & FileAttributes.ReadOnly) != 0)) { Console.Error.WriteLine("REFUSED: a vault file only with --checked-out and when writable"); return 2; }
        if (!vault && !file.StartsWith(@"C:\PDM-work\", StringComparison.OrdinalIgnoreCase)) { Console.Error.WriteLine("REFUSED: only P:\\ (checked out) or C:\\PDM-work copies"); return 2; }
        var sw = (ISldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application.34"));
        if (!sw.RevisionNumber().StartsWith("34.")) { Console.Error.WriteLine("Not SOLIDWORKS 2026"); return 2; }
        int e = 0, w = 0;
        var doc = sw.OpenDoc6(file, (int)swDocumentTypes_e.swDocASSEMBLY, (int)(swOpenDocOptions_e.swOpenDocOptions_Silent | swOpenDocOptions_e.swOpenDocOptions_OverrideDefaultLoadLightweight), "", ref e, ref w);
        if (doc == null) { Console.WriteLine("FAILED\topen " + e); return 3; }
        int rc = 0;
        try
        {
            ((AssemblyDoc)doc).ResolveAllLightWeightComponents(false);
            doc.ForceRebuild3(false);
            Feature sk = null, pl = null, top = null;
            for (var f = (Feature)doc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature()) { if (f.Name == a[1]) sk = f; if (f.Name == a[2]) pl = f; if (f.Name == "Top Plane") top = f; }
            // --new-plane <mm>: first make plane <plane> parallel to Top Plane at <mm> (negative = below), then use it
            int npi = Array.IndexOf(a, "--new-plane");
            if (npi > 0 && pl == null && top != null)
            {
                double want = double.Parse(a[npi + 1], Inv) / 1000.0;
                for (int t = 0; t < 2 && pl == null; t++)
                {
                    doc.ClearSelection2(true); top.Select2(false, 0);
                    int opt = (int)swRefPlaneReferenceConstraints_e.swRefPlaneReferenceConstraint_Distance | (t == 1 ? (int)swRefPlaneReferenceConstraints_e.swRefPlaneReferenceConstraint_OptionFlip : 0);
                    var np = (Feature)((FeatureManager)doc.FeatureManager).InsertRefPlane(opt, Math.Abs(want), 0, 0, 0, 0);
                    doc.ClearSelection2(true);
                    if (np == null) continue;
                    double y = ((double[])((MathTransform)((RefPlane)np.GetSpecificFeature2()).Transform).ArrayData)[10];
                    Console.WriteLine("NEW PLANE\ttry " + t + "\tat Y " + Math.Round(y * 1000, 3).ToString(Inv));
                    if (Math.Abs(y - want) < 1e-6) { np.Name = a[2]; pl = np; }
                    else { np.Select2(false, 0); doc.EditDelete(); doc.ClearSelection2(true); }
                }
                if (pl == null) { Console.WriteLine("FAILED\tnew plane not at " + a[npi + 1]); return 3; }
            }
            if (sk == null || pl == null) { Console.WriteLine("FAILED\tno " + (sk == null ? a[1] : a[2])); return 3; }
            var before = Points(sw, sk);
            Console.WriteLine("BEFORE\t" + before.Count + " points, Y " + string.Join(" ", before.Select(p => Math.Round(p[1] * 1000, 3)).Distinct().Select(v => v.ToString(Inv))));
            doc.ClearSelection2(true);
            bool s1 = sk.Select2(false, 0), s2 = pl.Select2(true, 0);
            bool ok = doc.Extension.ChangeSketchPlane((int)swInConfigurationOpts_e.swAllConfiguration, null);
            doc.ClearSelection2(true);
            doc.ForceRebuild3(false);
            var after = Points(sw, sk);
            Console.WriteLine("CHANGE\tselected " + s1 + "/" + s2 + "\tChangeSketchPlane " + ok);
            Console.WriteLine("AFTER\t" + after.Count + " points, Y " + string.Join(" ", after.Select(p => Math.Round(p[1] * 1000, 3)).Distinct().Select(v => v.ToString(Inv))));
            double dev = after.Count != before.Count ? 1e9 : before.Zip(after, (p, q) => Math.Max(Math.Abs(p[0] - q[0]), Math.Abs(p[2] - q[2])) * 1000).DefaultIfEmpty(0).Max();
            Console.WriteLine("IN-PLANE\tlargest change in X/Z " + Math.Round(dev, 4).ToString(Inv) + " mm");
            object ff, cc, ww; doc.Extension.GetWhatsWrong(out ff, out cc, out ww);
            var ef = ff as object[] ?? new object[0]; var wf = ww as bool[]; int errs = 0;
            for (int i = 0; i < ef.Length; i++) if (!(wf != null && i < wf.Length && wf[i])) errs++;
            Console.WriteLine("COUNT\terrors " + errs);
            if (!ok || errs > 0 || dev > 0.001) { rc = 1; Console.WriteLine("NOT SAVED"); }
            else { int se = 0, swn = 0; bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref se, ref swn); Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + se); if (!sv) rc = 1; }
        }
        finally { sw.CloseDoc(doc.GetTitle()); }
        return rc;
    }
}
