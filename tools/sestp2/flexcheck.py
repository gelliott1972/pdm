"""flexcheck: subassemblies whose instances differ inside (Admin 29 Nov, from stepkit on LS-08B-11).

A STEP file has one product definition per file + configuration: every instance of a subassembly gets the same inside,
so an instance whose parts sit differently (flexible, or mates solved differently) is drawn with the first one's parts.
This reads positions.txt only (no SOLIDWORKS, no STEP): for each subassembly file + configuration with more than one
instance, it compares where each child sits relative to its subassembly, instance by instance, with the first instance.

APEX-A199 (Grant 29 Nov): a fastener turned about its own bolt axis doesn't matter. "Only turned" is tight:
  - the part is a fastener (FAST-...), and its origin moved less than the tolerance (0.01 mm), and
  - its bolt axis points the same way as in the first instance (within 0.01 degrees), so the turn is purely about it.
    The bolt axis is the one own axis (X, Y or Z) that stays put in every turned instance of that fastener file in this
    screen; a file with no such single axis has no turned-only instances.
Those are counted as information only (exit 0, never a flag). Anything else that differs is a MOVE: listed, exit 1.

Usage: python -I flexcheck.py <positions.txt> [--tol-mm 0.01] [--tol-deg 0.01]
Exit: 0 no moves (turned-only fasteners may be counted), 1 moves listed, 2 bad input.
"""
import collections, math, sys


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


def mat(r):
    return [r[0:3], r[3:6], r[6:9]]


def rel(parent, child):
    """The child's placement in its parent's axes (SOLIDWORKS's row convention: world = local * R + t)."""
    P, C = mat(parent[0]), mat(child[0])
    PT = [[P[j][i] for j in range(3)] for i in range(3)]          # inverse of a rotation = its transpose
    R = [[sum(C[i][k] * PT[k][j] for k in range(3)) for j in range(3)] for i in range(3)]
    d = [child[1][i] - parent[1][i] for i in range(3)]
    T = [sum(d[k] * PT[k][j] for k in range(3)) for j in range(3)]
    return R, T


def turn(A, B):
    """The turn from placement A to placement B of the same part: (degrees, the axis in the part's own axes)."""
    BT = [[B[j][i] for j in range(3)] for i in range(3)]
    M = [[sum(A[i][k] * BT[k][j] for k in range(3)) for j in range(3)] for i in range(3)]   # v*A = (v*M)*B
    deg = math.degrees(math.acos(max(-1.0, min(1.0, (M[0][0] + M[1][1] + M[2][2] - 1) / 2))))
    ax = [M[1][2] - M[2][1], M[2][0] - M[0][2], M[0][1] - M[1][0]]
    n = math.sqrt(sum(x * x for x in ax))
    if n < 1e-9:   # 0 or 180 degrees: the axis from the diagonal
        ax = [math.sqrt(max(0.0, (M[i][i] + 1) / 2)) for i in range(3)]
        n = math.sqrt(sum(x * x for x in ax)) or 1
    return deg, [x / n for x in ax]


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

    def inside(p):
        return [(comps[k][0], comps[k][1]) + rel((comps[p][2], comps[p][3]), (comps[k][2], comps[k][3])) + (k,) for k in sorted(kids[p])]

    found = []          # (subassembly file, configuration, instance, first instance, part, part file, mm, degrees, own axis or None, note)
    for (f, c), insts in sorted(groups.items()):
        if len(insts) < 2:
            continue
        ref = inside(insts[0])
        for p in insts[1:]:
            here = inside(p)
            if len(here) != len(ref):
                found.append((f, c, p, insts[0], p, '', float('inf'), 0, None, '%d parts inside, %s has %d' % (len(here), insts[0], len(ref))))
            for kf, kc, R, T, k in here:
                cands = [x for x in ref if x[0] == kf and x[1] == kc]
                if not cands:
                    found.append((f, c, p, insts[0], k, kf, float('inf'), 0, None, 'no such part in ' + insts[0])); continue
                # the same part of the first instance nearest in position
                x = min(cands, key=lambda x: max(abs(T[i] - x[3][i]) for i in range(3)))
                mm = max(abs(T[i] - x[3][i]) for i in range(3))
                deg, ax = turn(x[2], R)
                if mm <= tol and deg <= tol_deg:
                    continue
                # the own axes (rows of the placement) that point the same way as in the first instance
                kept = frozenset(i for i in range(3) if math.degrees(math.acos(max(-1.0, min(1.0, sum(R[i][j] * x[2][i][j] for j in range(3)))))) <= tol_deg)
                found.append((f, c, p, insts[0], k, kf, mm, deg, kept, ''))

    # each fastener file's bolt axis: the one own axis that stays put in all its turned instances
    axes = {}
    for r in found:
        if r[5].startswith('FAST-') and r[6] <= tol and r[8]:
            axes[r[5]] = (axes[r[5]] & r[8]) if r[5] in axes else set(r[8])
    bolt = dict((k, next(iter(v))) for k, v in axes.items() if len(v) == 1)
    def only_turned(r):
        return r[5].startswith('FAST-') and r[6] <= tol and r[5] in bolt and r[8] is not None and bolt[r[5]] in r[8]
    moves = [r for r in found if not only_turned(r)]
    turned = [r for r in found if only_turned(r)]

    by_inst = collections.OrderedDict()
    for r in moves:
        by_inst.setdefault((r[0], r[1], r[2], r[3]), []).append(r)
    for (f, c, p, first), rs in by_inst.items():
        print('MOVED\t%s <%s>\t%s differs from %s (the STEP shows %s\'s inside for both):' % (f, c[1:-1] if c.startswith('<') else c, p, first, first))
        for r in sorted(rs, key=lambda r: -r[6])[:10]:
            print('\t%s\t%s' % (r[4], r[9] or 'moved %.2f mm, turned %.1f deg%s' % (r[6], r[7], '' if r[6] > tol else
                  ' (not purely about its bolt axis' + (' ' + 'XYZ'[bolt[r[5]]] if r[5] in bolt else ': no single bolt axis for this file') + ')')))
    t_inst = len(set((r[0], r[1], r[2]) for r in turned))
    print('INFO\tfasteners only turned about their own bolt axis (APEX-A199: doesn\'t matter): %d parts in %d subassembly instances%s'
          % (len(turned), t_inst, ('; bolt axes: ' + ', '.join('%s %s' % (k, 'XYZ'[v]) for k, v in sorted(bolt.items()))) if turned else ''))
    print('FLEXCHECK\t%d subassembly instances with parts MOVED inside (more than %.3f mm, or turned other than about a fastener\'s bolt axis)%s'
          % (len(by_inst), tol, '; %d with fasteners only turned (information)' % t_inst if t_inst else ''))
    return 1 if by_inst else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
