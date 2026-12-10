r"""fastsquare: turn every fastener in a structure STEP about its own bolt axis so its hex flats are square to the
assembly it sits in (Admin/Grant 11 Dec: Fiona dimensions bolts, nuts and washers in Revit; in the 8 Dec squared A-04
they came out at arbitrary turns, because kit fasteners are held by concentric mates only and the STEP shows every kit
with its first instance's turns).

Only the fasteners' placement directions change (each FAST- occurrence's ITEM_DEFINED_TRANSFORMATION gets a new
AXIS2_PLACEMENT_3D with the same origin and the same bolt axis); every other entity and line of the file is kept as
it is. Kit definitions are shared, so each kit's fix applies to all its instances.

Per fastener product (file + configuration), from its own shape: the bolt axis (the axis of most cylindrical faces, one
of its own X/Y/Z) and the side-face angle about it (planar faces parallel to the axis, mod 60 degrees; round washers:
none, so one of its own axes is squared instead). Each occurrence is turned by the smallest angle that puts a flat face
(or, for a washer, an own axis) square to one of its parent's axes.

  <stepkit python> -P fastsquare.py <in _STR.STEP> <out .STEP> [--mode frame|flats] [--check] [--positions-in <run positions.txt> --positions-out <file>]
--positions-in/-out (11 Dec, for revit-fiona, which pairs STEP parts with positions.txt by rotation and position): writes
positions.txt with every changed instance's rotation and translation taken from the fixed STEP (exporter's format; other
lines unchanged) and checks it (1e-3, 1 mm); README.txt and fasteners.csv next to the input are copied to the output folder.
--mode: frame (default, 11 Dec for Revit's families: each part's own axes square to its parent, a hex may show a corner)
or flats (a hex flat square, the part frame then at 30/60 degrees). The check measures whichever is chosen.
--positions-only: <out .STEP> is already fixed; only the positions step runs (positions-in and -out may be the same file).
--check: re-reads both files with OCC and compares every occurrence: fasteners keep their origin and bolt axis
(0.01 mm, 0.01 deg), every other occurrence is unchanged, and it reports how square the flats are to the top's axes
before and after. Exit: 0 written (and checked, if asked), 1 the check failed, 2 bad input.
Run with the Python that has OCP (stepkit's README), -P not -I: OCP is in its user site-packages.
"""
import math, re, sys, time
from collections import Counter, defaultdict

sys.path.insert(0, r'C:\code\apex')

ENT = re.compile(r'#(\d+)\s*=\s*(.*?);\s*(?=#\d+\s*=|ENDSEC)', re.S)
REF = re.compile(r'#(\d+)')


def parse(text):
    """{id: raw entity text after '=' (no ';')} for the DATA section."""
    start = text.index('DATA;') + 5
    end = text.index('ENDSEC;', start)
    return {int(m.group(1)): m.group(2) for m in ENT.finditer(text[start:end] + 'ENDSEC')}, end


def nums(raw):
    return [float(x) for x in re.findall(r'[-+]?\d+\.?\d*(?:[eE][-+]?\d+)?', raw.split('(', 2)[2])] if raw.count('(') >= 2 else []


def vec(ents, i):
    m = re.search(r'\(\s*([^()]*)\)\s*\)\s*$', ents[i])
    return [float(x) for x in m.group(1).split(',')]


def unit(v):
    n = math.sqrt(sum(x * x for x in v)); return [x / n for x in v]


def cross(a, b):
    return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]


def dot(a, b):
    return sum(x * y for x, y in zip(a, b))


def rot(v, k, ang):
    """v turned by ang (radians) about the unit vector k (Rodrigues)."""
    c, s = math.cos(ang), math.sin(ang)
    kxv = cross(k, v); kd = dot(k, v)
    return [v[i] * c + kxv[i] * s + k[i] * kd * (1 - c) for i in range(3)]


# 'frame' (default since 11 Dec, revit-fiona: Revit's bolt and nut families take their reference planes from the part
# frame): each fastener's own axes are squared onto its parent's (mod 90), so a hex may show a corner. 'flats': a hex flat
# is squared instead (mod 60), so the part frame may sit at 30 or 60 degrees.
MODE = 'frame'


def geometry(step_file):
    """fastener_geometry, with the flat angle replaced by the part frame (0 deg, mod 90) in 'frame' mode."""
    g = fastener_geometry(step_file)
    return {k: (v if v is None or MODE == 'flats' else (v[0], 0.0, 90.0)) for k, v in g.items()}


def fastener_geometry(step_file):
    """{product name: (bolt axis index, flat angle in degrees from the next own axis toward the one after, period)}"""
    from stepkit import occ
    from OCP.TopExp import TopExp_Explorer
    from OCP.TopAbs import TopAbs_FACE
    from OCP.TopoDS import TopoDS
    from OCP.BRepAdaptor import BRepAdaptor_Surface
    from OCP.GeomAbs import GeomAbs_Cylinder, GeomAbs_Plane
    root, doc, _ = occ.read_tree(step_file)
    out = {}
    for n in root.walk():
        if n.children or not n.name.upper().startswith('FAST-') or n.name in out:
            continue
        cyl = Counter(); planes = []
        ex = TopExp_Explorer(n.shape, TopAbs_FACE)
        while ex.More():
            s = BRepAdaptor_Surface(TopoDS.Face(ex.Current()))
            if s.GetType() == GeomAbs_Cylinder:
                d = s.Cylinder().Axis().Direction()
                a = [abs(d.X()), abs(d.Y()), abs(d.Z())]
                if max(a) > 0.9999: cyl[a.index(max(a))] += 1
            elif s.GetType() == GeomAbs_Plane:
                d = s.Plane().Axis().Direction(); planes.append((d.X(), d.Y(), d.Z()))
            ex.Next()
        if not cyl:
            out[n.name] = None; continue
        b = cyl.most_common(1)[0][0]; o = [i for i in range(3) if i != b]
        angs = Counter(round(math.degrees(math.atan2(p[o[1]], p[o[0]])) % 60, 1) % 60 for p in planes if abs(p[b]) < 1e-6)
        out[n.name] = (b, angs.most_common(1)[0][0], 60.0) if angs else (b, 0.0, 90.0)
    return out


def square(in_file, out_file, say=print):
    t0 = time.time()
    geo = geometry(in_file)
    text = open(in_file, encoding='utf-8', errors='surrogateescape', newline='').read()
    ents, data_end = parse(text)
    head = lambda i: ents[i].lstrip().split('(', 1)[0].strip()
    # product name per PRODUCT_DEFINITION
    pname = {i: re.match(r"\s*PRODUCT\s*\(\s*'([^']*)'", r).group(1) for i, r in ents.items() if head(i) == 'PRODUCT'}
    pdf_prod = {i: int(REF.findall(r)[0]) for i, r in ents.items() if head(i).startswith('PRODUCT_DEFINITION_FORMATION')}
    pd_name = {i: pname.get(pdf_prod.get(int(REF.findall(r)[0]))) for i, r in ents.items() if head(i) == 'PRODUCT_DEFINITION'}
    nauo = {i: [int(x) for x in REF.findall(r)[:2]] for i, r in ents.items() if head(i) == 'NEXT_ASSEMBLY_USAGE_OCCURRENCE'}
    pds_of = {int(REF.findall(r)[0]): i for i, r in ents.items() if head(i) == 'PRODUCT_DEFINITION_SHAPE' and REF.findall(r) and int(REF.findall(r)[0]) in nauo}
    cdsr_rr = {int(REF.findall(r)[1]): int(REF.findall(r)[0]) for i, r in ents.items() if head(i) == 'CONTEXT_DEPENDENT_SHAPE_REPRESENTATION'}
    rr_idt = {}
    for i, r in ents.items():
        m = re.search(r'REPRESENTATION_RELATIONSHIP_WITH_TRANSFORMATION\s*\(\s*#(\d+)', r)
        if m: rr_idt[i] = int(m.group(1))
    idt_users = Counter(rr_idt.values())
    nxt = max(ents) + 1
    new_lines, idt_new = [], {}
    stats = Counter(); turned = []
    for n, (parent_pd, child_pd) in nauo.items():
        name = pd_name.get(child_pd) or ''
        if not name.upper().startswith('FAST-'):
            continue
        g = geo.get(name)
        if g is None:
            stats['no bolt axis found (left as is)'] += 1; continue
        b, phi, period = g
        idt = rr_idt[cdsr_rr[pds_of[n]]]
        if idt_users[idt] != 1:
            stats['placement shared (left as is)'] += 1; continue
        it1, it2 = [int(x) for x in REF.findall(ents[idt])[:2]]
        if head(it1) != 'AXIS2_PLACEMENT_3D':
            stats['not an AXIS2_PLACEMENT_3D (left as is)'] += 1; continue
        loc, zid, xid = [int(x) for x in REF.findall(ents[it1])[:3]]
        Z = unit(vec(ents, zid)); X = unit(vec(ents, xid)); X = unit([X[i] - dot(X, Z) * Z[i] for i in range(3)]); Y = cross(Z, X)
        axes = [X, Y, Z]                       # the fastener's own axes, in its parent's axes
        v = axes[b]; o = [i for i in range(3) if i != b]
        u1, u2 = axes[o[0]], axes[o[1]]
        nrm = [math.cos(math.radians(phi)) * u1[i] + math.sin(math.radians(phi)) * u2[i] for i in range(3)]   # a flat's normal
        best = None
        for e in ([1, 0, 0], [0, 1, 0], [0, 0, 1]):
            p = [e[i] - dot(e, v) * v[i] for i in range(3)]
            if math.sqrt(dot(p, p)) < 0.3:
                continue
            p = unit(p)
            d = math.atan2(dot(v, cross(nrm, p)), dot(nrm, p))           # turn about v that brings the flat onto p
            per = math.radians(period)
            d = (d + per / 2) % per - per / 2
            if best is None or abs(d) < abs(best):
                best = d
        if best is None or abs(math.degrees(best)) < 1e-4:
            stats['already square'] += 1; continue
        newaxes = [axes[i] if i == b else rot(axes[i], v, best) for i in range(3)]
        nz, nx = newaxes[2], newaxes[0]
        f = lambda w: ', '.join('%.15f' % (0.0 if abs(c) < 1e-15 else c) for c in w)
        new_lines += ["#%d = DIRECTION ( 'NONE',  ( %s ) ) ;" % (nxt, f(nz)), "#%d = DIRECTION ( 'NONE',  ( %s ) ) ;" % (nxt + 1, f(nx)),
                      "#%d = AXIS2_PLACEMENT_3D ( 'NONE', #%d, #%d, #%d ) ;" % (nxt + 2, loc, nxt, nxt + 1)]
        idt_new[idt] = (it1, nxt + 2); nxt += 3
        stats['turned'] += 1; turned.append(abs(math.degrees(best)))

    # Bolt kits (MDL-...) whose parts are all fasteners on one bolt line: the kit itself may sit turned about that line
    # (concentric mates only). Its fasteners are square to the kit now, so turn each kit occurrence about its bolt line
    # until the kit's own axes are square to its parent's (mod 90). Every fastener in it keeps its origin and bolt axis.
    kids = defaultdict(list)
    for n, (ppd, cpd) in nauo.items():
        kids[ppd].append(n)
    kit_line = {}                                  # kit product definition -> (point, direction) of its bolt line, kit axes
    for pd, ns in kids.items():
        if not (pd_name.get(pd) or '').upper().startswith('MDL-'):
            continue
        pts, dirs, ok = [], [], True
        for n in ns:
            cname = pd_name.get(nauo[n][1]) or ''
            g = geo.get(cname)
            if not cname.upper().startswith('FAST-') or g is None:
                ok = False; break
            idt = rr_idt[cdsr_rr[pds_of[n]]]
            it1 = int(REF.findall(ents[idt])[0])
            loc, zid, xid = [int(x) for x in REF.findall(ents[it1])[:3]]
            Z = unit(vec(ents, zid)); X = unit(vec(ents, xid)); X = unit([X[i] - dot(X, Z) * Z[i] for i in range(3)])
            pts.append(vec(ents, loc)); dirs.append([X, cross(Z, X), Z][g[0]])
        if not ok:
            stats['kits not all fasteners (kit left as is)'] += 1
        if not ok or not pts:
            continue
        d0 = dirs[0]
        if any(abs(abs(dot(d, d0)) - 1) > 1e-6 for d in dirs) or \
           any(math.sqrt(dot(c, c)) > 0.01 for c in (cross([p[i] - pts[0][i] for i in range(3)], d0) for p in pts)):
            stats['kits with more than one bolt line (kit left as is)'] += 1
            continue
        kit_line[pd] = (pts[0], d0)
    kit_turned = []
    for n, (ppd, cpd) in nauo.items():
        if cpd not in kit_line:
            continue
        idt = rr_idt[cdsr_rr[pds_of[n]]]
        if idt_users[idt] != 1:
            stats['kit placement shared (left as is)'] += 1; continue
        it1 = int(REF.findall(ents[idt])[0])
        loc, zid, xid = [int(x) for x in REF.findall(ents[it1])[:3]]
        Z = unit(vec(ents, zid)); X = unit(vec(ents, xid)); X = unit([X[i] - dot(X, Z) * Z[i] for i in range(3)]); Y = cross(Z, X)
        O = vec(ents, loc)
        pl, vl = kit_line[cpd]
        tp = lambda w: [w[0] * X[i] + w[1] * Y[i] + w[2] * Z[i] for i in range(3)]   # kit axes -> parent axes
        v = unit(tp(vl)); p = [O[i] + tp(pl)[i] for i in range(3)]
        best = None
        for u in (X, Y, Z):                       # a kit axis across the bolt line, squared onto a parent axis (mod 90)
            uu = [u[i] - dot(u, v) * v[i] for i in range(3)]
            if math.sqrt(dot(uu, uu)) < 0.3: continue
            uu = unit(uu)
            for e in ([1, 0, 0], [0, 1, 0], [0, 0, 1]):
                q = [e[i] - dot(e, v) * v[i] for i in range(3)]
                if math.sqrt(dot(q, q)) < 0.3: continue
                q = unit(q)
                d = math.atan2(dot(v, cross(uu, q)), dot(uu, q)); per = math.pi / 2
                d = (d + per / 2) % per - per / 2
                if best is None or abs(d) < abs(best): best = d
        if best is None or abs(math.degrees(best)) < 1e-4:
            stats['kits already square'] += 1; continue
        nX, nZ = rot(X, v, best), rot(Z, v, best)
        nO = [p[i] + rot([O[k] - p[k] for k in range(3)], v, best)[i] for i in range(3)]
        f = lambda w: ', '.join('%.15f' % (0.0 if abs(c) < 1e-15 else c) for c in w)
        new_lines += ["#%d = CARTESIAN_POINT ( 'NONE',  ( %s ) ) ;" % (nxt, f(nO)),
                      "#%d = DIRECTION ( 'NONE',  ( %s ) ) ;" % (nxt + 1, f(nZ)), "#%d = DIRECTION ( 'NONE',  ( %s ) ) ;" % (nxt + 2, f(nX)),
                      "#%d = AXIS2_PLACEMENT_3D ( 'NONE', #%d, #%d, #%d ) ;" % (nxt + 3, nxt, nxt + 1, nxt + 2)]
        idt_new[idt] = (it1, nxt + 3); nxt += 4
        stats['kits turned about their bolt line'] += 1; kit_turned.append(abs(math.degrees(best)))
    # write: each changed ITEM_DEFINED_TRANSFORMATION points at its new placement; new entities before ENDSEC
    out = text[:data_end]
    for idt, (old, new) in idt_new.items():
        pat = re.compile(r'(#%d\s*=\s*ITEM_DEFINED_TRANSFORMATION\s*\([^;]*?)#%d\b' % (idt, old), re.S)
        out, k = pat.subn(lambda m: m.group(1) + '#%d' % new, out, count=1)
        if k != 1:
            raise RuntimeError('could not repoint #%d' % idt)
    nl = '\r\n' if '\r\n' in text[:2000] else '\n'
    out += nl.join(new_lines) + nl + text[data_end:]
    open(out_file, 'w', encoding='utf-8', errors='surrogateescape', newline='').write(out)
    say('FASTSQUARE\t%s\t%s%s\t(%.1f s)' % (', '.join('%s %d' % kv for kv in sorted(stats.items())),
        'fasteners turned by up to %.1f deg (median %.1f)' % (max(turned), sorted(turned)[len(turned) // 2]) if turned else '',
        '; kits turned by up to %.1f deg' % max(kit_turned) if kit_turned else '', time.time() - t0))
    say('FASTSQUARE\tbolt axis and flat angle per fastener: ' + '; '.join('%s %s' % (k, ('XYZ'[g[0]] + ' axis, flats at %g deg mod %g' % (g[1], g[2])) if g else 'none') for k, g in sorted(geo.items())))
    return stats


def check(in_file, out_file, say=print):
    """Both files read with OCC: every occurrence paired by tree position; fasteners keep origin and bolt axis, others are
    unchanged; how square each fastener's flats are to the top's axes, before and after."""
    from stepkit import occ
    geo = geometry(in_file)
    a, da, _ = occ.read_tree(in_file); b, db, _ = occ.read_tree(out_file)
    A, B = list(a.walk()), list(b.walk())
    if [n.names for n in A] != [n.names for n in B]:
        say('CHECK\tFAILED: the two trees differ'); return False
    worst_move = worst_axis = worst_other = 0.0; sq = {'before': [], 'after': []}
    for x, y in zip(A, B):
        Rx, tx = occ.trsf_to_rows(x.trsf); Ry, ty = occ.trsf_to_rows(y.trsf)
        Rx = [list(c) for c in zip(*Rx)]; Ry = [list(c) for c in zip(*Ry)]   # OCC: world = R * local, so own axis i = column i
        mv = max(abs(tx[i] - ty[i]) for i in range(3))
        g = geo.get(x.name) if x.name.upper().startswith('FAST-') and not x.children else None
        if x.children:
            continue                       # assemblies: judged by the parts in them (a bolt kit may turn about its bolt line)
        if g is None:
            worst_other = max(worst_other, mv, max(abs(Rx[i][j] - Ry[i][j]) for i in range(3) for j in range(3)))
            continue
        bi, phi, per = g
        worst_move = max(worst_move, mv)
        va, vb = Rx[bi], Ry[bi]                     # own axis bi in world (after the transpose above)
        worst_axis = max(worst_axis, math.degrees(math.acos(max(-1.0, min(1.0, dot(va, vb))))))
        for key, R in (('before', Rx), ('after', Ry)):
            o = [i for i in range(3) if i != bi]; v = R[bi]
            nrm = [math.cos(math.radians(phi)) * R[o[0]][k] + math.sin(math.radians(phi)) * R[o[1]][k] for k in range(3)]
            off = []
            for e in ([1, 0, 0], [0, 1, 0], [0, 0, 1]):
                p = [e[i] - dot(e, v) * v[i] for i in range(3)]
                if math.sqrt(dot(p, p)) < 0.3: continue
                p = unit(p); d = math.degrees(math.atan2(dot(v, cross(nrm, p)), dot(nrm, p)))
                off.append(abs((d + per / 2) % per - per / 2))
            sq[key].append(min(off) if off else 0.0)
    ok = worst_move <= 0.01 and worst_axis <= 0.01 and worst_other <= 1e-6
    def summ(xs):
        return '%d fasteners, %d within 0.1 deg of square to the top axes, worst %.2f deg' % (len(xs), sum(1 for x in xs if x <= 0.1), max(xs) if xs else 0)
    say('CHECK\t%s\tfastener origins moved at most %.4f mm, bolt axes turned at most %.4f deg; other occurrences changed at most %.2g'
        % ('OK' if ok else 'FAILED', worst_move, worst_axis, worst_other))
    what = 'part frames' if MODE == 'frame' else 'hex flats'
    say('CHECK\t%s before: ' % what + summ(sq['before']))
    say('CHECK\t%s after:  ' % what + summ(sq['after']))
    return ok


def _num(v, nd):
    s = ('%.' + str(nd) + 'f') % round(v, nd)
    s = s.rstrip('0').rstrip('.') if '.' in s else s
    return '0' if s in ('-0', '') else s


def rewrite_positions(in_step, out_step, pos_in, pos_out, say=print):
    """positions.txt to match the fixed STEP (revit-fiona pairs STEP parts with positions.txt by rotation and position):
    every instance whose placement changed (a fastener turned about its own axis, a bolt kit and the parts in it) gets
    its rotation and translation from the fixed STEP, in the exporter's format; every other line is kept as it is.
    Instances are matched to the ORIGINAL STEP with stepkit (exact there), then paired with the fixed STEP by tree position."""
    import os
    from stepkit import occ
    from stepkit.runs import Run
    from stepkit.model import Screen
    s = Screen(Run(os.path.dirname(os.path.abspath(pos_in))), step=in_step)
    if s.unmatched_step or s.unmatched_pos:
        say('POSITIONS\tnote: %d STEP parts and %d positions parts unmatched (left as they are)' % (len(s.unmatched_step), len(s.unmatched_pos)))
    b, db, _ = occ.read_tree(out_step)
    A, B = list(s.root.walk()), list(b.walk())
    if [n.names for n in A] != [n.names for n in B]:
        raise RuntimeError('the two STEP trees differ')
    new = {}
    for x, y in zip(A, B):
        if not x.inst:
            continue
        Rx, tx = occ.trsf_to_rows(x.trsf); Ry, ty = occ.trsf_to_rows(y.trsf)
        if max(abs(tx[i] - ty[i]) for i in range(3)) < 1e-6 and max(abs(Rx[i][j] - Ry[i][j]) for i in range(3) for j in range(3)) < 1e-9:
            continue
        m = [Ry[i][j] for j in range(3) for i in range(3)]          # the exporter's order: m[3j+i] = R[i][j]
        new[x.inst] = ' '.join(_num(v, 5) for v in m) + ' | ' + ' '.join(_num(v, 3) for v in ty)
    raw = open(pos_in, encoding='utf-8', newline='').read()
    nl = '\r\n' if '\r\n' in raw else '\n'
    out, n = [], 0
    for line in raw.split(nl):
        f = line.split('\t')
        if len(f) >= 5 and f[0] == 'COMP' and f[1] in new:
            f[4] = new[f[1]]; line = '\t'.join(f); n += 1
        out.append(line)
    open(pos_out, 'w', encoding='utf-8', newline='').write(nl.join(out))
    # check: every changed instance now matches the fixed STEP within revit-fiona's limits (1e-3 rotation, 1 mm)
    from stepkit.runs import read_positions
    P = {p['path']: p for p in read_positions(pos_out)}
    worst_r = worst_t = 0.0
    for y, x in zip(B, A):
        if not x.inst or x.inst not in P:
            continue
        Ry, ty = occ.trsf_to_rows(y.trsf); p = P[x.inst]
        worst_r = max(worst_r, max(abs(Ry[i][j] - p['R'][i][j]) for i in range(3) for j in range(3)))
        worst_t = max(worst_t, max(abs(ty[i] - p['t'][i]) for i in range(3)))
    ok = worst_r <= 1e-3 and worst_t <= 1.0
    say('POSITIONS\t%s\t%d lines rewritten; every matched instance against the fixed STEP: rotation within %.1e, position within %.3f mm'
        % ('OK' if ok else 'FAILED', n, worst_r, worst_t))
    return ok


def main(a):
    if len(a) < 2:
        print(__doc__); return 2
    import os, shutil
    opt = lambda k: a[a.index(k) + 1] if k in a else None
    if '--positions-only' not in a:        # --positions-only: <out .STEP> is already the fixed STEP; only rewrite positions
        global MODE
        if '--mode' in a:
            MODE = opt('--mode')
            if MODE not in ('frame', 'flats'):
                print('--mode frame|flats'); return 2
        square(a[0], a[1])
    ok = True
    if '--check' in a:
        ok = check(a[0], a[1])
    if opt('--positions-in') and opt('--positions-out'):
        ok = rewrite_positions(a[0], a[1], opt('--positions-in'), opt('--positions-out')) and ok
        src, dst = os.path.dirname(os.path.abspath(opt('--positions-in'))), os.path.dirname(os.path.abspath(opt('--positions-out')))
        if src != dst:
            for fn in ('README.txt', 'fasteners.csv'):
                if os.path.exists(os.path.join(src, fn)) and not os.path.exists(os.path.join(dst, fn)):
                    shutil.copy2(os.path.join(src, fn), os.path.join(dst, fn)); print('COPIED\t' + fn)
    return 0 if ok else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
