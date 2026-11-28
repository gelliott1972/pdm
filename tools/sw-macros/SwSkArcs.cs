// SwSkArcs (29 Nov 2026, A159): read-only. Every arc and circle of one sketch in a part configuration, in model
// coordinates (mm): centre, radius, and whether it is a full circle. Also the sketch's lines, for slots.
// Usage: SwSkArcs <part> <config> <sketch>
// Build: csc /platform:x64 /r:bin\SolidWorks.Interop.sldworks.dll /r:bin\SolidWorks.Interop.swconst.dll /out:bin\SwSkArcs.exe SwSkArcs.cs

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

static class SwSkArcs
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string Mm(double v) { return (v * 1000).ToString("0.###", Inv); }

    static int Main(string[] a)
    {
        if (a.Length < 3) { Console.Error.WriteLine("Usage: SwSkArcs <part> <config> <sketch>"); return 2; }
        string file = Path.GetFullPath(a[0]);
        if (file.StartsWith(@"M:\", StringComparison.OrdinalIgnoreCase) || file.IndexOf("Dropbox", StringComparison.OrdinalIgnoreCase) >= 0 || file.IndexOf(@"\.pdm", StringComparison.OrdinalIgnoreCase) >= 0)
        { Console.Error.WriteLine("REFUSED: never Dropbox or .pdm"); return 2; }
        var sw = (ISldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application.34"));
        if (!sw.RevisionNumber().StartsWith("34.")) { Console.Error.WriteLine("Not SOLIDWORKS 2026"); return 2; }
        int e = 0, w = 0;
        var doc = sw.OpenDoc6(file, (int)swDocumentTypes_e.swDocPART, (int)(swOpenDocOptions_e.swOpenDocOptions_Silent | swOpenDocOptions_e.swOpenDocOptions_ReadOnly), a[1], ref e, ref w);
        if (doc == null) { Console.WriteLine("FAILED\topen " + e); return 3; }
        try
        {
            doc.ShowConfiguration2(a[1]); doc.ForceRebuild3(false);
            Console.WriteLine("OPENED\t" + file + "\t" + ((Configuration)doc.GetActiveConfiguration()).Name);
            Feature f = null; for (var g = (Feature)doc.FirstFeature(); g != null && f == null; g = (Feature)g.GetNextFeature()) if (g.Name == a[2]) f = g;
            if (f == null) { Console.WriteLine("FAILED\tno sketch " + a[2]); return 3; }
            var sk = (Sketch)f.GetSpecificFeature2();
            var mu = (MathUtility)sw.GetMathUtility();
            var toModel = (MathTransform)sk.ModelToSketchTransform.Inverse();
            Func<double, double, double, string> P = (x, y, z) => { var p = (double[])((MathPoint)((MathPoint)mu.CreatePoint(new[] { x, y, z })).MultiplyTransform(toModel)).ArrayData; return "(" + Mm(p[0]) + ", " + Mm(p[1]) + ", " + Mm(p[2]) + ")"; };
            foreach (SketchPoint sp in (object[])sk.GetSketchPoints2() ?? new object[0])
                Console.WriteLine("POINT\t" + P(sp.X, sp.Y, sp.Z));
            foreach (SketchSegment sg in (object[])sk.GetSketchSegments() ?? new object[0])
            {
                var arc = sg as SketchArc;
                if (arc != null)
                {
                    var c = (SketchPoint)arc.GetCenterPoint2();
                    Console.WriteLine("ARC\t" + (sg.ConstructionGeometry ? "constr" : "geom") + "\tcentre " + P(c.X, c.Y, c.Z) + "\tr " + Mm(arc.GetRadius()) + (arc.IsCircle() == 1 ? "\tcircle" : "\tarc"));
                    continue;
                }
                var ln = sg as SketchLine;
                if (ln != null) { var p0 = (SketchPoint)ln.GetStartPoint2(); var p1 = (SketchPoint)ln.GetEndPoint2(); Console.WriteLine("LINE\t" + (sg.ConstructionGeometry ? "constr" : "geom") + "\t" + P(p0.X, p0.Y, p0.Z) + " -> " + P(p1.X, p1.Y, p1.Z)); }
            }
        }
        finally { sw.CloseDoc(doc.GetTitle()); }
        return 0;
    }
}
