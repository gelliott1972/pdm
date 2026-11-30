r"""A256 plan (30 Nov): read-only. Z extent of one weldment body (the K-beam diagonal) in thin slices at given X, from a
plain STEP, by intersecting it with a 1 mm thick box. Picks the largest solid of the first leaf whose path has <key>.
Usage: python diagx.py <step> <key> <x1,x2,...>"""
import sys
sys.path.insert(0, r'C:\code\apex')
from stepkit import occ
from OCP.BRepBuilderAPI import BRepBuilderAPI_Transform
from OCP.BRepPrimAPI import BRepPrimAPI_MakeBox
from OCP.BRepAlgoAPI import BRepAlgoAPI_Common
from OCP.gp import gp_Pnt
from OCP.GProp import GProp_GProps
from OCP.BRepGProp import BRepGProp

step, key, xs = sys.argv[1], sys.argv[2].upper(), [float(v) for v in sys.argv[3].split(',')]
root, doc, _ = occ.read_tree(step)


def leaves(n):
    if n.shape is not None and not n.children: yield n
    for ch in n.children: yield from leaves(ch)


n0 = next(n for n in leaves(root) if key in '/'.join(n.names).upper())
s = BRepBuilderAPI_Transform(n0.shape, n0.trsf, True).Shape()


def vol(x):
    g = GProp_GProps(); BRepGProp.VolumeProperties_s(x, g); return g.Mass()


big = max(occ.solids(s), key=vol)
print('BODY', '/'.join(n0.names), [round(v, 1) for v in occ.bbox(big, optimal=False)])
for x in xs:
    cut = BRepAlgoAPI_Common(big, BRepPrimAPI_MakeBox(gp_Pnt(x - 0.5, -500, -9000), gp_Pnt(x + 0.5, 500, 9000)).Shape()).Shape()
    bb = occ.bbox(cut, optimal=True) if vol(cut) > 0.01 else None
    print('X %.1f: ' % x + ('Z %.1f .. %.1f (centre %.1f)' % (bb[2], bb[5], (bb[2] + bb[5]) / 2) if bb else 'no steel'))
