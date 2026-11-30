r"""A248 (3): from plan.tsv (plan248.py) write, for one screen,
  list  : the addfixed list (kit file, configuration, rotation, origin; STA axes = top axes, checked identity)
  mates : after addfixed, with the ADDED lines it printed: per kit 4 concentrics (each anchor axis to the host plate's hole
          on that axis) and 1 coincident (the anchors' bearing face at the kit origin to the plate face there), for SwMate.
Usage: python -I mates248.py list  <plan.tsv> <LS> <out.tsv>
       python -I mates248.py mates <plan.tsv> <LS> <addfixed output.txt> <out mates.txt> <out floats.txt>
"""
import sys
import numpy as np

KIT = r'P:\APEX\GNRIC\MDL-ANCHOR-GNRIC.SLDASM'
import os
KIT = os.environ.get('KIT248', KIT)   # rehearsal: the copy's kit
OFF = {'ROOF_260X260_M12x125': (110, 110), 'FLOOR_200X200_M12x185': (60, 60), 'ROOF_260X340_M12x125': (110, 152),
       'BEAM_200X400_M12x125': (70, 170), 'BEAM_2A_M12x125': (0, 170)}
SIDES = {'BEAM_2A_M12x125': (1,)}       # A250 (30 Nov clean-up): the 2-anchor kit has its anchors at (0, 0, +-170) (SwGrout kit2a)
mode, plan, ls = sys.argv[1], sys.argv[2], sys.argv[3]
rows = [l.rstrip('\n').split('\t') for l in open(plan) if l.startswith(ls + '\t')]


def f3(v): return ','.join('%.4f' % x for x in v)


if mode == 'list':
    with open(sys.argv[4], 'w') as o:
        for r in rows: o.write('\t'.join([KIT, r[4].strip('<>'), r[5], r[6]]) + '\n')
    print(len(rows), 'kits listed for', ls)
    sys.exit(0)

added = [l.split('\t')[1] for l in open(sys.argv[4], encoding='utf-8', errors='replace') if l.startswith('ADDED\t')]
if len(added) != len(rows): print('FAILED: %d kits added, %d planned' % (len(added), len(rows))); sys.exit(1)
mates, floats = [], []
for r, kit in zip(rows, added):
    cfg = r[4].strip('<>'); a = [float(x) for x in r[5].split()]; o = np.array([float(x) for x in r[6].split()])
    M = np.array(a).reshape(3, 3)            # rows = images of the kit's X, Y, Z axes
    host = r[1].split('/', 1)[1]             # path below the STA
    ox, oz = OFF[cfg]
    y = M[1]; up = y / np.linalg.norm(y)
    pts = [o + sx * ox * M[0] + sz * oz * M[2] for sx in SIDES.get(cfg, (1, -1)) for sz in (1, -1)]
    for p in pts:
        q = p + 30 * up                        # any point on the axis
        mates.append('concentric;%s/*;cyl;%s;%s;%s;cyl;%s;%s' % (kit, f3(q), f3(up), host, f3(q), f3(up)))
    p0 = pts[0]; c = np.mean(pts, axis=0); inward = (c - p0) / np.linalg.norm(c - p0)
    # as on B-06's bracket (A245): the anchor's bearing face 10 mm off its axis, the plate face 30 mm in, both in the kit's y=0 plane
    mates.append('coincident;%s/*;plane;%s;%s;%s;plane;%s;%s' % (kit, f3(p0 + 10 * inward), f3(-up), host, f3(p0 + 30 * inward), f3(up)))
    floats.append(kit)
open(sys.argv[5], 'w').write('\n'.join(mates) + '\n')
open(sys.argv[6], 'w').write('\n'.join(floats) + '\n')
print(len(floats), 'kits,', len(mates), 'mates for', ls)
