"""flexcheck: subassemblies whose instances differ inside (Admin 29 Nov, from stepkit on LS-08B-11).

A STEP file has one product definition per file + configuration: every instance of a subassembly gets the same inside,
so an instance whose parts sit differently (flexible, or mates solved differently) is drawn with the first one's parts.
This reads positions.txt only (no SOLIDWORKS, no STEP): for each subassembly file + configuration with more than one
instance, it compares where each child sits relative to its subassembly, instance by instance, and lists the ones that
differ from the first instance (in positions order) by more than the tolerance.

Usage: python -I flexcheck.py <positions.txt> [--tol-mm 0.01] [--tol-deg 0.01]
Exit: 0 none, 1 some differ, 2 bad input.
"""
import collections, sys


def read(path):
    comps = {}
    for line in open(path, encoding='utf-8'):
        f = line.rstrip('\n').split('\t')
        if f[0] != 'COMP' or len(f) < 5:
            continue
        rot, tr = f[4].split('|')
        r = [float(x) for x in rot.split()]
        t = [float(x) for x in tr.split()]
        comps[f[1]] = (f[2].upper(), f[3], r, t)
    return comps


def rel(parent, child):
    """The child's placement in its parent's axes (SOLIDWORKS's row convention: world = local * R + t)."""
    rp, tp = parent; rc, tc = child
    P = [rp[0:3], rp[3:6], rp[6:9]]
    C = [rc[0:3], rc[3:6], rc[6:9]]
    PT = [[P[j][i] for j in range(3)] for i in range(3)]          # inverse of a rotation = its transpose
    R = [[sum(C[i][k] * PT[k][j] for k in range(3)) for j in range(3)] for i in range(3)]
    d = [tc[i] - tp[i] for i in range(3)]
    T = [sum(d[k] * PT[k][j] for k in range(3)) for j in range(3)]
    return R, T


def angle(A, B):
    """Degrees between two rotations."""
    tr = sum(A[i][k] * B[i][k] for i in range(3) for k in range(3))
    import math
    return math.degrees(math.acos(max(-1.0, min(1.0, (tr - 1) / 2))))


def main(a):
    if not a:
        print(__doc__); return 2
    tol = float(a[a.index('--tol-mm') + 1]) if '--tol-mm' in a else 0.01
    tol_deg = float(a[a.index('--tol-deg') + 1]) if '--tol-deg' in a else 0.01
    comps = read(a[0])
    kids = collections.defaultdict(list)
    for name in comps:
        if '/' in name:
            kids[name.rsplit('/', 1)[0]].append(name)
    groups = collections.defaultdict(list)          # (file, configuration) of a subassembly -> its instances
    for p in sorted(kids):
        if p in comps:
            groups[(comps[p][0], comps[p][1])].append(p)
    bad = moved = 0
    for (f, c), insts in sorted(groups.items()):
        if len(insts) < 2:
            continue
        def inside(p):
            out = []
            for k in sorted(kids[p]):
                R, T = rel((comps[p][2], comps[p][3]), (comps[k][2], comps[k][3]))
                out.append((comps[k][0], comps[k][1], R, T, k))
            return out
        ref = inside(insts[0])
        for p in insts[1:]:
            here = inside(p)
            worst = []
            for kf, kc, R, T, k in here:
                cands = [x for x in ref if x[0] == kf and x[1] == kc]
                if not cands:
                    worst.append((float('inf'), k, 'no such part in ' + insts[0])); continue
                # the nearest same part of the first instance: how far it moved (mm) and turned (degrees)
                best = min(((max(abs(T[i] - x[3][i]) for i in range(3)), angle(R, x[2])) for x in cands), key=lambda m: (m[0] > tol, m[1] > tol_deg, m[0]))
                if best[0] > tol or best[1] > tol_deg:
                    worst.append((best[0], k, 'moved %.2f mm, turned %.1f deg%s' % (best[0], best[1], ' (turned only: matters only if the part is not round about that axis)' if best[0] <= tol else '')))
            if len(here) != len(ref):
                worst.append((float('inf'), p, '%d parts inside, %s has %d' % (len(here), insts[0], len(ref))))
            if worst:
                bad += 1
                if any(d > tol for d, _, _ in worst):
                    moved += 1
                print('DIFFERS\t%s <%s>\t%s differs from %s (the STEP shows %s\'s inside for both):' % (f, c[1:-1] if c.startswith('<') else c, p, insts[0], insts[0]))
                for d, k, why in sorted(worst, reverse=True)[:10]:
                    print('\t%s\t%s' % (k, why))
    print('FLEXCHECK\t%d subassembly instances differ inside from their file\'s first instance: %d with parts moved (> %.3f mm), %d with parts only turned (> %.3f deg)'
          % (bad, moved, tol, bad - moved, tol_deg))
    return 1 if moved else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
