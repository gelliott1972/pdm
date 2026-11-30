r"""A256 plan (30 Nov): read-only. Every solid in a plain STEP whose box lies within <x0..x1> and y -100..100 (the K-beam
plane), with its part path, box and long axis, to compare A-04's grid-2 member with B-04's grid-4 end.
Usage: python kbend4.py <step> <x0> <x1>"""
import sys
sys.path.insert(0, r'C:\code\apex')
import numpy as np
from stepkit import occ
from OCP.BRepBuilderAPI import BRepBuilderAPI_Transform

step, x0, x1 = sys.argv[1], float(sys.argv[2]), float(sys.argv[3])
root, doc, _ = occ.read_tree(step)


def leaves(n):
    if n.shape is not None and not n.children: yield n
    for ch in n.children: yield from leaves(ch)


rows = []
for n in leaves(root):
    nm = '/'.join(n.names)
    if '/FAST-' in nm.upper() or 'DL_APEX' in nm.upper(): continue
    s = BRepBuilderAPI_Transform(n.shape, n.trsf, True).Shape()
    for so in occ.solids(s):
        bb = occ.bbox(so, optimal=False)
        if bb is None: continue
        lo, hi = np.array(bb[:3]), np.array(bb[3:])
        if hi[0] < x0 or lo[0] > x1 or hi[1] < -100 or lo[1] > 100: continue
        sz = hi - lo
        rows.append((lo[2], nm.split('/')[-2] + '/' + nm.split('/')[-1], lo, hi, sz))
for z, nm, lo, hi, sz in sorted(rows, key=lambda r: (r[2][0], r[0])):
    print('%-70s X %7.1f..%7.1f  Y %6.1f..%6.1f  Z %7.1f..%7.1f  size %s' % (nm[:70], lo[0], hi[0], lo[1], hi[1], lo[2], hi[2], np.round(sz, 1)))
