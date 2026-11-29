r"""A238 on the 11s: the joint 8.2 bolt kits (fixed, top level in the STA) follow the rail holes, which moved from 199 to 198 mm
from the rail centre (bolt 32 from the post face). Writes a SwGrout movelist: every top-level FAST- part centred on an old rail
hole axis (x = rail x +-199, z = rail z, within 60 mm of the rail in y) moves 1 mm towards the rail centre.
Usage: python a234_kitmove.py <STA xforms.txt> <out.tsv> [old=199] [new=198]"""
import sys
xf, out = sys.argv[1], sys.argv[2]
OLD = float(sys.argv[3]) if len(sys.argv) > 3 else 199.0
NEW = float(sys.argv[4]) if len(sys.argv) > 4 else 198.0
comps = {}
for l in open(xf, encoding='utf-8-sig'):
    f = l.rstrip('\n').split('\t')
    if f[0] == 'COMP' and '/' not in f[1]:
        comps[f[1]] = (f[2].upper(), [float(x) for x in f[4].split('|')[1].split()])
rails = [o for fn, o in comps.values() if fn.upper() in ('08XXX-BRA-01.SLDPRT', '08X11-BRA-01.SLDPRT')]  # A245: before or after the rename
lines, kinds = [], {}
for name, (fn, o) in sorted(comps.items()):
    if not fn.startswith('FAST-'):
        continue
    for r in rails:
        for s in (-1, 1):
            if abs(o[0] - (r[0] + s * OLD)) < 0.01 and abs(o[2] - r[2]) < 0.01 and abs(o[1] - r[1]) < 60:
                lines.append('%s\t%g 0 0' % (name, -s * (OLD - NEW)))
                kinds[fn] = kinds.get(fn, 0) + 1
open(out, 'w').write('\n'.join(lines) + '\n')
print(len(rails), 'rails,', len(lines), 'fastener parts to move:', kinds)
