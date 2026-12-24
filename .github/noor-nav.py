#!/usr/bin/env python3
"""Drive the Noor app on the emulator with adb + uiautomator dumps."""
import os, re, subprocess, sys, time, xml.etree.ElementTree as ET

OUT = 'out'
os.makedirs(OUT, exist_ok=True)

def sh(cmd, timeout=120):
    p = subprocess.run(cmd, shell=True, capture_output=True, text=True, timeout=timeout)
    return (p.stdout or '') + (p.stderr or '')

def dump(label):
    sh('adb shell uiautomator dump /sdcard/ui.xml >/dev/null 2>&1')
    xml = sh('adb shell cat /sdcard/ui.xml')
    open(f'{OUT}/ui_{label}.xml', 'w').write(xml)
    nodes = []
    try:
        root = ET.fromstring(xml)
    except Exception as e:
        print(f'[{label}] dump parse failed: {e}'); return nodes
    for n in root.iter('node'):
        t = (n.get('text') or '').strip()
        d = (n.get('content-desc') or '').strip()
        b = n.get('bounds') or ''
        if t or d:
            nodes.append((t or d, b))
    print(f'[{label}] visible text nodes ({len(nodes)}):')
    for t, b in nodes[:80]:
        print(f'    "{t}"  {b}')
    return nodes

def parse_bounds(b):
    m = re.match(r'\[(\d+),(\d+)\]\[(\d+),(\d+)\]', b or '')
    if not m: return None
    x1, y1, x2, y2 = map(int, m.groups())
    return (x1 + x2) // 2, (y1 + y2) // 2

def find(nodes, target):
    for t, b in nodes:
        if target in t:
            c = parse_bounds(b)
            if c: return c, t
    return None, None

def main():
    steps = sys.argv[1] if len(sys.argv) > 1 else ''
    for step in [s.strip() for s in steps.split(';') if s.strip()]:
        kind, _, arg = step.partition(':')
        if kind == 'dump':
            dump(arg or 'step')
        elif kind == 'shot':
            sh(f'adb exec-out screencap -p > {OUT}/{arg}.png')
            print(f'[shot] {arg}')
        elif kind == 'sleep':
            time.sleep(float(arg or 2))
        elif kind == 'stopapp':
            sh('adb shell am force-stop com.sosta.noor')
            print('[stopapp]')
        elif kind == 'startapp':
            print(sh('adb shell am start -W -n com.sosta.noor/.MainActivity').strip())
            time.sleep(6)
        elif kind == 'key':
            sh(f'adb shell input keyevent {arg}')
            print(f'[key] {arg}')
        elif kind == 'tap':
            nodes = dump('pre_' + re.sub(r'\W+', '', arg)[:12])
            c, t = find(nodes, arg)
            if c:
                sh(f'adb shell input tap {c[0]} {c[1]}')
                print(f'[tap] "{t}" at {c}')
            else:
                print(f'[tap] MISS "{arg}"')
        elif kind == 'tapxy':
            x, y = arg.split(',')
            sh(f'adb shell input tap {int(x)} {int(y)}')
            print(f'[tapxy] {x},{y}')
        elif kind == 'tapfrac':
            fx, fy = [float(v) for v in arg.split(',')]
            size = sh('adb shell wm size').strip()
            m = re.search(r'(\d+)x(\d+)', size)
            w, h = int(m.group(1)), int(m.group(2))
            sh(f'adb shell input tap {int(w*fx)} {int(h*fy)}')
            print(f'[tapfrac] {fx},{fy} -> {int(w*fx)},{int(h*fy)} (screen {w}x{h})')
        elif kind == 'swipe':
            x1, y1, x2, y2 = arg.split(',')
            sh(f'adb shell input swipe {x1} {y1} {x2} {y2} 300')
            print(f'[swipe] {arg}')
        else:
            print(f'[?] unknown step {step}')

main()
