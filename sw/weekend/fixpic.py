r"""04 fix list pictures (A254 ask, 30 Nov 2026), read-only from a plain STEP: every leaf part whose box meets the box around
<centre> (half sizes, mm, STEP axes) is meshed and drawn from two views. Parts whose path contains one of the --hl names are
coloured (one colour each, labelled in the legend); every overlap between two highlighted parts is drawn bright red.
Usage: python fixpic.py <step> <out.png> <cx,cy,cz> <hx,hy,hz> "<title>" --hl <path substring>=<label> ... [--views el,az;el,az]"""
import sys
sys.path.insert(0, r'C:\code\apex')
import numpy as np
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Patch
from mpl_toolkits.mplot3d.art3d import Poly3DCollection
from stepkit import occ
from OCP.BRepMesh import BRepMesh_IncrementalMesh
from OCP.TopExp import TopExp_Explorer
from OCP.TopAbs import TopAbs_FACE
from OCP.TopoDS import TopoDS
from OCP.BRep import BRep_Tool
from OCP.TopLoc import TopLoc_Location
from OCP.BRepBuilderAPI import BRepBuilderAPI_Transform
from OCP.BRepAlgoAPI import BRepAlgoAPI_Common
from OCP.GProp import GProp_GProps
from OCP.BRepGProp import BRepGProp

a = sys.argv[1:]
step, out = a[0], a[1]
auto = a[2] == 'auto'; c = None if auto else np.array([float(v) for v in a[2].split(',')]); h = np.array([float(v) for v in a[3].split(',')]); title = a[4]
hl, views, boxes = [], [(25, -60), (0, 0)], []   # --box x0,y0,z0,x1,y1,z1 (STEP axes): a proposed part, drawn red
i = 5
while i < len(a):
    if a[i] == '--hl': k, lab = a[i + 1].split('=', 1); hl.append((k.upper(), lab)); i += 2
    elif a[i] == '--box': boxes.append([float(v) for v in a[i + 1].split(',')]); i += 2
    elif a[i] == '--views': views = [tuple(float(x) for x in v.split(',')) for v in a[i + 1].split(';')]; i += 2
    else: i += 1
COLS = ['#1f77b4', '#2ca02c', '#ff7f0e', '#9467bd', '#8c564b', '#e377c2', '#17becf', '#bcbd22']
PERM = [0, 2, 1]   # STEP y is up: plot (x, z, y)
root, doc, _ = occ.read_tree(step)
if auto:   # centre on the first highlighted part's box, padded by h
    for n0 in (n for n in __import__('itertools').chain([root]) for n in []): pass
    def _lv(n):
        if n.shape is not None and not n.children: yield n
        for ch in n.children: yield from _lv(ch)
    n0 = next(n for n in _lv(root) if hl[0][0] in '/'.join(n.names).upper())
    bb = occ.bbox(BRepBuilderAPI_Transform(n0.shape, n0.trsf, True).Shape(), optimal=False)
    c = np.array([(bb[0] + bb[3]) / 2, (bb[1] + bb[4]) / 2, (bb[2] + bb[5]) / 2]); h = np.array([(bb[3] - bb[0]) / 2, (bb[4] - bb[1]) / 2, (bb[5] - bb[2]) / 2]) + h
    print('auto box', np.round(c, 1), np.round(h, 1))
lo, hi = c - h, c + h
tris, hs = [], []


def leaves(n):
    if n.shape is not None and not n.children: yield n
    for ch in n.children: yield from leaves(ch)


def mesh(s, col, defl=0.5):
    BRepMesh_IncrementalMesh(s, defl, False, 0.3, True)
    ex = TopExp_Explorer(s, TopAbs_FACE)
    while ex.More():
        f = TopoDS.Face(ex.Current()); loc = TopLoc_Location(); t = BRep_Tool.Triangulation_s(f, loc)
        if t is not None:
            tr = loc.Transformation()
            P = np.array([[q.X(), q.Y(), q.Z()] for q in [t.Node(j).Transformed(tr) for j in range(1, t.NbNodes() + 1)]])
            for j in range(1, t.NbTriangles() + 1):
                x, y, z = t.Triangle(j).Get(); tri = P[[x - 1, y - 1, z - 1]]
                if np.all(tri.max(0) >= lo) and np.all(tri.min(0) <= hi): tris.append((tri[:, PERM], col))
        ex.Next()


for n in leaves(root):
    s = BRepBuilderAPI_Transform(n.shape, n.trsf, True).Shape()
    bb = occ.bbox(s, optimal=False)
    if bb is None: continue
    x0, y0, z0, x1, y1, z1 = bb
    if x1 < lo[0] or x0 > hi[0] or y1 < lo[1] or y0 > hi[1] or z1 < lo[2] or z0 > hi[2]: continue
    path = '/'.join(n.names).upper()
    k = next((j for j, (key, lab) in enumerate(hl) if key in path), None)
    col = COLS[k % len(COLS)] if k is not None else ('#555555' if n.names[-1].upper().startswith('FAST') else '#d0d0d0')
    if k is not None: hs.append((k, s))
    mesh(s, col)
nred = 0
for ia in range(len(hs)):
    for ib in range(ia + 1, len(hs)):
        if hs[ia][0] == hs[ib][0]: continue
        for sa in occ.solids(hs[ia][1]):          # solid by solid: a compound against a compound can come back empty
            for sb in occ.solids(hs[ib][1]):
                cm = BRepAlgoAPI_Common(sa, sb).Shape(); g = GProp_GProps(); BRepGProp.VolumeProperties_s(cm, g)
                if g.Mass() < 1: continue
                nred += 1; print('OVERLAP', hl[hs[ia][0]][1], '|', hl[hs[ib][0]][1], round(g.Mass(), 1), 'mm3')
                mesh(cm, '#ff0000', 0.2)
from OCP.BRepPrimAPI import BRepPrimAPI_MakeBox
from OCP.gp import gp_Pnt
for bx in boxes: mesh(BRepPrimAPI_MakeBox(gp_Pnt(*bx[:3]), gp_Pnt(*bx[3:])).Shape(), '#ff0000', 1.0)
print(len(tris), 'triangles,', nred, 'overlaps drawn')
fig = plt.figure(figsize=(7 * len(views), 7))
L = np.array([0.4, -0.6, 0.7]); L = L / np.linalg.norm(L)
for v, (el, az) in enumerate(views):
    ax = fig.add_subplot(1, len(views), v + 1, projection='3d'); ax.computed_zorder = False
    fc = []
    for t, cc in tris:
        nrm = np.cross(t[1] - t[0], t[2] - t[0]); nn = np.linalg.norm(nrm); k2 = abs(nrm @ L) / nn if nn > 0 else 1
        rgb = np.array(matplotlib.colors.to_rgb(cc)); fc.append(tuple(np.clip(rgb * (0.45 + 0.55 * k2), 0, 1)) + (1.0,))
    base = [j for j, (t, cc) in enumerate(tris) if cc != '#ff0000']; red = [j for j, (t, cc) in enumerate(tris) if cc == '#ff0000']
    ax.add_collection3d(Poly3DCollection([tris[j][0] for j in base], facecolors=[fc[j] for j in base], edgecolors='none', alpha=0.5))
    if red: ax.add_collection3d(Poly3DCollection([tris[j][0] for j in red], facecolors='#ff0000', edgecolors='#aa0000', linewidths=0.2))
    cp, hp = c[PERM], h[PERM]
    ax.set_xlim(cp[0] - hp[0], cp[0] + hp[0]); ax.set_ylim(cp[1] - hp[1], cp[1] + hp[1]); ax.set_zlim(cp[2] - hp[2], cp[2] + hp[2])
    ax.set_box_aspect(hp); ax.view_init(el, az); ax.set_axis_off()
    ax.set_title('view %d (elev %g, az %g)' % (v + 1, el, az))
handles = [Patch(color=COLS[j % len(COLS)], label=lab) for j, (k, lab) in enumerate(hl)] + [Patch(color='#ff0000', label='proposed new member' if boxes else 'overlap')]
fig.legend(handles=handles, loc='lower center', ncol=min(5, len(handles)))
fig.suptitle(title)
plt.tight_layout(rect=(0, 0.06, 1, 0.96)); plt.savefig(out, dpi=100); print('saved', out)
