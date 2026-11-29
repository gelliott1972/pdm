# anchor_rows.py ALL_TABLES OUT_TSV : from DmTables output, the parts-list rows that name an anchor or a fixing to
# concrete. Look only.
import re, sys, collections
src, out = sys.argv[1], sys.argv[2]
pat = re.compile(r'hilti|HST|HIT-|anchor|embed|concrete|chemical|HAS-|HVU|RE ?500|\bstud\b|expansion|\bEXP\b|grout|mortar', re.I)
cur = None; tab = None; hits = []; files = 0; withbom = set(); rows = 0
for l in open(src, encoding='utf-8', errors='replace'):
    p = l.rstrip('\n').split('\t')
    if p[0] == 'FILE':
        cur = p[1].split('LS-08X-04' + chr(92))[-1]; files += 1
    elif p[0] == 'TABLE':
        tab = p
    elif p[0] == 'ROW':
        rows += 1
        if 'BOM' in tab[1]: withbom.add(cur)
        if pat.search(p[2]): hits.append((cur, tab[1].replace('swDmTableType', ''), tab[2], tab[-1], p[2]))
print(files, 'drawings;', len(withbom), 'with a parts list;', rows, 'rows read;', len(hits), 'matching rows')
c = collections.Counter(' | '.join(h[4].split(' | ')[2:]) for h in hits)
for k, v in c.most_common(): print(v, '|', k)
open(out, 'w', encoding='utf-8').write('\n'.join('\t'.join(h) for h in hits))
