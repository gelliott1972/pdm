"""sestp2: the TEST copy of sw\\sestp\\sestp.py for exporter stream 1 (APEX-A181; Dev, 29 Nov). sestp.py and SwSestp.exe are
not changed; this runs SwSestp2.exe, only in the agreed SOLIDWORKS test slot until Admin switches over. Changes:
  - A174: each tube part is squared only in the configurations this screen uses (from positions-before.txt, read before
    squaring), in one call (SwSestp2 square --configs-file). The cache key adds that configuration set, so a kept copy is
    used only for the same set.
  - --plain also skips END STEEL (SwSestp2 export --plain). --full-check: END STEEL also cut the old way, to compare.
  - 30 Nov (Admin, export-speed review): --plain also skips the exporter's per-body steel sweep; plain_steel.py then
    fills the AXES line's steel side and END STEEL in _LED.txt from the STEP with stepkit (stepkit's Python, BLAS
    threads 2), in the exporter's wording. The exporter's TIME lines (each stage's seconds) go to log.txt and the console.
  - 11 Dec (Grant, for Fiona's Revit dimensions): fastsquare.py turns every fastener in the STR STEP about its own bolt
    axis so its hex flats are square to the axes (bolt kits about their bolt line too); origins and bolt axes unchanged,
    checked with OCC. The STEP as exported stays as <LS>_STR.as-modelled.STEP. A failure keeps the exported STEP and
    makes the Result PROBLEMS.
  - the squaring time limit counts only the configurations squared.
  - positions.txt gets PartNo as its last column (A177/A179, Admin 29 Nov), read with Document Manager from the sandbox
    model after the export: the configuration's PartNo, else its parent configuration's (a derived <As Welded>), else the
    file's, else blank. Readers that take the first five columns are unchanged.
  - flexcheck.py on positions.txt after the export: subassembly instances whose inside differs from their file's first
    instance (the STEP can only show the first one's), in flexcheck.txt and the notes.

Square-edge STEP (SESTP) export, sandbox only (Grant, SW window, 22 Nov 2026).

A screen's structure goes to <LS>_STR.STEP with every tube and angle corner square (Revit shape only, not for mass), and
its DL_APEX tiles go to <LS>_LED.STEP as they are; both come from the same top assembly, so they overlay exactly.
Nothing in P:\\ or the vault changes: the model is a Pack and Go copy under C:\\PDM-work\\sestp\\runs\\.

Speed: a squared part is kept in C:\\PDM-work\\sestp\\cache\\, keyed to the exact vault files it was made from (the part and
every file it references, by md5). Next time, if those files are unchanged, the kept copy is dropped in; only new or
changed tube parts are squared again.

Time limits (Admin, 25 Nov, option A): squaring a part is one SOLIDWORKS call with a 30-min limit, or 75 min for a part
with more than 4 configurations. Reason, from 08X07-SFP (10 configurations, 15 tube bodies): the first configuration
switch and rebuild after opening takes ~10 min, each further configuration ~1 min; the whole part squared in one call took
39 min (2327 s). One call per configuration was tried: each call pays the ~10-min opening again (reopening the squared copy
and reading its 10 configurations took 16 min), ~21 calls, 3.5-4 h. The kept copy makes the long call a once-per-version
cost. (SwSestp still has "square <part> --before" and "--config <c>" for that per-configuration way; sestp.py does not use them.)

Usage (SOLIDWORKS lock held by sw: tools\\SwCmd\\bin\\SwCmd.exe lock --as sw --purpose ...):
  python tools/sestp2/sestp2.py run  --top <P:\\...\\top.SLDASM> --config <name> --ls <LS-08A-11> [--count] [--plain] [--label <word>]
  python sw/sestp/sestp.py seed --from <old sandbox model folder> --index <vault index json at that pin> --parts A,B,C
  python sw/sestp/sestp.py tubes <folder>        (no SOLIDWORKS: the tube parts in a folder)
  python sw/sestp/sestp.py tidy                  (remove the sandbox model copies of every run; STEPs, notes, cache stay)
A good run removes its own sandbox model copy unless --keep-model; a bad run keeps it for a look.
The run checks every file it used against the vault's latest (SSO login, read-only) and writes <LS>_SESTP notes.txt.
--count: before squaring, check on the unsquared copies that the new corner rule finds exactly the faces the 21 Nov rule
did (needed once for parts squared by the 21 Nov rule; slower).
"""
import argparse, datetime, hashlib, json, os, re, shutil, subprocess, sys, time

PDM = r'C:\code\pdm'
SESTP = r'C:\PDM-work\sestp'
CACHE = os.path.join(SESTP, 'cache')
RUNS = os.path.join(SESTP, 'runs')
MAC = os.path.join(PDM, r'tools\sw-macros\bin')
SWCMD = os.path.join(PDM, r'tools\SwCmd\bin\SwCmd.exe')
def _stepkit_py():
    """The Python with OCP for plain_steel.py and fastsquare.py (11 Dec: on the sw-laptop it is under C:\\Users\\admin):
    env var STEPKIT_PY if set, else %LOCALAPPDATA%\\Programs\\Python\\Python312\\python.exe, else Grant's PC's path."""
    if os.environ.get('STEPKIT_PY'):
        return os.environ['STEPKIT_PY']
    local = os.path.join(os.environ.get('LOCALAPPDATA', ''), 'Programs', 'Python', 'Python312', 'python.exe')
    if os.environ.get('LOCALAPPDATA') and os.path.exists(local):
        return local
    return r'C:\Users\grant\AppData\Local\Programs\Python\Python312\python.exe'


STEPKIT_PY = _stepkit_py()   # has OCP (in its user site-packages)
LOG = None


def say(*a):
    line = ' '.join(str(x) for x in a)
    print(line, flush=True)
    if LOG:
        with open(LOG, 'a', encoding='utf-8') as f:
            f.write(line + '\n')


def run(cmd, timeout=1800, quiet=False):
    t0 = time.time()
    p = subprocess.run(cmd, capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=timeout)
    out = (p.stdout or '') + (p.stderr or '')
    if LOG:
        with open(LOG, 'a', encoding='utf-8') as f:
            f.write('$ ' + ' '.join(cmd) + '\n' + out + '(exit %d, %d s)\n' % (p.returncode, time.time() - t0))
    if not quiet:
        for l in out.splitlines():
            if re.match(r'(PROBLEM|FAILED|REFUSED|DIFFERENT|SAVED|NOT SAVED|DONE|COUNT|MOVED|STR |LED |ENVELOPE|TILE|HIDDEN|WHATSWRONG|Written|Pack and Go|REPOINTED|TIME\t)', l.strip()):
                say('   ', l.strip())
    return p.returncode, out


def md5(path):
    h = hashlib.md5()
    with open(path, 'rb') as f:
        for b in iter(lambda: f.read(1 << 20), b''):
            h.update(b)
    return h.hexdigest()


def refs(path):
    """Files a part references, as Document Manager resolves them (no search folders)."""
    _, out = run([os.path.join(MAC, 'DmRefPaths.exe'), path], quiet=True)
    return [l.split('\t')[2] for l in out.splitlines() if l.startswith('REF\t')]


def is_tube(path):
    """A part with a structural member (a cut-list item measured by LENGTH)."""
    _, out = run([os.path.join(MAC, 'DmCutList.exe'), path, '*'], quiet=True)
    return 'UNIT_OF_MEASURE = LENGTH' in out


def key_of(vault_part):
    """md5 of the vault part and of every file it references: the cache key."""
    parts = [os.path.basename(vault_part).upper() + '=' + md5(vault_part)]
    for r in sorted(refs(vault_part)):
        parts.append(os.path.basename(r).upper() + '=' + (md5(r) if os.path.exists(r) else 'MISSING'))
    return hashlib.md5('\n'.join(parts).encode()).hexdigest(), parts


def cache_dir(name, key):
    return os.path.join(CACHE, name.upper(), key[:16])


def store(squared_file, name, key, parts, made_root, note):
    d = cache_dir(name, key)
    os.makedirs(d, exist_ok=True)
    shutil.copy2(squared_file, os.path.join(d, os.path.basename(squared_file)))
    json.dump({'key': key, 'sources': parts, 'made_root': made_root, 'made': note,
               'stored': datetime.datetime.now(datetime.timezone.utc).strftime('%Y-%m-%dT%H:%M:%SZ')},
              open(os.path.join(d, 'meta.json'), 'w'), indent=1)


def drop_in(name, key, target, new_root, stage):
    """Copy the kept squared part over the sandbox copy; its references are pointed into the new sandbox first (done in a
    staging folder with nothing beside it, so Document Manager sees the stored paths)."""
    d = cache_dir(name, key)
    meta = json.load(open(os.path.join(d, 'meta.json')))
    src = os.path.join(d, os.path.basename(target))
    os.makedirs(stage, exist_ok=True)
    tmp = os.path.join(stage, os.path.basename(target))
    shutil.copy2(src, tmp)
    os.chmod(tmp, 0o666)
    rc, out = run([os.path.join(MAC, 'DmRepoint.exe'), tmp, meta['made_root'], new_root], quiet=True)
    if rc != 0:
        say('    PROBLEM repointing', name, out.strip().splitlines()[-1:] )
        return False
    if os.path.exists(target):
        os.chmod(target, 0o666)
    shutil.copy2(tmp, target)
    return True


def bare_config(c):
    """A positions file's configuration field without its outer < > (the name itself may end in <As Machined>)."""
    return c[1:-1] if c.startswith('<') and c.endswith('>') else c


def positions(path):
    d = {}
    for l in open(path, encoding='utf-8'):
        f = l.rstrip('\n').split('\t')
        if f[0] == 'COMP':
            d[f[1]] = (f[2], f[3], [float(x) for x in f[4].replace('|', ' ').split()])
    return d


def tubes_in(folder):
    out = []
    for dp, _, fs in os.walk(folder):
        for f in fs:
            if f.upper().endswith('.SLDPRT') and is_tube(os.path.join(dp, f)):
                out.append(os.path.join(dp, f))
    return sorted(out)


def lock_held():
    _, out = run([SWCMD, 'status'], quiet=True)
    m = re.search(r'^Lock: (\S+)', out, re.M)
    return m and m.group(1).rstrip(';') == 'sw', out


def cmd_tubes(a):
    t0 = time.time()
    ts = tubes_in(a.folder)
    for t in ts:
        print(t)
    print(len(ts), 'tube parts,', int(time.time() - t0), 's')


def cmd_seed(a):
    """Keep parts squared in an earlier sandbox, after checking they were made from the vault files now in P:\\."""
    items = [i for i in json.load(open(a.index, encoding='utf-8'))['Items'] if 'removedAt' not in i]
    etag = {i['path']['S'].upper().replace('/', '\\'): i['etag']['S'] for i in items}
    root = os.path.abspath(a.__dict__['from'])
    for name in a.parts.split(','):
        hits = [os.path.join(dp, f) for dp, _, fs in os.walk(root) for f in fs if f.upper() == name.upper() + '.SLDPRT']
        if len(hits) != 1:
            print('SKIP', name, 'found', len(hits), 'times in', root); continue
        sq = hits[0]
        rel = os.path.relpath(sq, root)
        vault = 'P:\\' + rel
        k, parts = key_of(vault)
        # the vault files now in P:\ must be the ones of that pin
        bad = [p for p in [vault] + refs(vault) if etag.get(os.path.relpath(p, 'P:\\').upper()) != md5(p)]
        if bad:
            print('SKIP', name, 'P:\\ differs from that pin for', bad); continue
        store(sq, name, k, parts, root, 'seeded from ' + root + ' (squared 21/22 Nov with the 21 Nov rule; pin in ' + os.path.basename(a.index) + ')')
        print('KEPT', name, k[:16])


def cmd_run(a):
    global LOG
    T0 = time.time()
    ok, st = lock_held()
    if not ok:
        print('STOPPED: the SOLIDWORKS lock is not held by sw. Status:\n' + st); return 2
    stamp = datetime.datetime.now(datetime.timezone.utc).strftime('%Y-%m-%dT%H%MZ')
    # --plain (Admin, 25 Nov, the 0807 stairs for wireframe): the same export with the squaring step skipped; the run
    # folder is marked "plain"
    # --label <word> (Admin, 25 Nov): a word in the run folder's name and the notes' first line, e.g. "test"
    rd = os.path.join(RUNS, a.ls + (' plain' if a.plain else '') + (' ' + a.label if a.label else '') + ' ' + stamp)
    os.makedirs(rd)
    LOG = os.path.join(rd, 'log.txt')
    model = os.path.join(rd, 'model')
    top_rel = os.path.relpath(a.top, 'P:\\')
    top = os.path.join(model, top_rel)
    times = {}
    say('SESTP', a.ls, 'from', a.top, 'configuration', a.config, 'into', rd)

    t = time.time()
    rc, out = run([SWCMD, 'pack-and-go', a.top, model, '--as', 'sw'], timeout=1800)
    run([SWCMD, 'close', a.top, '--as', 'sw'], quiet=True)
    times['Pack and Go'] = time.time() - t
    if rc != 0 or not os.path.exists(top):
        say('STOPPED: Pack and Go failed'); return 1

    t = time.time()
    vault = vault_check(model, rd)
    say('VAULT', vault)
    times['Vault check'] = time.time() - t

    # positions first (A174): which configuration of each part the screen uses, before the cache keys are made
    t = time.time()
    rc, _ = run([os.path.join(MAC, 'SwSestp2.exe'), 'xforms', top, a.config, os.path.join(rd, 'positions-before.txt')], timeout=1200)
    times['Positions before'] = time.time() - t
    if rc != 0:
        say('STOPPED: could not read positions'); return 1
    USED.clear()
    for inst, (f, c, _) in positions(os.path.join(rd, 'positions-before.txt')).items():
        # positions files write the configuration as <name>; the part's own name is inside (8 Dec: the outer brackets went
        # into --configs-file, so "<TIE-104-WELDED<As Machined>>" was not found in GNRIC-BRP and the squared A-04 stopped)
        USED.setdefault(os.path.basename(f).upper(), set()).add(bare_config(c))

    t = time.time()
    tubes = tubes_in(model)
    plan = []
    for p in tubes:
        rel = os.path.relpath(p, model)
        name = os.path.splitext(os.path.basename(p))[0]
        used = USED.get(os.path.basename(p).upper(), set())
        if not used:
            say('   ', name, 'is not used by', a.config, '(no active instance): not squared')
            continue
        k, parts = key_of('P:\\' + rel)
        k = used_key(k, used)
        hit = os.path.exists(os.path.join(cache_dir(name, k), 'meta.json'))
        plan.append((name, p, k, parts, hit))
    # --plain-shape: parts that are tubes or angles drawn as plain extrudes (no structural member), squared with every body
    # counted (28 Nov, APEX-A124: 08X11-BRA-01 rail, 08X11-MSP-01 seat)
    PLAIN_SHAPE.clear()
    PLAIN_SHAPE.update(x.strip().upper() for x in a.plain_shape.split(',') if x.strip())
    for dp, _, fs in os.walk(model):
        for f in fs:
            n0 = os.path.splitext(f)[0]
            if f.upper().endswith('.SLDPRT') and n0.upper() in PLAIN_SHAPE and not any(x[1] == os.path.join(dp, f) for x in plan):
                p = os.path.join(dp, f)
                k, parts = key_of('P:\\' + os.path.relpath(p, model))
                k = used_key(hashlib.md5((k + '|plain-shape').encode()).hexdigest(), USED.get(f.upper(), set()))
                plan.append((n0, p, k, parts, os.path.exists(os.path.join(cache_dir(n0, k), 'meta.json'))))
    missing = PLAIN_SHAPE - set(x[0].upper() for x in plan)
    if missing:
        say('STOPPED: --plain-shape parts not in the model:', ', '.join(sorted(missing))); return 1
    times['Find tube parts'] = time.time() - t
    if a.plain:
        say('PLAIN: squaring skipped for', len(plan), 'tube and angle parts:', ', '.join(x[0] for x in plan))
        plan = []
    say('TUBE PARTS', len(plan), '| kept squared copies to use:', sum(1 for x in plan if x[4]), '| to square now:', sum(1 for x in plan if not x[4]))
    for name, p, k, _, hit in plan:
        say('   ', 'kept' if hit else 'SQUARE', name, k[:16])

    t = time.time()
    if a.count:
        for name, p, k, _, hit in plan:
            rc, _ = run([os.path.join(MAC, 'SwSestp2.exe'), 'count', p], timeout=900)
            if rc != 0:
                say('STOPPED: the corner rules disagree on', name); return 1
        times['Rule check (unsquared copies)'] = time.time() - t
        t = time.time()
    stage = os.path.join(rd, 'staging')
    for name, p, k, parts, hit in plan:
        if hit:
            if not drop_in(name, k, p, model, stage):
                say('STOPPED: could not drop in', name); return 1
        else:
            if not square_part(p, name):
                say('STOPPED: squaring failed for', name, '(see log.txt)'); return 1
            store(p, name, k, parts, model, 'squared in ' + rd)
    times['Square / drop in'] = time.time() - t

    t = time.time()
    rc, _ = run([os.path.join(MAC, 'SwSestp2.exe'), 'export', top, a.config, rd, a.ls] + (['--plain'] if a.plain else []) + (['--full-check'] if a.full_check else []) + (['--triangles-led'] if a.triangles_led else []), timeout=3600)
    times['Export (open, 2 STEPs, checks)'] = time.time() - t
    export_ok = rc == 0

    if a.plain:
        # the steel side and END STEEL from the STEP (the plain export skips the steel sweep); not part of the Result
        t = time.time()
        env = dict(os.environ, OPENBLAS_NUM_THREADS='2', OMP_NUM_THREADS='2', MKL_NUM_THREADS='2')
        try:
            p = subprocess.run([STEPKIT_PY, '-P', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'plain_steel.py'), rd, a.ls],
                               capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=600, env=env)
            out = (p.stdout or '') + (p.stderr or '')
            if LOG:
                with open(LOG, 'a', encoding='utf-8') as f:
                    f.write('$ plain_steel.py\n' + out + '(exit %d, %d s)\n' % (p.returncode, time.time() - t))
            for l in out.splitlines():
                if l.startswith('PLAIN STEEL'):
                    say('   ', l.strip())
            if p.returncode != 0:
                say('PLAIN STEEL not filled (exit %d): _LED.txt keeps "not measured"; see log.txt' % p.returncode)
        except (OSError, subprocess.TimeoutExpired) as e:
            say('PLAIN STEEL not filled:', e)
        times['Steel side and END STEEL (stepkit)'] = time.time() - t

    # Fasteners square (Grant 11 Dec, for Fiona's Revit dimensions): every bolt, nut, washer and anchor in the STR STEP is
    # turned about its own bolt axis until its hex flats are square to the axes (fastsquare.py; origins and bolt axes
    # unchanged, checked). The STEP as exported is kept as <LS>_STR.as-modelled.STEP.
    t = time.time()
    FASTSQ[:] = []
    stp = os.path.join(rd, a.ls + '_STR.STEP'); orig = os.path.join(rd, a.ls + '_STR.as-modelled.STEP')
    if os.path.exists(stp):
        try:
            os.replace(stp, orig)
            env = dict(os.environ, OPENBLAS_NUM_THREADS='2', OMP_NUM_THREADS='2', MKL_NUM_THREADS='2')
            p = subprocess.run([STEPKIT_PY, '-P', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'fastsquare.py'), orig, stp, '--check'],
                               capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=900, env=env)
            out = (p.stdout or '') + (p.stderr or '')
            if LOG:
                with open(LOG, 'a', encoding='utf-8') as f:
                    f.write('$ fastsquare.py\n' + out + '(exit %d, %d s)\n' % (p.returncode, time.time() - t))
            for l in out.splitlines():
                if l.startswith(('FASTSQUARE\t', 'CHECK\t')) and 'per fastener' not in l:
                    say('   ', l.strip())
            FASTSQ[:] = [l.split('\t', 1)[1].replace('\t', ': ') + '.' for l in out.splitlines() if l.startswith('CHECK\t')]
            if p.returncode != 0 or not os.path.exists(stp):
                say('PROBLEM fasteners not squared (exit %d); the STR STEP is the one as exported' % p.returncode)
                if os.path.exists(stp): os.remove(stp)
                os.replace(orig, stp); FASTSQ[:] = ['NOT squared: see log.txt']; export_ok = False
        except (OSError, subprocess.TimeoutExpired) as e:
            say('PROBLEM fasteners not squared:', e)
            if not os.path.exists(stp) and os.path.exists(orig): os.replace(orig, stp)
            FASTSQ[:] = ['NOT squared: %s' % e]; export_ok = False
    times['Fasteners square (fastsquare)'] = time.time() - t

    t = time.time()
    pn = add_partnos(os.path.join(rd, 'positions.txt'), model)
    times['PartNos (Document Manager)'] = time.time() - t
    say('PARTNOS', pn)
    # flexible or differently solved subassemblies: the STEP shows every instance with the first one's inside (29 Nov)
    _, fx = run([sys.executable, '-I', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'flexcheck.py'), os.path.join(rd, 'positions.txt')], quiet=True)
    open(os.path.join(rd, 'flexcheck.txt'), 'w', encoding='utf-8').write(fx)
    FLEX[:] = [l.split('	', 1)[1] for l in fx.splitlines() if l.startswith('FLEXCHECK')]
    say('FLEXCHECK', FLEX[0] if FLEX else '(no result)')
    before, after = positions(os.path.join(rd, 'positions-before.txt')), positions(os.path.join(rd, 'positions.txt'))
    moved = [n for n in before if n not in after or any(abs(x - y) > 0.01 for x, y in zip(before[n][2], after[n][2]))]
    say('POSITIONS', len(before), 'before,', len(after), 'after;', len(moved), 'moved or missing', moved[:10])
    # positions.txt to match the fastener-square STEP (11 Dec, revit-fiona pairs STEP parts with positions.txt by rotation
    # and position); the model's own placements stay in positions.as-modelled.txt. After the moved check, which compares
    # the model before and after.
    if FASTSQ and not FASTSQ[0].startswith('NOT'):
        t = time.time()
        pf = os.path.join(rd, 'positions.txt')
        shutil.copy2(pf, os.path.join(rd, 'positions.as-modelled.txt'))
        env = dict(os.environ, OPENBLAS_NUM_THREADS='2', OMP_NUM_THREADS='2', MKL_NUM_THREADS='2')
        try:
            p = subprocess.run([STEPKIT_PY, '-P', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'fastsquare.py'),
                                os.path.join(rd, a.ls + '_STR.as-modelled.STEP'), os.path.join(rd, a.ls + '_STR.STEP'), '--positions-only',
                                '--positions-in', pf, '--positions-out', pf], capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=900, env=env)
            out = (p.stdout or '') + (p.stderr or '')
            if LOG:
                with open(LOG, 'a', encoding='utf-8') as f:
                    f.write('$ fastsquare.py --positions-only\n' + out + '(exit %d, %d s)\n' % (p.returncode, time.time() - t))
            for l in out.splitlines():
                if l.startswith('POSITIONS\t'):
                    say('   ', l.strip())
            if p.returncode != 0:
                say('PROBLEM positions.txt not matched to the fastener-square STEP (exit %d); see log.txt' % p.returncode); export_ok = False
        except (OSError, subprocess.TimeoutExpired) as e:
            say('PROBLEM positions.txt not matched to the fastener-square STEP:', e); export_ok = False
        times['Positions for the square fasteners'] = time.time() - t

    for f in ('_STR', '_LED'):
        s = os.path.join(rd, a.ls + f + '.STEP')
        if os.path.exists(s):
            say('FILE', s, os.path.getsize(s) // 1024, 'KB')
    good = export_ok and not moved
    if good and not a.keep_model:
        t = time.time()
        tidy_run(rd)
        times['Tidy up'] = time.time() - t
    times['Total'] = time.time() - T0
    say('TIMES', ' | '.join('%s %d s' % kv for kv in times.items()))
    say('RESULT', 'OK' if good else 'PROBLEMS (see log.txt; the sandbox model is kept for a look)')
    write_notes(rd, a, vault, plan, before, moved, good, times)
    return 0 if good else 1


def add_partnos(pos_file, model):
    """A177/A179: PartNo as the last column of each COMP line, from a Document Manager probe of the sandbox model (no
    SOLIDWORKS): the configuration's, else its parent configuration's, else the file's, else blank."""
    if not os.path.exists(pos_file):
        return 'no positions.txt'
    out = os.path.join(os.path.dirname(pos_file), '_dmpartnos')
    shutil.rmtree(out, ignore_errors=True)
    run([os.path.join(PDM, 'tools', 'DmProbe', 'bin', 'DmProbe.exe'), model, out], quiet=True, timeout=1800)
    import csv
    files = {r['file'].upper(): r for r in csv.DictReader(open(os.path.join(out, 'files.csv'), encoding='utf-8-sig'))}
    cfgs = {(r['file'].upper(), r['config']): r for r in csv.DictReader(open(os.path.join(out, 'configs.csv'), encoding='utf-8-sig'))}
    shutil.rmtree(out, ignore_errors=True)
    stats = {'config': 0, 'parent': 0, 'file': 0, 'blank': 0}
    lines = []
    for l in open(pos_file, encoding='utf-8'):
        f = l.rstrip('\n').split('\t')
        if f[0] == 'COMP' and len(f) >= 5:
            fn, cfg = f[2].upper(), f[3][1:-1] if f[3].startswith('<') and f[3].endswith('>') else f[3]
            r = cfgs.get((fn, cfg)); src, pn = 'config', (r or {}).get('PartNo', '')
            if not pn and r and r.get('parent_config'):
                pn, src = (cfgs.get((fn, r['parent_config'])) or {}).get('PartNo', ''), 'parent'
            if not pn:
                pn, src = files.get(fn, {}).get('file_PartNo', ''), 'file'
            if not pn:
                src = 'blank'
            stats[src] += 1
            f = f[:5] + [pn]
        lines.append('\t'.join(f))
    open(pos_file, 'w', encoding='utf-8', newline='\n').write('\n'.join(lines) + '\n')
    return ', '.join('%s %d' % kv for kv in stats.items())


def configs_of(path):
    """Configuration names of a part, from Document Manager (no SOLIDWORKS)."""
    tmp = os.path.join(os.path.dirname(path), '_dmconfigs')
    shutil.rmtree(tmp, ignore_errors=True)
    os.makedirs(os.path.join(tmp, 'in')); os.makedirs(os.path.join(tmp, 'out'))
    shutil.copy2(path, os.path.join(tmp, 'in'))
    run([os.path.join(PDM, 'tools', 'DmProbe', 'bin', 'DmProbe.exe'), os.path.join(tmp, 'in'), os.path.join(tmp, 'out')], quiet=True)
    try:
        rows = open(os.path.join(tmp, 'out', 'configs.csv'), encoding='utf-8-sig').read().splitlines()[1:]
    except OSError:
        rows = []
    shutil.rmtree(tmp, ignore_errors=True)
    return [r.split(',')[1] for r in rows if r]


# Time limits for squaring one part (one SOLIDWORKS call for the whole part). Admin, 25 Nov, option A, from the 08X07-SFP
# timings: 10 configurations, 15 tube bodies; the first configuration switch and rebuild after opening took about 10 min,
# each further configuration about 1 min, and the whole part squared in one call took 39 min (2327 s). Splitting it into
# one call per configuration was written and timed: each call pays the ~10-min opening again (reopening the squared copy
# and reading its 10 configurations took 16 min), so about 21 calls, 3.5-4 h. So: parts with more than 4 configurations get
# 75 min in one call; every other part keeps 30 min. The squared part is kept in the cache (keyed to the exact vault files),
# so the long call is paid once per version of such a part.
SQUARE_LIMIT, SQUARE_LIMIT_MANY = 1800, 4500


PLAIN_SHAPE = set()
FLEX = []   # flexcheck's summary line for the notes
FASTSQ = []   # fastsquare's check lines for the notes
USED = {}   # part file name (upper case) -> the configurations of it this screen uses (positions-before.txt)


def used_key(k, used):
    """A174: the cache key adds the configuration set squared."""
    return hashlib.md5((k + '|configs=' + '|'.join(sorted(used))).encode()).hexdigest()


def square_part(p, name):
    """Square one sandbox part in one SOLIDWORKS call, with the longer limit for parts with more than 4 configurations."""
    used = sorted(USED.get(os.path.basename(p).upper(), set()))
    n_all = len(configs_of(p))
    n = len(used)
    limit = SQUARE_LIMIT_MANY if n > 4 else SQUARE_LIMIT
    say('   ', name, 'squaring', n, 'of', n_all, 'configurations:', ', '.join(used), '| time limit', limit // 60, 'min')
    cf = p + '.configs.txt'
    open(cf, 'w', encoding='utf-8').write('\n'.join(used) + '\n')
    try:
        rc, _ = run([os.path.join(MAC, 'SwSestp2.exe'), 'square', p, '--configs-file', cf] + (['--plain-shape'] if name.upper() in PLAIN_SHAPE else []), timeout=limit)
        return rc == 0
    except subprocess.TimeoutExpired:
        say('    TIME LIMIT', name, 'not squared in', limit // 60, 'min')
        return False


def vault_check(model, rd):
    """Every file in the sandbox came from P:\\; compare those P:\\ files with the vault's latest (SSO login, read-only)."""
    idx = os.path.join(rd, 'vault-index.json')
    # The CLI's output is in the console's code page on this PC (cp1252, not UTF-8: a check-in note with "Ø", 29 Nov),
    # so it is taken as bytes and read as UTF-8 if it is, else cp1252; kept as UTF-8.
    p = subprocess.run(['aws', 'dynamodb', 'scan', '--table-name', 'pdm-files', '--profile', 'pdm-admin', '--region', 'ap-east-1',
                        '--output', 'json'], stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=300)
    if p.returncode != 0:
        return 'NOT CHECKED (vault sign-in: %s)' % (p.stderr.decode('utf-8', 'replace').strip().splitlines() or ['?'])[-1]
    try:
        text = p.stdout.decode('utf-8')
    except UnicodeDecodeError:
        text = p.stdout.decode('cp1252', 'replace')
    open(idx, 'w', encoding='utf-8').write(text)
    items = [i for i in json.loads(text)['Items'] if 'removedAt' not in i]
    etag = {i['path']['S'].upper().replace('/', '\\'): i['etag']['S'] for i in items}
    files = [os.path.relpath(os.path.join(dp, f), model) for dp, _, fs in os.walk(model) for f in fs]
    # the pin: the latest check-in among the files this model uses (not the whole vault's latest)
    used = set(r.upper() for r in files)
    latest = max((i.get('updatedAt', {}).get('S', '') for i in items if i['path']['S'].upper().replace('/', '\\') in used), default='?')
    diff = [r for r in files if not os.path.exists('P:\\' + r) or etag.get(r.upper()) != md5('P:\\' + r)]
    os.remove(idx)
    return ('P:\\ matches the vault for all %d files used (pin: latest check-in among them %s)' % (len(files), latest)) if not diff else \
        ('P:\\ DIFFERS from the vault for %d of %d files: %s' % (len(diff), len(files), ', '.join(diff[:10])))


def tidy_run(rd):
    """Remove the sandbox model and staging copies of a run (the STEPs, notes, log and position files stay; the kept
    squared parts in the cache stay)."""
    freed = 0
    for sub in ('model', 'staging'):
        d = os.path.join(rd, sub)
        if os.path.isdir(d):
            for dp, _, fs in os.walk(d):
                for f in fs:
                    p = os.path.join(dp, f)
                    freed += os.path.getsize(p)
                    os.chmod(p, 0o666)
            try:
                shutil.rmtree(d)
            except OSError:
                # SOLIDWORKS can keep the last folder it used open for a while; whatever is left goes at the next tidy
                time.sleep(5)
                shutil.rmtree(d, ignore_errors=True)
    left = [s for s in ('model', 'staging') if os.path.isdir(os.path.join(rd, s))]
    say('TIDY', rd, 'sandbox copy removed,' if not left else 'partly removed (in use, try "tidy" later),', freed // (1 << 20), 'MB')


def cmd_tidy(a):
    for r in sorted(os.listdir(RUNS)):
        tidy_run(os.path.join(RUNS, r))


def write_notes(rd, a, vault, plan, before, moved, good, times):
    led = os.path.join(rd, a.ls + '_LED.txt')
    # LED CORNER and ENVELOPE without their label (the Revit import reads "bottom-left of the LED face seen from the front ...");
    # APEX-A67's LED FACE (one per face on a wrap), AXES and END STEEL lines with theirs
    corner = [l.split('\t', 1)[1] if l.startswith(('LED CORNER', 'ENVELOPE')) else l for l in open(led, encoding='utf-8')
              if l.startswith(('LED CORNER', 'ENVELOPE', 'LED FACE', 'AXES', 'END STEEL'))] if os.path.exists(led) else []
    plain = getattr(a, 'plain', False)
    label = getattr(a, 'label', '')
    L = ['%s %s, %s, made by SW (SOLIDWORKS 2026)%s' % (a.ls, 'PLAIN STEP (corners as in the vault, NOT squared)' if plain else 'square-edge STEP (SESTP)', os.path.basename(rd)[len(a.ls) + 1:],
                                                       ('   ' + label.upper() + ' RUN: not for issue') if label else ''),
         '',
         'Result: ' + ('OK' if good else 'PROBLEMS, see log.txt'),
         'Two STEP files (AP203) from the same top assembly, %s (configuration %s), in the same axes, so they overlay:' % (a.top, a.config),
         ('  %s_STR.STEP   the structure as modelled (corners not squared: for analysis, not for the Revit import)' % a.ls) if plain else
         ('  %s_STR.STEP   the structure, every tube and angle corner square (Revit SHAPE ONLY: not for mass or weight)' % a.ls),
         '  %s_LED.STEP   the DL_APEX tiles%s, as in the vault (not squared)' % (a.ls, ' and the 250x250 triangle LED panels (--triangles-led)' if getattr(a, 'triangles_led', False) else ''),
         'Source: ' + vault,
         'Sandbox only: nothing checked out, nothing written to P:\\ or the vault.',
         '',
         'Tube and angle parts: %d (%d kept squared copies used, %d squared in this run)' % (len(plan), sum(1 for x in plan if x[4]), sum(1 for x in plan if not x[4])),
         '  ' + ', '.join(x[0] for x in plan),
        ] + (['  Plain-extrude parts squared with every body counted: ' + ', '.join(sorted(PLAIN_SHAPE))] if PLAIN_SHAPE else []) + ["  " + n for n in a.note] + [
         'Positions: %d active components; %d moved while squaring or exporting.' % (len(before), len(moved)),
         'Fasteners: every bolt, nut, washer and anchor in %s_STR.STEP is turned about its own axis so its hex flats are square to the axes (positions and bolt axes unchanged; positions.txt matches this STEP; the model as exported is in %s_STR.as-modelled.STEP and positions.as-modelled.txt). ' % (a.ls, a.ls) + ' '.join(FASTSQ),
         "Subassemblies whose instances differ inside (the STEP shows each with its first instance's inside; details in flexcheck.txt): " + (FLEX[0] if FLEX else 'not checked'),
         "positions.txt columns: COMP, instance, file, <configuration>, transform, PartNo (last; from Document Manager: the configuration's, else its parent configuration's, else the file's, else blank).",
         '',
         'LED face (APEX-A49):'] + ['  ' + c.strip() for c in corner] + [
         '',
         'Times: ' + ' | '.join('%s %d s' % kv for kv in times.items())]
    open(os.path.join(rd, a.ls + '_SESTP notes.txt'), 'w', encoding='utf-8').write('\n'.join(L) + '\n')


def main():
    ap = argparse.ArgumentParser()
    sp = ap.add_subparsers(dest='cmd', required=True)
    r = sp.add_parser('run'); r.add_argument('--top', required=True); r.add_argument('--config', required=True)
    r.add_argument('--ls', required=True); r.add_argument('--count', action='store_true')
    r.add_argument('--plain', action='store_true', help='skip the squaring step (plain STEP; run folder marked "plain")')
    r.add_argument('--label', default='', help='a word for the run folder name and the notes, e.g. test')
    r.add_argument('--plain-shape', default='', help='parts (names, comma-separated) that are tubes or angles drawn as plain extrudes: squared with every body counted')
    r.add_argument('--note', action='append', default=[], help='a line for the notes file (repeatable)')
    r.add_argument('--keep-model', action='store_true', help='keep the sandbox model after a good run (it is always kept after a bad one)')
    r.add_argument('--triangles-led', action='store_true', help='the 250x250 triangle LED panels go to the LED STEP with the DL_APEX tiles, not the STR (Grant 1 Jan 2027, LS-08B-04; the LED report stays on DL_APEX)')
    r.add_argument('--full-check', action='store_true', help='END STEEL also cut every body the old way, to compare (test slot)')
    s = sp.add_parser('seed'); s.add_argument('--from', required=True); s.add_argument('--index', required=True); s.add_argument('--parts', required=True)
    t = sp.add_parser('tubes'); t.add_argument('folder')
    sp.add_parser('tidy', help='remove the sandbox model copies of every run (STEPs, notes and the cache stay)')
    a = ap.parse_args()
    if a.cmd == 'run' and not a.top.upper().startswith('P:\\'):
        sys.exit('--top must be a P:\\ file')
    sys.exit({'run': cmd_run, 'seed': cmd_seed, 'tubes': cmd_tubes, 'tidy': cmd_tidy}[a.cmd](a) or 0)


if __name__ == '__main__':
    main()
