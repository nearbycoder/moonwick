#!/usr/bin/env python3
"""Summarises a forgiveness CSV (Bot -mw-forgive): per-zone mean success, the curve's rank correlation, the sawtooth
inside beacon segments and the success by hop kind. Usage: tools/forgive.py run.csv [--table]"""
import csv, sys, statistics as st
from collections import defaultdict

rows = list(csv.DictReader(open(sys.argv[1])))
for r in rows:
    r['s'] = float(r['s']); r['gap'] = float(r['gap']); r['dy'] = float(r['dy']); r['k'] = int(r['k']); r['toBeacon'] = int(r['toBeacon'])
zones = sorted({r['zone'] for r in rows})

def spearman(x, y):
    def rank(v):
        o = sorted(range(len(v)), key=lambda i: v[i]); rk = [0] * len(v)
        i = 0
        while i < len(o):
            j = i
            while j + 1 < len(o) and v[o[j + 1]] == v[o[i]]: j += 1
            for k in range(i, j + 1): rk[o[k]] = (i + j) / 2
            i = j + 1
        return rk
    rx, ry = rank(x), rank(y); mx, my = st.mean(rx), st.mean(ry)
    num = sum((a - mx) * (b - my) for a, b in zip(rx, ry))
    den = (sum((a - mx) ** 2 for a in rx) * sum((b - my) ** 2 for b in ry)) ** .5
    return num / den if den else 0

print(f"{'zone':14} {'hops':>5} {'mean s':>7} {'s<.4':>5} {'first3':>7} {'last3':>6} {'crux':>5}  kinds")
means = []
for z in zones:
    zr = [r for r in rows if r['zone'] == z]
    m = st.mean(r['s'] for r in zr); means.append(m)
    f3 = [r['s'] for r in zr if 1 <= r['k'] <= 3]; l3 = [r['s'] for r in zr if 0 <= r['toBeacon'] <= 2 and r['k'] > 3]
    cr = [r['s'] for r in zr if r['crux'] == '1']
    kinds = defaultdict(int)
    for r in zr: kinds[r['hop']] += 1
    ks = " ".join(f"{k}:{100 * v // len(zr)}" for k, v in sorted(kinds.items()))
    print(f"{z:14} {len(zr):5} {m:7.3f} {sum(r['s'] < .4 for r in zr):5} {st.mean(f3) if f3 else 0:7.3f} {st.mean(l3) if l3 else 0:6.3f} {st.mean(cr) if cr else 0:5.2f}  {ks}")
idx = list(range(len(zones)))
print(f"overall mean s {st.mean(r['s'] for r in rows):.3f}; Spearman(zone, 1-s) = {spearman(idx, [1 - m for m in means]):.3f}")
if len(means) >= 12: print(f"z12 mean {means[11]:.3f} vs z10 {means[9]:.3f} ({'below' if means[11] < means[9] else 'NOT below'})")
f3 = [r['s'] for r in rows if 1 <= r['k'] <= 3]; l3 = [r['s'] for r in rows if 0 <= r['toBeacon'] <= 2 and r['k'] > 3]
# the crux run: the three hops that end on a beacon (k is 0 on the hop that lands on one; the CSV's crux column marks the run)
cr = [r['s'] for r in rows if r['crux'] == '1']
if f3 and l3: print(f"sawtooth: first 3 hops after a beacon {st.mean(f3):.3f}, two before one {st.mean(l3):.3f}, diff {st.mean(f3) - st.mean(l3):+.3f}")
if f3 and cr: print(f"sawtooth: first 3 hops after a beacon {st.mean(f3):.3f}, crux run (last 3 into one) {st.mean(cr):.3f}, diff {st.mean(f3) - st.mean(cr):+.3f}")
print("by kind:")
for k in sorted({r['hop'] for r in rows}):
    kr = [r['s'] for r in rows if r['hop'] == k]
    print(f"  {k:7} {len(kr):5} mean {st.mean(kr):.3f}")
seqs = sorted({r['seq'] for r in rows if r['seq'] != '-'})
if seqs:
    print("sequences:")
    for q in seqs:
        kr = [r['s'] for r in rows if r['seq'] == q]
        print(f"  {q:14} {len(kr):4} mean {st.mean(kr):.3f}")
if '--table' in sys.argv:
    # mean s by kind, gap bin (.5 m) and dy bin (.5 m), for the generator's lookup
    t = defaultdict(list)
    for r in rows:
        t[(r['hop'], round(r['gap'] * 2) / 2, round(r['dy'] * 2) / 2)].append(r['s'])
    for key in sorted(t):
        if len(t[key]) >= 4: print(f"TABLE {key[0]} {key[1]:.1f} {key[2]:.1f} {st.mean(t[key]):.3f} {len(t[key])}")
