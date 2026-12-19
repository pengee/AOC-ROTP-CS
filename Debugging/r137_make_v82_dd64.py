#!/usr/bin/env python -I
"""Build Debugging/x64_bp_setup_v82_leafcall.dd64 from the proven v81b set.

V82 = SUPERSET of v81b (BEGINPLAY/HDR/PAY/WALK/LEAF/WTYPE/CNTA/CNTB, retagged V82)
plus the two FProperty::SerializeItem call sites inside the leaf handler
sub_44E6B90 (register law pinned by disasm, see docs/STATUS r137 notes):

  0x44E74D0  mov rcx,[r14]        rcx = FProperty*          (name dword at +8)
  0x44E74D3  movsxd r9,[rsi+0Ch]  rsi = layout cmd entry (+16 cmd, +1C type case)
  0x44E74DE  add r9,rdi           r9  = value OUTPUT ptr
  0x44E74E9  mov r8,[r15+0B0h]    r8  = ARCHIVE ptr (+A0 tot, +A8 pos)
  0x44E74F3  call [rax+0C8h]      callee = concrete serializer (RVA vs base 0x140000000)

Goals of one genuine-server run with this set (r137 open items):
  1. j9 (TOptional<FVector_NetQuantize>) callee RVA -> IDA decompile -> float law
  2. gap [7324..99867) consumers: LEAFCALL pos trace shows which reads ate it
  3. container root-space route (pos continuity across the c=0 terminal)
"""
import json, copy, os

HERE = os.path.dirname(os.path.abspath(__file__))
src = os.path.join(HERE, "x64_bp_setup_v81b_walk_ordinals.dd64")
dst = os.path.join(HERE, "x64_bp_setup_v82_leafcall.dd64")

d = json.load(open(src, encoding="utf-8"))
for b in d["breakpoints"]:
    b["commandText"] = b["commandText"].replace("V81B", "V82")
    b["name"] = b["name"].replace("V81B", "V82")

tmpl = d["breakpoints"][0]

def bp(addr, name, cmd):
    b = copy.deepcopy(tmpl)
    b["address"] = addr
    b["name"] = name
    b["commandText"] = cmd
    return b

LEAFCALL = ('log "V82 LEAFCALL{tag} prop={{p:rcx}} nm={{d:[rcx+8]}} cmd={{d:[rsi+16]}} '
            'tc={{d:[rsi+1C]}} callee={{p:[[rcx]+0C8]}} pos={{d:[r8+A8]}} '
            'tot={{d:[r8+A0]}} out={{p:r9}}"')

d["breakpoints"].append(bp(
    "0x44E74F3",
    "V82 LEAFCALL: SerializeItem call site 1 (sub_44E6B90 loc_44E74D0). "
    "rcx=prop nm=[rcx+8], rsi=cmd entry (+1C type case, +16 cmd), r8=archive, "
    "r9=value out, callee=[[rcx]+0C8] = concrete serializer RVA (module base 0x140000000).",
    LEAFCALL.format(tag="")))
d["breakpoints"].append(bp(
    "0x44E6EF0",
    "V82 LEAFCALL2: SerializeItem call site 2 (same function earlier block). "
    "Register law assumed same as site 1 - VERIFY against site 1 first hits.",
    LEAFCALL.format(tag="2")))

json.dump(d, open(dst, "w", encoding="utf-8"), indent=1, ensure_ascii=False)
print("wrote", dst, "bps:", len(d["breakpoints"]))
for b in d["breakpoints"]:
    print(" ", b["address"], b["name"][:60])
