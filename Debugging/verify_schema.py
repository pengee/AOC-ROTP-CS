# -*- coding: utf-8 -*-
"""Verification: re-derive ch3 PC open from the correlated schema and assert ground truth."""
import json, os

schema_dir = r"D:\DEV\AOC\AOC-ROTP-CS\Debugging\output\schema"

with open(os.path.join(schema_dir, "netguid_export_schema.json"), encoding="utf-8") as f:
    export = json.load(f)
with open(os.path.join(schema_dir, "bunch_schema.json"), encoding="utf-8") as f:
    bunch = json.load(f)
with open(os.path.join(schema_dir, "subobject_schema.json"), encoding="utf-8") as f:
    subobj = json.load(f)

fails = []
def check(cond, msg):
    print(("PASS: " if cond else "FAIL: ") + msg)
    if not cond:
        fails.append(msg)

# --- ch3 export section chSeq 954 ---
s954 = export["3"]["sections"][0]
check(s954["ch_seq"] == 954, "ch3 section[0] is chSeq 954")
check(s954["declared_count"] == 3, "ch3 chSeq954 declared NetGUID count = 3")

# Path registrations (RegisterNetGUIDFromPath) in order
paths = [e["path"] for e in s954["entries"] if e.get("path")]
expected_paths = [
    "/Game/ThirdPersonCPP/Blueprints/AoCPlayerControllerBP",
    "Default__AoCPlayerControllerBP_C",
    "/Game/Levels/Verra_World_Master/Verra_World_Master",
    "Verra_World_Master",
    "PersistentLevel",
    "/Script/GameSystemsPlugin",
    "GlobalGMCommands",
]
check(paths == expected_paths, f"ch3 chSeq954 path registration order matches ({len(paths)} paths): {paths}")

# GUID values for the key paths
guid_by_path = {e["path"]: e["object_id"] for e in s954["entries"] if e.get("path")}
check(guid_by_path["/Game/ThirdPersonCPP/Blueprints/AoCPlayerControllerBP"] == 4074085207143396457,
      "AoCPlayerControllerBP path GUID == 4074085207143396457")
check(guid_by_path["GlobalGMCommands"] == 485698175673737329,
      "GlobalGMCommands GUID == 485698175673737329")

# --- ch3 export section chSeq 956 (BP_AOCHUD) ---
s956 = [s for s in export["3"]["sections"] if s["ch_seq"] == 956][0]
check(s956["declared_count"] == 1, "ch3 chSeq956 declared NetGUID count = 1")
p956 = [e["path"] for e in s956["entries"] if e.get("path")]
check(p956 == ["/Game/UI/Widgets/BP_AOCHUD", "BP_AOCHUD_C"],
      f"ch3 chSeq956 paths: {p956}")

# --- GlobalGMCommands is registered (chSeq 954) BEFORE instantiation (chSeq 955) ---
ggm_reg_seq = None
for s in export["3"]["sections"]:
    for e in s["entries"]:
        if e.get("path") == "GlobalGMCommands":
            ggm_reg_seq = s["ch_seq"]
check(ggm_reg_seq == 954, f"GlobalGMCommands registered at chSeq {ggm_reg_seq} (before instantiation chSeq 955)")

subs = subobj["3"]["subobjects"]
check(len(subs) == 1 and subs[0]["sub_object_class"] == "GlobalGMCommands" and subs[0]["ch_seq"] == 955,
      f"GlobalGMCommands instantiated at chSeq 955 on ch3 (subobject schema: {subs})")

# --- Bunch structure for PC open ---
b3 = bunch["3"]["structure"]
open_events = [(e["event"], e["ch_seq"], e.get("bits"), e.get("netguids_only")) for e in b3]
check(open_events[0] == ("receive", 954, None, True), f"bunch[0] = netguids-only receive chSeq954: {open_events[0]}")
check(open_events[1] == ("merge", 954, 1314, None), f"bunch[1] = merge chSeq954 1314 bits: {open_events[1]}")
check(open_events[2] == ("complete", 955, 1314, None), f"bunch[2] = complete chSeq955 1314 bits: {open_events[2]}")

print()
if fails:
    print(f"{len(fails)} FAILURES")
    for msg in fails:
        print("  - " + msg)
else:
    print("ALL CHECKS PASSED")
