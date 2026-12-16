#!/usr/bin/env python
# THE ABILITY CATALOG EXPORTER (r121, 2026-12-08): generative seed-data tool for the
# Generic Ability Catalog (docs/plans/PLAN - Generic Ability Catalog.md). Reads the
# client's design-data cache CacheDB.dbc (read-only) and emits SeedData/abilities.json -
# the checked-in, diffable hand-off the C# host upserts into the SQLite Abilities table.
# The JSON is NOT runtime storage (that is SQLite; this is the extraction artifact).
#
# WHAT IS PROVEN GROUND HERE (the r121 research, all verified against THIS file):
#  - THE SECTION TABLE: u32@20 = 369 descriptors, stride 32 at +56:
#      [16B table FGuid][u32 0][u32 sectionSize][u32 0][u32 entryCount]
#    the FGuid's middle 8 bytes = the type id used in the inline $#typeId:objectId$
#    refs (verified: Skill 0x04224F3ACCDD26A6 = sec272, SkillRank 0x434767EE0D8559EC =
#    sec270, ABILITY 0x198CB7F1DD552CB7 = sec000 - the same constant the wire ch19
#    AbilityGroupTag carries). Section bodies are concatenated from 11864; the record
#    store starts where the bodies end (129008505 for this build).
#  - THE RECORD STORE is dominated by the r52-D STRING-CHAIN artifact: for a chain
#    entry's framed "payload" = the NEXT string (framing double-count). So the payload
#    of a name entry is treated as its EXPRESSION only when it is printable text with
#    call syntax ('$#' or '('); otherwise it is the chain artifact and the association
#    comes from the standalone records (positional attribution, marked as such).
#  - THE EXPRESSIONS carry design refs in text: $#<dec typeId>:<dec objectId>$ where
#    the decimals are EXACTLY the raw 64-bit design ids (verified: the Quick Wit expr's
#    first ref = 0x04224F3ACCDD26A6 : 0x5429E4BFDB512A84 = our ch3 SkillRank16 'Quick
#    Wit' map key, LevelingDesignMaps.cs row 0). Symbolic refs ($Skill:X$) occur too.
#  - DISPLAY NAMES + DESCRIPTIONS are FText pools in the ABILITY sections (sec000
#    defs, sec004 passives): [u32 len]name[0] [namespace] [keyhash] [description...]
#    followed by a binary cross-ref tail that carries the raw LE design guid within a
#    short window (verified: 'Quick Wit' @667220 -> 0x5429E58601CD0000 @667774).
#  - THE KEYED-HEADER LAW (r122 C1 - SUPERSEDES the r121 window law): every ABILITY
#    record body in the section region ENDS with a keyed header
#      [u64 ABILITY_TYPE_ID][u64 99][u8 0x43][pad][u64 wire guid @ hdr+26]
#    (2,113 records this build; the TAG is the SAME 0x198CB7F1DD552CB7 the wire ch19
#    AbilityGroupTag carries = the design-provider map key). Bare family u64s elsewhere
#    (index regions, cross-ref tails) carry NO header - that prefix IS the discriminator
#    r121's "first family u64 after the description" lacked (its audit: only 1/57
#    wire-proven bard KnownAbilities ids matched the r121 column). Row pairing: the
#    display FText entry belongs to the NEXT keyed header after it (measured 2026-12-08:
#    gap p50 281 / p95 601, cap 2048). Pinned: all 57 wire ids of
#    ComponentChainEmitter.AbilityKnownDesignIds are keyed guids; Quick Wit exact.
#  - DESIGN GUIDS ARE NOT STORED PLAIN AS RECORD KEYS (the r33 finding stands for the
#    record store) - the keyed header above is the client-side KEY. A row's guid comes
#    from: named constants (DefaultAoCRecordConstants, name-matched), the keyed header of
#    its display entry, or null. The full IDB property schema (which expression =
#    Cooldown) stays the M5/D3 dig - everything here labels its confidence.
#
# Usage:
#   python -I Debugging/dbc_export_abilities.py            # emit with timestamp
#   python -I Debugging/dbc_export_abilities.py --stable   # deterministic (no timestamp)
# Output: src/Aoc.Server/SeedData/abilities.json   (schemaVersion 1; CHECKED-IN dir -
# NOT under the git-ignored runtime data/, which would silently kill the diffability)
import struct, sys, os, re, json, bisect

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import dbc_dump  # reuse the record scan (chain walk) - do NOT fork the parser

DB_PATH = dbc_dump.P
CONSTANTS_PATH = r'D:/DEV/AOC/Extracted/Exports/AOC/Config/DefaultAoCRecordConstants.json'
OUT_PATH = os.path.normpath(os.path.join(HERE, '..', 'src', 'Aoc.Server', 'SeedData', 'abilities.json'))

SCHEMA_VERSION = 2   # v2 (r122 C1'): designGuid is the WIREFRAME design id via the keyed-header law
ABILITY_TYPE_ID = 0x198CB7F1DD552CB7   # sec000 table mid8 = the wire ch19 AbilityGroupTag
KEYED_SHAPE_U64 = 99                   # keyed header: the u64 right after the TAG
KEYED_SHAPE_BYTE = 0x43                # keyed header: the shape byte at +16 (guid at +26)
KEYED_MAX_GAP = 2048                   # display-entry -> next keyed header cap (measured p95 601)
FAMILY_HIGH = (0x5429, 0x542A)         # the design-id family high16 (the r53-E family)
CLASS_PREFIXES = ('Ranger', 'Bard', 'Cleric', 'Fighter', 'Rogue', 'Summoner', 'Tank',
                  'Mage', 'Assassin', 'Weaponmaster', 'Guardian', 'None')
REF_RE = re.compile(r'\$\#(\d+):(-?\d+)\$')
SYM_RE = re.compile(r'\$([A-Za-z_][A-Za-z0-9_]*):([^$]+)\$')


def section_table(data):
    n = struct.unpack_from('<I', data, 20)[0]
    assert n == 369, 'section count %d' % n
    secs, cum = [], 11864
    off = 56
    for k in range(n):
        fg = data[off:off + 16]
        _, size, _, count = struct.unpack_from('<IIII', data, off + 16)
        mid8 = struct.unpack_from('<Q', fg, 4)[0]
        secs.append({'index': k, 'typeId': mid8, 'offset': cum, 'size': size, 'count': count})
        off += 32
        cum += size
    assert off == 11864
    return secs, cum  # cum = the record-store start


def sec000_pool(data, lo, hi):
    """Every [u32 len][printable+NUL] string entry in [lo,hi), offset-sorted.
    No chain requirement - these are FText pools, not record streams."""
    out = []
    for m in re.finditer(rb'[\x20-\x7e]{2,1000}\x00', data[lo:hi]):
        e = m.end()
        if e < 5:
            continue
        i = m.start() - 4
        if i < 0:
            continue
        if struct.unpack_from('<I', data, lo + i)[0] != (e - m.start()):
            continue
        out.append((lo + m.start(), m.group(0)[:-1].decode('ascii')))
    return out


def is_key_entry(s):
    return (s.startswith('[') and s.endswith(']') and len(s) == 34) or \
           (len(s) == 32 and all(c in '0123456789ABCDEFabcdef' for c in s))


def norm(s):
    return re.sub(r'[^a-z0-9]', '', s.lower())


def family_hits(data):
    """Every unaligned u64 in the design-id family, with its offset (the raw-guid scan)."""
    hits = []
    for pat in (b'\x29\x54', b'\x2a\x54'):
        start = 0
        while True:
            i = data.find(pat, start)
            if i < 0:
                break
            start = i + 1
            j = i - 6
            if j < 0:
                continue
            v = struct.unpack_from('<Q', data, j)[0]
            if (v >> 48) in FAMILY_HIGH:
                hits.append((j, v))
    hits.sort()
    return hits


def keyed_records(data, store_start):
    """THE KEYED-HEADER LAW (r122 C1). Every ABILITY record body ends with
    [TAG][u64 99][u8 0x43][pad][u64 wire guid @ hdr+26]. Scan ONLY the section-body region
    (< store_start): the record store's bare family u64 cross-refs carry no header.
    Returns offset-sorted [(hdr_off, guid)]. 2,113 on this build."""
    tag = struct.pack('<Q', ABILITY_TYPE_ID)
    out = []
    i = data.find(tag, 0, store_start)
    while i != -1:
        if (i + 34 <= store_start and
                struct.unpack_from('<Q', data, i + 8)[0] == KEYED_SHAPE_U64 and
                data[i + 16] == KEYED_SHAPE_BYTE):
            g = struct.unpack_from('<Q', data, i + 26)[0]
            if g:
                out.append((i, g))
        i = data.find(tag, i + 1, store_start)
    out.sort()
    return out


def parse_constants():
    rows = []
    txt = open(CONSTANTS_PATH, encoding='utf-8-sig').read()
    for name, guid, ttype, nm in re.findall(
            r'^(\w+)=\(Guid=(-?\d+),TypeId=(-?\d+),Name="([^"]*)"\)', txt, re.M):
        rows.append({'name': name, 'guid': int(guid) & 0xFFFFFFFFFFFFFFFF,
                     'typeId': int(ttype) & 0xFFFFFFFFFFFFFFFF, 'constName': nm})
    return rows


def text_of(data, poff, size, cap=16384):
    if size == 0 or size > cap:
        return None
    b = data[poff:poff + size].rstrip(b'\x00')
    if not b or not all(9 <= c < 127 or c in (10, 13) for c in b):
        return None
    return b.decode('ascii')


def resolve_expr(expr):
    """Hybrid cooldown resolution (the user decision): parse the simple shapes only.
    'SelectFloat(<var>, A, B)' -> upgraded A / base B. Plain float -> base = value.
    Anything else -> null (unresolved; the wire knob stays authoritative)."""
    if expr is None:
        return [], []
    kinds = []
    m = re.search(r'SelectFloat\s*\(\s*[A-Za-z_][A-Za-z0-9_]*\s*,\s*([-\d.]+)\s*,\s*([-\d.]+)\s*\)\s*$',
                  expr.strip().splitlines()[-1])
    if m:
        kinds.append({'kind': 'selectFloat', 'upgraded': float(m.group(1)), 'base': float(m.group(2))})
    else:
        try:
            kinds.append({'kind': 'const', 'base': float(expr.strip())})
        except ValueError:
            pass
    return kinds, []


def main():
    stable = '--stable' in sys.argv
    data = open(DB_PATH, 'rb').read()
    secs, store_start = section_table(data)
    keyed = keyed_records(data, store_start)          # r122 C1: the keyed-header wire-guid table
    keyed_offs = [h for h, _ in keyed]

    def keyed_guid_after(eoff):
        """The keyed header closing the body that contains pool entry eoff: the NEXT header
        after it, accepted within KEYED_MAX_GAP (measured p50 281 / p95 601; beyond that the
        entry is not a body's FText). Returns guid or None."""
        k = bisect.bisect_right(keyed_offs, eoff)
        if k < len(keyed) and keyed[k][0] - eoff <= KEYED_MAX_GAP:
            return keyed[k][1]
        return None
    records = [r for r in dbc_dump.scan(data) if r[0] >= store_start]
    rec_offs = [r[0] for r in records]

    def enclosing(off):
        k = bisect.bisect_right(rec_offs, off) - 1
        if k >= 0:
            o, n, p, s = records[k]
            if p <= off < p + s:
                return n
        return None

    # ---- 1. the display/description entries + their nearby raw design guids (sec000/004)
    by_idx = {s['index']: s for s in secs}
    pool_sections = [s for s in (by_idx.get(0), by_idx.get(4)) if s]
    entries = []  # dicts: displayName, namespace, description, guids, offsets
    pool_strings = []
    for s in pool_sections:
        pool_strings.extend(sec000_pool(data, s['offset'], s['offset'] + s['size']))
    pool_strings.sort()
    poffs = [x[0] for x in pool_strings]
    famhits = [h for h in family_hits(data) if h[0] < store_start]  # section-body-region hits
    # FText ENTRY shape (r121, byte-verified on Quick Wit): [len-prefixed name]
    # [namespace '[HEX32]'] [key HEX32] [u32 blobLen][blob with CR/LF-separated text
    # parts]. The descriptions are BLOBS (the 361-byte QW case), NOT chain strings.
    def blob_after(key_off, key_str):
        kEnd = key_off + len(key_str) + 1
        L = struct.unpack_from('<I', data, kEnd)[0]
        if not (40 <= L <= 8192):
            return None
        blob = data[kEnd + 4:kEnd + 4 + L]
        parts = [m.decode('ascii') for m in re.findall(rb'[\x20-\x7e]{20,}', blob)]
        return parts or None
    for i, (off, s) in enumerate(pool_strings):
        if s.startswith('/Game/') or is_key_entry(s):
            continue
        if len(s) > 64:
            continue
        # the key entry (namespace or HEX32) must follow within 3 pool strings
        key_at = None
        for j in range(i + 1, min(i + 4, len(pool_strings))):
            if is_key_entry(pool_strings[j][1]):
                key_at = j
                break
        if key_at is None:
            continue
        desc_parts = []
        # walk the consecutive key entries (namespace, then keyhash), then the blob
        for j in range(key_at, min(key_at + 3, len(pool_strings))):
            if not is_key_entry(pool_strings[j][1]):
                break
            parts = blob_after(pool_strings[j][0], pool_strings[j][1])
            if parts:
                desc_parts = parts
                break
        if not desc_parts:
            continue
        # OFFSET order (the entry's own guid is the first hit, r121), deduped by value
        guids, seen_g = [], set()
        for h, v in famhits:
            if off - 16 <= h < off + 1200 and v not in seen_g:
                seen_g.add(v)
                guids.append(v)
        entries.append({'offset': off, 'displayName': s, 'description': ' '.join(desc_parts),
                        'descriptionParts': desc_parts, 'guidCandidates': guids})
    ent_norm = {}
    for e in entries:
        ent_norm.setdefault(norm(e['displayName']), []).append(e)

    # ---- 2. ability rows: minimal class-prefixed store names
    NAME_RE = re.compile(r'^(' + '|'.join(CLASS_PREFIXES) + r')_[A-Za-z0-9_]+$')
    PATH_RE = re.compile(r'^/[A-Za-z0-9_./+-]+$')
    class_names = {}
    for o, n, p, s in records:
        if NAME_RE.match(n):
            class_names.setdefault(n, []).append((o, p, s))
    all_names = set(class_names)
    assets_pending = []
    rows = {}
    expr_family_all = {}
    for o, n, p, s in records:
        if NAME_RE.match(n):
            # a row is MINIMAL: no other row name is a strict prefix + '_'
            parent = next((q for q in all_names if q != n and n.startswith(q + '_')), None)
            if parent is None:
                expr = None
                payload = text_of(data, p, s)
                if payload and ('$#' in payload or '(' in payload):
                    expr = payload.rstrip('\x00')
                rows[n] = {'recordName': n, 'classKey': n.split('_')[0],
                           'name': n.split('_', 1)[1], 'offset': o,
                           'expr': expr, 'assets': assets_pending}
            assets_pending = []
        elif PATH_RE.match(n) and n.startswith('/'):
            assets_pending.append(n)
    # sub-expression family: any name-prefixed text record with refs/calls
    for o, n, p, s in records:
        if NAME_RE.match(n) and n not in rows:
            payload = text_of(data, p, s)
            if payload and ('$#' in payload or '(' in payload):
                parent = max((q for q in all_names if n.startswith(q + '_')), key=len, default=None)
                if parent:
                    expr_family_all.setdefault(parent, []).append({'name': n, 'expr': payload, 'offset': o})

    # ---- 3. enrich rows: family exprs, refs, resolved cooldowns, display/guid matching
    constants = parse_constants()
    # A pool entry is CLAIMED ONCE (r121 fix: duplicate normalized tails across classes made
    # several rows share one FText entry -> shared guid -> the import's unique guard downgraded
    # 35 of them; claiming at the source keeps the artifact honest). Claim order = sorted
    # recordName (deterministic); losers fall to null display/guid with candidates preserved.
    claimed_entries = set()
    # ...and a guid is CLAIMED ONCE too (two adjacent FText entries' windows can contain the
    # same first-hits; the second claimant advances to its next unclaimed candidate, else
    # stays unresolved - the import's unique index is the last-resort guard, never the plan).
    claimed_guids = set()
    for n in sorted(rows):
        row = rows[n]
        row['exprFamily'] = expr_family_all.get(n, [])
        texts = [row['expr']] if row['expr'] else []
        texts += [f['expr'] for f in row['exprFamily']]
        refs = []
        seen_refs = set()
        for t in texts:
            if not t:
                continue
            for m in REF_RE.finditer(t):
                tpe, obj = int(m.group(1)) & 0xFFFFFFFFFFFFFFFF, int(m.group(2)) & 0xFFFFFFFFFFFFFFFF
                key = (tpe, obj)
                if key not in seen_refs:
                    seen_refs.add(key)
                    refs.append({'typeId': tpe, 'objectId': obj})
        row['refs'] = sorted(refs, key=lambda r: (r['typeId'], r['objectId']))
        kinds, _ = resolve_expr(row['expr'])
        row['cooldownKinds'] = kinds  # parse SHAPE only - diagnostic, never consumed for the wire
        # r122 NULL-OUT (was: base = the SelectFloat false-branch): r121 D2 PROVED the
        # primary-expr -> Cooldown field attribution WRONG (QW: this expr parses 1.0, the
        # tooltip + native show 8 s = the CHARACTER GlobalCoolDown, and Cooldown @record+0x298
        # is a COMPILED FAoCExpression the sec000 stream never stores as plain text). Until the
        # D3 provider-schema dig resolves expr -> field, NO per-ability seconds are claimed.
        # The wire knob AOC_CH77_COOLDOWN_SECONDS (default 8.0 = the GCD) stays authoritative.
        row['cooldownSecondsBase'] = None
        # display/description match on the normalized tail (claim-once, see above)
        cands = ent_norm.get(norm(row['name']), [])
        if not cands:
            cands = ent_norm.get(norm(n), [])
        free = [c for c in cands if c['offset'] not in claimed_entries]
        pick = None
        if len(free) == 1:
            pick = free[0]
        elif len(free) > 1:
            tok = [c for c in free if n in (c['description'] or '')]
            pick = tok[0] if tok else free[0]
            if len(tok) != 1:
                row['displayNameMatch'] = 'ambiguous'
        if pick:
            claimed_entries.add(pick['offset'])
            row['displayName'] = pick['displayName']
            row['description'] = pick['description'] or None
            row['descriptionParts'] = pick['descriptionParts']
        else:
            row['displayName'] = None
            row['description'] = None
            row['descriptionParts'] = []
        # guid resolution: constants by name, then the sec000 window candidates
        guid = None
        src = None
        named = [c for c in constants if norm(c['name']) == norm(row['name']) and
                 c['typeId'] == ABILITY_TYPE_ID]
        if named and named[0]['guid'] not in claimed_guids:
            guid, src = named[0]['guid'], 'constants'
        elif pick:
            # r122 C1 KEYED-HEADER LAW (supersedes the r121 window law - that one grabbed
            # bare family-u64 CROSS-REFS: audit 2026-12-08 found only 1/57 wire-proven bard
            # KnownAbilities ids in its 202 resolved). The display FText entry belongs to
            # the record body ending at the next keyed header within KEYED_MAX_GAP.
            kg = keyed_guid_after(pick['offset'])
            if kg is not None and kg not in claimed_guids:
                guid, src = kg, 'keyed-header'
        if pick and pick['guidCandidates']:
            row['guidCandidates'] = ['0x%016X' % g for g in pick['guidCandidates']]
        if guid is not None:
            claimed_guids.add(guid)
        row['designGuid'] = ('0x%016X' % guid) if guid is not None else None
        row['designGuidSource'] = src
        row['attribution'] = 'chain-positional'
        row['exprFieldAttribution'] = 'unverified'  # M5: which field this expr belongs to

    # ---- 4. the skill tables (shape-only, sec272 Skill + sec270 SkillRank)
    def sec_rows(idx, rowlen=28):
        s = by_idx.get(idx)
        if not s:
            return []
        lo, size = s['offset'], s['size']
        out = []
        i = 0
        # entries here = [32-hex-hash + NUL][u32][class name + NUL] then binary; find the
        # printable entry heads, then parse 28-byte [u64][u64][0x63][f32][f32] rows inside
        for m in re.finditer(rb'[0-9A-F]{32}\x00', data[lo:lo + size]):
            h = lo + m.start()
            out.append({'offset': h, 'hash': m.group(0)[:-1].decode()})
        return out
    sec272 = sec_rows(272)
    sec270 = sec_rows(270)

    # ---- 5. assemble + write
    doc = {
        'schemaVersion': SCHEMA_VERSION,
        'generatedUtc': None if stable else __import__('datetime').datetime.now(
            __import__('datetime').timezone.utc).isoformat().replace('+00:00', 'Z'),
        'source': {'file': DB_PATH.replace('\\', '/'), 'bytes': len(data),
                   'recordStoreStart': store_start},
        'abilityTypeId': '0x%016X' % ABILITY_TYPE_ID,
        'designFamilyHigh': ['0x5429', '0x542A'],
        'sections': [{'index': s['index'], 'typeId': '0x%016X' % s['typeId'],
                      'offset': s['offset'], 'size': s['size'], 'count': s['count']}
                     for s in secs],
        'constants': [{'name': c['name'], 'guid': '0x%016X' % c['guid'],
                       'typeId': '0x%016X' % c['typeId']} for c in constants],
        'localizableEntries': entries,
        'abilities': [rows[k] for k in sorted(rows)],
        'skillTablesShapeOnly': {'sec272SkillEntries': sec272, 'sec270SkillRankEntries': sec270},
        'notes': [
            'cooldownSecondsBase is NULL by design since r122: r121 D2 disproved the primary-'
            'expr -> Cooldown attribution (Quick Wit parses 1.0 from SelectFloat but the true '
            '8 s is the CHARACTER GlobalCoolDown - Cooldown @record+0x298 is a COMPILED '
            'FAoCExpression, never plain text in the dbc; see docs/plans/PLAN - Generic '
            'Ability Catalog.md sec 5a). cooldownKinds keeps the parse SHAPE as diagnostic '
            'only. Re-pin per-ability seconds ONLY after the D3 provider-schema dig. The wire '
            'knob AOC_CH77_COOLDOWN_SECONDS (default 8.0 = the GCD) stays authoritative.',
            'designGuid null rows are honest unresolved entries; guidCandidates lists them.',
            'assets are POSITIONAL (the store string-chain order); expr texts are VERBATIM.',
            'r122 C1 (schemaVersion 2): designGuid follows the KEYED-HEADER law - every '
            'ABILITY record body ends [ABILITY_TYPE_ID][u64 99][0x43][guid @+26] (2,113 '
            'records; the TAG is the wire ch19 AbilityGroupTag). Pairing: the display FText '
            'entry maps to the next keyed header within 2048 B. The r121 window law is '
            'RETIRED - it grabbed bare family-u64 cross-refs (1/57 wire hits in the C1 '
            'audit). CERTIFIED EVERY RUN: all 57 ComponentChainEmitter/ArchetypeProfile '
            'wire-proven KnownAbilities ids are keyed guids; Quick Wit numerically exact.',
        ],
    }
    os.makedirs(os.path.dirname(OUT_PATH), exist_ok=True)
    js = json.dumps(doc, indent=1, sort_keys=True, ensure_ascii=False)
    with open(OUT_PATH, 'w', encoding='utf-8', newline='\n') as f:
        f.write(js + '\n')

    # ---- 6. the pins (they run on every generation - this IS the certification)
    qw = rows.get('Bard_QuickWit')
    assert qw is not None, 'Bard_QuickWit row missing'
    assert qw['expr'] and 'SelectFloat' in qw['expr'], 'QW expr missing'
    assert any(r['objectId'] == 0x5429E4BFDB512A84 for r in qw['refs']), 'QW ch3-map-key ref missing'
    assert qw['displayName'] == 'Quick Wit', 'QW display name mismatch: %r' % qw['displayName']
    assert qw['description'] and 'Bard_QuickWit_Apply' in qw['description'], 'QW description mismatch'
    assert qw['designGuid'] == '0x5429E58601CD0000', 'QW guid mismatch: %r' % qw['designGuid']
    assert qw['designGuidSource'] == 'keyed-header', 'QW guid not via the keyed law: %r' % qw['designGuidSource']
    assert len(rows) >= 1000, 'row sanity: %d' % len(rows)
    # r122 C1 THE WIRE CROSS-PIN: every wire-proven KnownAbilities design id (the C# profile
    # list, capture-anchored since r96) MUST be a keyed guid of this file - the law bridges
    # the client design cache and our emitted wire ids. Parsing the C# source keeps ONE truth.
    ap_path = os.path.normpath(os.path.join(HERE, '..', 'src', 'Aoc.GameServer', 'World', 'ArchetypeProfile.cs'))
    ap_src = open(ap_path, encoding='utf-8').read()
    mlist = re.search(r'KnownAbilitiesIds:\s*\[(.*?)\]', ap_src, re.S)
    assert mlist, 'KnownAbilitiesIds list missing from ArchetypeProfile.cs'
    wire_ids = [int(x, 16) for x in re.findall(r'0x([0-9A-Fa-f]{6,})UL', mlist.group(1))]
    assert len(wire_ids) == 57, 'wire-known list size %d (expected 57)' % len(wire_ids)
    keyed_set = set(g for _, g in keyed)
    missing = [i for i in wire_ids if i not in keyed_set]
    assert not missing, 'wire-known ids MISSING from keyed table: %s' % [hex(i) for i in missing]
    resolved = [r['designGuid'] for r in rows.values() if r['designGuid']]
    assert len(resolved) == len(set(resolved)), 'duplicate designGuid in artifact'
    named_qw = sum(1 for r in rows.values() if r['designGuid'])
    src_counts = {}
    for r in rows.values():
        if r['designGuid']:
            src_counts[r['designGuidSource']] = src_counts.get(r['designGuidSource'], 0) + 1
    print('wrote', OUT_PATH, '(%d bytes)' % len(js))
    print('rows: %d | guid-resolved: %d %s | display-matched: %d | expr-rows: %d | '
          'expr-family: %d | localizable: %d | constants: %d | keyed-records: %d' %
          (len(rows), named_qw, src_counts,
           sum(1 for r in rows.values() if r['displayName']),
           sum(1 for r in rows.values() if r['expr']),
           sum(len(r['exprFamily']) for r in rows.values()),
           len(entries), len(constants), len(keyed)))
    print('PINS OK: Quick Wit keyed-law guid; 57/57 wire KnownAbilities ids in the keyed '
          'table; refs+display+description; rows >= 1000; guid-uniqueness')


if __name__ == '__main__':
    main()
