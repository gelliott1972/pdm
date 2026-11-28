r"""A159 (29 Nov 2026): the five files the BC-07 mirror changes. Records their S3 versionIds before check-out, as d_files.py
does, in C:\PDM-work\a159\versions-before.tsv.
Usage: python a159_files.py [--list]
"""
import hashlib, json, subprocess, sys
fs = [r'APEX\SC08\LS-08X-07\_Shared\08X07-BKP.SLDPRT'] + [r'APEX\SC08\LS-08X-07\ShaftBC\08Z07-SFA-%dX.SLDASM' % n for n in (1, 2, 3, 4)]
if '--list' in sys.argv:
    print('\n'.join('P:\\' + x for x in fs)); sys.exit(0)
out = subprocess.run(['aws', 'dynamodb', 'scan', '--table-name', 'pdm-files', '--profile', 'pdm-admin', '--region', 'ap-east-1', '--output', 'json'],
                     capture_output=True, text=True, check=True).stdout
items = {i['path']['S'].replace('/', '\\').upper(): i for i in json.loads(out)['Items'] if 'path' in i and 'removedAt' not in i}
rows, bad = [], 0
for f in fs:
    i = items.get(f.upper())
    if i is None:
        print('NOT IN VAULT', f); bad += 1; continue
    same = hashlib.md5(open('P:\\' + f, 'rb').read()).hexdigest() == i['etag']['S'].strip('"')
    lock = i.get('lockedBy', {}).get('S', '')
    if not same or lock: bad += 1
    rows.append('\t'.join([f, i.get('updatedAt', {}).get('S', ''), i['versionId']['S'], i['etag']['S'].strip('"'), lock, 'same' if same else 'P: DIFFERS']))
open(r'C:\PDM-work\a159\versions-before.tsv', 'w').write('\n'.join(rows) + '\n')
print(len(rows), 'files recorded;', bad, 'problems (not in vault, P: differs, or locked)')
