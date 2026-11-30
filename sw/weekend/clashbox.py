r"""Read-only: every NOT-allowed clash of a plain run (stepkit's own placement and allow-list), with both bodies' boxes and the
overlap's box and size, so the cause can be read off. Same bodies as stepkit.check (positions.txt placement).
Usage: python clashbox.py <run folder> [min mm3]"""
import sys
sys.path.insert(0, r'C:\code\apex')
from stepkit import clash, occ
from stepkit.model import Screen
from stepkit.runs import Run
from OCP.BRepAlgoAPI import BRepAlgoAPI_Common
from OCP.Bnd import Bnd_Box
from OCP.BRepBndLib import BRepBndLib


def fb(b): return 'X %.1f..%.1f Y %.1f..%.1f Z %.1f..%.1f' % b


def box(s):
    b = Bnd_Box(); BRepBndLib.Add_s(s, b, False); p, q = b.CornerMin(), b.CornerMax()
    return (p.X(), q.X(), p.Y(), q.Y(), p.Z(), q.Z())


run = Run(sys.argv[1]); mn = float(sys.argv[2]) if len(sys.argv) > 2 else 1.0
s = Screen(run)
rules = clash.load_allow(None)
res = clash.find(s)
for a, b, v in sorted(res['hits'], key=lambda h: -(h[2] or 0)):
    if v is None or v < mn or clash.allowed(rules, a[0], b[0], v): continue
    c = BRepAlgoAPI_Common(a[2], b[2]).Shape()
    ba, bb, bc = box(a[2]), box(b[2]), box(c)
    print('%.1f mm3  %s#%d  vs  %s#%d' % (v, a[0].path, a[1], b[0].path, b[1]))
    print('     A %s\n     B %s\n     overlap %s  (size %.1f x %.1f x %.1f)' % (fb(ba), fb(bb), fb(bc), bc[1] - bc[0], bc[3] - bc[2], bc[5] - bc[4]))
