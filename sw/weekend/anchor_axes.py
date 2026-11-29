r"""Job 3 proof (A168), 29 Nov 2026: every roof anchor (FAST-HST3-R-M12x125-A4 inside a MDL-ANCHOR-GNRIC kit) must sit on a
main hole of a new roof plate: its axis (the part's origin, on its axis) within 0.01 mm of a main-hole centre, across the
vertical. Main holes, in each plate part's own axes (mm): 08XXX-HBA-01 and 08X11-HBW-04 (+-110, +-110) about (0, 0); 08X11-DBW-01
(+-110, +-152) about (0, 509.261), x/z of the part. Also reports any anchor still at an old +-85 position.
Usage: python anchor_axes.py <xforms.txt> [<xforms.txt> ...]
"""
import sys

PLATES = {'08XXX-HBA-01.SLDPRT': (0.0, 0.0, 110, 110), '08X11-HBW-04.SLDPRT': (0.0, 0.0, 110, 110), '08X11-DBW-01.SLDPRT': (0.0, 509.261, 110, 152)}
OLD = {'08XXX-HBA-01.SLDPRT': (85, 85), '08X11-HBW-04.SLDPRT': (85, 85), '08X11-DBW-01.SLDPRT': (85, 125)}


def load(p):
    rows = []
    for l in open(p, encoding='utf-8-sig'):
        f = l.rstrip('\n').split('\t')
        if f[0] != 'COMP':
            continue
        rot, org = f[4].split('|')
        rows.append((f[1], f[2], [float(x) for x in rot.split()], [float(x) for x in org.split()]))
    return rows


def world(r, o, p):   # row-vector layout, as SwGrout xforms writes it
    return [p[0] * r[0] + p[1] * r[3] + p[2] * r[6] + o[0], p[0] * r[1] + p[1] * r[4] + p[2] * r[7] + o[1], p[0] * r[2] + p[1] * r[5] + p[2] * r[8] + o[2]]


for path in sys.argv[1:]:
    rows = load(path)
    holes, old = [], []
    for n, f, r, o in rows:
        if f in PLATES:
            cx, cz, dx, dz = PLATES[f]
            for sx in (-1, 1):
                for sz in (-1, 1):
                    holes.append((world(r, o, [cx + sx * dx, 0, cz + sz * dz]), n))
                    ox, oz = OLD[f]
                    old.append(world(r, o, [cx + sx * ox, 0, cz + sz * oz]))
    anchors = [(n, o) for n, f, r, o in rows if f == 'FAST-HST3-R-M12x125-A4.SLDPRT']
    worst, bad, atold = 0.0, [], 0
    for n, p in anchors:
        d = min(((p[0] - h[0][0]) ** 2 + (p[2] - h[0][2]) ** 2) ** 0.5 for h in holes) if holes else 1e9
        worst = max(worst, d)
        if d > 0.01:
            bad.append((n, round(d, 3)))
        if any(((p[0] - q[0]) ** 2 + (p[2] - q[2]) ** 2) ** 0.5 < 0.01 for q in old):
            atold += 1
    used = sum(1 for h in holes if any(((p[0] - h[0][0]) ** 2 + (p[2] - h[0][2]) ** 2) ** 0.5 < 0.01 for _, p in anchors))
    print('%s: %d roof anchors, %d main holes (%d with an anchor); worst %.4f mm; off >0.01 mm: %d; at an old position: %d'
          % (path, len(anchors), len(holes), used, worst, len(bad), atold))
    for b in bad[:10]:
        print('   OFF', b)
