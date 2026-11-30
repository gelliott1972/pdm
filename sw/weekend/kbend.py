r"""Read-only: the K-beam RH-end plate 08X04-PLP-01 (largest X inside <s>04-KBA-02) against the K-beam weldment <s>04-KBP-01,
from a plain STR.STEP: boxes, every KBP-01 solid that overlaps the plate, and the overlap volume and box.
Usage: python kbend.py <STR.STEP>"""
import sys, re
sys.path.insert(0, r'C:\code\apex')
from stepkit import occ
from OCP.BRepBuilderAPI import BRepBuilderAPI_Transform
from OCP.BRepBndLib import BRepBndLib
from OCP.Bnd import Bnd_Box
from OCP.BRepAlgoAPI import BRepAlgoAPI_Common
from OCP.GProp import GProp_GProps
from OCP.BRepGProp import BRepGProp
from OCP.TopExp import TopExp_Explorer
from OCP.TopAbs import TopAbs_SOLID
from OCP.TopoDS import TopoDS

root, doc, _ = occ.read_tree(sys.argv[1])


def leaves(n):
    if n.shape is not None and not n.children: yield n
    for c in n.children: yield from leaves(c)


def box(s):
    b = Bnd_Box(); BRepBndLib.Add_s(s, b, False); p, q = b.CornerMin(), b.CornerMax()
    return (p.X(), p.Y(), p.Z(), q.X(), q.Y(), q.Z())


def fmt(b): return 'X %.1f..%.1f Y %.1f..%.1f Z %.1f..%.1f' % (b[0], b[3], b[1], b[4], b[2], b[5])


def vol(s):
    g = GProp_GProps(); BRepGProp.VolumeProperties_s(s, g); return g.Mass()


plates, kbp = [], []
for n in leaves(root):
    path = '/'.join(n.names); leaf = n.names[-1].upper()
    if (sys.argv[2] if len(sys.argv) > 2 else 'KBA-02') not in path.upper(): continue
    s = BRepBuilderAPI_Transform(n.shape, n.trsf, True).Shape()
    if leaf.startswith('08X04-PLP-01'): plates.append((path, s))
    if re.search(r'04-KBP-0[0-9]', leaf): kbp.append((path, s))
print('PLP-01 in KBA-02:', len(plates), ' KBP-01:', len(kbp))
for path, s in plates:
    b = box(s); print('PLATE', path[-60:], fmt(b), 'vol %.0f' % vol(s))
for kpath, k in kbp:
    print('KBP-01', kpath[-60:], fmt(box(k)))
    ex = TopExp_Explorer(k, TopAbs_SOLID); i = 0
    while ex.More():
        so = TopoDS.Solid(ex.Current()); i += 1
        for path, s in plates:
            c = BRepAlgoAPI_Common(so, s).Shape(); v = vol(c)
            if v > 1: print('  OVERLAP solid %d (%s, vol %.0f) with %s: %.0f mm3, overlap %s' % (i, fmt(box(so)), vol(so), path.split('/')[-1], v, fmt(box(c))))
        ex.Next()
    print('  solids', i)
