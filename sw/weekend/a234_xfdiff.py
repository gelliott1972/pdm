r"""Rehearsal proof 'nothing else moves': compare two SwGrout xforms files of the same top (before = vault, after = copy).
Names are matched after mapping the renamed files; components may differ only where listed as expected (file name regexes).
Prints counts, every moved/added/removed component not expected (first 40), and the expected ones grouped.
Usage: python a234_xfdiff.py <before> <after> [expected regex ...]"""
import re, sys, collections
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
        d[k] = (fn, f[3], [float(x) for x in r.split()], [float(x) for x in o.split()])
    return d
b, a = load(sys.argv[1]), load(sys.argv[2])
exp = [re.compile(x, re.I) for x in sys.argv[3:]]
isexp = lambda fn: any(e.search(fn) for e in exp)
odd, ok, grp = [], 0, collections.Counter()
for k in sorted(set(b) | set(a)):
    if k not in a: what = 'REMOVED'; fn = b[k][0]
    elif k not in b: what = 'ADDED'; fn = a[k][0]
    else:
        fb, cb, rb, ob = b[k]; fa, ca, ra, oa = a[k]; fn = fa
        dm = max(abs(x - y) for x, y in zip(ob, oa)); dr = max(abs(x - y) for x, y in zip(rb, ra))
        if dm < 0.001 and dr < 1e-6 and cb == ca: ok += 1; continue
        what = 'MOVED %.3f mm' % dm if (dm >= 0.001 or dr >= 1e-6) else 'CONFIG %s -> %s' % (cb, ca)
        if dm < 0.001 and dr < 1e-6: what = 'CONFIG %s -> %s' % (cb, ca)
    if isexp(fn): grp[(what.split()[0], fn, what if what.startswith('MOVED') else '')] += 1
    else: odd.append('%s\t%s\t%s' % (what, k, fn))
print('UNCHANGED', ok, '\tNOT EXPECTED', len(odd))
for l in odd[:400]: print('  ' + l)
for (w, fn, m), n in sorted(grp.items()): print('  expected\t%s\t%s\t%s\tx%d' % (w, fn, m, n))
