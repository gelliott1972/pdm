// SwPlateHoles (28 Nov 2026, roof plates A167/A168): add a through cut of round holes to the flat face of a part body, at
// given positions from a given centre, in all configurations. Read-only "list" mode prints the planar faces of the part
// (normal, centre, size) so the right face can be picked.
//   list:  SwPlateHoles <part> list
//   add:   SwPlateHoles <part> add <feature name> <normal x,y,z> <centre x,y,z mm> <u x,y,z> <dia mm> <holes.txt> [--checked-out]
//          The face is the planar face whose outward normal is <normal> and which contains <centre>. Each line of holes.txt is
//          "a b" in mm: hole centre = centre + a*u + b*(normal x u). The cut goes through all, opposite to the normal.
//          Saves only with 0 rebuild errors and every hole found afterwards (a cylinder of <dia> on that axis).
// Writes only a checked-out P:\ file or a copy under C:\PDM-work\.
// Build: csc /platform:x64 /r:bin\SolidWorks.Interop.sldworks.dll /r:bin\SolidWorks.Interop.swconst.dll /out:bin\SwPlateHoles.exe SwPlateHoles.cs

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

static class SwPlateHoles
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string Mm(double v) { return (v * 1000).ToString("0.###", Inv); }
    static double[] V(string s, double k) { return s.Split(',').Select(x => double.Parse(x, Inv) * k).ToArray(); }

    static int Main(string[] a)
    {
        bool co = a.Contains("--checked-out"); a = a.Where(x => x != "--checked-out").ToArray();
        // --suppress <feature> (repeatable): suppress that feature in all configurations before the cut (e.g. the old holes)
        var sup = new List<string>();
        for (int i = Array.IndexOf(a, "--suppress"); i >= 0; i = Array.IndexOf(a, "--suppress")) { sup.Add(a[i + 1]); a = a.Where((x, k) => k != i && k != i + 1).ToArray(); }
        if (a.Length < 2) { Console.Error.WriteLine("Usage: SwPlateHoles <part> list | add <name> <normal> <centre mm> <u> <dia mm> <holes.txt> [--checked-out]"); return 2; }
        string file = Path.GetFullPath(a[0]); bool add = a[1] == "add";
        if (file.StartsWith(@"M:\", StringComparison.OrdinalIgnoreCase) || file.IndexOf("Dropbox", StringComparison.OrdinalIgnoreCase) >= 0 || file.IndexOf(@"\.pdm", StringComparison.OrdinalIgnoreCase) >= 0)
        { Console.Error.WriteLine("REFUSED: never Dropbox or .pdm"); return 2; }
        if (add)
        {
            bool vault = file.StartsWith(@"P:\", StringComparison.OrdinalIgnoreCase);
            if (vault && (!co || (File.GetAttributes(file) & FileAttributes.ReadOnly) != 0)) { Console.Error.WriteLine("REFUSED: a vault file only with --checked-out and when writable"); return 2; }
            if (!vault && !file.StartsWith(@"C:\PDM-work\", StringComparison.OrdinalIgnoreCase)) { Console.Error.WriteLine("REFUSED: only P:\\ (checked out) or C:\\PDM-work copies"); return 2; }
        }
        var sw = (ISldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application.34"));
        if (!sw.RevisionNumber().StartsWith("34.")) { Console.Error.WriteLine("Not SOLIDWORKS 2026"); return 2; }
        int e = 0, w = 0;
        var doc = sw.OpenDoc6(file, (int)swDocumentTypes_e.swDocPART, (int)swOpenDocOptions_e.swOpenDocOptions_Silent | (add ? 0 : (int)swOpenDocOptions_e.swOpenDocOptions_ReadOnly), "", ref e, ref w);
        if (doc == null) { Console.WriteLine("FAILED\topen " + e); return 3; }
        int rc = 0;
        try
        {
            doc.ForceRebuild3(false);
            Console.WriteLine("OPENED\t" + file + "\t" + ((Configuration)doc.GetActiveConfiguration()).Name);
            var faces = new List<Face2>();
            foreach (Body2 b in (object[])((PartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true) ?? new object[0])
                foreach (Face2 f in (object[])b.GetFaces() ?? new object[0]) if (((Surface)f.GetSurface()).IsPlane()) faces.Add(f);
            if (!add)
            {
                foreach (var f in faces)
                {
                    var n = (double[])f.Normal; var bx = (double[])f.GetBox();
                    Console.WriteLine("FACE\tnormal " + string.Join(",", n.Select(x => Math.Round(x, 4).ToString(Inv))) + "\tbox " + Mm(bx[0]) + ".." + Mm(bx[3]) + ", " + Mm(bx[1]) + ".." + Mm(bx[4]) + ", " + Mm(bx[2]) + ".." + Mm(bx[5]) + "\tarea " + Math.Round(f.GetArea() * 1e6, 1).ToString(Inv));
                }
                return 0;
            }
            foreach (var sn in sup)
            {
                Feature sf = null; for (var g = (Feature)doc.FirstFeature(); g != null && sf == null; g = (Feature)g.GetNextFeature()) if (g.Name == sn) sf = g;
                if (sf == null) { Console.WriteLine("FAILED\tno feature " + sn); return 3; }
                bool ok = sf.SetSuppression2((int)swFeatureSuppressionAction_e.swSuppressFeature, (int)swInConfigurationOpts_e.swAllConfiguration, null);
                Console.WriteLine("SUPPRESSED\t" + sn + "\t" + ok + "\tin all configurations");
                if (!ok) { Console.WriteLine("FAILED\tcould not suppress " + sn); return 3; }
            }
            doc.ForceRebuild3(false);
            faces.Clear();
            foreach (Body2 b in (object[])((PartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true) ?? new object[0])
                foreach (Face2 f in (object[])b.GetFaces() ?? new object[0]) if (((Surface)f.GetSurface()).IsPlane()) faces.Add(f);
            string name = a[2]; var nrm = V(a[3], 1); var cen = V(a[4], 0.001); var u = V(a[5], 1); double dia = double.Parse(a[6], Inv) / 1000;
            var vv = new[] { nrm[1] * u[2] - nrm[2] * u[1], nrm[2] * u[0] - nrm[0] * u[2], nrm[0] * u[1] - nrm[1] * u[0] };
            var holes = File.ReadAllLines(a[7]).Where(l => l.Trim() != "" && !l.StartsWith("#")).Select(l => l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).Select(x => double.Parse(x, Inv) / 1000).ToArray()).ToList();
            Face2 face = null;
            foreach (var f in faces)
            {
                var n = (double[])f.Normal; if (Math.Abs(n[0] - nrm[0]) + Math.Abs(n[1] - nrm[1]) + Math.Abs(n[2] - nrm[2]) > 1e-6) continue;
                var cp = (double[])f.GetClosestPointOn(cen[0], cen[1], cen[2]);
                // the face's plane passes through the centre (the centre itself may sit in a hole of the face)
                if (Math.Abs((cp[0] - cen[0]) * nrm[0] + (cp[1] - cen[1]) * nrm[1] + (cp[2] - cen[2]) * nrm[2]) < 1e-7) { face = f; break; }
            }
            if (face == null) { Console.WriteLine("FAILED\tno planar face with that normal through the centre"); return 3; }
            doc.ClearSelection2(true);
            ((Entity)face).Select4(false, null);
            doc.SketchManager.InsertSketch(true);
            var sk = (Sketch)doc.SketchManager.ActiveSketch;
            var mu = (MathUtility)sw.GetMathUtility();
            var toSk = sk.ModelToSketchTransform;
            doc.SketchManager.AddToDB = true;
            foreach (var h in holes)
            {
                var p = new[] { cen[0] + h[0] * u[0] + h[1] * vv[0], cen[1] + h[0] * u[1] + h[1] * vv[1], cen[2] + h[0] * u[2] + h[1] * vv[2] };
                var sp = (double[])((MathPoint)((MathPoint)mu.CreatePoint(p)).MultiplyTransform(toSk)).ArrayData;
                doc.SketchManager.CreateCircleByRadius(sp[0], sp[1], 0, dia / 2);
            }
            doc.SketchManager.AddToDB = false;
            var skFeat = (Feature)sk;
            doc.SketchManager.InsertSketch(true);
            doc.ClearSelection2(true);
            skFeat.Select2(false, 0);
            var cut = (Feature)((FeatureManager)doc.FeatureManager).FeatureCut4(true, false, false, (int)swEndConditions_e.swEndCondThroughAll, 0, 0.01, 0.01, false, false, false, false, 0, 0, false, false, false, false, false, true, true, true, true, false, (int)swStartConditions_e.swStartSketchPlane, 0, false, false);
            doc.ClearSelection2(true);
            if (cut == null) { Console.WriteLine("FAILED\tcut not made"); return 3; }
            cut.Name = name; skFeat.Name = name + "_Sketch";
            // a feature made in one weldment configuration (As Welded / As Machined) comes in suppressed in the other: the
            // holes belong in every configuration, as the old ones did
            bool us = cut.SetSuppression2((int)swFeatureSuppressionAction_e.swUnSuppressFeature, (int)swInConfigurationOpts_e.swAllConfiguration, null);
            Console.WriteLine("UNSUPPRESSED\t" + name + "\t" + us + "\tin all configurations");
            doc.ForceRebuild3(false);
            // check: every hole found as a cylinder of that diameter on the right axis
            int found = 0;
            var cyl = new List<double[]>();
            foreach (Body2 b in (object[])((PartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true) ?? new object[0])
                foreach (Face2 f in (object[])b.GetFaces() ?? new object[0])
                {
                    var su = (Surface)f.GetSurface(); if (!su.IsCylinder()) continue;
                    var cp = (double[])su.CylinderParams; if (Math.Abs(cp[6] * 2 - dia) > 1e-6) continue;
                    cyl.Add(cp);
                }
            foreach (var h in holes)
            {
                var p = new[] { cen[0] + h[0] * u[0] + h[1] * vv[0], cen[1] + h[0] * u[1] + h[1] * vv[1], cen[2] + h[0] * u[2] + h[1] * vv[2] };
                bool ok = cyl.Any(cp => { var d = new[] { p[0] - cp[0], p[1] - cp[1], p[2] - cp[2] }; var ax = new[] { cp[3], cp[4], cp[5] };
                    double t = d[0] * ax[0] + d[1] * ax[1] + d[2] * ax[2]; double r = Math.Sqrt(Math.Pow(d[0] - t * ax[0], 2) + Math.Pow(d[1] - t * ax[1], 2) + Math.Pow(d[2] - t * ax[2], 2));
                    return r < 1e-6 && Math.Abs(Math.Abs(ax[0] * nrm[0] + ax[1] * nrm[1] + ax[2] * nrm[2]) - 1) < 1e-6; });
                if (ok) found++; else Console.WriteLine("MISSING\thole at " + Mm(p[0]) + ", " + Mm(p[1]) + ", " + Mm(p[2]));
            }
            object ff, cc, ww; doc.Extension.GetWhatsWrong(out ff, out cc, out ww);
            var ef = ff as object[] ?? new object[0]; var wf = ww as bool[]; int errs = 0;
            for (int i = 0; i < ef.Length; i++) if (!(wf != null && i < wf.Length && wf[i])) errs++;
            Console.WriteLine("HOLES\t" + found + " of " + holes.Count + " found\terrors " + errs);
            if (found != holes.Count || errs > 0) { rc = 1; Console.WriteLine("NOT SAVED"); }
            else { int se = 0, swn = 0; bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref se, ref swn); Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + se); if (!sv) rc = 1; }
        }
        catch (Exception ex) { Console.WriteLine("FAILED\t" + ex.Message); rc = 3; }
        finally { sw.CloseDoc(doc.GetTitle()); }
        return rc;
    }
}
