# r30: enumerate the CPF_Net (0x20) property layout order from the live jsonl dump.
# Validate the method against the KNOWN PC field-space map (AActor[0,13) AController[13,17)
# APlayerController[17,98) gap[98,1025) BP_C[1025,1031) Max=1032), then enumerate the pawn chain.
import json

P = r'D:/DEV/AOC/Extracted/AOCClient-Win64-Shipping-dump-20260801-154126.jsonl'
classes = {}
with open(P, 'r', encoding='utf-8', errors='replace') as f:
    for line in f:
        try:
            obj = json.loads(line)
        except Exception:
            continue
        if obj.get('kind') == 'class':
            classes[obj['name']] = obj

def is_net(prop):
    try:
        return (int(prop['prop_flags'], 16) & 0x20) != 0
    except Exception:
        return False

def chain_of(name):
    chain = []
    n = name
    while n and n in classes:
        chain.append(n)
        n = classes[n].get('super', '')
    return chain  # most-derived first

def net_props(name):
    """the class's OWN net props in dump (declaration/offset) order"""
    return [p for p in classes[name].get('props', []) if is_net(p)]

print('=== VALIDATION: the PC chain (known map: Actor[0,13) Controller[13,17) PC[17,98) gap 927 BP_C[1025,1031) Max 1032)')
pc_chain = chain_of('AoCPlayerController_C') if 'AoCPlayerController_C' in classes else None
# find the PC BP: class with super PlayerController
pc_bp = None
for n, o in classes.items():
    if o.get('super') == 'PlayerController' and 'BP' not in n:
        pc_bp = n
        break
cands = [n for n, o in classes.items() if o.get('super') == 'PlayerController']
print('BP candidates with super=PlayerController:', cands[:6])
if cands:
    name = cands[0]
    ch = chain_of(name)
    print('chain (derived->base):', ch)
    idx = 0
    # enumerate base-first
    for cls in reversed(ch):
        np_ = net_props(cls)
        tot = len(classes[cls].get('props', []))
        fnc = len(classes[cls].get('funcs', []))
        print('  %-24s net=%3d total=%3d funcs=%3d  -> [%d..%d)' % (cls, len(np_), tot, fnc, idx, idx + len(np_)))
        idx += len(np_)
    print('  net-only total so far:', idx, ' (BP start expected 1025, gap = 927 unexplained)')
    # try: does total-props explain the gap? enumerate ALL props of the C++ chain after PC's net?
    tot_all = sum(len(classes[c].get('props', [])) for c in ch)
    tot_funcs = sum(len(classes[c].get('funcs', [])) for c in ch)
    print('  chain ALL props:', tot_all, ' ALL funcs:', tot_funcs)

print()
print('=== THE PAWN CHAIN: PlayerPawn_C ===')
ch = chain_of('PlayerPawn_C')
print('chain (derived->base):', ch)
idx = 0
ranges = []
for cls in reversed(ch):
    np_ = net_props(cls)
    fnc = len(classes[cls].get('funcs', []))
    ranges.append((cls, idx, idx + len(np_)))
    print('  %-24s net=%3d funcs=%4d -> [%d..%d)' % (cls, len(np_), fnc, idx, idx + len(np_)))
    idx += len(np_)
print('  net-only total:', idx)
print()
# dump entries 95..min(idx,125) with names
entries = []
for cls in reversed(ch):
    for p in net_props(cls):
        entries.append((cls, p['name'], p['type']))
print('=== pawn net-prop entries 90..%d ===' % min(idx, 130))
for i in range(90, min(idx, 130)):
    if i < len(entries):
        cls, nm, ty = entries[i]
        print('  %4d  %-18s %-40s %s' % (i, cls, nm, ty))
