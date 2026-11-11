"""V78 GameState rep-layout handle decoder (P5 staged capture, 2026-11-11). CRACKED.

Turns a v79-instrument x64dbg trace (Debugging/x64_bp_setup_v79_gamestate_names.dd64) into the
AAoCGameStateBase / AAoCGameStateBP_C rep-layout handle table - the durable asset for the P5.2
sparse-generative ActorRootRepLayout build (and for decoding the captured 123,427-bit block, whose
changelist SerializeInt width was unknown until these handles pinned the field-space Max).

FIELD MODEL (x64dbg {p:} prints QWORDS, 8 bytes, little-endian - the meaningful 32-bit is the LOW
dword = int(hex) & 0xFFFFFFFF):
  h    .lo  = the assigned ABSOLUTE rep-layout handle
  node      = the class-node pointer (clusters a class's properties; the field space is cached per class)
  nstart.lo = the node's base handle (child.start = parent.start + parent.count - the r45 builder rule)
  n20  .lo  = the FProperty NamePrivate FName INDEX -> resolve via fname_dictionary.json  <<< the name
  hash .lo  = the field's name hash (cross-check)
(The n18/n28/dn* columns from the dd64 are double-indirection artifacts - unused. n20 is the one.)

The GameState node is identified by carrying the GS replicated-property names; it sits at
nstart=18 count=16 handles 18..33 -> the actor field-space handle Max ~ 34/35 (vs PC 1032).

Usage:  python -X utf8 v78_decode_gamestate_handles.py [trace_path]
"""
import io
import json
import os
import re
import sys
from collections import defaultdict

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CL = os.path.join(ROOT, "ClientLogs")
TRACE = sys.argv[1] if len(sys.argv) > 1 else os.path.join(CL, "x64dbg_TraceExecLogger_v79_gamestate.txt")
DICT = os.path.join(CL, "fname_dictionary.json")
OUT = os.path.join(ROOT, "Debugging", "output", "v78_gamestate_handles.txt")

RE = re.compile(
    r"V45 PROP h=(\w+) obj=(\w+) name=(\w+) hash=(\w+) node=(\w+) nstart=(\w+) "
    r"n18=(\w+) n20=(\w+) n28=(\w+) dn0=(\w+) dn8=(\w+) dn10=(\w+)")
LO = lambda hx: int(hx, 16) & 0xFFFFFFFF

# AAoCGameStateBase replicated properties, SDK declaration order (GameSystemsPlugin_classes.hpp).
# The unresolved h22 fname (number-tagged) is GameTimeScalar by this order.
GS_ORDER = [
    "GlobalPvpState", "bAllowCombatSprint", "bEnableCombatABTesting", "GameTimeScalar",
    "GameTimeNightAccelerationScalar", "CombatSettings", "EstateIDToOwnerGuid",
    "NodeIDToClientNodeData", "bVassalshipProtectionEnabled", "NodePercentLevelCompleteFastMap",
    "NodeNumberOfCitizensFastMap", "GuildWarRewards", "CityNodeWarRewards",
    "ReplicatedGlobalQuestCache", "ServiceConnectionFlags",
]
GS_SET = set(GS_ORDER)


def main():
    if not os.path.exists(TRACE):
        print("TRACE NOT FOUND:", TRACE, "\nRun the v79 BP setup in x64dbg on a live login first.")
        return
    names = {int(k): v for k, v in json.load(io.open(DICT, encoding="utf-8")).items()}
    bynode = defaultdict(dict)          # node -> {handle: (name, hash)}
    for line in io.open(TRACE, encoding="utf-8", errors="replace"):
        m = RE.search(line)
        if not m:
            continue
        h = LO(m.group(1)); node = m.group(5); hash_ = LO(m.group(4))
        nm = names.get(LO(m.group(8)))
        bynode[node][h] = (nm, hash_)

    # Locate the GameState node = the node carrying the most GS-set names.
    gs_node, gs_best = None, []
    for node, ents in bynode.items():
        hits = [h for h, (nm, _) in ents.items() if nm in GS_SET]
        if len(hits) > len(gs_best):
            gs_best, gs_node = hits, node

    lines = ["=== V78 GameState rep-layout handle map (P5.2 asset) ===",
             "trace=%s  prop-nodes=%d" % (os.path.basename(TRACE), len(bynode)), ""]
    if gs_node is None:
        lines.append("NO GameState node found - rerun the v79 capture on a live login.")
    else:
        ents = dict(sorted(bynode[gs_node].items()))
        lo, hi = min(ents), max(ents)
        named = sum(1 for (_, _) in ents.values() if _)
        lines.append("GameState node=%s  nstart=%d  handles=%d..%d  entries=%d named=%d"
                     % (gs_node, lo, lo, hi, len(ents), named))
        lines.append("field-space handle Max >= %d  (head.start+1+head.count; vs PC 1032)" % (hi + 1))
        lines.append("")
        lines.append("  h     name                                hash         source")
        for h in sorted(ents):
            nm, hash_ = ents[h]
            src = "trace FName" if nm else "SDK decl-order fill"
            shown = nm or "[GameTimeScalar by SDK order]"
            lines.append("  %-5d %-35s 0x%08X   %s" % (h, shown, hash_, src))
        # Confirm each GS_ORDER name got a handle.
        have = {nm for nm, _ in ents.values() if nm}
        missing = [n for n in GS_ORDER if n not in have]
        lines.append("")
        if missing:
            lines.append("Unresolved-by-FName (filled by SDK order): %s" % missing)
        else:
            lines.append("All GS replicated properties resolved.")
    out = "\n".join(lines) + "\n"
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with io.open(OUT, "w", encoding="utf-8") as f:
        f.write(out)
    print(out)
    print("written:", OUT)


if __name__ == "__main__":
    main()
