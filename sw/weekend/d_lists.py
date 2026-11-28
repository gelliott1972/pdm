r"""D (APEX-A128/A147/A149), 28 Nov 2026: the setcomplist files for every assembly D switches, from Document Manager
(DmComps in the scratchpad). Writes C:\PDM-work\d-run\lists\<asm name>.tsv ("<config>\t<component>\t<new config>").
- HBAs and 08X06-SFW-01: every 08XXX-PLP PL_200x140[-Perpendicular slots] -> PL_200x140x16[-Perpendicular slots]
- 08X06-SFW-01 also: 08X06-SFW-04 Updated<As Machined> -> Updated-12<As Machined>
- 08X06-LMW, 08X11-LMW, 08B11-LMW-01: in configurations whose GNRIC-LM is a PL-395 one: GNRIC-LM -> PL-383..., and their
  08XXX-PLP 200x140 -> x16 (only unsuppressed components in configurations used on the screens)
Usage: python d_lists.py <DmComps.exe> <files list>
"""
import os, subprocess, sys

dm, flist = sys.argv[1], sys.argv[2]
out = r'C:\PDM-work\d-run\lists'
os.makedirs(out, exist_ok=True)
PLP = {'PL_200x140': 'PL_200x140x16', 'PL_200x140-Perpendicular slots': 'PL_200x140x16-Perpendicular slots'}
LM = {'PL-395+6M+250-SPL<As Machined>': 'PL-383+6M+250-SPL<As Machined>', 'PL-395+1M+204-MITRE<As Machined>': 'PL-383+1M+204-MITRE<As Machined>',
      'PL-395+5M+250-SPL<As Machined>': 'PL-383+5M+250-SPL<As Machined>', 'PL-395+3M+0-EC<As Machined>': 'PL-383+3M+0-EC<As Machined>'}
USED = {'08X06-LMW': ['LS-08X-06-LCMM40X80-01A', 'LS-08X-06-LCMM40X80-01A_SLOTS_PARALLEL_SHORT_AXIS', 'LS-08X-06-LCMM40X80-02A'],
        '08X11-LMW': ['LS-08X-11-LCMM40X80-01A', 'LS-08X-11-LCMM40X80-02A'], '08B11-LMW-01': ['LS-08X-11-LCMM40X80-02A_SHAFT_B']}
total = 0
for f in [l.strip() for l in open(flist) if l.strip().upper().endswith('.SLDASM')]:
    name = os.path.splitext(os.path.basename(f))[0]
    if 'MDL-TIE-BEAM' in name:
        continue
    rows = []
    res = subprocess.run([dm, f], capture_output=True, text=True, encoding='utf-8', errors='replace').stdout
    for l in res.splitlines():
        c = l.split('\t')
        if len(c) < 5 or 'False' not in c[4]:
            continue
        cfg, comp, ref, fn = c[0], c[1], c[2], c[3]
        if name in USED and cfg not in USED[name]:
            continue
        if fn.upper() == '08XXX-PLP.SLDPRT' and ref in PLP:
            rows.append((cfg, comp, PLP[ref]))
        elif fn.upper() == 'GNRIC-LM.SLDPRT' and ref in LM:
            rows.append((cfg, comp, LM[ref]))
        elif fn.upper() == '08X06-SFW-04.SLDPRT' and ref == 'Updated<As Machined>':
            rows.append((cfg, comp, 'Updated-12<As Machined>'))
    if rows:
        open(os.path.join(out, name + '.tsv'), 'w').write('\n'.join('\t'.join(r) for r in rows) + '\n')
        total += len(rows)
        print(name, len(rows))
print('total', total)
