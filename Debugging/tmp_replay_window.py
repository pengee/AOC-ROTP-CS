import json

path = r"D:/DEV/AOC/AOC-ROTP-CS/ClientLogs/AOC_replay.log"
out = []
with open(path, "r", encoding="utf-8", errors="replace") as f:
    for line in f:
        if '"frame":54' not in line and '"frame":540' not in line:
            continue
        try:
            j = json.loads(line)
        except Exception:
            continue
        fr = j["frame"]
        if not (539 <= fr <= 544):
            continue
        cat = j["category"]
        verb = j.get("verbosity", "")
        if verb == "VeryVerbose" and cat == "LogNetPackageMap":
            continue
        if verb == "Verbose" and cat in ("LogNet", "LogNetTraffic"):
            continue
        out.append((fr, cat, verb, j["message"][:160]))

print(len(out), "lines in [539,544]")
for fr, cat, verb, m in out:
    print(f"{fr} [{verb}] {cat}: {m}")
