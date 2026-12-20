# r139 verification v2: the sec43/24 ids are 6-byte LE design ids. Per-section occurrence
# counts of the 8 trailing class row-ids (and the 2 off-pattern ids) in CLASS sec43 vs PAIR sec24.
import struct, re

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
whole = open(P, 'rb').read()
SEC43 = whole[12275869:12275869 + 4300]
SEC24 = whole[12102675:12102675 + 12839]

ids = {
    'Ranger   62CEC1ED5678': 0x000062CEC1ED5678,
    'Bard*    62CEC20F5679': 0x000062CEC20F5679,
    'Cleric   62CEC23A567A': 0x000062CEC23A567A,
    'Fighter  62CEC256567B': 0x000062CEC256567B,
    'Rogue    62CEC312567C': 0x000062CEC312567C,
    'Summoner 62CEC3A3567D': 0x000062CEC3A3567D,
    'Tank     62CEC4A1567E': 0x000062CEC4A1567E,
    'Mage     62CEC52C567F': 0x000062CEC52C567F,
    'offpat1  62FF9F5E5679': 0x000062FF9F5E5679,
    'offpat2  620E5A965678': 0x0000620E5A965678,
}
def hits(blob, v6):
    return len(re.findall(re.escape(v6), blob))
for label, v in ids.items():
    v6 = struct.pack('<Q', v)[:6]
    print(f'{label}  sec43={hits(SEC43, v6)}  sec24={hits(SEC24, v6)}  file-total={hits(whole, v6)}')
