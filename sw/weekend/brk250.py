r"""A250: plan rows for B-11's three concrete-beam brackets, copied from B-06's bracket kit (A245, mated, 0.00 mm off):
the kit's pose in 08BXX-MSA-01's axes on B-06, applied to B-11's MSA-01-1 (Default, BEAM_200X400) and -2/-3 (2A, BEAM_2A:
same pose: BEAM_2A has its two anchors on the kit's centreline at (0, 0, +-170), made by SwGrout kit2a). Appends to plan.tsv.
Usage: python -I brk250.py <B-06 positions.txt> <B-11 positions.txt> <plan.tsv>"""
import sys
import numpy as np


def load(p):
    d = {}
    for l in open(p, encoding='utf-8-sig'):
        f = l.rstrip('\n').split('\t')
        if f[0] != 'COMP': continue
        r, o = f[4].split('|')
        T = np.eye(4); T[:3, :3] = np.array([float(x) for x in r.split()]).reshape(3, 3).T; T[:3, 3] = [float(x) for x in o.split()]
        d[f[1]] = (f[2], f[3], T)
    return d


b6, b11 = load(sys.argv[1]), load(sys.argv[2])
kit = [k for k, v in b6.items() if v[0] == 'MDL-ANCHOR-GNRIC.SLDASM']
assert len(kit) == 1, kit
rel = np.linalg.inv(b6['08B06-STA-01-1/08BXX-MSA-01-1'][2]) @ b6[kit[0]][2]
print('B-06 kit in MSA axes:', np.round(rel[:3, 3], 3), np.round(rel[:3, :3], 3).tolist())
rows = []
for n in (1, 2, 3):
    k = '08B11-STA-01-1/08BXX-MSA-01-%d' % n
    fn, cf, T = b11[k]
    R = rel.copy(); cfg = 'BEAM_200X400_M12x125'
    if cf == '<2A>':
        cfg = 'BEAM_2A_M12x125'   # 30 Nov (Admin): BEAM_2A's anchors are at (0, 0, +-170), kit origin on the plate centre: no offset
    K = T @ R
    host = k + '/08BXX-MSW-01-1'
    rows.append('\t'.join(['LS-08B-11', host, 'BXX-MSW-01.SLDPRT'.join(['08', '']), b11[host][1], '<%s>' % cfg,
                           ' '.join('%g' % x for x in np.round(K[:3, :3].T, 5).flatten()), ' '.join('%.4f' % x for x in K[:3, 3])]))
    print(n, cf, cfg, 'kit at', np.round(K[:3, 3], 3))
open(sys.argv[3], 'a').write('\n'.join(rows) + '\n')
