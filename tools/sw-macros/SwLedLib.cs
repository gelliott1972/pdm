// SwLedLib: builds the DL APEX 1G LED panel library part from a table (led session / Grant, 28 Nov 2026). A NEW file only,
// only under C:\PDM-work\led\. One configuration per table row, named by the panel type; each configuration has its own
// features (other configurations have them suppressed), so a new type = a new row in the table, then rebuild the part.
// Geometry per row (simple envelope after P:\APEX\PANELS\DL_APEX.SLDPRT, no rear power box):
//   cabinet W x H x 40, FLAT back, no mounts, no box (Grant, Desk led-7: 1G panels are 40 front face to back; the
//   optional mount zone 40..50 inset 40 is kept behind the Mounts switch, off), and on the mitred edge a 45 degree rear bevel from the front-face edge to 40 in at 40 deep
//   (as DL_APEX's Cut_Miter_* features). Origin at the FRONT-FACE TOP-LEFT corner, front face on the Front Plane, x right,
//   y up, depth toward -z. Optional module seams: a sketch of the 250 grid on the front face (display only).
// Properties per configuration: PartNo (= panel type), Description, Weight (kg, from the table), MitreEdge, W, H.
// Mass is NOT overridden (the modelled solid mass is printed); the table weight is in the Weight property.
// Table: CSV with columns panel_type,w_mm,h_mm,mitre_edge,...,weight_kg (C:\code\apex\data\led\LS-08A-06-V3-panel-parts.csv).
// Usage: SwLedLib.exe <table.csv> <out.SLDPRT> [probe]
// Build: csc /platform:x64 /r:bin\SolidWorks.Interop.sldworks.dll /r:bin\SolidWorks.Interop.swconst.dll /out:bin\SwLedLib.exe SwLedLib.cs
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

static class SwLedLib
{
    const double mm = 0.001;
    const double Depth = 40, MountDepth = 10, Inset = 40, Bevel = 40;
    const bool Mounts = false;
    static ModelDoc2 doc;
    static SketchManager skm;
    static MathUtility mu;
    static CultureInfo Inv = CultureInfo.InvariantCulture;

    static bool Sketch(string plane)
    {
        doc.ClearSelection2(true);
        if (!doc.Extension.SelectByID2(plane, "PLANE", 0, 0, 0, false, 0, null, 0)) return false;
        skm.InsertSketch(true);
        skm.AddToDB = true;
        return true;
    }
    static void EndSketch() { skm.AddToDB = false; skm.InsertSketch(true); }

    // a line between two MODEL points (mm), drawn in the active sketch
    static void LM(double[] p, double[] q)
    {
        var t = (MathTransform)skm.ActiveSketch.ModelToSketchTransform;
        var a = (MathPoint)((MathPoint)mu.CreatePoint(new double[] { p[0] * mm, p[1] * mm, p[2] * mm })).MultiplyTransform(t);
        var b = (MathPoint)((MathPoint)mu.CreatePoint(new double[] { q[0] * mm, q[1] * mm, q[2] * mm })).MultiplyTransform(t);
        var A = (double[])a.ArrayData; var B = (double[])b.ArrayData;
        skm.CreateLine(A[0], A[1], 0, B[0], B[1], 0);
    }
    static void Poly(params double[][] pts) { for (int i = 0; i < pts.Length; i++) LM(pts[i], pts[(i + 1) % pts.Length]); }

    static Feature Extrude(double depth, bool flip, int t0 = 0, double startOffset = 0, bool flipStart = false)
    {
        return (Feature)doc.FeatureManager.FeatureExtrusion3(true, false, flip, (int)swEndConditions_e.swEndCondBlind, 0, depth * mm, 0, false, false, false, false, 0, 0, false, false,
            false, false, true, true, true, t0, startOffset * mm, flipStart);
    }
    static Feature CutThroughBoth()
    {
        return (Feature)doc.FeatureManager.FeatureCut4(false, false, false, (int)swEndConditions_e.swEndCondThroughAll, (int)swEndConditions_e.swEndCondThroughAll, 0.01, 0.01, false, false, false, false,
            0, 0, false, false, false, false, false, true, true, true, true, false, 0, 0, false, false);
    }
    static void Name(Feature f, string n) { if (f != null) f.Name = n; }
    static double[] Box()
    {
        var bx = (double[])((PartDoc)doc).GetPartBox(true);
        return bx.Select(v => Math.Round(v * 1000, 3)).ToArray();
    }

    static int Main(string[] a)
    {
        if (a.Length < 2) { Console.Error.WriteLine("Usage: SwLedLib <table.csv> <out.SLDPRT> [probe]"); return 2; }
        string outp = Path.GetFullPath(a[1]);
        if (!outp.StartsWith(@"C:\PDM-work\led\", StringComparison.OrdinalIgnoreCase) || File.Exists(outp) || !outp.EndsWith(".SLDPRT", StringComparison.OrdinalIgnoreCase))
        { Console.Error.WriteLine("REFUSED: a new .SLDPRT under C:\\PDM-work\\led only: " + outp); return 2; }
        bool probe = a.Length > 2 && a[2] == "probe";
        var lines = File.ReadAllLines(a[0]).Where(l => l.Trim() != "").ToList();
        var hdr = lines[0].Split(',').Select(s => s.Trim()).ToList();
        Func<string[], string, string> col = (r, n) => r[hdr.IndexOf(n)].Trim();
        var rows = lines.Skip(1).Select(l => l.Split(',')).ToList();
        if (probe) rows = rows.Take(2).ToList();

        var sw = (ISldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application.34"));
        if (!sw.RevisionNumber().StartsWith("34.")) { Console.Error.WriteLine("Not SOLIDWORKS 2026"); return 2; }
        mu = (MathUtility)sw.GetMathUtility();
        string tpl = sw.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplatePart);
        doc = (ModelDoc2)sw.NewDocument(tpl, 0, 0, 0);
        if (doc == null) { Console.Error.WriteLine("FAILED: no new part from " + tpl); return 3; }
        skm = doc.SketchManager;
        int rc = 0;
        try
        {
            doc.SketchManager.DisplayWhenAdded = false;
            sw.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, false);
            var cm = doc.ConfigurationManager;
            string first = ((Configuration)doc.GetActiveConfiguration()).Name;
            // all configurations first, each suppressing features made while another configuration is active
            foreach (var r in rows)
            {
                var c = cm.AddConfiguration2(col(r, "panel_type"), "", "", (int)swConfigurationOptions2_e.swConfigOption_SuppressByDefault, "", "", false);
                if (c == null) throw new Exception("could not add configuration " + col(r, "panel_type"));
            }
            foreach (var r in rows)
            {
                string t = col(r, "panel_type"), m = col(r, "mitre_edge").ToLowerInvariant();
                double W = double.Parse(col(r, "w_mm"), Inv), H = double.Parse(col(r, "h_mm"), Inv), kg = double.Parse(col(r, "weight_kg"), Inv);
                if (!doc.ShowConfiguration2(t)) throw new Exception("no configuration " + t);
                // cabinet: W x H on the Front Plane, 40 deep toward -z
                if (!Sketch("Front Plane")) throw new Exception("no Front Plane");
                Poly(new[] { 0.0, 0, 0 }, new[] { W, 0, 0 }, new[] { W, -H, 0 }, new[] { 0.0, -H, 0 });
                EndSketch();
                var fCab = Extrude(Depth, true);
                if (fCab == null) throw new Exception(t + ": cabinet extrude failed");
                Name(fCab, t + " cabinet");
                // mount zone (off since Grant, Desk led-7, 28 Nov: 1G panels have a FLAT back, overall 40 deep, no mounts, no box)
                if (Mounts && !Sketch("Front Plane")) throw new Exception("no Front Plane");
                if (Mounts) {
                Poly(new[] { Inset, -Inset, 0 }, new[] { W - Inset, -Inset, 0 }, new[] { W - Inset, -(H - Inset), 0 }, new[] { Inset, -(H - Inset), 0 });
                EndSketch();
                var fMt = Extrude(MountDepth, true, (int)swStartConditions_e.swStartOffset, Depth, true);
                if (fMt == null) throw new Exception(t + ": mount extrude failed");
                Name(fMt, t + " mounts"); }
                // mitre: a triangle on the plane across that edge, cut through all both ways
                if (m != "none" && m != "")
                {
                    string pl; double[][] tri;
                    if (m == "top") { pl = "Right Plane"; tri = new[] { new[] { 0.0, 0, 0 }, new[] { 0.0, 0, -Depth }, new[] { 0.0, -Bevel, -Depth } }; }
                    else if (m == "bottom") { pl = "Right Plane"; tri = new[] { new[] { 0.0, -H, 0 }, new[] { 0.0, -H, -Depth }, new[] { 0.0, -H + Bevel, -Depth } }; }
                    else if (m == "left") { pl = "Top Plane"; tri = new[] { new[] { 0.0, 0, 0 }, new[] { 0.0, 0, -Depth }, new[] { Bevel, 0, -Depth } }; }
                    else if (m == "right") { pl = "Top Plane"; tri = new[] { new[] { W, 0, 0 }, new[] { W, 0, -Depth }, new[] { W - Bevel, 0, -Depth } }; }
                    else throw new Exception(t + ": unknown mitre edge " + m);
                    if (!Sketch(pl)) throw new Exception("no " + pl);
                    Poly(tri);
                    EndSketch();
                    var fCut = CutThroughBoth();
                    if (fCut == null) throw new Exception(t + ": mitre cut failed");
                    Name(fCut, t + " mitre " + m);
                }
                // module seams (display only): the 250 grid on the front face
                if (!Sketch("Front Plane")) throw new Exception("no Front Plane");
                for (double x = 250; x < W - 1; x += 250) LM(new[] { x, 0.0, 0 }, new[] { x, -H, 0 });
                for (double y = 250; y < H - 1; y += 250) LM(new[] { 0.0, -y, 0 }, new[] { W, -y, 0 });
                EndSketch();
                var fs = (Feature)doc.FeatureByPositionReverse(0);
                if (fs != null && fs.GetTypeName2() == "ProfileFeature") Name(fs, t + " module seams");
                doc.ForceRebuild3(false);
                // properties and mass
                var pm = doc.Extension.CustomPropertyManager[t];
                Action<string, string> P = (k, v) => pm.Add3(k, (int)swCustomInfoType_e.swCustomInfoText, v, (int)swCustomPropertyAddOption_e.swCustomPropertyReplaceValue);
                P("PartNo", t); P("Description", "DL APEX LED PANEL " + W.ToString(Inv) + "x" + H.ToString(Inv) + " 1G" + (m == "none" || m == "" ? "" : " MITRE " + m.ToUpperInvariant()));
                P("W", W.ToString(Inv)); P("H", H.ToString(Inv)); P("MitreEdge", m == "" ? "none" : m); P("Weight", kg.ToString("0.###", Inv));
                string massNote = "";
                try
                {
                    var mp2 = (MassProperty2)doc.Extension.CreateMassProperty2();
                    massNote = "mass kg " + mp2.Mass.ToString("0.###", Inv);
                }
                catch (Exception ex) { massNote = "mass override failed: " + ex.Message; }
                var bx = Box();
                var bodies = (object[])((PartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true);
                Console.WriteLine("ROW\t" + t + "\tW " + W + " H " + H + " mitre " + m + "\tbox " + string.Join(" ", bx.Select(v => v.ToString(Inv))) + "\tbodies " + (bodies == null ? 0 : bodies.Length) + "\t" + massNote);
            }
            // the template's own configuration goes
            doc.ShowConfiguration2(col(rows[0], "panel_type"));
            if (cm.ActiveConfiguration.Name != first) doc.DeleteConfiguration2(first);
            doc.ForceRebuild3(false);
            int e = 0, w = 0;
            bool ok = doc.Extension.SaveAs3(outp, (int)swSaveAsVersion_e.swSaveAsCurrentVersion, (int)swSaveAsOptions_e.swSaveAsOptions_Silent, null, null, ref e, ref w);
            Console.WriteLine((ok ? "SAVED\t" : "SAVE FAILED\t" + e + "\t") + outp + "\tconfigurations " + ((string[])doc.GetConfigurationNames()).Length + "\terrors " + doc.Extension.GetWhatsWrongCount());
            if (!ok) rc = 1;
        }
        catch (Exception ex) { Console.WriteLine("FAILED\t" + ex.Message); rc = 3; }
        finally { sw.CloseDoc(doc.GetTitle()); }
        return rc;
    }
}
