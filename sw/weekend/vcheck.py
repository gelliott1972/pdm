r"""Check-in check (29 Nov 2026): for each P:\ path in a list file, the vault index row (updatedAt, lock) and whether P:\
equals the vault copy (md5 = etag). Prints the latest updatedAt (the new pin for those files).
Usage: python vcheck.py <list.txt>
"""
import hashlib, json, subprocess, sys
out = subprocess.run(['aws', 'dynamodb', 'scan', '--table-name', 'pdm-files', '--profile', 'pdm-admin', '--region', 'ap-east-1', '--output', 'json'],
                     capture_output=True, text=True, check=True).stdout
items = {i['path']['S'].upper(): i for i in json.loads(out)['Items'] if 'path' in i and 'removedAt' not in i}
latest, bad = '', 0
for line in open(sys.argv[1]):
    p = line.strip()
    if not p:
        continue
    key = p[3:].replace('\\', '/').upper()
    i = items.get(key)
    if i is None:
        print('NOT IN VAULT', p); bad += 1; continue
    same = hashlib.md5(open(p, 'rb').read()).hexdigest() == i['etag']['S'].strip('"')
    lock = i.get('lockedBy', {}).get('S', '')
    u = i.get('updatedAt', {}).get('S', '')
    latest = max(latest, u)
    if lock or not same:
        bad += 1
    print(u, p, 'locked by ' + lock if lock else 'not locked', 'P: same' if same else 'P: DIFFERS')
print('LATEST', latest, '|', bad, 'problems')
