r"""D fix (29 Nov 2026): the six STA files that need TOP_OF_SUBFRAME / SUBFRAME_INTERFACE_LEVEL 6 lower (the head-plate
stack 16+5+16). Records their S3 versionIds before check-out, as d_files.py does, in C:\PDM-work\d-run\versions-before-sta.tsv.
Usage: python d_files_sta.py [--list]
"""
import hashlib, json, subprocess, sys
fs = [r'APEX\SC08\LS-08X-%s\08%s%s-STA-01.SLDASM' % (n, s, n) for n in ('06', '11') for s in 'ABC']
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
open(r'C:\PDM-work\d-run\versions-before-sta.tsv', 'w').write('\n'.join(rows) + '\n')
print(len(rows), 'files recorded;', bad, 'problems (not in vault, P: differs, or locked)')
