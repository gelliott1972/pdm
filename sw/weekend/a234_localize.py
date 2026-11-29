r"""Point every component path stored in the given copy assemblies into <copy root> (DmRepoint comp, Document Manager), when a
stored path lies in another copy under C:\PDM-work\grout\a234\ or on P:\. Same file name, same relative place.
Usage: python a234_localize.py <copy root> <asm> [...]"""
import os, re, subprocess, sys
D = r'C:\code\pdm\tools\sw-macros\bin'
BS = '\\'
root = sys.argv[1].rstrip(BS)
PAT = re.compile(r'(?i)^(C:\\PDM-work\\grout\\a234\\[^\\]+|P:)\\(.*)$')
for a in sys.argv[2:]:
    out = subprocess.run([D + r'\DmRefPaths.exe', a], capture_output=True, text=True).stdout
    stored = sorted({l.split('\t')[5] for l in out.splitlines() if l.startswith('COMP\t')})
    for p in stored:
        if p.lower().startswith(root.lower() + BS):
            continue
        m = PAT.match(p)
        if not m:
            print('SKIP', p); continue
        np_ = root + BS + m.group(2)
        if not os.path.exists(np_):
            print('MISSING', np_); continue
        r = subprocess.run([D + r'\DmRepoint.exe', 'comp', a, os.path.basename(p), np_], capture_output=True, text=True).stdout
        print(os.path.basename(a), os.path.basename(p), [l for l in r.splitlines() if l.startswith(('REPLACED', 'FAILED', 'REFUSED'))])
    out = subprocess.run([D + r'\DmRefPaths.exe', a], capture_output=True, text=True).stdout
    left = [l.split('\t')[5] for l in out.splitlines() if l.startswith('COMP\t') and not l.split('\t')[5].lower().startswith(root.lower() + BS)]
    print(os.path.basename(a), 'stored outside the copy now:', len(left))
