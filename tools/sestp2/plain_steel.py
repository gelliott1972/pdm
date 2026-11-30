r"""plain_steel: fill a plain run's steel side and END STEEL (APEX-A67) from its STEP, with stepkit (30 Nov, Admin).

SwSestp2 export --plain skips the per-body steel sweep, so its _LED.txt has "steel side: from the STEP" in the AXES line
and "END STEEL\tnot measured: a plain run (export --plain)". This measures both on the run's STR STEP + positions.txt with
stepkit's endsteel (same definition as the exporter; matched it on A-06 and B-04) and writes them into _LED.txt in the
exporter's own wording. Read-only on everything else.

  <stepkit python> -P plain_steel.py <run folder> <LS>      (-P, not -I: OCP is in the user site-packages)
Run with the Python that has OCP (stepkit's README): C:\Users\grant\AppData\Local\Programs\Python\Python312\python.exe
Prints PLAIN STEEL lines; exit 0 filled, 1 not measured (the lines say why; _LED.txt keeps the placeholders), 2 bad input.
"""
import os, re, sys, time

APEX = r'C:\code\apex'
SIDE_PLACEHOLDER = 'steel side: from the STEP'
ES_PLACEHOLDER = 'END STEEL\tnot measured: a plain run (export --plain)'


def num(v):
    """The exporter's Mm() style: up to 3 decimals, no trailing zeros."""
    return ('%.3f' % v).rstrip('0').rstrip('.') if v is not None else '?'


def main(a):
    if len(a) != 2:
        print(__doc__); return 2
    rd, ls = a
    led = os.path.join(rd, ls + '_LED.txt')
    if not os.path.exists(led):
        print('PLAIN STEEL\tnot measured: no', led); return 1
    sys.path.insert(0, APEX)
    t0 = time.time()
    from stepkit.runs import Run
    from stepkit.model import Screen
    from stepkit import endsteel
    from stepkit.clash import bodies
    run = Run(rd)
    s = Screen(run)
    t1 = time.time()
    txt = open(led, encoding='utf-8').read()
    lines = txt.splitlines()

    # the steel side: steel bodies along the front face's outward axis, against the LED face plane
    ff = endsteel._front_face(run)
    if ff is None:
        print('PLAIN STEEL\tnot measured: no LED corner/axes in the LED notes'); return 1
    info = run.led_corner()
    out = info['out']
    jn = [i for i in range(3) if abs(out[i]) > 0.5][0]
    face = ff[3]                                   # X lo, X hi, Y lo, Y hi, Z lo, Z hi (mm)
    plane = face[2 * jn + 1] if out[jn] > 0 else face[2 * jn]
    bs = [b for b in bodies(s) if b[0].kind == 'steel']
    if not bs:
        side = 'no steel found'
    else:
        slo = min(b[3][jn] for b in bs); shi = max(b[3][jn + 3] for b in bs)
        side = 'steel at %s %s than the LED face' % ('larger' if (slo + shi) / 2 > plane else 'smaller', 'xyz'[jn])
    t2 = time.time()

    # END STEEL, in the exporter's wording
    r = endsteel.measure(s)
    t3 = time.time()
    cy = re.search(r'LED CORNER\t.*?\tY (-?[\d.]+)\t', txt)
    wrap = re.search(r'LED CORNER\t.*\(front: the vertical face with the most tiles, facing (.+? \(-?\d+ -?\d+ -?\d+\))', txt)
    if not r.get('ok'):
        es = None; why = r.get('why', '?')
    elif r.get('any_left') is None and r.get('any_right') is None:
        es = 'END STEEL\tnot measured: no steel in a 1 mm slice just above the LED corner\'s height (Y %s)' % (cy.group(1) if cy else '?')
    else:
        mem = 'none in the slice' if r.get('members_left') is None and r.get('members_right') is None else \
            'left %s\tright %s' % (num(r['members_left']), num(r['members_right']))
        es = ('END STEEL\talong the screen, from each LED end (left, right seen from the front) to the outermost steel face, in a 1 mm slice just above the LED corner\'s height (Y %s), mm, positive = steel beyond the LED end, negative = inside it:'
              % (cy.group(1) if cy else '?')
              + '\tany steel: left %s\tright %s' % (num(r['any_left']), num(r['any_right']))
              + '\tmembers (tube or angle): ' + mem
              + ('\t(front face %s)' % wrap.group(1) if wrap else ''))

    n_side = n_es = 0
    for i, l in enumerate(lines):
        if l.startswith('AXES\t') and SIDE_PLACEHOLDER in l:
            lines[i] = l.replace(SIDE_PLACEHOLDER, side); n_side += 1
        elif l == ES_PLACEHOLDER and es:
            lines[i] = es; n_es += 1
    if n_side or n_es:
        open(led, 'w', encoding='utf-8', newline='\r\n').write('\n'.join(lines) + '\n')
    print('PLAIN STEEL\tsteel side (%d steel bodies): %s\t%s' % (len(bs), side, 'written' if n_side else 'NOT written (no placeholder in the AXES line)'))
    print('PLAIN STEEL\tEND STEEL: %s\t%s' % (es.split('\t', 1)[1][:40] + '...' + es[-120:] if es else 'not measured: ' + why,
                                              'written' if n_es else 'NOT written'))
    print('PLAIN STEEL\ttimes: read STEP + match %.1f s, side %.1f s, END STEEL %.1f s (%s bodies cut)' % (t1 - t0, t2 - t1, t3 - t2, r.get('bodies_cut', '?')))
    return 0 if (n_side and n_es) else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
