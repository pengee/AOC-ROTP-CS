# r53: walk the ch3 window B (993-996) content as the BackwardsCompatible_r record
# stream: [the export section][records: [packed handle][packed len][window]].
# The content = the 4 fragments concatenated (the exports ride inline in the pInit).
import struct, re, base64

SRC = r'D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer/Protocol/Emit/PlayerConfigWindowProbe.cs'
txt = open(SRC, encoding='utf-8').read()
blobs = []
for m in re.finditer(r'FromBase64String\((.*?)\)\s*;?', txt, re.S):
    parts = re.findall(r'"([A-Za-z0-9+/=]*)"', m.group(1))
    if parts: blobs.append(base64.b64decode(''.join(parts)))
winB = b''.join(blobs[5:9])
N = len(winB) * 8
bits = []
for b in winB:
    for i in range(8): bits.append('1' if (b >> i) & 1 else '0')
S = ''.join(bits)
print('window B bits:', N)

def rd(p, n):
    v = 0
    for i in range(n):
        if p + i < N and S[p+i] == '1': v |= 1 << i
    return v

def sip(p):
    v = 0; sh = 0
    while p + 8 <= N:
        cont = 1 if S[p] == '1' else 0
        c = rd(p+1, 7); p += 8
        v |= c << sh; sh += 7
        if not cont: return v, p
    return None, p

p = 0
# the export section: [bit0=0][u32 count][entries...]. The entry walk = the
# PackageMapExporter form: [guid 128][flags 8][if hasPath: the outer chain + the FString + the checksum?]
# - the entries = complex; use the DUMPER-7-free approach: parse with our known writer's form.
# Simpler: find the record-stream start by BRUTE walking the exports with the
# readExported shape used in PawnAppearanceEmitterTests... here: just parse count and
# then TRY the entry walk; on failure, report the failure point.
b0 = rd(p, 1); p += 1
count = rd(p, 32); p += 32
print('export bit0=%d count=%d' % (b0, count))

def read_exported(p, depth=0):
    guid = rd(p, 128); p += 128
    flags = rd(p, 8); p += 8
    hasPath = flags & 1
    noLoad = (flags >> 1) & 1
    hasChecksum = (flags >> 2) & 1
    res = {'guid': guid, 'flags': flags}
    if hasPath:
        # the outer = a recursive entry OR the 128-bit null terminator (the writer form)
        outerGuid = rd(p, 128)
        if outerGuid != 0 and depth < 6:
            p, outer = read_exported(p, depth+1)
            res['outer'] = outer
        else:
            p += 128  # the explicit null
        pathLen = rd(p, 32)
        if pathLen > 256:
            raise ValueError('pathLen %d @%d' % (pathLen, p))
        p += 32
        bs = bytearray()
        for i in range(pathLen):
            bs.append(rd(p, 8)); p += 8
        res['path'] = bytes(bs)
        if hasChecksum:
            res['checksum'] = rd(p, 32); p += 32
    return p, res

try:
    for e in range(count):
        p, exp = read_exported(p)
        print('exp[%d] guid=%016X flags=%02X path=%r' % (e, exp['guid'] & 0xFFFFFFFFFFFFFFFF, exp['flags'], exp.get('path')))
except Exception as ex:
    print('export walk failed at bit', p, ex)

# the content blocks (the 2.1 grammar): [2-bit hdr][if !actor: guid 128][stably 1]
# [if !stably: deleted 1 (+ the class/outer)][SIP payload][the payload = the records]
blocks = []
while p + 32 <= N:
    hdr = rd(p, 2); p += 2
    if hdr & 1:  # the actor-root
        plen, p2 = sip(p)
        blocks.append(('ACTOR', hdr, plen, p2))
        p = p2 + (plen or 0)
        if plen == 0: break
        continue
    guid = rd(p, 128); p += 128
    stably = rd(p, 1); p += 1
    if stably:
        plen, p2 = sip(p)
        blocks.append(('STABLE %012X' % (guid & 0xFFFFFFFFFFFF), hdr, plen, p2))
        p = p2 + (plen or 0)
        continue
    deleted = rd(p, 1); p += 1
    if deleted:
        cr = rd(p, 8); p += 8
        blocks.append(('DELETE %012X cr=%d' % (guid & 0xFFFFFFFFFFFF, cr), hdr, 0, p))
        continue
    classGuid = rd(p, 128); p += 128
    outerIsActor = rd(p, 1); p += 1
    if not outerIsActor:
        p += 128
    plen, p2 = sip(p)
    blocks.append(('DYN %012X class=%012X' % (guid & 0xFFFFFFFFFFFF, classGuid & 0xFFFFFFFFFFFF), hdr, plen, p2))
    p = p2 + (plen or 0)
print('blocks:', len(blocks))
for label, hdr, plen, vstart in blocks[:20]:
    print('%-34s hdr=%d payloadBits=%s start=%d head=%s' % (label, hdr, plen, vstart, S[vstart:vstart+40]))
if p < N:
    print('remaining:', N - p)
