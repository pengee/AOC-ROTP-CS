#!/usr/bin/env python3
"""Distill the client's FastArray decode log into a per-delta ground-truth model.

Phase 6 P6.1a: the original fa_expected_model.json grouped by (ch, seq, prop), which
CONCATENATES multiple client delta decodes that share one bunch — each `num_changed`
event is one client delta decode (1605 Reading deltas), and a single bunch can carry
several StatInt32InstRep deltas back to back (ch19_seq983 carries dozens). The per-delta
segmentation below keys each delta by (ch, seq, prop, ordinal) where ordinal counts the
prop's deltas within the anchor, so the locator can find each delta's own run.

Input : Debugging/output/array_replication.json  (the client's own decode log)
Output: Debugging/output/fa_expected_model_deltas.json (one row per Reading delta)

Event sequence per delta (Reading): [header]* [received {element_count}] num_changed
{num_changed, num_deletes} then new_element {element_id} x num_changed. The delta is
anchored on its num_changed event; element_count comes from the nearest preceding
`received` event for the same (anchor, prop); the new_element ids following it (until
the next num_changed) are the RepKeys in wire order.
"""
import json
import sys
from collections import defaultdict

SRC = "Debugging/output/array_replication.json"
DST = "Debugging/output/fa_expected_model_deltas.json"


def main() -> int:
    with open(SRC, encoding="utf-8") as f:
        events = json.load(f)

    deltas = []
    last_received = {}  # (ch, seq, prop) -> element_count from the latest `received`
    open_prop = None    # prop whose num_changed we are under (ids attach to it)
    for e in events:
        et = e.get("event_type")
        direction = e.get("direction")
        prop = e.get("property_type")
        a = e.get("anchor", {})
        key = (a.get("ch_index"), a.get("ch_seq"), prop)
        if direction != "Reading":
            continue
        if et == "received":
            last_received[key] = e.get("element_count")
        elif et == "num_changed":
            open_prop = prop
            deltas.append({
                "ch": a.get("ch_index"),
                "seq": a.get("ch_seq"),
                "packet_id": a.get("packet_id"),
                "prop": prop,
                "num_changed": e.get("num_changed", 0),
                "num_deletes": e.get("num_deletes", 0),
                "element_count": last_received.get(key),
                "element_ids": [],
            })
        elif et == "new_element" and open_prop == prop and deltas:
            deltas[-1]["element_ids"].append(e.get("element_id"))

    # ordinal = the delta's index among the same (ch, seq, prop) — 0-based
    seen = defaultdict(int)
    for d in deltas:
        k = (d["ch"], d["seq"], d["prop"])
        d["ordinal"] = seen[k]
        seen[k] += 1

    multi = sum(1 for d in deltas if d["num_changed"] and seen[(d["ch"], d["seq"], d["prop"])] > 1)
    with open(DST, "w", encoding="utf-8") as f:
        json.dump(deltas, f, indent=1)

    from collections import Counter
    by_prop = Counter(d["prop"] for d in deltas)
    print(f"deltas: {len(deltas)}  props: {dict(by_prop)}")
    print(f"anchors with >1 delta of the same prop: {multi}")
    print(f"keyed (num_changed>0 and element_ids): "
          f"{sum(1 for d in deltas if d['num_changed'] and d['element_ids'])}")
    print(f"wrote {DST}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
