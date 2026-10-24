# r43 STATUS insert: the 2026-10-24a entry (the v3 no-show + v4)
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-24a - round 43 (THE v3 NO-SHOW + V4: NO ASSET PATHS IN FRAGA): the r43 run reproduced the r42 failure VERBATIM (the archetype pair's "Failed to load path name" x2 -> the corrupt-packet verdict -> 36 queued bunches) WITH THE noLoad=true FLIP PROVABLY ABSENT FROM THE WIRE - the running host was a pre-v3 build (the stale-host law again); the wire "Size 6.4+78.0" ch19 initial MYSTERY CLOSED: that size prints the bunch REMAINDER after the pme export section was carved out (our fragA = 1109B total = ~1025B exports + 84B remainder; measured via a throwaway BuildChain dump) - the wire WAS our fragA; V4 = the archetype pair REMOVED from fragA entirely (14 entries): the pair is redundant (the ch4 open's own eager copy binds the CDO - live-proven; the SNA's archetype/level refs = static guids resolved from the client's own data), and removal kills the asset-residency race under EVERY hypothesis (stale host, NoLoad-ignored-for-statics, or a real load-bearing pair - none can eager-load what is not there); fragA now carries ONLY /Script-relative + pawn-relative paths; the measured fragA = 906B; Chain test re-indexed (14 entries: storage 0-4, appearance 5, components 6-11, class chain 12/13); the NEXT RUN MUST BE A VERIFIED REBUILD (dotnet build the solution, restart the host - confirm the server console prints the AOC_BIND_RESOURCE_STORAGE splice line)

- THE STALE-HOST TELL (this round's): the wire eager-loaded the archetype pair (noLoad=false
  behavior) while the source had noLoad=true; combined with the r40-era 16-entry count on the
  wire, the running binary = r40/r41 vintage. THE USER-FACING RULE: after ANY emitter change,
  rebuild + restart and check the server console for the new [Sequencer] marker lines.
- THE SIZE-PRINT LAW: the client's "Reliable Bunch ... Size H+D" for a pme=1 bunch prints D
  AFTER the export section is consumed - D is the remainder, not the bunch. (Explains the
  78-byte "initial" that matched nothing we emit.)

"""

out = raw.replace(ANCHOR, ENTRY + ANCHOR, 1)
tmp = P + '.tmp'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
print('inserted', len(ENTRY), 'bytes')
