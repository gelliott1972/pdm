r"""A32 leg check (read-only, from a plain STR.STEP): each 08X04-HBW-04 leg: length (oriented box), and the gap from its foot
to the nearest GNRIC-PLP FP-350 plate (0 = touching, i.e. welded on).
Usage: python leg04.py <STR.STEP>"""
import sys
sys.path.insert(0, r'C:\code\apex')
from stepkit import occ
from OCP.BRepBuilderAPI import BRepBuilderAPI_Transform
from OCP.BRepBndLib import BRepBndLib
from OCP.Bnd import Bnd_OBB, Bnd_Box
from OCP.BRepExtrema import BRepExtrema_DistShapeShape

root, doc, _ = occ.read_tree(sys.argv[1])


def leaves(n):
    if n.shape is not None and not n.children: yield n
    for c in n.children: yield from leaves(c)


legs, plates = [], []
for n in leaves(root):
    leaf = n.names[-1].upper()
    s = None
    if leaf.startswith('08X04-HBW-04'): legs.append((n, BRepBuilderAPI_Transform(n.shape, n.trsf, True).Shape()))
    elif leaf.startswith('GNRIC-PLP_FP-350'): plates.append((n, BRepBuilderAPI_Transform(n.shape, n.trsf, True).Shape()))
print('legs', len(legs), 'FP-350 plates', len(plates))
for n, s in legs:
    o = Bnd_OBB(); BRepBndLib.AddOBB_s(s, o, True, True, False)
    dims = sorted(round(2 * h, 2) for h in (o.XHSize(), o.YHSize(), o.ZHSize()))
    b = Bnd_Box(); BRepBndLib.Add_s(s, b, False); p, q = b.CornerMin(), b.CornerMax()
    best = None
    for m, t in plates:
        d = BRepExtrema_DistShapeShape(s, t)
        if d.IsDone() and (best is None or d.Value() < best[0]): best = (d.Value(), '/'.join(m.names))
    print('%s  size %s  box Y %.1f..%.1f  nearest FP-350 gap %.3f mm (%s)' % ('/'.join(n.names)[-70:], dims, p.Y(), q.Y(),
          best[0] if best else -1, best[1][-60:] if best else 'none'))
