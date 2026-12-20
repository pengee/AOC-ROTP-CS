import struct, os
P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
data = open(P, 'rb').read()
# BASE id at 101679160, seven u32 10s at 101679132, stride 56, 18 rows
BASE_ID_OFF = 101679160
STRIDE = 56
NAMES = {0x634D499C567C: 'STR', 0x634D499C567A: 'DEX', 0x634D499C567B: 'CON',
         0x634D499C567F: 'INT', 0x634D499C567D: 'WIS', 0x634D499C567E: 'MEN'}
print('row layout guess: [7x u32 values][u64 id][u64 ??][u32 refA][u32 ??][u32 refB] = 56B')
for r in range(-1, 19):
    row = BASE_ID_OFF - 28 + r * STRIDE
    vals = struct.unpack_from('<7I', data, row)
    id_ = struct.unpack_from('<Q', data, row + 28)[0]
    unk = struct.unpack_from('<Q', data, row + 36)[0]
    ra = struct.unpack_from('<I', data, row + 44)[0]
    u20 = struct.unpack_from('<I', data, row + 48)[0]
    rb = struct.unpack_from('<I', data, row + 52)[0]
    # also f32 interpretation of the seven
    f = struct.unpack_from('<7f', data, row)
    print(f'r{r:2d} @{row}: vals={vals}')
    print(f'      f32={[round(x,3) for x in f]} id={id_:016X} unk={unk:016X} refA={ra:#x} u20={u20:#x} refB={rb:#x}')
