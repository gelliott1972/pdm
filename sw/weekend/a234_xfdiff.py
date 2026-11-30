r"""Proof 'nothing else moves': compare two SwGrout xforms files (or sestp positions.txt) of the same top (before, after).
Names are matched after mapping the renamed files; components may differ only where listed as expected (file name regexes).
A component counts as changed if ANY of the 12 transform numbers changes (rotation 1e-6, translation 0.001 mm) or its
configuration changes. Each change is also judged against its PARENT: "with parent" = its pose relative to the parent
subassembly is unchanged (it only rode along). A part that changed relative to its parent is never hidden: expected
changes are listed PER COMPONENT (A248: the J330 post lesson), with the move in mm and the turn in degrees.
Usage: python a234_xfdiff.py <before> <after> [expected regex ...]"""
import re, sys, math
import numpy as np
REN = [('08X11-BRA-01', '08XXX-BRA-01'), ('08X11-MSP-01', '08XXX-MSP-01')]


def load(p):
    d = {}
    for l in open(p, encoding='utf-8-sig'):
        f = l.rstrip('\n').split('\t')
        if f[0] != 'COMP': continue
        k = f[1]
        for a, b in REN: k = k.replace(a, b)
        fn = f[2]
        for a, b in REN: fn = fn.replace(a, b)
        r, o = f[4].split('|')
        T = np.eye(4); T[:3, :3] = np.array([float(x) for x in r.split()]).reshape(3, 3).T; T[:3, 3] = [float(x) for x in o.split()]
        d[k] = (fn, f[3], T)
    return d


def diff(Tb, Ta):
    dm = float(np.max(np.abs(Tb[:3, 3] - Ta[:3, 3])))
    dr = float(np.max(np.abs(Tb[:3, :3] - Ta[:3, :3])))
    R = Tb[:3, :3].T @ Ta[:3, :3]
    ang = math.degrees(math.acos(max(-1.0, min(1.0, (np.trace(R) - 1) / 2))))
    return dm, dr, ang


def rel(d, k):
    par = k.rsplit('/', 1)[0] if '/' in k else None
    if par is None or par not in d: return d[k][2]
    # T is a true 4x4 (ArrayData rows = axis images, transposed on load), so this is the pose in the parent's axes
    return np.linalg.inv(d[par][2]) @ d[k][2]


b, a = load(sys.argv[1]), load(sys.argv[2])
exp = [re.compile(x, re.I) for x in sys.argv[3:]]
isexp = lambda fn: any(e.search(fn) for e in exp)
odd, ok, expd, expk = [], 0, [], set()
for k in sorted(set(b) | set(a)):
    if k not in a: line = 'REMOVED\t%s\t%s' % (k, b[k][0]); fn = b[k][0]
    elif k not in b: line = 'ADDED\t%s\t%s' % (k, a[k][0]); fn = a[k][0]
    else:
        fb, cb, Tb = b[k]; fa, ca, Ta = a[k]; fn = fa
        dm, dr, ang = diff(Tb, Ta)
        if dm < 0.001 and dr < 1e-6 and cb == ca: ok += 1; continue
        if dm < 0.001 and dr < 1e-6: line = 'CONFIG %s -> %s\t%s\t%s' % (cb, ca, k, fn)
        else:
            pm, pr, pang = diff(rel(b, k), rel(a, k)) if '/' in k else (dm, dr, ang)
            how = 'with parent' if (pm < 0.001 and pr < 1e-6) else 'vs parent %.3f mm %.3f deg' % (pm, pang)
            line = 'MOVED %.3f mm TURNED %.3f deg (%s)%s\t%s\t%s' % (dm, ang, how, '' if cb == ca else ' CONFIG %s -> %s' % (cb, ca), k, fn)
    par = k.rsplit('/', 1)[0] if '/' in k else None
    rides = par in expk and '(with parent)' in line          # only rode along with an expected parent
    if isexp(fn) or rides: expd.append(line + ('	(rides with expected parent)' if rides and not isexp(fn) else '')); expk.add(k)
    else: odd.append(line)
print('UNCHANGED', ok, '\tNOT EXPECTED', len(odd), '\tEXPECTED', len(expd))
for l in odd[:400]: print('  ' + l)
for l in expd: print('  expected\t' + l)
