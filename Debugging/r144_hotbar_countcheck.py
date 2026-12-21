#!/usr/bin/env python3
"""r144 scratch - verify the LogAoC_Ability category count in the genuine log
(scanner reported 200 vs rg's 100 - which is right, and why?)."""
import re, io
rx = re.compile(r'"category":"([^"]*)"')
n_cat = n_lit = n_second = 0
for line in io.open(r'D:\DEV\AOC\AOC-ROTP-CS\ClientLogs\AOC_replay.log', encoding='utf-8', errors='replace'):
    if 'LogAoC_Ability' in line:
        n_lit += 1
        g = rx.search(line)
        if g and g.group(1) == 'LogAoC_Ability':
            n_cat += 1
        elif 'LogAoC_Ability' in line[line.end() if False else 1:]:
            pass
    if line.count('LogAoC_Ability') >= 2:
        n_second += 1
print('literal-in-line lines:', n_lit)
print('first-category==LogAoC_Ability:', n_cat)
print('lines containing the token twice:', n_second)
