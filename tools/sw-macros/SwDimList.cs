// SwDimList (29 Nov 2026, A235 rehearsal): read-only list of every dimension of a part or assembly, sketch dimensions
// included: full name, value (mm or deg), and the feature it belongs to. Opens silently, never saves.
// Usage: SwDimList <file> [config]
// Build: csc /platform:x64 /r:bin\SolidWorks.Interop.sldworks.dll /r:bin\SolidWorks.Interop.swconst.dll /out:bin\SwDimList.exe SwDimList.cs

using System;
using System.IO;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

static class SwDimList
{
    static int Main(string[] a)
    {
        if (a.Length < 1) { Console.Error.WriteLine("Usage: SwDimList <file> [config]"); return 2; }
        var sw = (ISldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application.34"));
        string f = Path.GetFullPath(a[0]);
        int type = f.EndsWith(".SLDASM", StringComparison.OrdinalIgnoreCase) ? (int)swDocumentTypes_e.swDocASSEMBLY : (int)swDocumentTypes_e.swDocPART;
        int e = 0, w = 0;
        var doc = sw.OpenDoc6(f, type, (int)swOpenDocOptions_e.swOpenDocOptions_Silent | (int)swOpenDocOptions_e.swOpenDocOptions_ReadOnly, a.Length > 1 ? a[1] : "", ref e, ref w);
        if (doc == null) { Console.WriteLine("FAILED\topen " + e); return 3; }
        try
        {
            for (var ft = (Feature)doc.FirstFeature(); ft != null; ft = (Feature)ft.GetNextFeature())
            {
                Show(ft);
                for (var s = (Feature)ft.GetFirstSubFeature(); s != null; s = (Feature)s.GetNextSubFeature()) Show(s);
            }
        }
        finally { sw.CloseDoc(doc.GetTitle()); }
        return 0;
    }

    static void Show(Feature ft)
    {
        for (var dd = (DisplayDimension)ft.GetFirstDisplayDimension(); dd != null; dd = (DisplayDimension)ft.GetNextDisplayDimension(dd))
        {
            var d = dd.GetDimension2(0);
            if (d == null) continue;
            double v = d.GetSystemValue2("");
            bool ang = d.GetType() == (int)swDimensionParamType_e.swDimensionParamTypeDoubleAngular;
            Console.WriteLine("DIM\t" + d.FullName + "\t" + Math.Round(ang ? v * 180 / Math.PI : v * 1000, 4) + (ang ? " deg" : "") + "\t" + ft.Name + (d.DrivenState == (int)swDimensionDrivenState_e.swDimensionDriven ? "\tdriven" : ""));
        }
    }
}
