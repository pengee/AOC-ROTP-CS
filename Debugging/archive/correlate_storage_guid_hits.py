# THE GUID HIT CORRELATION (r40): map the bit-search hits to channels/chSeq via the
# carve json, and mark which bunches our replay routes already deliver.
import json, re

carve = json.load(open(r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/_per_bunch_carve_intermediate.json'))

# build pkt_idx -> [(ch, chSeq, kind, bits)]
pkt_map = {}
for ch, c in carve.items():
    for fb in c.get('fixture_bunches') or []:
        pkt_map.setdefault(fb['fixture_pkt_idx'], []).append(
            (int(ch), fb['ch_seq'], fb['kind'], fb['bits']))

FAMILY = {10341538: [(79,199),(97,5437)],
          10341546: [(79,1890),(82,6783),(83,241),(597,243),(598,244),(1290,5609),(1344,5609),(78,4018)],
          10341548: [(78,4498),(79,2029),(84,6003),(85,1804),(90,257),(599,6006),(600,260)],
          10341550: [(78,4986),(79,2168),(93,7336),(94,257),(603,7339),(604,260)],
          10341556: [(97,238),(118,1043),(118,1985),(607,241),(773,238),(1082,238),(1300,241),(1354,241),(1417,238),(1487,238)]}

for oid in sorted(FAMILY):
    print('== oid %d ==' % oid)
    for pkt, bit in FAMILY[oid]:
        info = pkt_map.get(pkt, [])
        print('  pkt#%d bit %5d -> %s' % (pkt, bit, info if info else 'NO BUNCH IN CARVE'))
