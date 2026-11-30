r"""Item 7 (A254 ask): what each end of a header tube meets. Read-only from a plain STEP: the part's box (STEP axes), then
every other leaf part whose exact distance to a thin slab at each end face (long axis = the box's longest side) is under 2 mm.
Usage: python hbwends.py <step> <path substring of the part, e.g. 08C04-HBW-01-1>"""
import sys
sys.path.insert(0, r'C:\code\apex')
import numpy as np
from stepkit import occ
from OCP.BRepBuilderAPI import BRepBuilderAPI_Transform
from OCP.BRepPrimAPI import BRepPrimAPI_MakeBox
from OCP.gp import gp_Pnt
from OCP.BRepExtrema import BRepExtrema_DistShapeShape

step, key = sys.argv[1], sys.argv[2].upper()
root, doc, _ = occ.read_tree(step)


def leaves(n):
    if n.shape is not None and not n.children: yield n
    for ch in n.children: yield from leaves(ch)


parts = []
for n in leaves(root):
    s = BRepBuilderAPI_Transform(n.shape, n.trsf, True).Shape(); bb = occ.bbox(s, optimal=False)
    if bb is not None: parts.append(('/'.join(n.names), s, np.array(bb)))
me = [p for p in parts if key in p[0].upper()]
assert me, 'no part matches ' + key
name, s0, bb = me[0]
lo, hi = bb[:3], bb[3:]; ax = int(np.argmax(hi - lo))
print('PART', name, 'box', np.round(lo, 1), np.round(hi, 1), 'long axis', 'XYZ'[ax], 'length %.1f' % (hi - lo)[ax])
for end, v in (('low end', lo[ax]), ('high end', hi[ax])):
    a, b = lo.copy() - 1, hi.copy() + 1; a[ax] = v - 0.5; b[ax] = v + 0.5
    slab = BRepPrimAPI_MakeBox(gp_Pnt(*a), gp_Pnt(*b)).Shape()
    print('==', end, '%s = %.1f' % ('XYZ'[ax], v))
    for nm, s, pb in parts:
        if nm == name: continue
        if np.any(pb[3:] < a - 3) or np.any(pb[:3] > b + 3): continue
        d = BRepExtrema_DistShapeShape(slab, s); d.Perform()
        if d.IsDone() and d.Value() < 2: print('  %.2f mm  %s' % (d.Value(), nm))
