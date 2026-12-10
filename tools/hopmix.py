#!/usr/bin/env python3
"""Hop mix per zone from a bot log (tools/bot.sh output) and the chi-square statistic of zone x hop kind: how much the
zones differ in the moves they ask for. Climb = a Jump that needs a clamber (dy over 1.45 m, 2.2 m in low gravity).
Usage: tools/hopmix.py bot.txt"""
import sys, re
from collections import defaultdict
c = defaultdict(lambda: defaultdict(int)); kinds = set(); pieces = defaultdict(lambda: defaultdict(int))
for line in open(sys.argv[1]):
    m = re.match(r'^(ok  |FAIL)\s+(\d+)\s+(\S+)\s+(\S+)\s+gap\s+(-?[\d.]+)\s+dy\s+(-?[\d.]+)\s+(\S+)', line)
    if not m: continue
    z, h, dy, piece = m.group(3), m.group(4), float(m.group(6)), m.group(7)
    if h == 'Jump' and dy > (2.2 if z.startswith('z12') else 1.45): h = 'Climb'
    c[z][h] += 1; kinds.add(h); pieces[z][piece] += 1
kinds = sorted(kinds); zones = sorted(c)
print(f"{'zone':14} {'n':>4} " + " ".join(f"{k:>6}" for k in kinds))
for z in zones:
    n = sum(c[z].values())
    print(f"{z:14} {n:4} " + " ".join(f"{100 * c[z][k] / n:5.0f}%" for k in kinds))
N = sum(sum(c[z].values()) for z in zones); chi = 0
for z in zones:
    nz = sum(c[z].values())
    for k in kinds:
        nk = sum(c[x][k] for x in zones); e = nz * nk / N
        if e > 0: chi += (c[z][k] - e) ** 2 / e
print(f"chi2 = {chi:.0f} (zones {len(zones)}, kinds {len(kinds)}, hops {N}); Cramer's V = {(chi / (N * (min(len(zones), len(kinds)) - 1))) ** .5:.3f}")
crates = {z: pieces[z].get('crate_a', 0) for z in zones if pieces[z].get('crate_a', 0) and not z.startswith('z01')}
print("crate_a outside z01:", crates if crates else 0)
for z in zones:
    if 'Lift' in kinds: pass
print("Lift hops:", {z: c[z]['Lift'] for z in zones if c[z]['Lift']})
