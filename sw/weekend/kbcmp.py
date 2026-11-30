r"""B-04 vs C-04 K-beam (read-only, from plain positions.txt): every part under <screen>-KBA-01, posed in KBA-01's axes,
matched by file name + configuration + order along the beam; prints differences (> 0.01 mm or rotation), and the RH end
(the 5 parts with the largest beam-axis coordinate) of each.
Usage: python -I kbcmp.py <B positions.txt> <C positions.txt>"""
import sys, re, collections
import numpy as np


def load(p):
    rows = {}
    for l in open(p, encoding='utf-8-sig'):
        f = l.rstrip('\n').split('\t')
        if f[0] != 'COMP': continue
        r, o = f[4].split('|')
        T = np.eye(4); T[:3, :3] = np.array([float(x) for x in r.split()]).reshape(3, 3).T; T[:3, 3] = [float(x) for x in o.split()]
        rows[f[1]] = (f[2], f[3], T)
    kb = [k for k in rows if re.search(r'/08[A-Z]04-KBA-01-1$', k)][0]
    K = np.linalg.inv(rows[kb][2])
    out = collections.defaultdict(list)
    for k, (fn, cf, T) in rows.items():
        if k.startswith(kb + '/') and fn.upper().endswith('.SLDPRT'):
            R = K @ T
            name = re.sub(r'^08[A-Z]04', '08X04', fn.upper())
            out[(name, cf)].append((R, k))
    for v in out.values(): v.sort(key=lambda t: tuple(np.round(t[0][:3, 3], 1)))
    return out, kb


(b, kb), (c, kc) = load(sys.argv[1]), load(sys.argv[2])
print('B', kb, 'C', kc)
nd = 0
for key in sorted(set(b) | set(c)):
    lb, lc = b.get(key, []), c.get(key, [])
    if len(lb) != len(lc): print('COUNT', key, 'B', len(lb), 'C', len(lc)); nd += 1
    for (Rb, nb), (Rc, nc) in zip(lb, lc):
        dm = np.max(np.abs(Rb[:3, 3] - Rc[:3, 3])); dr = np.max(np.abs(Rb[:3, :3] - Rc[:3, :3]))
        if dm > 0.01 or dr > 1e-6:
            nd += 1
            print('DIFF %s %s  B %s  C %s  (%.2f mm, rot %.4f)' % (key[0], key[1], np.round(Rb[:3, 3], 1), np.round(Rc[:3, 3], 1), dm, dr))
print('differences', nd)
allb = [(R[:3, 3], k[0], k[1]) for k, v in b.items() for R, n in v]
ax = int(np.argmax(np.ptp(np.array([p for p, _, _ in allb]), axis=0)))
print('beam axis (KBA-01 axes):', 'XYZ'[ax])
for lab, d in (('B', b), ('C', c)):
    pts = sorted(((R[:3, 3], k[0], k[1]) for k, v in d.items() for R, n in v), key=lambda t: -t[0][ax])[:6]
    print(lab, 'RH end:'); [print('   ', np.round(p, 1), n, cf) for p, n, cf in pts]
