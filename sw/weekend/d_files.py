r"""D (APEX-A128/A145/A147/A149), 28 Nov 2026: the vault files D may change, and their current S3 versionIds (for the undo).
Writes C:\PDM-work\d-run\versions-before.tsv: path, updatedAt, versionId, etag, lockedBy, P:\ equals vault.
Usage: python d_files.py [--list]   (--list prints the P:\ paths, one per line, for pdm checkout)
"""
import glob, hashlib, json, os, subprocess, sys

def files():
    f = [r'APEX\SC08\_Shared\08XXX-PLP.SLDPRT', r'APEX\SC08\_Shared\08XXX-PLP-20.SLDPRT', r'APEX\GNRIC\GNRIC-LM.SLDPRT',
         r'APEX\SC08\_Shared\MDL-TIE-BEAM-TO-SUBFRAME-BOLTS-08XXX.SLDASM', r'APEX\SC08\_Shared\MDL-TIE-BEAM-ENDPLATE-BOLTS-08XXX.SLDASM',
         r'APEX\SC08\LS-08X-06\_Shared\08X06-LMW.SLDASM', r'APEX\SC08\LS-08X-11\_Shared\08X11-LMW.SLDASM', r'APEX\SC08\LS-08X-11\ShaftB\08B11-LMW-01.SLDASM',
         r'APEX\SC08\LS-08X-06\_Shared\08X06-SFW-04.SLDPRT', r'APEX\SC08\LS-08X-06\_Shared\08X06-SFW-01.SLDASM']
    for n in ('06', '11'):
        for s in 'ABC':
            d = r'APEX\SC08\LS-08X-%s\Shaft%s' % (n, s)
            f.append(r'%s\08%s%s-HB-SKEL.SLDPRT' % (d, s, n))
            for p in sorted(glob.glob(os.path.join('P:\\', d, '08%s%s-HB[AWP]-0[123].SLD[AP]*' % (s, n)))):
                f.append(os.path.relpath(p, 'P:\\'))
    return f

fs = files()
if '--list' in sys.argv:
    print('\n'.join('P:\\' + x for x in fs))
    sys.exit(0)
out = subprocess.run(['aws', 'dynamodb', 'scan', '--table-name', 'pdm-files', '--profile', 'pdm-admin', '--region', 'ap-east-1', '--output', 'json'],
                     capture_output=True, text=True, check=True).stdout
items = {i['path']['S'].replace('/', '\\').upper(): i for i in json.loads(out)['Items'] if 'path' in i and 'removedAt' not in i}
os.makedirs(r'C:\PDM-work\d-run', exist_ok=True)
rows, bad = [], 0
for f in fs:
    i = items.get(f.upper())
    if i is None:
        print('NOT IN VAULT', f); bad += 1; continue
    md = hashlib.md5(open('P:\\' + f, 'rb').read()).hexdigest()
    same = md == i['etag']['S'].strip('"')
    lock = i.get('lockedBy', {}).get('S', '')
    if not same or lock:
        bad += 1
    rows.append('\t'.join([f, i.get('updatedAt', {}).get('S', ''), i['versionId']['S'], i['etag']['S'].strip('"'), lock, 'same' if same else 'P: DIFFERS']))
open(r'C:\PDM-work\d-run\versions-before.tsv', 'w').write('\n'.join(rows) + '\n')
print(len(rows), 'files recorded;', bad, 'problems (not in vault, P: differs, or locked)')
