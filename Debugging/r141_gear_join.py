# r141 gear dig (step 17): join the 8 sec289 starter-gear rows to CLASSES.
# The row keys (0x630F78A65678 family) appear only in sec289's bodies as BINARY ids; the
# record store references design objects as TEXT "$#<dec typeId>:<dec objectId>$". Search the
# record store for the DECIMAL text of (a) each row key, (b) sec289's typeId, and list the
# enclosing record names - a record named like Ranger_Starter... or an archetype row joining
# CLASS id -> gear row key settles the mapping. Also scan names for starter-gear-ish records
# whose payload text references the CLASS display rows (0x62CEC...567x decimals).
import struct, re, os, sys, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dbc_dump

P = dbc_dump.P
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'
GEAR = {0x6311E2B55678: 'R1/R2-low', 0x630F78A65678: 'R1', 0x6311E2CB5679: 'R3-BARD',
        0x6311E302567A: 'R4', 0x6311E337567C: 'R5', 0x6311E345567D: 'R6', 0x6311E351567E: 'R7'}
CLS = {'Ranger': 0x62CEC1ED5678, 'Bard': 0x62CEC20F5679, 'Cleric': 0x62CEC23A567A,
       'Fighter': 0x62CEC256567B, 'Rogue': 0x62CEC312567C, 'Summoner': 0x62CEC3A3567D,
       'Tank': 0x62CEC4A1567E, 'Mage': 0x62CEC52C567F}
SEC289_TH = 0x755EADF869DEF228

def main():
    data = open(P, 'rb').read()
    store_start = 129008505
    recs = [r for r in dbc_dump.scan(data) if r[0] >= store_start]
    print('store records:', len(recs))
    pat = re.compile(rb'\$\#(\d+):(-?\d+)\$')
    hits = {}
    for o, n, p, s in recs:
        if s > 60000:
            continue
        pay = data[p:p + s]
        if b'$#' not in pay:
            continue
        for m in pat.finditer(pay):
            tv = int(m.group(1)) & 0xFFFFFFFFFFFFFFFF
            ov = int(m.group(2)) & 0xFFFFFFFFFFFFFFFF
            if ov in GEAR:
                hits.setdefault(('GEAR', GEAR[ov], n), set()).add('%016X type %016X' % (ov, tv))
            elif ov in CLS.values():
                lbl = [k for k, v in CLS.items() if v == ov][0]
                hits.setdefault(('CLASS', lbl, n), set()).add('%016X type %016X' % (ov, tv))
            elif tv == SEC289_TH:
                hits.setdefault(('SEC289REF', hex(ov), n), set()).add('%016X type %016X' % (ov, tv))
    for (kind, key, name), v in sorted(hits.items()):
        print(f'  [{kind}] {key} rec={name!r} refs={sorted(v)[:3]}')

    # name scan: starter/archetype/equipment-set records
    print('\nstarter-ish record NAMES:')
    for o, n, p, s in recs:
        if re.search(r'(?i)(starter.?gear|archetype|class.?gear|starting.?equip|initial.?gear|character.?creat|newchar)', n):
            print(f'  {n!r} off={o} size={s}')
    json.dump({f'{k}|{a}|{b}': sorted(v) for (k, a, b), v in hits.items()},
              open(os.path.join(OUT, 'r141_rowkey_refs.json'), 'w'), indent=1)

if __name__ == '__main__':
    main()
