// DmTables <folder-or-file> : Document Manager only (no SOLIDWORKS). Prints every table (parts lists, revision and
// general tables) stored in each drawing: one line per row. Look only; files are opened read-only.
// The licence key is read from the SW_DM_KEY environment variable and is never printed.
using System;
using System.IO;
using System.Linq;
using SolidWorks.Interop.swdocumentmgr;

static class DmTables
{
    static int Main(string[] args)
    {
        if (args.Length != 1) { Console.Error.WriteLine("Usage: DmTables <folder-or-file>"); return 2; }
        string key = Environment.GetEnvironmentVariable("SW_DM_KEY");
        if (string.IsNullOrEmpty(key)) { Console.Error.WriteLine("SW_DM_KEY is not set."); return 2; }
        var factory = (ISwDMClassFactory)new SwDMClassFactory();
        var app = factory.GetApplication(key);
        var files = File.Exists(args[0]) ? new[] { args[0] } : Directory.GetFiles(args[0], "*.SLDDRW", SearchOption.AllDirectories).Where(f => !Path.GetFileName(f).StartsWith("~")).OrderBy(f => f).ToArray();
        foreach (var f in files)
        {
            SwDmDocumentOpenError err;
            ISwDMDocument doc = null;
            try { doc = app.GetDocument(f, SwDmDocumentType.swDmDocumentDrawing, true, out err); }
            catch (Exception ex) { Console.WriteLine("FILE\t" + f + "\tERROR " + ex.Message); continue; }
            if (doc == null) { Console.WriteLine("FILE\t" + f + "\tERROR " + err); continue; }
            Console.WriteLine("FILE\t" + f);
            try
            {
                var d10 = (ISwDMDocument10)doc;
                foreach (SwDmTableType tt in Enum.GetValues(typeof(SwDmTableType)))
                {
                    string[] names = null;
                    try { names = d10.GetTableNames(tt) as string[]; } catch (Exception) { }
                    if (names == null) continue;
                    foreach (var n in names)
                    {
                        try
                        {
                            var t = (ISwDMTable5)d10.GetTable(n); string sheet = ""; try { sheet = t.Sheet == null ? "" : t.Sheet.Name; } catch (Exception) { }
                            SwDmTableError te; int rows, cols;
                            var cells = t.GetTableCellText(out te, out rows, out cols) as string[];
                            Console.WriteLine("TABLE\t" + tt + "\t" + n + "\t" + rows + "x" + cols);
                            if (cells == null) continue;
                            for (int r = 0; r < rows; r++)
                                Console.WriteLine("ROW\t" + r + "\t" + string.Join(" | ", Enumerable.Range(0, cols).Select(c => (cells[r * cols + c] ?? "").Replace("\r", " ").Replace("\n", " "))));
                        }
                        catch (Exception ex) { Console.WriteLine("TABLE\t" + tt + "\t" + n + "\tERROR " + ex.Message); }
                    }
                }
            }
            catch (Exception ex) { Console.WriteLine("  ERROR " + ex.Message); }
            finally { doc.CloseDoc(); }
        }
        return 0;
    }
}
