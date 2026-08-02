# -*- coding: utf-8 -*-
"""Why 271 channels lack fixture joins? Check fixture ch=85 vs client ChIndex alignment."""
import json, re, os
from collections import Counter

# Load fixture keys directly
fixture_path = r"D:\DEV\AOC\AOC-ROTP\tools\replay_decoded.txt"
ch_counter = Counter()
bunch_counter = Counter()
with open(fixture_path, encoding="utf-8", errors="replace") as f:
    for line in f:
        m = re.search(r'\[bunch\d+\]\s+ch=(\d+)\s+kind=(\S+)', line)
        if m:
            ch_counter[int(m.group(1))] += 1
            bunch_counter[m.group(2)] += 1

print("Fixture bunch kinds by channel (top 20):")
for ch, cnt in ch_counter.most_common(20):
    print(f"  ch={ch}: {cnt}")
print(f"\nTotal distinct ch in fixture: {len(ch_counter)}")
print(f"\nBunch kinds overall: {dict(bunch_counter.most_common())}")
