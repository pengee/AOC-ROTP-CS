# r40 STATUS insert: the 2026-10-24h entry before "## End-to-end state" (byte-safe form)
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-24h - round 40 (THE RESOURCESTORAGE GUID HUNT + THE BIND SHIPPED): the whole-fixture bit search (62.2M bits, 4 encodings) proves guid 10341556 has NO registration anywhere in the capture - every occurrence is a params-form REFERENCE (the 971/985/ch3-1012 TargetStorage, shifted f=1, + the 983 pair) - because it is the genuine's NEXT guid allocation after the pawn's 8 sub-object guids (10341540..54, stride 2, pkt#78's open stream; 56 = the dynamically-created 6th storage); the five sibling storages resolve via region 955's 139-bit marker blocks ([00][guid plain 128][stably=1][SIP 0] @1550-2245, pure guid markers) + fragA NoLoad paths that hit NATIVE pawn members - and UResourceStorageComponent : UItemStorageComponent (SDK :17033) is NOT a native member, so the r51 invented path "ResourceStorageComponent" lazy-loads to nothing ("InternalLoadObject failed"); THE BIND (gated AOC_BIND_RESOURCE_STORAGE, default ON) = ResourceStorageBind.Splice (a GmCommands-form CLASS-CARRYING DynamicSubObject creation block - [stably=0][deleted=0][ClassGuid=minted static 0x5253435000000056][outer=the channel actor][SIP 0], 269 bits - inserted after the 5th marker by a content walk) + the fragA class chain (the module outer + the leaf "ResourceStorageComponent" under /Script/GameSystemsPlugin, NoLoad=false so the UClass binds) + the r51 dead NoLoad registration for 56 REMOVED (a path registration on the guid would shadow the class-based construct); the ch3 window family also mapped this round: 966-991 = 13x[521b GUIDExport + 1965b cont] (10341548's equipment window, NOT replayed), 999-1010 = W1/W2/W3 (already riding AOC_SEND_PC_POSTINIT), the 1011-1023 plains incl. ch3-1012 (5153b, references 56 f=1 - the PC-channel sibling of the 985, also unbound until now); ResourceStorageBindTests 4/4 + the Chain test updated (16 export entries, the Character Appearance anchor +269); the live test = the "TargetStorage does not exist" line DISAPPEARING + whether Quick Wit activates

- THE GUID FAMILY MAP (the bit search's deliverable): the pawn's open stream (pkt#78) = 8
  sub-object registrations [@2698=10341540 .. @6018=10341554] each preceded by the pawn guid
  (the outer); the tail's h108 payloads target 46/48/50/56 (Backpack/Equipment/Quest/Resource);
  the ch19-959/967 + ch3-999/1002/1007 GUIDExport fragments (513/521/545b) export ONLY 46/48/50;
  56 NEVER gets an export - the genuine client must have received it via a creation we have not
  found (or its own late binding), which is why the replay could never reproduce it verbatim.
- THE LAW REINFORCED (the NoLoad-path form): a path registration resolves ONLY against an
  object the client can already find by name under the outer (a native member); a dynamically
  created component needs the CLASS-CARRYING block (the ch6/GmCommands form) - the five native
  storages + our new 6th now both have theirs.
- THE LIVE CHECKLIST for the next run: (1) LogNetPackageMap "Serialized Object NULL as
  <ObjectId: 10341556>" GONE; (2) LogAoC_Inventory "TargetStorage does not exist" GONE;
  (3) LogNetPackageMap/LogLoadSource lines naming ResourceStorageComponent class resolution
  (the fragA chain binding); (4) whether Stat_Stamina registers (the payload may feed the stat
  table - the second known blocker); (5) the Quick Wit press reaching ServerTriggerAbility.

"""

out = raw.replace(ANCHOR, ENTRY + ANCHOR, 1)
tmp = P + '.tmp'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
print('inserted', len(ENTRY), 'bytes; ? scan:', out.count(b'?') - raw.count(b'?'))
