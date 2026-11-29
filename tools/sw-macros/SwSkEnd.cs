// SwSkEnd (29 Nov 2026, D follow-up on 08C06-HBW-03): make a sketch line's end follow a point of another sketch instead of
// a length dimension. In <sketch>: delete the dimension <dim> (e.g. D1@Sketch5), then add a coincident relation between the
// sketch point at <from> and the point of <target sketch> at <to> (model coordinates, mm, matched within 0.01 mm), rebuild,
// and save only if that end now sits at <to> (0.001 mm) with 0 rebuild errors.
// --offset=<mm> (A183): the end goes that far beyond the target point along model X, held by a horizontal dimension to it.
// Usage: SwSkEnd <part> <sketch> <dim full name> <target sketch> <from x,y,z> <to x,y,z> [--checked-out]
// Writes only a checked-out P:\ file or a copy under C:\PDM-work\.
// Build: csc /platform:x64 /r:bin\SolidWorks.Interop.sldworks.dll /r:bin\SolidWorks.Interop.swconst.dll /out:bin\SwSkEnd.exe SwSkEnd.cs

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

static class SwSkEnd
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static double[] V(string s) { return s.Split(',').Select(x => double.Parse(x, Inv) / 1000).ToArray(); }

    static SketchPoint Find(MathUtility mu, Sketch sk, double[] p)
    {
        var toModel = (MathTransform)sk.ModelToSketchTransform.Inverse();
        foreach (SketchPoint q in (object[])sk.GetSketchPoints2() ?? new object[0])
        {
            var m = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { q.X, q.Y, q.Z })).MultiplyTransform(toModel)).ArrayData;
            if (Math.Abs(m[0] - p[0]) + Math.Abs(m[1] - p[1]) + Math.Abs(m[2] - p[2]) < 1e-5) return q;
        }
        return null;
    }

    static int Main(string[] a)
    {
        bool co = a.Contains("--checked-out"); a = a.Where(x => x != "--checked-out").ToArray();
        double offset = 0; var oa = a.FirstOrDefault(x => x.StartsWith("--offset=")); if (oa != null) { offset = double.Parse(oa.Substring(9), Inv) / 1000; a = a.Where(x => x != oa).ToArray(); }
        if (a.Length < 6) { Console.Error.WriteLine("Usage: SwSkEnd <part> <sketch> <dim> <target sketch> <from x,y,z> <to x,y,z> [--checked-out]"); return 2; }
        string file = Path.GetFullPath(a[0]);
        if (file.StartsWith(@"M:\", StringComparison.OrdinalIgnoreCase) || file.IndexOf("Dropbox", StringComparison.OrdinalIgnoreCase) >= 0 || file.IndexOf(@"\.pdm", StringComparison.OrdinalIgnoreCase) >= 0)
        { Console.Error.WriteLine("REFUSED: never Dropbox or .pdm"); return 2; }
        bool vault = file.StartsWith(@"P:\", StringComparison.OrdinalIgnoreCase);
        if (vault && (!co || (File.GetAttributes(file) & FileAttributes.ReadOnly) != 0)) { Console.Error.WriteLine("REFUSED: a vault file only with --checked-out and when writable"); return 2; }
        if (!vault && !file.StartsWith(@"C:\PDM-work\", StringComparison.OrdinalIgnoreCase)) { Console.Error.WriteLine("REFUSED: only P:\\ (checked out) or C:\\PDM-work copies"); return 2; }
        var sw = (ISldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application.34"));
        if (!sw.RevisionNumber().StartsWith("34.")) { Console.Error.WriteLine("Not SOLIDWORKS 2026"); return 2; }
        int e = 0, w = 0;
        var doc = sw.OpenDoc6(file, (int)swDocumentTypes_e.swDocPART, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref e, ref w);
        if (doc == null) { Console.WriteLine("FAILED\topen " + e); return 3; }
        int rc = 0;
        try
        {
            doc.ForceRebuild3(false);
            var mu = (MathUtility)sw.GetMathUtility();
            Feature skf = null, tgf = null;
            for (var f = (Feature)doc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature())
            {
                if (f.Name == a[1]) skf = f;
                if (f.Name == a[3]) tgf = f;
                for (var s = (Feature)f.GetFirstSubFeature(); s != null; s = (Feature)s.GetNextSubFeature()) if (s.Name == a[3] && tgf == null) tgf = s;
            }
            if (skf == null || tgf == null) { Console.WriteLine("FAILED\tno " + (skf == null ? a[1] : a[3])); return 3; }
            var sk = (Sketch)skf.GetSpecificFeature2(); var tg = (Sketch)tgf.GetSpecificFeature2();
            var from = V(a[4]); var to = V(a[5]);
            var pf = Find(mu, sk, from); var pt = Find(mu, tg, to);
            Console.WriteLine("POINTS\tline end at " + a[4] + " " + (pf != null) + "\ttarget at " + a[5] + " " + (pt != null));
            if (pf == null || pt == null) { rc = 1; Console.WriteLine("NOT SAVED"); return rc; }
            // edit the sketch: delete the dimension, add the relation
            doc.ClearSelection2(true);
            skf.Select2(false, 0);
            doc.EditSketch();
            bool del;
            if (a[2] == "coincident")
            {
                // A195 (29 Nov): instead of a dimension, delete the coincident relation(s) holding the line end (to another sketch's point)
                pf = Find(mu, sk, from); int n = 0;
                foreach (SketchRelation r in (object[])sk.RelationManager.GetRelations((int)swSketchRelationFilterType_e.swAll) ?? new object[0])
                {
                    if (r.GetRelationType() != (int)swConstraintType_e.swConstraintType_COINCIDENT) continue;
                    bool mine = false;
                    foreach (object en in (object[])r.GetEntities() ?? new object[0])
                    {
                        var q = en as SketchPoint; if (q == null) continue;
                        var tm = (MathTransform)((Sketch)q.GetSketch()).ModelToSketchTransform.Inverse();
                        var m = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { q.X, q.Y, q.Z })).MultiplyTransform(tm)).ArrayData;
                        if (Math.Abs(m[0] - from[0]) + Math.Abs(m[1] - from[1]) + Math.Abs(m[2] - from[2]) < 1e-5) mine = true;
                    }
                    if (mine && sk.RelationManager.DeleteRelation(r)) n++;
                }
                del = n > 0;
                Console.WriteLine("RELATION\tcoincident on the line end deleted " + n);
            }
            else
            {
                del = doc.Extension.SelectByID2(a[2], "DIMENSION", 0, 0, 0, false, 0, null, 0) && doc.Extension.DeleteSelection2(0);
                Console.WriteLine("DIMENSION\t" + a[2] + " deleted " + del);
            }
            doc.ClearSelection2(true);
            var sd = ((SelectionMgr)doc.SelectionManager).CreateSelectData();
            pf = Find(mu, sk, from); pt = Find(mu, tg, to);
            var want = (double[])to.Clone();
            if (offset != 0)
            {
                // A183 (29 Nov): the end goes <offset> mm along model X beyond the target point, held by a horizontal dimension to it
                want[0] += offset;
                var m2s = sk.ModelToSketchTransform;
                var sp = (double[])((MathPoint)((MathPoint)mu.CreatePoint(want)).MultiplyTransform(m2s)).ArrayData;
                bool mv = pf != null && pf.SetCoords(sp[0], sp[1], sp[2]);
                pf = Find(mu, sk, want);
                bool s1 = pf != null && pf.Select4(false, sd), s2 = pt != null && pt.Select4(true, sd);
                bool inp = sw.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate);
                sw.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, false);   // no Modify box
                var dd = (DisplayDimension)doc.AddHorizontalDimension2(sp[0] - offset / 2, sp[1] + 0.15, 0);
                sw.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, inp);
                bool dv = false;
                if (dd != null) { var dm = dd.GetDimension2(0); dv = dm.SetSystemValue3(offset, (int)swSetValueInConfiguration_e.swSetValue_InAllConfigurations, null) == 0; Console.WriteLine("DIMENSION\t" + dm.FullName + "\t" + Math.Round(dm.GetSystemValue2("") * 1000, 3) + " mm"); }
                Console.WriteLine("OFFSET\tmoved " + mv + "\tselected " + s1 + "/" + s2 + "\tdimension " + (dd != null) + " set " + dv);
            }
            else
            {
                bool s1 = pf != null && pf.Select4(false, sd), s2 = pt != null && pt.Select4(true, sd);
                doc.SketchAddConstraints("sgCOINCIDENT");
                Console.WriteLine("RELATION\tcoincident\tselected " + s1 + "/" + s2);
            }
            doc.ClearSelection2(true);
            doc.SketchManager.InsertSketch(true);
            doc.ForceRebuild3(false);
            var now = Find(mu, sk, want);
            object ff, cc, ww; doc.Extension.GetWhatsWrong(out ff, out cc, out ww);
            var ef = ff as object[] ?? new object[0]; var wf = ww as bool[]; int errs = 0;
            for (int i = 0; i < ef.Length; i++) if (!(wf != null && i < wf.Length && wf[i])) errs++;
            Console.WriteLine("RESULT\tline end at " + a[5] + " " + (now != null) + "\terrors " + errs + "\tsketch status " + ((swConstrainedStatus_e)sk.GetConstrainedStatus()));
            if (!del || now == null || errs > 0) { rc = 1; Console.WriteLine("NOT SAVED"); }
            else { int se = 0, swn = 0; bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref se, ref swn); Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + se); if (!sv) rc = 1; }
        }
        catch (Exception ex) { Console.WriteLine("FAILED\t" + ex.Message); rc = 3; }
        finally { sw.CloseDoc(doc.GetTitle()); }
        return rc;
    }
}
