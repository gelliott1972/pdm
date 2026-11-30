r"""A248 plan (read-only): roof and floor plate anchor kits for B/C-06 and B/C-11, with A-06/A-11 as the pattern.
From each screen's latest plain-run positions.txt (absolute transforms, mm):
  1. On A: every MDL-ANCHOR-GNRIC kit, its host plate (nearest instance of a host file whose origin is within 400 mm),
     and the kit's pose in the host's axes. Poses are grouped by host file + configuration + kit configuration.
  2. On B/C: every instance of those host files + configurations; for each, the kit pose(s) A uses on that host type.
  3. Report per screen: hosts, kits to add, hosts on A without a kit, host types on B/C not seen on A (listed, not guessed).
Usage: python -I plan248.py <out.tsv>
"""
import glob, os, sys, collections
import numpy as np

RUNS = r'C:\PDM-work\sestp\runs'
HOSTS = ('08XXX-HBA-01.SLDPRT', '08X11-HBW-04.SLDPRT', '08X11-DBW-01.SLDPRT', 'GNRIC-PLP.SLDPRT')


def latest(ls, before='2026-11-29T1900Z'):
    ds = sorted(d for d in glob.glob(os.path.join(RUNS, ls + ' plain *')) if os.path.basename(d).split()[-1] < before
                and os.path.exists(os.path.join(d, 'positions.txt')))
    return ds[-1]


def read(ls):
    rows = []
    for l in open(os.path.join(latest(ls), 'positions.txt'), encoding='utf-8-sig'):
        f = l.rstrip('\n').split('\t')
        if f[0] != 'COMP' or len(f) < 5: continue
        r, o = f[4].split('|')
        T = np.eye(4); T[:3, :3] = np.array([float(x) for x in r.split()]).reshape(3, 3).T; T[:3, 3] = [float(x) for x in o.split()]  # ArrayData rows = axis images
        rows.append((f[1], f[2].upper(), f[3], T))
    return rows


def hosts(rows):
    return [r for r in rows if r[1] in HOSTS and (r[1] != 'GNRIC-PLP.SLDPRT' or 'FP-200X200' in r[2].upper())]


def bolt_hosts(ls):
    # kit name -> host FILE, from the vault every-bolt proof (STEP product names: <file>_<config>-<n>)
    id_ = ls.replace('LS-', '').replace('-', '')
    m = {}
    for l in open(os.path.join(r'C:\PDM-work\grout\a234', 'proofs-V-' + id_[2:], 'boltholes-' + id_ + '.txt'), encoding='utf-8'):
        if 'FAST-HST3' not in l or 'through:' not in l: continue
        kit = l.split()[1].split('/')[0]                     # MDL-ANCHOR-GNRIC_<cfg>-<n>
        host = l.split('through:')[1].strip().split('/')[-1].split('_')[0]
        m[(kit.rsplit('-', 1)[0].split('_', 1)[1], int(kit.rsplit('-', 1)[1]))] = host.upper() + '.SLDPRT'
    return m


pattern = collections.defaultdict(list)   # (host file, host cfg) -> [(kit cfg, rel)]
seen_hosts = collections.Counter(); kitted = collections.Counter()
for ls in ['LS-08A-06', 'LS-08A-11']:
    rows = read(ls); hs = hosts(rows)
    kits = [r for r in rows if r[1] == 'MDL-ANCHOR-GNRIC.SLDASM']
    print('==', ls, os.path.basename(latest(ls)), 'kits', len(kits), 'host instances', len(hs))
    used = set(); bh = bolt_hosts(ls); kitcount = collections.Counter()
    for k in sorted(kits, key=lambda r: int(r[0].rsplit('-', 1)[1])):
        # host file from the every-bolt proof; the STEP numbers kits per configuration in tree order
        kc = k[2].strip('<>'); kitcount[kc] += 1
        hf = bh.get((kc, kitcount[kc]))
        d = sorted(((np.linalg.norm(h[3][:3, 3] - k[3][:3, 3]), h) for h in hs if hf is None or h[1] == hf), key=lambda t: t[0])
        dist, h = d[0]
        rel = np.linalg.inv(h[3]) @ k[3]
        pattern[(h[1], h[2])].append((k[2], np.round(rel, 3), ls, k[0], h[0], round(dist, 1)))
        used.add(h[0])
    for h in hs:
        seen_hosts[(ls, h[1], h[2])] += 1
        if h[0] in used: kitted[(ls, h[1], h[2])] += 1
print('\nPATTERN (host file, config -> kit config, kit origin in host axes, how many on A)')
for key, v in sorted(pattern.items()):
    groups = collections.defaultdict(list)
    for kc, rel, ls, kn, hn, dist in v:
        groups[(kc, tuple(rel.flatten()))].append((ls, kn, dist))
    for (kc, relf), who in groups.items():
        rel = np.array(relf).reshape(4, 4)
        print(' ', key[0], key[1], '->', kc, 'at', rel[:3, 3], 'x%d' % len(who), 'max host-kit dist', max(w[2] for w in who))
print('\nHOSTS ON A (instances / with a kit)')
for (ls, f, c), n in sorted(seen_hosts.items()):
    print(' ', ls, f, c, n, '/', kitted[(ls, f, c)])
out = open(sys.argv[1], 'w')
print('\nPLAN FOR B/C')
for ls in ['LS-08B-06', 'LS-08C-06', 'LS-08B-11', 'LS-08C-11']:
    rows = read(ls); hs = hosts(rows)
    have = [r for r in rows if r[1] == 'MDL-ANCHOR-GNRIC.SLDASM']
    add = 0; unknown = collections.Counter(); bytype = collections.Counter()
    for h in hs:
        pv = pattern.get((h[1], h[2]))
        if not pv: unknown[(h[1], h[2])] += 1; continue
        # the A pattern for this host type: one kit per distinct (kit cfg, rel) seen per host instance on A
        per = collections.defaultdict(set)
        for kc, rel, lsA, kn, hn, dist in pv: per[hn].add((kc, tuple(rel.flatten())))
        poses = max(per.values(), key=len)   # a host instance on A carries this many kits
        for kc, relf in sorted(poses):
            K = h[3] @ np.array(relf).reshape(4, 4)
            out.write('\t'.join([ls, h[0], h[1], h[2], kc, ' '.join('%g' % x for x in np.round(K[:3, :3].T, 5).flatten()),
                                 ' '.join('%.4f' % x for x in K[:3, 3])]) + '\n')
            add += 1; bytype[(h[1], h[2], kc)] += 1
    print('==', ls, os.path.basename(latest(ls)), 'kits now', len(have), 'host instances', len(hs), 'kits to add', add)
    for k, n in sorted(bytype.items()): print('   ', k, n)
    for k, n in sorted(unknown.items()): print('    NO PATTERN ON A (listed, not guessed):', k, n)
out.close()
