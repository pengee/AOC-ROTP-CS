# helper: region-955 content bits (LSB-first) from the probe source's byte literal
import re

SRC = r'D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer/Protocol/Emit/AppearanceChainRegionProbe.cs'
txt = open(SRC, 'r', encoding='utf-8').read()
m = re.search(r'byte\[\]\s*Content\s*=\s*\[(.*?)\];', txt, re.S)
raw = bytes(int(x) for x in re.findall(r'\d+', m.group(1)))

_cache = None
def region_bits():
    global _cache
    if _cache is None:
        out = []
        for b in raw:
            for i in range(8):
                out.append('1' if (b >> i) & 1 else '0')
        _cache = out
    return _cache
