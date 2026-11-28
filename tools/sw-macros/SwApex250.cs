// SwApex250: STEP 1 of the new DL APEX LED panel library (led session, Grant's go "go SW step 1", 28 Nov 2026).
// Makes a NEW part, only under C:\PDM-work\led\: configuration 250x1000-STD-10G, origin at the bottom-left corner of the
// LED face (seen from the audience), X right, Y up, LED face on the Front Plane (Z 0) facing +Z, body toward -Z.
// Global variables: width 250, length 1000, module 250, t_module 4, t_total 40, t_cabinet = t_total - t_module,
// n_modules = int(length / module). Planes PL_Left/Right/Centre/Bottom/Top/Back driven by them.
// Bodies: M1 (sketch on the Front Plane, 250 x module, extruded t_module toward -Z, not merged), patterned up Y by module,
// n_modules instances (M1..Mn named bottom to top); Cabinet (sketch on PL_Back, extruded t_cabinet toward the front, not
// merged). Sketches are tied to the planes by relations (no loose geometry). Writes step1-front.png and step1-iso.png.
// Usage: SwApex250.exe <out.SLDPRT>
// Build: csc /platform:x64 /r:bin\SolidWorks.Interop.sldworks.dll /r:bin\SolidWorks.Interop.swconst.dll /out:bin\SwApex250.exe SwApex250.cs
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

static class SwApex250
{
    const double mm = 0.001;
    static ModelDoc2 doc;
    static SketchManager skm;
    static MathUtility mu;
    static ISldWorks sw;
    static CultureInfo Inv = CultureInfo.InvariantCulture;

    static void Say(string s) { Console.WriteLine(s); }
    static Feature Last() { return (Feature)doc.FeatureByPositionReverse(0); }
    static bool SelPlane(string name, bool append, int mark)
    {
        return doc.Extension.SelectByID2(name, "PLANE", 0, 0, 0, append, mark, null, 0);
    }
    static double[] ToSketch(double x, double y, double z)
    {
        var t = (MathTransform)skm.ActiveSketch.ModelToSketchTransform;
        var p = (MathPoint)((MathPoint)mu.CreatePoint(new double[] { x * mm, y * mm, z * mm })).MultiplyTransform(t);
        return (double[])p.ArrayData;
    }
    // a rectangle from model corner points (mm), returned as its 4 lines: bottom, right, top, left
    static SketchLine[] Rect(double x0, double y0, double x1, double y1, double z)
    {
        var P = new[] { ToSketch(x0, y0, z), ToSketch(x1, y0, z), ToSketch(x1, y1, z), ToSketch(x0, y1, z) };
        var L = new SketchLine[4];
        for (int i = 0; i < 4; i++)
        {
            var a = P[i]; var b = P[(i + 1) % 4];
            L[i] = (SketchLine)skm.CreateLine(a[0], a[1], 0, b[0], b[1], 0);
            if (L[i] == null) throw new Exception("line failed");
        }
        // join the corners
        for (int i = 0; i < 4; i++)
        {
            doc.ClearSelection2(true);
            ((SketchPoint)L[i].GetEndPoint2()).Select4(false, null);
            ((SketchPoint)L[(i + 1) % 4].GetStartPoint2()).Select4(true, null);
            doc.SketchAddConstraints("sgMERGEPOINTS");
        }
        return L;
    }
    static void Rel(SketchSegment s, string plane, string rel)
    {
        doc.ClearSelection2(true);
        s.Select4(false, null);
        if (!SelPlane(plane, true, 0)) throw new Exception("cannot select " + plane);
        doc.SketchAddConstraints(rel);
        Say("  REL	" + rel + " " + plane + "	" + Status());
    }
    // bottom-left corner of a Rect onto the origin (projected), then the width on the bottom line and the height on the right line
    static string[] TieAndDim(SketchLine[] L, double wx, double wy, double hx, double hy)
    {
        doc.ClearSelection2(true);
        ((SketchPoint)L[0].GetStartPoint2()).Select4(false, null);
        if (!doc.Extension.SelectByID2("Point1@Origin", "EXTSKETCHPOINT", 0, 0, 0, true, 0, null, 0)) throw new Exception("cannot select the origin");
        doc.SketchAddConstraints("sgCOINCIDENT");
        Say("  REL\tcorner on origin\t" + Status());
        var r = new string[2];
        doc.ClearSelection2(true); ((SketchSegment)L[0]).Select4(false, null);
        var d1 = (DisplayDimension)doc.AddDimension2(wx * mm, wy * mm, 0);
        doc.ClearSelection2(true); ((SketchSegment)L[1]).Select4(false, null);
        var d2 = (DisplayDimension)doc.AddDimension2(hx * mm, hy * mm, 0);
        if (d1 == null || d2 == null) throw new Exception("dimension failed");
        r[0] = ((Dimension)d1.GetDimension2(0)).FullName.Split('@')[0]; r[1] = ((Dimension)d2.GetDimension2(0)).FullName.Split('@')[0];
        Say("  DIMS\t" + r[0] + ", " + r[1] + "\t" + Status());
        return r;
    }
    static void Rel1(SketchSegment s, string rel) { doc.ClearSelection2(true); s.Select4(false, null); doc.SketchAddConstraints(rel); Say("  REL	" + rel + "	" + Status()); }
    static string Status() { var sk = skm.ActiveSketch; return sk == null ? "?" : ((swConstrainedStatus_e)sk.GetConstrainedStatus()).ToString() + " relations " + sk.RelationManager.GetRelationsCount(0); }
    static void Eq(string e)
    {
        var em = doc.GetEquationMgr();
        int r = em.Add3(em.GetCount(), e, true, (int)swInConfigurationOpts_e.swAllConfiguration, null);
        if (r < 0) r = em.Add2(em.GetCount(), e, true);
        if (r < 0) throw new Exception("equation refused: " + e);
        em.EvaluateAll();
    }
    static Feature Plane(string name, string refPlane, int constraint, double dist)
    {
        doc.ClearSelection2(true);
        if (!SelPlane(refPlane, false, 0)) throw new Exception("cannot select " + refPlane);
        var f = (Feature)doc.FeatureManager.InsertRefPlane(constraint, dist * mm, 0, 0, 0, 0);
        if (f == null) throw new Exception("plane " + name + " failed");
        f.Name = name;
        return f;
    }
    // where a plane actually is: its origin in model coordinates (mm)
    static double[] PlaneAt(string name)
    {
        var f = (Feature)((PartDoc)doc).FeatureByName(name);
        var rp = (RefPlane)f.GetSpecificFeature2();
        var t = (MathTransform)rp.Transform;
        var d = (double[])t.ArrayData;
        return new[] { d[9] / mm, d[10] / mm, d[11] / mm, d[6], d[7], d[8] };
    }
    static void Dims(Feature f)
    {
        for (var dd = (DisplayDimension)f.GetFirstDisplayDimension(); dd != null; dd = (DisplayDimension)f.GetNextDisplayDimension(dd))
        {
            var d = (Dimension)dd.GetDimension2(0);
            Say("  DIM\t" + d.FullName + "\t" + Math.Round(d.SystemValue / mm, 3).ToString(Inv));
        }
    }
    static string DimNamed(Feature f, double value)
    {
        for (var dd = (DisplayDimension)f.GetFirstDisplayDimension(); dd != null; dd = (DisplayDimension)f.GetNextDisplayDimension(dd))
        {
            var d = (Dimension)dd.GetDimension2(0);
            if (Math.Abs(d.SystemValue / mm - value) < 1e-6 || Math.Abs(d.SystemValue - value) < 1e-9) return d.FullName.Split('@')[0] + "@" + f.Name;
        }
        return null;
    }

    static int Main(string[] a)
    {
        if (a.Length != 1) { Console.Error.WriteLine("Usage: SwApex250 <out.SLDPRT>"); return 2; }
        string outp = Path.GetFullPath(a[0]), dir = Path.GetDirectoryName(outp);
        if (!outp.StartsWith(@"C:\PDM-work\led\", StringComparison.OrdinalIgnoreCase) || File.Exists(outp) || !outp.EndsWith(".SLDPRT", StringComparison.OrdinalIgnoreCase))
        { Console.Error.WriteLine("REFUSED: a new .SLDPRT under C:\\PDM-work\\led only: " + outp); return 2; }
        sw = (ISldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application.34"));
        if (!sw.RevisionNumber().StartsWith("34.")) { Console.Error.WriteLine("Not SOLIDWORKS 2026"); return 2; }
        mu = (MathUtility)sw.GetMathUtility();
        sw.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, false);
        string tpl = sw.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplatePart);
        doc = (ModelDoc2)sw.NewDocument(tpl, 0, 0, 0);
        if (doc == null) { Console.Error.WriteLine("FAILED: no new part from " + tpl); return 3; }
        skm = doc.SketchManager;
        int rc = 0;
        try
        {
            doc.Extension.SetUserPreferenceInteger((int)swUserPreferenceIntegerValue_e.swUnitSystem, 0, (int)swUnitSystem_e.swUnitSystem_MMGS);
            var cfg = (Configuration)doc.GetActiveConfiguration();
            cfg.Name = "250x1000-STD-10G";
            Say("CONFIG\t" + ((Configuration)doc.GetActiveConfiguration()).Name);
            // global variables
            foreach (var e in new[] { "\"width\" = 250", "\"length\" = 1000", "\"module\" = 250", "\"t_module\" = 4", "\"t_total\" = 40",
                                      "\"t_cabinet\" = \"t_total\" - \"t_module\"", "\"n_modules\" = int ( \"length\" / \"module\" )" }) Eq(e);
            // planes
            int dist = (int)swRefPlaneReferenceConstraints_e.swRefPlaneReferenceConstraint_Distance, coin = (int)swRefPlaneReferenceConstraints_e.swRefPlaneReferenceConstraint_Coincident;
            Plane("PL_Left", "Right Plane", coin, 0);
            Plane("PL_Right", "Right Plane", dist, 250); Eq("\"D1@PL_Right\" = \"width\"");
            Plane("PL_Centre", "Right Plane", dist, 125); Eq("\"D1@PL_Centre\" = \"width\" / 2");
            Plane("PL_Bottom", "Top Plane", coin, 0);
            Plane("PL_Top", "Top Plane", dist, 1000); Eq("\"D1@PL_Top\" = \"length\"");
            Plane("PL_Back", "Front Plane", dist, 40); Eq("\"D1@PL_Back\" = \"t_total\"");
            doc.ForceRebuild3(false);
            // flip any plane on the wrong side
            foreach (var p in new[] { new { n = "PL_Right", ax = 0, want = 250.0 }, new { n = "PL_Centre", ax = 0, want = 125.0 }, new { n = "PL_Top", ax = 1, want = 1000.0 }, new { n = "PL_Back", ax = 2, want = -40.0 } })
            {
                var at = PlaneAt(p.n);
                if (Math.Abs(at[p.ax] - p.want) > 0.01)
                {
                    var f = (Feature)((PartDoc)doc).FeatureByName(p.n);
                    var fd = (RefPlaneFeatureData)f.GetDefinition();
                    fd.AccessSelections(doc, null);
                    fd.ReversedReferenceDirection[0] = !fd.ReversedReferenceDirection[0];
                    f.ModifyDefinition(fd, doc, null);
                    doc.ForceRebuild3(false);
                    at = PlaneAt(p.n);
                }
                Say("PLANE\t" + p.n + "\tat " + Math.Round(at[p.ax], 3).ToString(Inv) + " (want " + p.want.ToString(Inv) + ")");
                if (Math.Abs(at[p.ax] - p.want) > 0.01) throw new Exception(p.n + " is on the wrong side");
            }
            // M1: sketch on the Front Plane, tied to PL_Left / PL_Right / PL_Bottom, height = module
            doc.ClearSelection2(true); SelPlane("Front Plane", false, 0);
            skm.InsertSketch(true); skm.AddToDB = true;
            var L = Rect(0, 0, 250, 250, 0);
            skm.AddToDB = false;
            Rel1((SketchSegment)L[0], "sgHORIZONTAL2D"); Rel1((SketchSegment)L[2], "sgHORIZONTAL2D"); Rel1((SketchSegment)L[1], "sgVERTICAL2D"); Rel1((SketchSegment)L[3], "sgVERTICAL2D");
            var dM = TieAndDim(L, 125, -20, 270, 125);
            Say("SKETCH\tM1 sketch\t" + Status());
            skm.InsertSketch(true);
            var skM = Last(); skM.Name = "Sketch_M1";
            Eq("\"" + dM[0] + "@Sketch_M1\" = \"width\""); Eq("\"" + dM[1] + "@Sketch_M1\" = \"module\"");
            doc.ClearSelection2(true); skM.Select2(false, 0);
            var fM = (Feature)doc.FeatureManager.FeatureExtrusion3(true, false, true, (int)swEndConditions_e.swEndCondBlind, 0, 4 * mm, 0, false, false, false, false, 0, 0, false, false,
                false, false, false, true, true, 0, 0, false);
            if (fM == null) throw new Exception("M1 extrude failed");
            fM.Name = "Extrude_M1";
            Eq("\"D1@Extrude_M1\" = \"t_module\"");
            doc.ForceRebuild3(false);
            // pattern M1 up Y
            var bodies = (object[])((PartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true);
            var m1 = (Body2)bodies[0];
            Edge yEdge = null;
            foreach (Edge ed in (object[])m1.GetEdges())
            {
                var cv = (Curve)ed.GetCurve();
                if (!cv.IsLine()) continue;
                var lp = (double[])cv.LineParams;
                if (Math.Abs(Math.Abs(lp[4]) - 1) < 1e-9) { yEdge = ed; break; }
            }
            if (yEdge == null) throw new Exception("no edge along Y on M1");
            doc.ClearSelection2(true);
            var sm = (SelectionMgr)doc.SelectionManager;
            var sd1 = sm.CreateSelectData(); sd1.Mark = 1; ((Entity)yEdge).Select4(false, sd1);
            var sd2 = sm.CreateSelectData(); sd2.Mark = 256; m1.Select2(true, sd2);
            var fP = (Feature)doc.FeatureManager.FeatureLinearPattern5(4, 250 * mm, 1, 10 * mm, false, false, "NULL", "NULL", false, false, false, false, true, false, false, false, false, false, 0, 0, false, false);
            if (fP == null) throw new Exception("module pattern failed");
            fP.Name = "Pattern_Modules";
            doc.ForceRebuild3(false);
            Dims(fP);
            var by = Last();
            // direction: if the copies went down, reverse
            var bb = (double[])((PartDoc)doc).GetPartBox(true);
            if (bb[1] < -1e-6)
            {
                var d2 = (LinearPatternFeatureData)fP.GetDefinition(); d2.AccessSelections(doc, null); d2.D1ReverseDirection = !d2.D1ReverseDirection; fP.ModifyDefinition(d2, doc, null); doc.ForceRebuild3(false);
            }
            string sp = DimNamed(fP, 250), ct = null;
            for (var x = (DisplayDimension)fP.GetFirstDisplayDimension(); x != null; x = (DisplayDimension)fP.GetNextDisplayDimension(x))
            { var d = (Dimension)x.GetDimension2(0); if (Math.Abs(d.SystemValue - 4) < 1e-9) ct = d.FullName.Split('@')[0] + "@" + fP.Name; }
            if (sp != null) Eq("\"" + sp + "\" = \"module\"");
            if (ct != null) Eq("\"" + ct + "\" = \"n_modules\"");
            Say("PATTERN\tspacing " + (sp ?? "NOT LINKED") + "\tcount " + (ct ?? "NOT LINKED"));
            // Cabinet: sketch on PL_Back tied to the four planes, extruded t_cabinet toward the front
            doc.ClearSelection2(true); SelPlane("PL_Back", false, 0);
            skm.InsertSketch(true); skm.AddToDB = true;
            var C = Rect(0, 0, 250, 1000, -40);
            skm.AddToDB = false;
            Rel1((SketchSegment)C[0], "sgHORIZONTAL2D"); Rel1((SketchSegment)C[2], "sgHORIZONTAL2D"); Rel1((SketchSegment)C[1], "sgVERTICAL2D"); Rel1((SketchSegment)C[3], "sgVERTICAL2D");
            var dC = TieAndDim(C, 125, -20, 270, 500);

            Say("SKETCH\tCabinet sketch\t" + Status());
            skm.InsertSketch(true);
            var skC = Last(); skC.Name = "Sketch_Cabinet";
            doc.ClearSelection2(true); skC.Select2(false, 0);
            var fC = (Feature)doc.FeatureManager.FeatureExtrusion3(true, false, true, (int)swEndConditions_e.swEndCondBlind, 0, 36 * mm, 0, false, false, false, false, 0, 0, false, false,
                false, false, false, true, true, 0, 0, false);
            if (fC == null) throw new Exception("cabinet extrude failed");
            fC.Name = "Extrude_Cabinet";
            Eq("\"D1@Extrude_Cabinet\" = \"t_cabinet\"");
            Eq("\"" + dC[0] + "@Sketch_Cabinet\" = \"width\""); Eq("\"" + dC[1] + "@Sketch_Cabinet\" = \"length\"");
            doc.ForceRebuild3(false);
            bb = (double[])((PartDoc)doc).GetPartBox(true);
            var cb = ((object[])((PartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true)).Cast<Body2>().Select(b => (double[])b.GetBodyBox()).OrderBy(x => x[2]).First();
            Say("CABINET	z " + Math.Round(cb[2] / mm, 3) + ".." + Math.Round(cb[5] / mm, 3));
            if (cb[2] < -40 * mm - 1e-6)
            {
                var e3 = (ExtrudeFeatureData2)fC.GetDefinition(); e3.AccessSelections(doc, null); e3.ReverseDirection = !e3.ReverseDirection; fC.ModifyDefinition(e3, doc, null); doc.ForceRebuild3(false);
            }
            // names and colours: modules bottom to top M1..Mn, cabinet
            bodies = (object[])((PartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true);
            var list = bodies.Cast<Body2>().Select(b => new { b, box = (double[])b.GetBodyBox() }).ToList();
            var cab = list.OrderBy(x => x.box[2]).First();   // deepest = cabinet
            cab.b.Name = "Cabinet";
            cab.b.MaterialPropertyValues2 = new double[] { 0.75, 0.76, 0.78, 1, 1, 0.5, 0.3, 0, 0 };
            int k = 1;
            foreach (var x in list.Where(x => x.b != cab.b).OrderBy(x => x.box[1]))
            {
                x.b.Name = "M" + k++;
                x.b.MaterialPropertyValues2 = new double[] { 0.05, 0.05, 0.06, 1, 1, 0.3, 0.2, 0, 0 };
            }
            doc.ForceRebuild3(false);
            // report
            bb = (double[])((PartDoc)doc).GetPartBox(true);
            Say("BOX\t" + string.Join(" ", bb.Select(v => Math.Round(v / mm, 3).ToString(Inv))));
            bodies = (object[])((PartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true);
            foreach (Body2 b in bodies) Say("BODY\t" + b.Name + "\t" + string.Join(" ", ((double[])b.GetBodyBox()).Select(v => Math.Round(v / mm, 3).ToString(Inv))));
            var em = doc.GetEquationMgr();
            for (int i = 0; i < em.GetCount(); i++) Say("EQ\t" + em.Equation[i] + "\t= " + em.Value[i].ToString(Inv));
            int errs = doc.Extension.GetWhatsWrongCount();
            Say("ERRORS\t" + errs);
            // pictures
            int ee = 0, ww = 0;
            doc.ShowNamedView2("*Front", -1); doc.ViewZoomtofit2(); doc.GraphicsRedraw2();
            doc.Extension.SaveAs3(Path.Combine(dir, "step1-front.png"), 0, (int)swSaveAsOptions_e.swSaveAsOptions_Silent, null, null, ref ee, ref ww);
            doc.ShowNamedView2("*Isometric", -1); doc.ViewZoomtofit2(); doc.GraphicsRedraw2();
            doc.Extension.SaveAs3(Path.Combine(dir, "step1-iso.png"), 0, (int)swSaveAsOptions_e.swSaveAsOptions_Silent, null, null, ref ee, ref ww);
            bool ok = doc.Extension.SaveAs3(outp, (int)swSaveAsVersion_e.swSaveAsCurrentVersion, (int)swSaveAsOptions_e.swSaveAsOptions_Silent, null, null, ref ee, ref ww);
            Say((ok ? "SAVED\t" : "SAVE FAILED\t" + ee + "\t") + outp);
            if (!ok || errs > 0) rc = 1;
        }
        catch (Exception ex) { Say("FAILED\t" + ex.Message); rc = 3; }
        finally { sw.CloseDoc(doc.GetTitle()); }
        return rc;
    }
}
