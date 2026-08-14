**Verified addresses:**
| Symbol | RVA | Runtime VA |
|--------|-----|------------|
| GObjects | 0xD6E2F70 | `0x7FF6BFD02F70` |
| GNames | 0xD5C5E10 | `0x7FF6BF985E10` |
| GWorld | 0xD868E98 | `0x7FF6C0628E98` |
| ProcessEvent | 0x1745670 | `0x7FF6B4505670` |
| AppendString | 0x1503A70 | `0x7FF6B42C3A70` |
| AOB pattern | 0xDA6AA7B | `0x7FF6B750AA7B` (inside 10K-line function) |

**Key functions:**
- `0x7FF6B750AA40` — 10,000+ line UObject property processing function (contains the AOB pattern)
- `0x7FF6B74F54B0` — UObject method with flag check at offset `0x1AB`
- `0x7FF6B4505670` — ProcessEvent

**Notes:**
- The function at `0x7FF6B74F54B0` is likely a UObject property serialization method.
- `[rcx+0x1AB]` with flag `0x40` — this is the UObject flag check.

------------------------------------

## UPDATED

Gobject: 7FF6B3EE20E0
AOB: 7FF6A76092F0

Gname: 7FF6B3DFDEC0
AOB: 7FF6A7D159DA

Gworld: 7FF6B407CE98
AOB: 7FF6AB05B440

FSparseDelegateStorage: 7FF6B3A15510
AOB: 7FF6A7F4E87B

GEngine: 7FF6B407F4C8