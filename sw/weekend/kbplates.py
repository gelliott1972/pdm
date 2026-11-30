r"""A249 question (read-only, no SOLIDWORKS): the 04 K-beam landing plates in a plain STEP: size, thickness, holes, where.
Usage: python kbplates.py <STR.STEP>"""
import sys, collections
sys.path.insert(0, r'C:\code\apex')
from stepkit import occ
from OCP.BRepBuilderAPI import BRepBuilderAPI_Transform
from OCP.TopExp import TopExp_Explorer
from OCP.TopAbs import TopAbs_FACE
from OCP.TopoDS import TopoDS
from OCP.BRepAdaptor import BRepAdaptor_Surface
from OCP.GeomAbs import GeomAbs_Cylinder
from OCP.BRepBndLib import BRepBndLib
from OCP.Bnd import Bnd_OBB

root, doc, _ = occ.read_tree(sys.argv[1])
KEYS = ('08X04-PLP-02', '08X04-PLP-05', '08X04-BKP-06', '08X04-BKP-07', 'GNRIC-PLP_FP-400')


def leaves(n):
    if n.shape is not None and not n.children: yield n
    for ch in n.children: yield from leaves(ch)


summary = collections.Counter()
for n in leaves(root):
    nm = '/'.join(n.names)
    leaf = n.names[-1].upper()
    if not any(k in leaf for k in KEYS): continue
    s = BRepBuilderAPI_Transform(n.shape, n.trsf, True).Shape()
    obb = Bnd_OBB(); BRepBndLib.AddOBB_s(s, obb, True, True, False)
    dims = sorted(round(2 * x, 1) for x in (obb.XHSize(), obb.YHSize(), obb.ZHSize()))
    c = obb.Center()
    holes = collections.Counter(); seen = set()
    ex = TopExp_Explorer(s, TopAbs_FACE)
    while ex.More():
        a = BRepAdaptor_Surface(TopoDS.Face(ex.Current()))
        if a.GetType() == GeomAbs_Cylinder:
            cy = a.Cylinder(); p = cy.Location(); r = round(cy.Radius(), 2)
            k = (round(p.X()), round(p.Y()), round(p.Z()), r)
            if r < 15 and k not in seen: seen.add(k); holes[2 * r] += 1
        ex.Next()
    summary[(n.names[-1].split('_')[0], tuple(dims), tuple(sorted(holes.items())))] += 1
    print('%-80s %s holes %s centre (%.0f, %.0f, %.0f)' % (nm[-80:], dims, dict(holes), c.X(), c.Y(), c.Z()))
print('\nSUMMARY (part, size, holes dia: count) x instances')
for k, v in sorted(summary.items()): print(' ', k, 'x', v)
