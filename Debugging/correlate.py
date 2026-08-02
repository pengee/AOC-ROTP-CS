"""
AOC Log <-> Fixture Correlator
==============================
Joins the analyzer outputs (client-side interpretation, from log_analyzer.py)
with the fixture decode (server->client byte stream, from AOC-ROTP/tools/replay_decoder.py)
to produce consolidated schema documents.

Join key: (ChIndex, ChSeq). PacketId is NOT a join key (the replay server's
keepalives skew the client's PacketId counter vs the fixture's seq field);
the tool computes the PacketId <-> fixture-seq drift as a diagnostic only.

Inputs (paths overridable):
  --analyzer-output  Debugging/output/            (the 15 *.json files)
  --fixture-decode   AOC-ROTP/tools/replay_decoded.txt
  --out              Debugging/output/schema/

Outputs (JSON):
  netguid_export_schema.json     Ordered export GUID list per actor-open
  bunch_schema.json              Per-channel ordered bunch structure (bits, netguids_only)
  subobject_schema.json          Per-actor sub-object instantiations
  serialization_schema.json      SerializeObject path/NULL + SerializeNewActor + checksums
  channel_open_schema.json       Consolidated per-channel open story + drift diagnostic

Usage:
  python correlate.py
  python correlate.py --analyzer-output <dir> --fixture-decode <file> --out <dir>
"""

import argparse
import json
import os
import re
import sys
from collections import defaultdict


# ---------------------------------------------------------------------------
# Fixture decode parser
# ---------------------------------------------------------------------------

PACKET_HEADER_RE = re.compile(
    r'=== Packet #(\d+)\s+seq=(\d+)\s+ack=(\d+)\s+raw=(\d+)B\s+'
    r'bunch_start_bit=(\d+)\s+bunch_bits=(\d+) ==='
)
BUNCH_LINE_RE = re.compile(
    r'\[bunch(\d+)\]\s+ch=(\d+)\s+kind=(\S+)\s+bits=(\d+)\s+rel=(\d+)\s+'
    r'part=(\d)([IF-])([IF-])\s+chSeq=(\d+)\s+name=(\S+)'
)
BAD_BUNCH_RE = re.compile(r'\[bunch(\d+)\]\s+BAD bunch_data_bits=(-?\d+)')
HEX_LINE_RE = re.compile(r'hex\[(\d+)B\]:\s+(.*)')
STR_LINE_RE = re.compile(r'str@(\d+):\s+(.*)')


def parse_fixture_decode(path):
    """Parse replay_decoded.txt into a packet list and a (ch, chSeq) index."""
    packets = []          # list of dicts
    bunch_index = defaultdict(list)   # (ch_index, ch_seq) -> [bunch dicts]
    current = None
    current_bunch = None

    with open(path, 'r', encoding='utf-8', errors='replace') as f:
        for line in f:
            line = line.rstrip('\n')

            m = PACKET_HEADER_RE.search(line)
            if m:
                current = {
                    'pkt_idx': int(m.group(1)),
                    'seq': int(m.group(2)),
                    'ack': int(m.group(3)),
                    'raw_bytes': int(m.group(4)),
                    'bunch_start_bit': int(m.group(5)),
                    'bunch_bits': int(m.group(6)),
                    'bunches': [],
                    'keepalive': False,
                }
                packets.append(current)
                current_bunch = None
                continue

            if current is None:
                continue

            if line.strip() == '(no bunches in packet - keepalive/ack only)':
                current['keepalive'] = True
                continue

            m = BUNCH_LINE_RE.search(line)
            if m:
                b = {
                    'bunch_idx': int(m.group(1)),
                    'ch_index': int(m.group(2)),
                    'kind': m.group(3),
                    'bits': int(m.group(4)),
                    'rel': int(m.group(5)),
                    'part': m.group(6),
                    'part_initial': m.group(7) == 'I',
                    'part_final': m.group(8) == 'F',
                    'ch_seq': int(m.group(9)),
                    'name': m.group(10).strip("'"),
                    'hex': '',
                    'strings': [],
                    'bad': False,
                }
                current['bunches'].append(b)
                current_bunch = b
                key = (b['ch_index'], b['ch_seq'])
                bunch_index[key].append({
                    'pkt_idx': current['pkt_idx'],
                    'seq': current['seq'],
                    'bunch_idx': b['bunch_idx'],
                    'ch_index': b['ch_index'],
                    'kind': b['kind'],
                    'bits': b['bits'],
                    'rel': b['rel'],
                    'part': b['part'],
                    'part_initial': b['part_initial'],
                    'part_final': b['part_final'],
                    'ch_seq': b['ch_seq'],
                    'name': b['name'],
                })
                continue

            m = BAD_BUNCH_RE.search(line)
            if m:
                current_bunch = {
                    'bunch_idx': int(m.group(1)),
                    'ch_index': None,
                    'kind': 'BAD',
                    'bits': int(m.group(2)),
                    'rel': None,
                    'part': None,
                    'part_initial': False,
                    'part_final': False,
                    'ch_seq': None,
                    'name': '',
                    'hex': '',
                    'strings': [],
                    'bad': True,
                }
                current['bunches'].append(current_bunch)
                continue

            m = HEX_LINE_RE.search(line)
            if m and current_bunch is not None:
                current_bunch['hex'] = m.group(2).strip()
                continue

            m = STR_LINE_RE.search(line)
            if m and current_bunch is not None:
                current_bunch['strings'].append({
                    'offset': int(m.group(1)),
                    'text': m.group(2).strip("'"),
                })
                continue

    return packets, bunch_index


# ---------------------------------------------------------------------------
# Analyzer output loaders
# ---------------------------------------------------------------------------

def load_json(path):
    with open(path, 'r', encoding='utf-8') as f:
        return json.load(f)


def load_analyzer_outputs(out_dir):
    def p(name):
        return os.path.join(out_dir, name)

    result = {}
    result['channel_lifecycle'] = load_json(p('channel_lifecycle.json'))
    result['netguid_timeline'] = load_json(p('netguid_timeline.json'))
    result['subobject_instantiation'] = load_json(p('subobject_instantiation.json'))
    result['partial_bunch_lifecycle'] = load_json(p('partial_bunch_lifecycle.json'))
    result['packagemap_serialization'] = load_json(p('packagemap_serialization.json'))
    result['subobject_lifecycle'] = load_json(p('subobject_lifecycle.json'))
    result['channel_open_close'] = load_json(p('channel_open_close.json'))
    result['raw_packet_flow'] = load_json(p('raw_packet_flow.json'))
    result['unreliable_bunch'] = load_json(p('unreliable_bunch.json'))
    return result


# ---------------------------------------------------------------------------
# Join
# ---------------------------------------------------------------------------

def anchor_key(anchor):
    """Canonical (ch_index, ch_seq) from an analyzer anchor dict."""
    ch = anchor.get('ch_index')
    seq = anchor.get('ch_seq')
    if ch is None:
        return None
    return (ch, seq if seq is not None else 0)


def join(analyzer, bunch_index):
    """Build per-channel open stories from analyzer events + fixture bunches."""
    channels = {}   # ch_index -> story dict

    # --- Seed channels from channel_lifecycle ---
    for ch_str, lc in analyzer['channel_lifecycle'].items():
        ch = int(ch_str)
        channels[ch] = {
            'ch_index': ch,
            'type': lc.get('type'),
            'actor_class': lc.get('actor_class'),
            'actor_path': lc.get('actor_path'),
            'net_guid': lc.get('net_guid'),
            'replicator_class': lc.get('replicator_class'),
            'destroyed': lc.get('destroyed', False),
            'events': lc.get('events', []),
            'bunch_sizes': lc.get('bunch_sizes', []),
            'rpcs': lc.get('rpcs', []),
        }

    # --- Open/close completions ---
    for ev in analyzer['channel_open_close']:
        ch = ev.get('channel_index')
        if ch is None or ch not in channels:
            if ch is not None and ch not in channels:
                channels[ch] = {
                    'ch_index': ch, 'type': None, 'actor_class': None,
                    'actor_path': None, 'net_guid': None,
                    'replicator_class': None, 'destroyed': False,
                    'events': [], 'bunch_sizes': [], 'rpcs': [],
                }
        story = channels.get(ch)
        if story is None:
            continue
        story.setdefault('open_close', []).append(ev)

    # --- NetGUID timeline, grouped by (ch, chSeq) ---
    export_by_key = defaultdict(list)
    for ng in analyzer['netguid_timeline']:
        key = anchor_key(ng.get('anchor') or {})
        if key is None:
            continue
        export_by_key[key].append(ng)

    for ch, story in channels.items():
        story['export_sections'] = []

    # Assign export sections to channels in order (preserving timeline order).
    # Order the keys by first-seen timeline order.
    seen_order = {}
    next_order = 0
    for ng in analyzer['netguid_timeline']:
        key = anchor_key(ng.get('anchor') or {})
        if key is None:
            continue
        if key not in seen_order:
            seen_order[key] = next_order
            next_order += 1

    for key, order in sorted(seen_order.items(), key=lambda kv: kv[1]):
        ch, seq = key
        if ch not in channels:
            continue
        entries = export_by_key[key]
        channels[ch].setdefault('export_sections', []).append({
            'ch_seq': seq,
            'packet_id': entries[0].get('anchor', {}).get('packet_id') if entries else None,
            'count': entries[0].get('netguids_only_bunch_count') if entries else None,
            'entries': entries,
        })

    # --- Partial bunch lifecycle, grouped by channel ---
    for pb in analyzer['partial_bunch_lifecycle']:
        ch = pb.get('channel_index')
        if ch is None or ch not in channels:
            continue
        channels[ch].setdefault('partial_bunches', []).append(pb)

    # --- Sub-object instantiations, grouped by channel ---
    for so in analyzer['subobject_instantiation']:
        ch = so.get('channel_index')
        if ch is None or ch not in channels:
            continue
        channels[ch].setdefault('subobjects', []).append(so)

    # --- SerializeObject events, grouped by channel ---
    for se in analyzer['packagemap_serialization'].get('serialize_object', []):
        key = anchor_key(se.get('anchor') or {})
        if key is None:
            continue
        ch = key[0]
        if ch not in channels:
            continue
        channels[ch].setdefault('serialize_object', []).append(se)

    # --- SerializeNewActor events, grouped by channel ---
    for se in analyzer['packagemap_serialization'].get('serialize_new_actor', []):
        key = anchor_key(se.get('anchor') or {})
        if key is None:
            continue
        ch = key[0]
        if ch not in channels:
            continue
        channels[ch].setdefault('serialize_new_actor', []).append(se)

    # --- Network checksums, grouped by channel ---
    for nc in analyzer['packagemap_serialization'].get('network_checksums', []):
        key = anchor_key(nc.get('anchor') or {})
        if key is None:
            continue
        ch = key[0]
        if ch not in channels:
            continue
        channels[ch].setdefault('network_checksums', []).append(nc)

    # --- Join fixture bunches: for each (ch, chSeq) in the channel, find
    #     fixture bunches with matching (ch, chSeq). Record the fixture
    #     packet index + seq as byte-level anchor. ---
    for ch, story in channels.items():
        fixture_bunches = []
        seen_keys = set()
        for pb in story.get('partial_bunches', []):
            key = (pb.get('channel_index'), pb.get('ch_seq'))
            if key in seen_keys:
                continue
            seen_keys.add(key)
            for fb in bunch_index.get(key, []):
                fixture_bunches.append({
                    'fixture_pkt_idx': fb['pkt_idx'],
                    'fixture_seq': fb['seq'],
                    'bunch_idx': fb['bunch_idx'],
                    'kind': fb['kind'],
                    'bits': fb['bits'],
                    'ch_seq': fb['ch_seq'],
                })
        # Also include export-section bunches (GUIDExport) that the partial
        # bunch lifecycle may not cover.
        for section in story.get('export_sections', []):
            key = (ch, section['ch_seq'])
            if key in seen_keys:
                continue
            for fb in bunch_index.get(key, []):
                fixture_bunches.append({
                    'fixture_pkt_idx': fb['pkt_idx'],
                    'fixture_seq': fb['seq'],
                    'bunch_idx': fb['bunch_idx'],
                    'kind': fb['kind'],
                    'bits': fb['bits'],
                    'ch_seq': fb['ch_seq'],
                })
        story['fixture_bunches'] = fixture_bunches

    return channels


# ---------------------------------------------------------------------------
# Schema emission
# ---------------------------------------------------------------------------

def build_export_schema(channels):
    """Ordered export GUID list per actor-open."""
    out = {}
    for ch, story in sorted(channels.items()):
        sections = []
        for sec in story.get('export_sections', []):
            entries = []
            for e in sec['entries']:
                entries.append({
                    'path': e.get('path_name'),
                    'object_id': e.get('object_id'),
                    'server_id': e.get('server_id'),
                    'randomizer': e.get('randomizer'),
                    'load_result': e.get('load_result'),
                    'net_guid_value': e.get('net_guid_value'),
                    'outer_guid': e.get('outer_guid'),
                })
            sections.append({
                'ch_seq': sec['ch_seq'],
                'packet_id': sec['packet_id'],
                'declared_count': sec['count'],
                'entries': entries,
            })
        if sections:
            out[str(ch)] = {
                'actor_class': story.get('actor_class'),
                'actor_path': story.get('actor_path'),
                'net_guid': story.get('net_guid'),
                'sections': sections,
            }
    return out


def build_bunch_schema(channels):
    out = {}
    for ch, story in sorted(channels.items()):
        # Ordered bunch structure from partial bunch lifecycle (complete
        # events carry the final merged bit counts) + export sections.
        events = story.get('partial_bunches', [])
        structure = []
        for ev in events:
            structure.append({
                'event': ev.get('event_type'),
                'ch_seq': ev.get('ch_seq'),
                'bits': ev.get('bits'),
                'num_bytes_left': ev.get('num_bytes_left'),
                'crc': ev.get('crc'),
                'netguids_only': ev.get('netguids_only'),
                'packet_id': (ev.get('anchor') or {}).get('packet_id'),
            })
        # Add export-section netguids_only markers if not already present.
        known = {(s.get('event'), s.get('ch_seq')) for s in structure}
        for sec in story.get('export_sections', []):
            if ('receive', sec['ch_seq']) not in known:
                structure.append({
                    'event': 'receive',
                    'ch_seq': sec['ch_seq'],
                    'bits': None,
                    'netguids_only': True,
                    'packet_id': sec['packet_id'],
                    'declared_count': sec['count'],
                })
        structure.sort(key=lambda s: (s.get('ch_seq') or 0))
        out[str(ch)] = {
            'actor_class': story.get('actor_class'),
            'actor_path': story.get('actor_path'),
            'net_guid': story.get('net_guid'),
            'bunch_sizes': story.get('bunch_sizes', []),
            'structure': structure,
        }
    return out


def build_subobject_schema(channels):
    out = {}
    for ch, story in sorted(channels.items()):
        subs = []
        for so in story.get('subobjects', []):
            subs.append({
                'sub_object_class': so.get('sub_object_class'),
                'actor': so.get('actor_class'),
                'outer': so.get('outer'),
                'ch_seq': so.get('ch_seq'),
                'packet_id': so.get('packet_id'),
            })
        for sl in story.get('subobject_lifecycle', []):
            pass  # lifecycle events are actor-addr based; not anchored per-channel
        if subs:
            out[str(ch)] = {
                'actor_class': story.get('actor_class'),
                'actor_path': story.get('actor_path'),
                'subobjects': subs,
            }
    return out


def build_serialization_schema(channels):
    out = {}
    for ch, story in sorted(channels.items()):
        nulls = []
        paths = []
        for se in story.get('serialize_object', []):
            if se.get('serialized_path') == 'NULL':
                nulls.append(se)
            else:
                paths.append(se)
        sna = story.get('serialize_new_actor', [])
        nc = story.get('network_checksums', [])
        if nulls or paths or sna or nc:
            out[str(ch)] = {
                'actor_class': story.get('actor_class'),
                'actor_path': story.get('actor_path'),
                'serialize_object_null': [{
                    'object_id': s.get('object_id'),
                    'server_id': s.get('server_id'),
                    'randomizer': s.get('randomizer'),
                    'ch_seq': (s.get('anchor') or {}).get('ch_seq'),
                    'packet_id': (s.get('anchor') or {}).get('packet_id'),
                } for s in nulls],
                'serialize_object_path': [{
                    'path': s.get('serialized_path'),
                    'object_id': s.get('object_id'),
                    'ch_seq': (s.get('anchor') or {}).get('ch_seq'),
                    'packet_id': (s.get('anchor') or {}).get('packet_id'),
                } for s in paths],
                'serialize_new_actor': [{
                    'event': s.get('event_type'),
                    'actor_name': s.get('actor_name'),
                    'bit_pos': s.get('bit_pos'),
                    'ch_seq': (s.get('anchor') or {}).get('ch_seq'),
                    'packet_id': (s.get('anchor') or {}).get('packet_id'),
                } for s in sna],
                'network_checksums': [{
                    'path': c.get('path'),
                    'checksum': c.get('checksum'),
                    'ch_seq': (c.get('anchor') or {}).get('ch_seq'),
                    'packet_id': (c.get('anchor') or {}).get('packet_id'),
                } for c in nc],
            }
    return out


def build_channel_open_schema(channels, packets):
    """Consolidated per-channel open story + PacketId-skew diagnostic."""
    out = {}
    for ch, story in sorted(channels.items()):
        # Drift diagnostic: compare the client's packet_id (from events) with
        # the fixture seq for the same (ch, chSeq).
        drifts = []
        for fb in story.get('fixture_bunches', []):
            client_pkt = None
            for pb in story.get('partial_bunches', []):
                if pb.get('ch_seq') == fb.get('ch_seq'):
                    client_pkt = (pb.get('anchor') or {}).get('packet_id')
                    break
            if client_pkt is not None:
                drifts.append({
                    'ch_seq': fb['ch_seq'],
                    'client_packet_id': client_pkt,
                    'fixture_seq': fb['fixture_seq'],
                    'drift': client_pkt - fb['fixture_seq'],
                })
        out[str(ch)] = {
            'ch_index': ch,
            'type': story.get('type'),
            'actor_class': story.get('actor_class'),
            'actor_path': story.get('actor_path'),
            'net_guid': story.get('net_guid'),
            'destroyed': story.get('destroyed', False),
            'open_close': story.get('open_close', []),
            'fixture_bunches': story.get('fixture_bunches', []),
            'drift_diagnostic': drifts,
            'events': story.get('events', []),
            'rpcs': story.get('rpcs', []),
        }
    return out


def compute_summary(channels):
    with_actor = sum(1 for s in channels.values() if s.get('actor_class'))
    with_export = sum(1 for s in channels.values() if s.get('export_sections'))
    with_subobj = sum(1 for s in channels.values() if s.get('subobjects'))
    with_serialize = sum(1 for s in channels.values() if s.get('serialize_object'))
    with_fixture = sum(1 for s in channels.values() if s.get('fixture_bunches'))
    total_sections = sum(len(s.get('export_sections', [])) for s in channels.values())
    total_entries = sum(
        len(e) for s in channels.values()
        for sec in s.get('export_sections', [])
        for e in [sec['entries']]
    )
    total_nulls = sum(
        1 for s in channels.values()
        for se in s.get('serialize_object', [])
        if se.get('serialized_path') == 'NULL'
    )
    total_paths = sum(
        1 for s in channels.values()
        for se in s.get('serialize_object', [])
        if se.get('serialized_path') != 'NULL'
    )
    return {
        'channels_total': len(channels),
        'channels_with_actor': with_actor,
        'channels_with_export_sections': with_export,
        'channels_with_subobjects': with_subobj,
        'channels_with_serialize_events': with_serialize,
        'channels_with_fixture_joins': with_fixture,
        'export_sections_total': total_sections,
        'export_entries_total': total_entries,
        'serialize_object_null_total': total_nulls,
        'serialize_object_path_total': total_paths,
    }


def write_json(path, data):
    with open(path, 'w', encoding='utf-8') as f:
        json.dump(data, f, indent=2, ensure_ascii=False)
    print(f"  Wrote {path} ({os.path.getsize(path):,} bytes)")


def main():
    ap = argparse.ArgumentParser(description='AOC log <-> fixture correlator')
    here = os.path.dirname(os.path.abspath(__file__))
    default_out = os.path.join(here, 'output')
    default_fixture = os.path.join(
        here, '..', '..', 'AOC-ROTP', 'tools', 'replay_decoded.txt')
    ap.add_argument('--analyzer-output', default=default_out)
    ap.add_argument('--fixture-decode', default=default_fixture)
    ap.add_argument('--out', default=os.path.join(default_out, 'schema'))
    args = ap.parse_args()

    os.makedirs(args.out, exist_ok=True)

    print(f"Loading analyzer outputs from: {args.analyzer_output}")
    analyzer = load_analyzer_outputs(args.analyzer_output)
    print(f"  channel_lifecycle: {len(analyzer['channel_lifecycle'])} channels")
    print(f"  netguid_timeline:  {len(analyzer['netguid_timeline'])} entries")
    print(f"  partial_bunches:   {len(analyzer['partial_bunch_lifecycle'])} events")
    print(f"  subobjects:        {len(analyzer['subobject_instantiation'])}")
    print(f"  serialize_object:  {len(analyzer['packagemap_serialization'].get('serialize_object', []))}")

    print(f"Loading fixture decode from: {args.fixture_decode}")
    packets, bunch_index = parse_fixture_decode(args.fixture_decode)
    print(f"  {len(packets)} packets, {len(bunch_index)} (ch, chSeq) bunch keys")

    print("Joining...")
    channels = join(analyzer, bunch_index)
    print(f"  {len(channels)} channels")

    summary = compute_summary(channels)
    print("  Summary:", json.dumps(summary))

    print("Emitting schemas...")
    write_json(os.path.join(args.out, 'netguid_export_schema.json'),
               build_export_schema(channels))
    write_json(os.path.join(args.out, 'bunch_schema.json'),
               build_bunch_schema(channels))
    write_json(os.path.join(args.out, 'subobject_schema.json'),
               build_subobject_schema(channels))
    write_json(os.path.join(args.out, 'serialization_schema.json'),
               build_serialization_schema(channels))
    write_json(os.path.join(args.out, 'channel_open_schema.json'),
               build_channel_open_schema(channels, packets))

    # Machine-readable join summary for the verification step
    write_json(os.path.join(args.out, '_summary.json'), {
        'summary': summary,
        'channels': channels,
    })

    print("Done.")


if __name__ == '__main__':
    sys.exit(main())
