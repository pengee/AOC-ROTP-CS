# r53: decode the ch3-996 design-map window's entry structure. The SDK shape =
# FDesignDataObjectId {i64 Guid, i64 TypeId, FName Name} = 24 bytes. The window =
# the 993 pInit (w/ exports) + the 994/995 conts + the 996 final; the content rides
# byte-aligned in the probe fragments. Steps: concatenate window B's content, locate
# the design-id family (the int64s with the 0x5429E4xx top), and map the entries.
import struct, re, base64, json

SRC = r'D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer/Protocol/Emit/PlayerConfigWindowProbe.cs'
txt = open(SRC, encoding='utf-8').read()
blobs = []
for m in re.finditer(r'FromBase64String\((.*?)\)\s*;?', txt, re.S):
    parts = re.findall(r'"([A-Za-z0-9+/=]*)"', m.group(1))
    if parts:
        blobs.append(base64.b64decode(''.join(parts)))
# window B = the last 4 fragments (993 pInit, 994/995 conts, 996 final)
winB = b''.join(blobs[5:9])
print('window B bytes:', len(winB))

def u64le(bs, off):
    return struct.unpack_from('<q', bs, off)[0]

# scan every 8-byte window for the design-id family: the top 16 bits = 0x5429
# (0x5429E4D51CE60000 -> the top = 0x5429); count the STRONG candidates
cands = []
for i in range(0, len(winB) - 8):
    v = struct.unpack_from('<Q', winB, i)[0]
    if 0x5429000000000000 <= v <= 0x542A000000000000:
        cands.append((i, v))
print('0x5429-family u64 hits (byte-aligned):', len(cands))
for i, v in cands[:40]:
    print('  @%6d  0x%016X (%d)' % (i, v, v))
