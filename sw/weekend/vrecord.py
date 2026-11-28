r"""Before a check-out (28 Nov 2026): record the S3 versionId of each P:\ path in a list file (the undo), as d_files.py does.
Usage: python vrecord.py <list.txt> <out.tsv>
Columns: path, updatedAt, versionId, etag, lockedBy, P:\ equals vault.
"""
import hashlib, json, subprocess, sys
out = subprocess.run(['aws', 'dynamodb', 'scan', '--table-name', 'pdm-files', '--profile', 'pdm-admin', '--region', 'ap-east-1', '--output', 'json'],
                     capture_output=True, text=True, check=True).stdout
items = {i['path']['S'].upper(): i for i in json.loads(out)['Items'] if 'path' in i and 'removedAt' not in i}
rows, bad = [], 0
for line in open(sys.argv[1]):
    p = line.strip()
    if not p:
        continue
    rel = p[3:]
    i = items.get(rel.replace('\\', '/').upper())
    if i is None:
        print('NOT IN VAULT', p); bad += 1; continue
    same = hashlib.md5(open(p, 'rb').read()).hexdigest() == i['etag']['S'].strip('"')
    lock = i.get('lockedBy', {}).get('S', '')
    if not same or lock:
        bad += 1
    rows.append('\t'.join([rel, i.get('updatedAt', {}).get('S', ''), i['versionId']['S'], i['etag']['S'].strip('"'), lock, 'same' if same else 'P: DIFFERS']))
open(sys.argv[2], 'w').write('\n'.join(rows) + '\n')
print(len(rows), 'files recorded;', bad, 'problems (not in vault, P: differs, or locked)')
