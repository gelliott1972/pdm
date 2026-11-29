// SwHoleCfg (29 Nov 2026, A235/A238 joint 8.2 rehearsal): move or add the round holes of a simple part.
//   move <part> <sketch> <old>=<new>[,...]      in <sketch>, every point (and circle centre) whose sketch X is <old> mm goes to
//                                              X <new> mm (Y kept); for undimensioned hole sketches (08X11-BRA-01 Sketch4,
//                                              08X11-MSP-01 Sketch2)
//   cutin <part> <config> <plane> <dia> <x:y,..> <feature>  through-all round holes only in <config>, <feature> off there
//   addcut <part> <source cut> <config> <x,..>  a copy of <source cut> (same sketch plane, circle radius and end conditions) with
//                                              its circles at sketch X = each <x> mm (Y 0); the new cut is unsuppressed only in
//                                              <config>, and <source cut> is suppressed in <config>
// Writes only a checked-out P:\ file (--checked-out, writable) or a copy under C:\PDM-work\. Rebuilds, saves only with 0 errors.
// Build: csc /platform:x64 /r:bin\SolidWorks.Interop.sldworks.dll /r:bin\SolidWorks.Interop.swconst.dll /out:bin\SwHoleCfg.exe SwHoleCfg.cs

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

static class SwHoleCfg
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static double Mm(string s) { return double.Parse(s, Inv) / 1000; }

    static int Main(string[] a)
    {
        bool co = a.Contains("--checked-out"); a = a.Where(x => x != "--checked-out").ToArray();
        if (a.Length < 4) { Console.Error.WriteLine("Usage: SwHoleCfg move <part> <sketch> <old>=<new>[,...] | addcut <part> <source cut> <config> <x,...> [--checked-out]"); return 2; }
        string file = Path.GetFullPath(a[1]);
        if (file.StartsWith(@"M:\", StringComparison.OrdinalIgnoreCase) || file.IndexOf("Dropbox", StringComparison.OrdinalIgnoreCase) >= 0 || file.IndexOf(@"\.pdm", StringComparison.OrdinalIgnoreCase) >= 0) { Console.Error.WriteLine("REFUSED: never Dropbox or .pdm"); return 2; }
        bool vault = file.StartsWith(@"P:\", StringComparison.OrdinalIgnoreCase);
        if (vault && (!co || (File.GetAttributes(file) & FileAttributes.ReadOnly) != 0)) { Console.Error.WriteLine("REFUSED: a vault file only with --checked-out and writable"); return 2; }
        if (!vault && !file.StartsWith(@"C:\PDM-work\", StringComparison.OrdinalIgnoreCase)) { Console.Error.WriteLine("REFUSED: only P:\\ (checked out) or C:\\PDM-work copies"); return 2; }
        var sw = (ISldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application.34"));
        if (!sw.RevisionNumber().StartsWith("34.")) { Console.Error.WriteLine("Not SOLIDWORKS 2026"); return 2; }
        int e = 0, w = 0;
        var doc = sw.OpenDoc6(file, (int)swDocumentTypes_e.swDocPART, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref e, ref w);
        if (doc == null) { Console.WriteLine("FAILED\topen " + e); return 3; }
        int rc = 0;
        try
        {
            bool ok = a[0] == "move" ? Move(doc, a[2], a[3]) : a[0] == "addcut" ? AddCut(doc, a[2], a[3], a[4]) : a[0] == "cutin" ? CutIn(doc, a[2], a[3], a[4], a[5], a[6]) : false;
            doc.ForceRebuild3(false);
            object ff, cc, ww; doc.Extension.GetWhatsWrong(out ff, out cc, out ww);
            var ef = ff as object[] ?? new object[0]; var wf = ww as bool[]; int errs = 0;
            for (int i = 0; i < ef.Length; i++) if (!(wf != null && i < wf.Length && wf[i])) errs++;
            Console.WriteLine("REBUILD\terrors " + errs);
            if (!ok || errs > 0) { rc = 1; Console.WriteLine("NOT SAVED"); }
            else { int se = 0, sn = 0; bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref se, ref sn); Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + se); if (!sv) rc = 1; }
        }
        catch (Exception ex) { Console.WriteLine("FAILED\t" + ex.Message + "\n" + ex.StackTrace); rc = 3; }
        finally { sw.CloseDoc(doc.GetTitle()); }
        return rc;
    }

    static Feature Find(ModelDoc2 doc, string name)
    {
        for (var f = (Feature)doc.FirstFeature(); f != null; f = (Feature)f.GetNextFeature())
        {
            if (f.Name == name) return f;
            for (var s = (Feature)f.GetFirstSubFeature(); s != null; s = (Feature)s.GetNextSubFeature()) if (s.Name == name) return s;
        }
        return null;
    }

    static bool Move(ModelDoc2 doc, string sketch, string map)
    {
        var skf = Find(doc, sketch); if (skf == null) { Console.WriteLine("FAILED\tno " + sketch); return false; }
        var pairs = map.Split(',').Select(p => p.Split('=')).Select(p => Tuple.Create(Mm(p[0]), Mm(p[1]))).ToList();
        doc.ClearSelection2(true); skf.Select2(false, 0); doc.EditSketch();
        var sk = (Sketch)doc.SketchManager.ActiveSketch;
        int moved = 0;
        foreach (SketchPoint q in (object[])sk.GetSketchPoints2() ?? new object[0])
            foreach (var p in pairs)
                if (Math.Abs(q.X - p.Item1) < 1e-6) { double y = q.Y, z = q.Z; bool r = q.SetCoords(p.Item2, y, z); Console.WriteLine("POINT\t" + Math.Round(p.Item1 * 1000, 3) + " -> " + Math.Round(p.Item2 * 1000, 3) + "\t" + r + "\tnow " + Math.Round(q.X * 1000, 3)); if (r) moved++; break; }
        doc.SketchManager.InsertSketch(true);
        Console.WriteLine("MOVED\t" + moved + " points");
        return moved > 0;
    }

    // cutin <part> <config> <plane> <dia mm> <x:y,...> <feature off in config> (A237, 29 Nov): round through-all holes (both
    // directions) sketched on <plane> at sketch points x:y mm, present only in <config>, where <feature> is suppressed
    static bool CutIn(ModelDoc2 doc, string cfg, string plane, string dia, string pts, string off)
    {
        var names = (string[])doc.GetConfigurationNames();
        if (!names.Contains(cfg)) { Console.WriteLine("FAILED\tno configuration " + cfg); return false; }
        var pf = Find(doc, plane); var of = Find(doc, off);
        if (pf == null || of == null) { Console.WriteLine("FAILED\tno " + (pf == null ? plane : off)); return false; }
        doc.ShowConfiguration2(cfg);
        doc.ClearSelection2(true); pf.Select2(false, 0);
        doc.SketchManager.InsertSketch(true);
        doc.SketchManager.AddToDB = true;
        double r = Mm(dia) / 2;
        foreach (var p in pts.Split(',')) { var q = p.Split(':'); doc.SketchManager.CreateCircleByRadius(Mm(q[0]), Mm(q[1]), 0, r); }
        doc.SketchManager.AddToDB = false;
        doc.SketchManager.InsertSketch(true);
        Feature sk = (Feature)doc.FeatureByPositionReverse(0);
        doc.ClearSelection2(true); sk.Select2(false, 0);
        var cut = doc.FeatureManager.FeatureCut4(false, false, false,
            (int)swEndConditions_e.swEndCondThroughAll, (int)swEndConditions_e.swEndCondThroughAll, 0, 0,
            false, false, false, false, 0, 0, false, false, false, false, false, true, true, true, true, false,
            (int)swStartConditions_e.swStartSketchPlane, 0, false, false);
        if (cut == null) { Console.WriteLine("FAILED\tcut not made"); return false; }
        Console.WriteLine("CUT\t" + cut.Name + "\tfrom " + sk.Name + "\tdia " + dia + "\tat " + pts);
        var others = names.Where(n => n != cfg).ToArray();
        bool s1 = others.Length == 0 || cut.SetSuppression2((int)swFeatureSuppressionAction_e.swSuppressFeature, (int)swInConfigurationOpts_e.swSpecifyConfiguration, others);
        bool s2 = cut.SetSuppression2((int)swFeatureSuppressionAction_e.swUnSuppressFeature, (int)swInConfigurationOpts_e.swSpecifyConfiguration, new[] { cfg });
        bool s3 = of.SetSuppression2((int)swFeatureSuppressionAction_e.swSuppressFeature, (int)swInConfigurationOpts_e.swSpecifyConfiguration, new[] { cfg });
        Console.WriteLine("SUPPRESSION\t" + cut.Name + " only in " + cfg + " " + (s1 && s2) + "\t" + off + " off in " + cfg + " " + s3);
        return s1 && s2 && s3;
    }

    static bool AddCut(ModelDoc2 doc, string src, string cfg, string xs)
    {
        var sf = Find(doc, src); if (sf == null) { Console.WriteLine("FAILED\tno " + src); return false; }
        var fd = (ExtrudeFeatureData2)sf.GetDefinition();
        var srcSketchF = (Feature)sf.GetFirstSubFeature();
        var srcSk = (Sketch)srcSketchF.GetSpecificFeature2();
        double r = 0;
        foreach (SketchSegment sg in (object[])srcSk.GetSketchSegments() ?? new object[0]) if (sg is SketchArc) { r = ((SketchArc)sg).GetRadius(); break; }
        if (r <= 0) { Console.WriteLine("FAILED\tno circle in " + srcSketchF.Name); return false; }
        // the source sketch's plane: select it via the sketch's reference entity
        int rt = 0; var refEnt = srcSk.GetReferenceEntity(ref rt);
        doc.ClearSelection2(true);
        bool sel = refEnt is Feature ? ((Feature)refEnt).Select2(false, 0) : ((Entity)refEnt).Select4(false, null);
        if (!sel) { Console.WriteLine("FAILED\tcould not select the plane of " + srcSketchF.Name); return false; }
        doc.SketchManager.InsertSketch(true);
        doc.SketchManager.AddToDB = true;
        foreach (var x in xs.Split(',').Select(Mm)) doc.SketchManager.CreateCircleByRadius(x, 0, 0, r);
        doc.SketchManager.AddToDB = false;
        // finish the sketch, select it, cut with the source's end conditions
        doc.SketchManager.InsertSketch(true);
        Feature last = (Feature)doc.FeatureByPositionReverse(0);
        doc.ClearSelection2(true); last.Select2(false, 0);
        var fm = doc.FeatureManager;
        var cut = fm.FeatureCut4(fd.BothDirections == false ? true : false, fd.FlipSideToCut, fd.ReverseDirection,
            fd.GetEndCondition(true), fd.GetEndCondition(false), fd.GetDepth(true), fd.GetDepth(false),
            false, false, false, false, 0, 0, false, false, false, false, false, true, true, true, true, false,
            (int)swStartConditions_e.swStartSketchPlane, 0, false, false);
        if (cut == null) { Console.WriteLine("FAILED\tcut not made (end " + fd.GetEndCondition(true) + "/" + fd.GetEndCondition(false) + ", both " + fd.BothDirections + ")"); return false; }
        Console.WriteLine("CUT\t" + cut.Name + "\tfrom " + last.Name + "\tr " + Math.Round(r * 1000, 3) + "\tat X " + xs);
        // suppression per configuration
        var names = (string[])doc.GetConfigurationNames();
        if (!names.Contains(cfg)) { Console.WriteLine("FAILED\tno configuration " + cfg); return false; }
        var others = names.Where(n => n != cfg).ToArray();
        bool s1 = cut.SetSuppression2((int)swFeatureSuppressionAction_e.swSuppressFeature, (int)swInConfigurationOpts_e.swSpecifyConfiguration, others);
        bool s2 = cut.SetSuppression2((int)swFeatureSuppressionAction_e.swUnSuppressFeature, (int)swInConfigurationOpts_e.swSpecifyConfiguration, new[] { cfg });
        bool s3 = sf.SetSuppression2((int)swFeatureSuppressionAction_e.swSuppressFeature, (int)swInConfigurationOpts_e.swSpecifyConfiguration, new[] { cfg });
        Console.WriteLine("SUPPRESSION\t" + cut.Name + " only in " + cfg + " " + (s1 && s2) + "\t" + src + " off in " + cfg + " " + s3);
        return s1 && s2 && s3;
    }
}
