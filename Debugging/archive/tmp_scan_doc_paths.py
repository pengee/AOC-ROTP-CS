"""Throwaway: scan backticked path-like tokens in docs/**/*.md to size the
DocTests path-resolution whitelist. Output -> Debugging/output/doc_path_scan.txt"""
import re
import pathlib
from collections import defaultdict

root = pathlib.Path(__file__).resolve().parent.parent
hits = defaultdict(set)
for p in sorted(root.glob("docs/**/*.md")):
    text = p.read_text(encoding="utf-8", errors="replace")
    for m in re.finditer(r"`([^`\n]+)`", text):
        tok = m.group(1)
        if "/" in tok or "\\" in tok:
            if tok.startswith(("http", "%", "D:", "C:")):
                continue
            if len(tok) > 120:
                continue
            hits[tok].add(str(p.relative_to(root)))

out = root / "Debugging" / "output" / "doc_path_scan.txt"
with out.open("w", encoding="utf-8") as f:
    for tok in sorted(hits):
        files = sorted(hits[tok])
        f.write(f"{tok}\n")
        for fl in files[:5]:
            f.write(f"    <- {fl}\n")
print(f"{len(hits)} distinct path-like tokens -> {out}")
