// SwMate (29 Nov 2026, APEX-A245): add mates between faces found by geometry, and optionally float a fixed component first.
// Usage: SwMate <asm> [--checked-out] [--float <comp>] <mate> [<mate> ...]
//   <mate> = concentric|coincident;<compA>;<cyl|plane>;<x,y,z>;<dx,dy,dz>;<compB>;<cyl|plane>;<x,y,z>;<dx,dy,dz>
//   comp names are paths as Name2 shows them (e.g. MDL-ANCHOR-GNRIC-1/FAST-HST3-R-M12x125-A4-1), points/directions in the
//   assembly's model space, mm. cyl: a cylindrical face whose axis passes within 0.05 mm of the point, parallel to the
//   direction (the one with the largest radius below 20 mm wins, so a hole or a bolt shank); plane: a planar face through the
//   point (0.01 mm) with that normal (same sense) whose box holds the point.
// Saves only when every mate is added, the rebuild has no new errors, and the floated component has not moved (0.001 mm).
// Writes only a checked-out P:\ file (--checked-out, writable) or a copy under C:\PDM-work\. Never M:\, Dropbox or .pdm.
// Build: csc /platform:x64 /r:bin\SolidWorks.Interop.sldworks.dll /r:bin\SolidWorks.Interop.swconst.dll /out:bin\SwMate.exe SwMate.cs
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

static class SwMate
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static double[] V(string s) { return s.Split(',').Select(x => double.Parse(x, Inv)).ToArray(); }
    static double[] Xf(MathTransform t, double[] p, bool dir)
    {
        var a = (double[])t.ArrayData; // rotation 0-8 (rows), translation 9-11, scale 12
        double x = p[0], y = p[1], z = p[2];
        var r = new[] { a[0] * x + a[3] * y + a[6] * z, a[1] * x + a[4] * y + a[7] * z, a[2] * x + a[5] * y + a[8] * z };
        if (!dir) { r[0] += a[9]; r[1] += a[10]; r[2] += a[11]; }
        return r;
    }
    static double Dot(double[] a, double[] b) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }
    static double[] Sub(double[] a, double[] b) { return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }
    static double[] Unit(double[] a) { var n = Math.Sqrt(Dot(a, a)); return new[] { a[0] / n, a[1] / n, a[2] / n }; }

    static Face2 Find(Component2 c, string kind, double[] pmm, double[] d)
    {
        var p = pmm.Select(v => v / 1000).ToArray(); d = Unit(d);
        var t = c.Transform2; Face2 best = null; double bestR = -1; object bi;
        foreach (Body2 b in (object[])c.GetBodies3((int)swBodyType_e.swSolidBody, out bi) ?? new object[0])
            foreach (Face2 f in (object[])b.GetFaces() ?? new object[0])
            {
                var s = (Surface)f.GetSurface();
                if (kind == "cyl" && s.IsCylinder())
                {
                    var q = (double[])s.CylinderParams; // origin, axis, radius (part space)
                    var o = Xf(t, new[] { q[0], q[1], q[2] }, false); var ax = Unit(Xf(t, new[] { q[3], q[4], q[5] }, true));
                    if (Math.Abs(Math.Abs(Dot(ax, d)) - 1) > 1e-6) continue;
                    var w = Sub(p, o); var along = Dot(w, ax); var perp = Sub(w, new[] { ax[0] * along, ax[1] * along, ax[2] * along });
                    if (Math.Sqrt(Dot(perp, perp)) > 5e-5) continue;
                    if (q[6] < 0.02 && q[6] > bestR) { bestR = q[6]; best = f; }
                }
                else if (kind == "plane" && s.IsPlane())
                {
                    var q = (double[])s.PlaneParams; // normal, root point (part space)
                    var n = Unit(Xf(t, new[] { q[0], q[1], q[2] }, true)); var o = Xf(t, new[] { q[3], q[4], q[5] }, false);
                    if (f.FaceInSurfaceSense()) n = new[] { -n[0], -n[1], -n[2] };
                    if (Dot(n, d) < 1 - 1e-6) continue;
                    if (Math.Abs(Dot(Sub(p, o), n)) > 1e-5) continue;
                    var bx = (double[])f.GetBox(); // part space
                    // A248: all 8 corners (a part turned inside its kit turns its box too; two corners are not enough)
                    var lo = new[] { 1e9, 1e9, 1e9 }; var hi = new[] { -1e9, -1e9, -1e9 };
                    for (int m = 0; m < 8; m++)
                    {
                        var cc = Xf(t, new[] { bx[(m & 1) == 0 ? 0 : 3], bx[(m & 2) == 0 ? 1 : 4], bx[(m & 4) == 0 ? 2 : 5] }, false);
                        for (int i = 0; i < 3; i++) { lo[i] = Math.Min(lo[i], cc[i]); hi[i] = Math.Max(hi[i], cc[i]); }
                    }
                    bool inside = true; for (int i = 0; i < 3; i++) if (p[i] < lo[i] - 1e-5 || p[i] > hi[i] + 1e-5) inside = false;
                    if (inside) return f;
                }
            }
        return best;
    }

    static int Errs(ModelDoc2 doc, List<string> names)
    {
        object ff, cc, ww; doc.Extension.GetWhatsWrong(out ff, out cc, out ww);
        var ef = ff as object[] ?? new object[0]; var wf = ww as bool[]; int n = 0;
        for (int i = 0; i < ef.Length; i++) if (!(wf != null && i < wf.Length && wf[i])) { n++; try { names.Add(((Feature)ef[i]).Name); } catch { } }
        return n;
    }

    static int Main(string[] a)
    {
        var args = a.ToList(); bool co = args.Remove("--checked-out");
        var flos = new List<string>(); int fi;   // A248: --float may be given several times
        while ((fi = args.IndexOf("--float")) >= 0) { flos.Add(args[fi + 1]); args.RemoveRange(fi, 2); }
        // A248: mates may also come from a file, one per line (@file)
        args = args.SelectMany(x => x.StartsWith("@") ? File.ReadAllLines(x.Substring(1)).Where(l => l.Trim().Length > 0) : new[] { x }).ToList();
        if (args.Count < 2) { Console.Error.WriteLine("Usage: SwMate <asm> [--checked-out] [--float <comp>] <mate>..."); return 2; }
        string file = Path.GetFullPath(args[0]);
        if (file.StartsWith(@"M:\", StringComparison.OrdinalIgnoreCase) || file.IndexOf("Dropbox", StringComparison.OrdinalIgnoreCase) >= 0 || file.IndexOf(@"\.pdm", StringComparison.OrdinalIgnoreCase) >= 0) { Console.Error.WriteLine("REFUSED"); return 2; }
        bool vault = file.StartsWith(@"P:\", StringComparison.OrdinalIgnoreCase);
        if (vault && (!co || (File.GetAttributes(file) & FileAttributes.ReadOnly) != 0)) { Console.Error.WriteLine("REFUSED: a vault file only with --checked-out and when writable"); return 2; }
        if (!vault && !file.StartsWith(@"C:\PDM-work\", StringComparison.OrdinalIgnoreCase)) { Console.Error.WriteLine("REFUSED: only P:\\ (checked out) or C:\\PDM-work copies"); return 2; }
        var sw = (ISldWorks)Activator.CreateInstance(Type.GetTypeFromProgID("SldWorks.Application.34"));
        if (!sw.RevisionNumber().StartsWith("34.")) { Console.Error.WriteLine("Not SOLIDWORKS 2026"); return 2; }
        int e = 0, w = 0;
        var doc = sw.OpenDoc6(file, (int)swDocumentTypes_e.swDocASSEMBLY, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref e, ref w);
        if (doc == null) { Console.WriteLine("FAILED\topen " + e); return 3; }
        int rc = 0;
        try
        {
            var asm = (AssemblyDoc)doc; asm.ResolveAllLightWeightComponents(false); doc.ForceRebuild3(false);
            var pre = new List<string>(); Errs(doc, pre);
            Console.WriteLine("PRE-EXISTING\t" + pre.Count + " errors\t" + string.Join(", ", pre));
            var comps = ((object[])asm.GetComponents(false) ?? new object[0]).Cast<Component2>().ToDictionary(c => c.Name2, StringComparer.OrdinalIgnoreCase);
            var fcs = new List<Tuple<Component2, double[]>>();
            foreach (var flo in flos)
            {
                Component2 fc;
                if (!comps.TryGetValue(flo, out fc)) { Console.WriteLine("FAILED\tno " + flo); return 3; }
                fcs.Add(Tuple.Create(fc, (double[])fc.Transform2.ArrayData));
                if (fc.IsFixed()) { doc.ClearSelection2(true); fc.Select4(false, null, false); asm.UnfixComponent(); doc.ClearSelection2(true); }
                Console.WriteLine("FLOATED\t" + flo + "\tfixed now " + fc.IsFixed());
            }
            int ok = 0, n = 0;
            foreach (var m in args.Skip(1))
            {
                n++; var p = m.Split(';');
                // A248: "<kit>/*" = any part directly under that subassembly whose face matches (first found)
                Func<string, string, string, string, Face2> pick = (nm, kind, pt, dir) =>
                {
                    Component2 c;
                    if (!nm.EndsWith("/*")) return comps.TryGetValue(nm, out c) ? Find(c, kind, V(pt), V(dir)) : null;
                    var pfx = nm.Substring(0, nm.Length - 1);
                    foreach (var kv in comps) if (kv.Key.StartsWith(pfx, StringComparison.OrdinalIgnoreCase) && kv.Key.IndexOf('/', pfx.Length) < 0) { var f = Find(kv.Value, kind, V(pt), V(dir)); if (f != null) return f; }
                    return null;
                };
                var fa = pick(p[1], p[2], p[3], p[4]); var fb = pick(p[5], p[6], p[7], p[8]);
                if (fa == null || fb == null) { Console.WriteLine("MATE " + n + "\tFAILED face " + (fa == null ? p[1] : p[5])); continue; }
                doc.ClearSelection2(true);
                bool s1 = ((Entity)fa).Select4(true, null), s2 = ((Entity)fb).Select4(true, null);
                int type = p[0] == "concentric" ? (int)swMateType_e.swMateCONCENTRIC : (int)swMateType_e.swMateCOINCIDENT;
                int er;
                var mf = asm.AddMate5(type, (int)swMateAlign_e.swMateAlignCLOSEST, false, 0, 0, 0, 0, 0, 0, 0, 0, false, false, 0, out er) as Feature;
                doc.ClearSelection2(true);
                Console.WriteLine("MATE " + n + "\t" + p[0] + "\t" + p[1] + " | " + p[5] + "\tselected " + s1 + "/" + s2 + "\t" + (mf != null ? mf.Name + " error " + er : "NOT ADDED error " + er));
                if (mf != null && er == (int)swAddMateError_e.swAddMateError_NoError) ok++;
            }
            doc.ForceRebuild3(false);
            var now = new List<string>(); Errs(doc, now); var fresh = now.Where(x => !pre.Contains(x)).ToList();
            double moved = 0;
            foreach (var t in fcs) { var aft = (double[])t.Item1.Transform2.ArrayData; double m1 = 0; for (int i = 0; i < 12; i++) m1 = Math.Max(m1, Math.Abs(aft[i] - t.Item2[i]) * (i >= 9 ? 1000 : 1)); if (m1 > 0.001) Console.WriteLine("  MOVED\t" + t.Item1.Name2 + "\t" + m1.ToString("0.####", Inv)); moved = Math.Max(moved, m1); }
            Console.WriteLine("RESULT\tmates " + ok + "/" + n + "\tnew errors " + fresh.Count + " " + string.Join(", ", fresh) + "\tfloated parts " + fcs.Count + ", most moved " + moved.ToString("0.####", Inv) + " mm/rot");
            if (ok != n || fresh.Count > 0 || moved > 0.001) { rc = 1; Console.WriteLine("NOT SAVED"); }
            else { int se = 0, swn = 0; bool sv = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref se, ref swn); Console.WriteLine(sv ? "SAVED\t" + file : "SAVE FAILED\t" + se); if (!sv) rc = 1; }
        }
        catch (Exception ex) { Console.WriteLine("FAILED\t" + ex.Message); rc = 3; }
        finally { sw.CloseDoc(doc.GetTitle()); }
        return rc;
    }
}
