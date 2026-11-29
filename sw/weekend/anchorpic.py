r"""Picture of one joint from a STEP (A235 rehearsal, 29 Nov 2026): every leaf part whose box meets a box around <centre>
(half sizes hx hy hz, mm, STEP axes) is meshed and drawn shaded from two views. Colours by part name: rail (BRA) red,
seat (MSP) blue, fasteners (FAST) dark grey, everything else light grey. Read-only.
Clash variant: every washer (WSH) in the box that overlaps a non-fastener part has the overlap drawn bright red.
Usage: python -I clashpic.py <step> <out.png> <cx,cy,cz> <hx,hy,hz> [title]"""
import sys
sys.path.insert(0, r'C:\code\apex')
import numpy as np
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
from mpl_toolkits.mplot3d.art3d import Poly3DCollection
from stepkit import occ
from OCP.BRepMesh import BRepMesh_IncrementalMesh
from OCP.TopExp import TopExp_Explorer
from OCP.TopAbs import TopAbs_FACE
from OCP.TopoDS import TopoDS
from OCP.BRep import BRep_Tool
from OCP.TopLoc import TopLoc_Location
from OCP.BRepBuilderAPI import BRepBuilderAPI_Transform
from OCP.Bnd import Bnd_Box
from OCP.BRepBndLib import BRepBndLib

step, out = sys.argv[1], sys.argv[2]
c = np.array([float(v) for v in sys.argv[3].split(',')]); h = np.array([float(v) for v in sys.argv[4].split(',')])
title = sys.argv[5] if len(sys.argv) > 5 else ''
PERM = [0, 2, 1]  # STEP y is up in the STA axes: plot (x, z, y)
root, doc, _ = occ.read_tree(step)
tris = []
shapes = []
def leaves(n):
    if n.shape is not None and not n.children: yield n
    for ch in n.children: yield from leaves(ch)
for n in leaves(root):
    s = BRepBuilderAPI_Transform(n.shape, n.trsf, True).Shape()
    bb = occ.bbox(s, optimal=False)
    if bb is None: continue
    x0, y0, z0, x1, y1, z1 = bb
    lo, hi = c - h, c + h
    if x1 < lo[0] or x0 > hi[0] or y1 < lo[1] or y0 > hi[1] or z1 < lo[2] or z0 > hi[2]: continue
    nm = '/'.join(n.names).upper(); leaf = n.names[-1].upper() if n.names else ''
    col = '#d62728' if 'BRA-01' in leaf else '#1f77b4' if 'MSP-01' in leaf else '#444444' if leaf.startswith('FAST') else '#cfcfcf'
    if 'MSP-01' in leaf: col = '#9ecae1'
    if leaf.startswith('FAST-WSH'): col = '#ffbf00'
    shapes.append((leaf, s))
    BRepMesh_IncrementalMesh(s, 0.5, False, 0.3, True)
    ex = TopExp_Explorer(s, TopAbs_FACE)
    while ex.More():
        f = TopoDS.Face(ex.Current()); loc = TopLoc_Location()
        t = BRep_Tool.Triangulation_s(f, loc)
        if t is not None:
            tr = loc.Transformation()
            P = [t.Node(i).Transformed(tr) for i in range(1, t.NbNodes() + 1)]
            P = np.array([[p.X(), p.Y(), p.Z()] for p in P])
            for i in range(1, t.NbTriangles() + 1):
                a, b2, c2 = t.Triangle(i).Get()
                tri = P[[a - 1, b2 - 1, c2 - 1]]
                if np.all(tri.max(0) >= lo) and np.all(tri.min(0) <= hi): tris.append((tri[:, PERM], col))
        ex.Next()
from OCP.BRepAlgoAPI import BRepAlgoAPI_Common
from OCP.GProp import GProp_GProps
from OCP.BRepGProp import BRepGProp
for la, sa in shapes:
    if not la.startswith('FAST-WSH'): continue
    for lb, sb in shapes:
        if lb.startswith('FAST'): continue
        cm = BRepAlgoAPI_Common(sa, sb).Shape(); g = GProp_GProps(); BRepGProp.VolumeProperties_s(cm, g)
        if g.Mass() < 1: continue
        print('CLASH', la, lb, round(g.Mass(), 1), 'mm3')
        BRepMesh_IncrementalMesh(cm, 0.2, False, 0.2, True)
        ex = TopExp_Explorer(cm, TopAbs_FACE)
        while ex.More():
            f = TopoDS.Face(ex.Current()); loc = TopLoc_Location(); t = BRep_Tool.Triangulation_s(f, loc)
            if t is not None:
                tr = loc.Transformation(); P = np.array([[q.X(), q.Y(), q.Z()] for q in [t.Node(i).Transformed(tr) for i in range(1, t.NbNodes() + 1)]])
                for i in range(1, t.NbTriangles() + 1):
                    a, b2, c2 = t.Triangle(i).Get(); tris.append((P[[a - 1, b2 - 1, c2 - 1]][:, PERM], '#ff0000'))
            ex.Next()
print(len(tris), 'triangles')
fig = plt.figure(figsize=(14, 7))
for k, (el, az, lab) in enumerate([(-90, -90, 'looking UP at the plate (from below)'), (-20, -60, 'iso from below')]):
    ax = fig.add_subplot(1, 2, k + 1, projection='3d')
    L = np.array([0.4, -0.6, 0.7]); L = L / np.linalg.norm(L); fc = []
    for t, cc in tris:
        nrm = np.cross(t[1] - t[0], t[2] - t[0]); nn = np.linalg.norm(nrm); k2 = abs(nrm @ L) / nn if nn > 0 else 1
        rgb = np.array(matplotlib.colors.to_rgb(cc)); fc.append(tuple(np.clip(rgb * (0.45 + 0.55 * k2), 0, 1)) + (1.0,))
    ax.computed_zorder = False
    base = [i for i, (t, cc) in enumerate(tris) if cc != '#ff0000']; red = [i for i, (t, cc) in enumerate(tris) if cc == '#ff0000']
    ax.add_collection3d(Poly3DCollection([tris[i][0] for i in base], facecolors=[fc[i] for i in base], edgecolors='none', alpha=0.55))
    if red: ax.add_collection3d(Poly3DCollection([tris[i][0] for i in red], facecolors='#ff0000', edgecolors='#aa0000', linewidths=0.2))
    cp, hp = c[PERM], h[PERM]
    ax.set_xlim(cp[0] - hp[0], cp[0] + hp[0]); ax.set_ylim(cp[1] - hp[1], cp[1] + hp[1]); ax.set_zlim(cp[2] - hp[2], cp[2] + hp[2])
    ax.set_box_aspect(hp); ax.view_init(el, az); ax.set_title(lab); ax.set_axis_off()
fig.suptitle(title + '   (plate PLATE ONLY blue-grey, anchors dark, any overlap with a washer RED)')
plt.tight_layout(); plt.savefig(out, dpi=110); print('saved', out)
