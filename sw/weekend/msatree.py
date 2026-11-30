r"""Read-only: the STEP tree under each 08BXX-MSA-01 instance in a plain STR.STEP: leaf names, solid count, bounding box.
Usage: python msatree.py <STR.STEP>"""
import sys
sys.path.insert(0, r'C:\code\apex')
from stepkit import occ
from OCP.BRepBuilderAPI import BRepBuilderAPI_Transform
from OCP.BRepBndLib import BRepBndLib
from OCP.Bnd import Bnd_Box
from OCP.TopExp import TopExp_Explorer
from OCP.TopAbs import TopAbs_SOLID, TopAbs_FACE

root, doc, _ = occ.read_tree(sys.argv[1])


def walk(n, depth, inside):
    nm = n.names[-1] if n.names else '?'
    here = inside or '08BXX-MSA-01' in nm.upper()
    if here:
        line = '  ' * depth + nm
        if n.shape is not None:
            s = BRepBuilderAPI_Transform(n.shape, n.trsf, True).Shape()
            b = Bnd_Box(); BRepBndLib.Add_s(s, b)
            p0, p1 = b.CornerMin(), b.CornerMax(); x0, y0, z0, x1, y1, z1 = p0.X(), p0.Y(), p0.Z(), p1.X(), p1.Y(), p1.Z()
            ns = 0; ex = TopExp_Explorer(s, TopAbs_SOLID)
            while ex.More(): ns += 1; ex.Next()
            nf = 0; ex = TopExp_Explorer(s, TopAbs_FACE)
            while ex.More(): nf += 1; ex.Next()
            line += '   children %d solids %d faces %d box X %.0f..%.0f Y %.0f..%.0f Z %.0f..%.0f' % (len(n.children), ns, nf, x0, x1, y0, y1, z0, z1)
        print(line)
    for ch in n.children: walk(ch, depth + 1 if here else depth, here)


walk(root, 0, False)
