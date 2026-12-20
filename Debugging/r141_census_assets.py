# r141 census (9): asset-side negative/positive classification from AssetRegistry.json.
# Scan ObjectPath lines for the bar/GCD/stats/XP keywords; bucket by top folder; print
# distinct asset-name samples per bucket so the report can say WHAT the hits are.
import re, json, collections

AR = r'D:/DEV/AOC/Extracted/Exports/AOC/AssetRegistry.json'
PATS = ['ActionBar', 'Hotbar', 'Loadout', 'GCD', 'LevelUpCurve', 'Quickbar',
        'ClassStat', 'StartingStat', 'Starter', 'Preset', 'Cooldown', 'XP',
        'LevelUp', 'Bar_']
paths = []
with open(AR, encoding='utf-8', errors='replace') as f:
    for line in f:
        if '"ObjectPath"' in line:
            m = re.search(r'"ObjectPath"\s*:\s*"([^"]+)"', line)
            if m:
                paths.append(m.group(1))
print(f'total ObjectPath entries: {len(paths)}')
for pat in PATS:
    hits = [p for p in paths if pat.lower() in p.lower()]
    if not hits:
        print(f'--- {pat}: 0')
        continue
    # bucket by first 3 folders
    buck = collections.Counter('/'.join(h.split('/')[:4]) for h in hits)
    names = sorted({h.split('/')[-1].split('.')[0] for h in hits})
    print(f'--- {pat}: {len(hits)} paths, {len(names)} distinct names')
    for b, c in buck.most_common(6):
        print(f'    {c:4d}  {b}')
    for n in names[:14]:
        print(f'      e.g. {n}')
