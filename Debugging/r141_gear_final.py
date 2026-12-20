# r141 FINAL dig: (1) recover ROW 0's row key (its header straddles the section-289 boundary),
# (2) re-verify all 8 row headers from raw bytes, (3) apply the fixture-anchored rid->wire-slot
# law to every row entry and print the per-class kit with sec161 names.
import struct, json, os

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'
data = open(P, 'rb').read()
OFF289, SIZE289 = 101674564, 4565
blob_off = [16, 632, 1200, 1728, 2344, 2872, 3400, 4016]  # first ENTRY of each row (parsed table)
names = json.load(open(os.path.join(OUT, 'r141_sec161_guid_names.json')))

# r139 law (ArchetypeProfile.ClassDisplayRows): tail16 = 0x5677 + ECharacterClass ordinal.
TAIL2CLASS = {0x5678: 'Ranger', 0x5679: 'Bard', 0x567A: 'Cleric', 0x567B: 'Fighter',
              0x567C: 'Rogue', 0x567D: 'Summoner', 0x567E: 'Tank', 0x567F: 'Mage'}

# rid -> wire slot, anchored from the Bard row (rids[3]) against ItemStorageTable.StartingEquipment
RID2SLOT = {0x1cbf0d: 1, 0x1cbf24: 2, 0x1cbf50: 5, 0x1cbf65: 6, 0x1cc00a: 17, 0x1cc021: 15,
            0x1cc039: 23, 0x1cc0ae: 26, 0x1cc0c6: 29, 0x1cc0da: 33, 0x42cd29: 35, 0x42cf56: 38,
            0x1cc135: 16}

print('== raw header at the section boundary (R0, header starts BEFORE the section) ==')
print('pre-40:', data[OFF289 - 40:OFF289].hex(' '))
print('blob[0:16]:', data[OFF289:OFF289 + 16].hex(' '))
# hypothesis: 44-byte header = [u32 pad][u64 key][u64 0][u64 ptrA][u32 0][u64 ptrB][u32 count]
hdr = data[OFF289 - 28:OFF289 + 16]
if len(hdr) == 44:
    pad, key, z, ptrA, z2, ptrB, cnt = (struct.unpack_from('<I', hdr, 0)[0],
        struct.unpack_from('<Q', hdr, 4)[0] & 0xFFFFFFFFFFFF, struct.unpack_from('<Q', hdr, 12)[0],
        struct.unpack_from('<Q', hdr, 20)[0], struct.unpack_from('<I', hdr, 28)[0],
        struct.unpack_from('<Q', hdr, 32)[0], struct.unpack_from('<I', hdr, 40)[0])
    print(f'R0 header-by-hypothesis: pad={pad:#x} key={key:#014x} z={z} ptrA={ptrA:#x} z2={z2} ptrB={ptrB:#x} cnt={cnt}')

print()
print('== R1..R7 headers (44 bytes ending at first-entry offset) ==')
keys = [None]
for i, e in enumerate(blob_off[1:], start=1):
    h = OFF289 + e - 44
    raw = data[h:OFF289 + e]
    pad, key, z, ptrA, z2, ptrB, cnt = (struct.unpack_from('<I', raw, 0)[0],
        struct.unpack_from('<Q', raw, 4)[0] & 0xFFFFFFFFFFFF, struct.unpack_from('<Q', raw, 12)[0],
        struct.unpack_from('<Q', raw, 20)[0], struct.unpack_from('<I', raw, 28)[0],
        struct.unpack_from('<Q', raw, 32)[0], struct.unpack_from('<I', raw, 40)[0])
    keys.append(key)
    cls = TAIL2CLASS.get(key & 0xFFFF, '?')
    print(f'R{i}: key={key:#014x} tail={key & 0xFFFF:#06x} -> {cls:9s} cnt={cnt} pad={pad:#x} z={z} z2={z2}')

print()
print('== per-row kits (rid->slot anchored; design id -> sec161 name) ==')
rows = json.load(open(os.path.join(OUT, 'r141_sec289_rows.json')))['rows']
result = {}
for i, row in enumerate(rows):
    key = keys[i]
    cls = TAIL2CLASS.get(key & 0xFFFF if key else 0, 'R0?')
    print(f'-- R{i} key={key and hex(key)} ({cls}) n={len(row)}')
    out_rows = []
    for off, rid, ds in row:
        v = int(ds)
        nm = names.get(ds) or '(NO sec161 name)'
        slot = RID2SLOT.get(rid)
        s = f'{slot}' if slot is not None else f'rid{rid:#x}?'
        print(f'   slot={s:10s} {v =:#018x}  {nm}')
        out_rows.append({'rid': rid, 'slot': slot, 'id': hex(v), 'name': nm})
    result[f'R{i}'] = {'key': key and hex(key), 'class': cls, 'rows': out_rows}
json.dump(result, open(os.path.join(OUT, 'r141_kit_final.json'), 'w'), indent=1)
print('wrote r141_kit_final.json')
