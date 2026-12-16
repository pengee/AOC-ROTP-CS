// G2 GAMEPLAY-REPLY KICKOFF LAW PINS (2026-11-29): the genuine ch77 design-actor window, decoded
// offline from the r55/r58b oracle (Ch77ReplyProbe - test-assembly bytes only; production holds
// zero captured bits, G5). Owner doc: docs/archive/PLAN - Gameplay Reply ch77.md.
//
// THE WINDOW (the genuine's ch77 pair, seqs 954/955, content 2793 + 6905 bits; the r63-calibrated
// emission form - open+partial-initial on the first bunch, partial-final on the second - COMPLETED
// this window LIVE, so the two-bunch form is the ship shape regardless of the internal
// initial/closer semantic tension, which stays an open question in the PLAN).
//
//   INIT  = the COMPLETE NetGUID export section (gate 0 + count 6 + six entries): the components
//           592 AlignmentComponent, 594 InteractInfo, 596 BaseCharacterInfo, 598 CombatInfo,
//           600 AbilityComponent, 602 StatsComponent, each under the design actor 586 - ALL under
//           the GENUINE's session family 60|0x6EE87EE4 (every id must be re-minted per session).
//           The r56 "FName-indexed export paths" note is OVERTURNED for this section: ANSI paths
//           parse it bit-exact end to end.
//   CLOSER= head = the raw 128-bit design-actor guid 586|60|0x6EE87EE4 @0 + the captured
//           archetype slot @128..255 (0x1CB486316E8BBB21 - the r59 remap target).
//           At 3264 the StatComponent(602) FastArray delta (r36 grammar):
//           [u32 alloc=25][u64 0][u32 changed=9] + 9 x 128-bit elements
//           [u32 elementKey][u64 subject id][u32 value] - keys 17..25 (write order 17,19,18,20,
//           21,22,23,24,25), pairs share the subject's guid high half + the value. The
//           +1.0/-1.0 pair (24/25, design ids 0x5429E7C0/0x5429E594) = the spell APPLY/REMOVE.
//           At 4805 the ULevelingComponent re-create (958) with the design-map payload (1823 b,
//           the payload IS the bunch tail).
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.World;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class Ch77GameplayReplyLawTests
{
    private const ulong Srv = 60;
    private const uint SessionRnd = 0x6EE87EE4;
    private const ulong DesignActor = 586;

    private static ulong ReadAt(byte[] f, int bit, int n)
    {
        var r = new Ue5BitReader(f, 6905);
        r.Position = bit;
        return n == 32 ? r.ReadUInt32() : r.ReadUInt64();
    }

    // ── the initial: the export section (our registration surface) ─────────────────────

    [Fact]
    public void Initial_Is_The_Complete_Export_Section_Six_Components_Under_The_Design_Actor()
    {
        var seen = new List<(ulong Obj, string? Path)>();
        int consumed = PartialReassembler.StripExportSection(
            Ch77ReplyProbe.Initial.Bytes, 0, Ch77ReplyProbe.Initial.Bits,
            (_, g) => seen.Add((g.ObjectId, g.Path)), 77);

        Assert.Equal(Ch77ReplyProbe.Initial.Bits, consumed);   // the section = the ENTIRE initial
        Assert.Equal(6u, ReadAt(Ch77ReplyProbe.Initial.Bytes, 1, 32));   // gate(1) + count = 6

        // entry-before-outer wire order reports each guid twice (pathless first, path-resolved
        // after); distinct-with-path = exactly the six components, each under the SNA 586.
        var withPath = seen.Where(x => x.Path is not null)
                           .GroupBy(x => x.Obj)
                           .Select(g => (Obj: g.Key, Path: g.Last().Path)).ToList();
        Assert.Equal(6, withPath.Count);

        var byPath = withPath.ToDictionary(x => x.Path!, x => x.Obj);
        Assert.Equal(592ul, byPath["AlignmentComponent"]);
        Assert.Equal(594ul, byPath["InteractInfo"]);
        Assert.Equal(596ul, byPath["BaseCharacterInfo"]);
        Assert.Equal(598ul, byPath["CombatInfo"]);
        Assert.Equal(600ul, byPath["AbilityComponent"]);
        Assert.Equal(602ul, byPath["StatsComponent"]);

        // THE 2026-11-08 DEAD-REPLAY ROOT CAUSE LIVES HERE: 594/596/598 are the components whose
        // CAPTURED checksums produced the NetChecksumMismatch fatal - a generative reply must
        // mint its OWN component registrations + checksums, never replay these bytes.
        // The ids ride the GENUINE session family (60|0x6EE87EE4) - re-key per session (the
        // Ch19Randomizer law).
    }

    // ── the closer head: the design-actor identity slots ───────────────────────────────

    [Fact]
    public void Closer_Head_Is_The_Design_Actor_Guid_Then_The_Captured_Archetype_Slot()
    {
        byte[] f = Ch77ReplyProbe.Final.Bytes;
        Assert.Equal(DesignActor, ReadAt(f, 0, 64));           // 586 raw at bit 0
        Assert.Equal(Srv, ReadAt(f, 64, 32));
        Assert.Equal((ulong)SessionRnd, ReadAt(f, 96, 32));
        // the r59 remap slot: the captured archetype 0x1CB486316E8BBB21 (lo32@128, hi32@160) -
        // the genuine's unreplayed registration; our replay rewrote it to the pawn CDO.
        Assert.Equal(0x6E8BBB21u, ReadAt(f, 128, 32));
        Assert.Equal(0x1CB48631u, ReadAt(f, 160, 32));
    }

    // ── the closer: the StatComponent(602) FastArray delta ─────────────────────────────

    private readonly record struct DeltaElement(int Bit, uint Key, ulong Subject, uint ValueBits);

    private static readonly DeltaElement[] Elements =
    [
        new(3392, 17, 0x0000631F_5CD65678UL, 0x4261768A),     // 56.365760803222656
        new(3520, 19, 0x0000631F_5D125679UL, 0x4261768A),     // 56.365760803222656
        new(3648, 18, 0x0000634D_48455678UL, 0x430CC000),     // 140.75
        new(3776, 20, 0x0000634D_486D5679UL, 0x430CC000),     // 140.75
        new(3904, 21, 0x00006357_C09A5679UL, 0x3F866666),     // 1.05
        new(4032, 22, 0x00006372_7E7656D0UL, 0x3F800000),     // 1.0
        new(4160, 23, 0x00006372_7E7756E2UL, 0x3F800000),     // 1.0
        new(4288, 24, 0x5429E7C0_562F018EUL, 0x3F800000),     // 1.0
        new(4416, 25, 0x5429E594_439B0079UL, 0xBF800000),     // -1.0
    ];

    [Fact]
    public void StatComponent_Delta_Header_25_0_9_Then_Nine_128bit_Elements()
    {
        byte[] f = Ch77ReplyProbe.Final.Bytes;
        // the r36 FastArray delta header law, dead-exact at 3264 (inside the 602 block, whose
        // span G2.3 anchored closer 3242 -> 4805): alloc = 25 (== the last element key),
        // the u64 zero field, NumChanged = 9.
        Assert.Equal(25u, ReadAt(f, 3264, 32));
        Assert.Equal(0UL, ReadAt(f, 3296, 64));
        Assert.Equal(9u, ReadAt(f, 3360, 32));

        foreach (DeltaElement e in Elements)
        {
            Assert.Equal(e.Key, ReadAt(f, e.Bit, 32));
            Assert.Equal(e.Subject, ReadAt(f, e.Bit + 32, 64));
            Assert.Equal(e.ValueBits, ReadAt(f, e.Bit + 96, 32));
        }
        Assert.Equal(4544, Elements[^1].Bit + 128);            // the elements tile 3392..4544
    }

    [Fact]
    public void Spell_Apply_And_Remove_Are_The_Last_Element_Pair()
    {
        // Keys 24/25 carry the design-id family subjects (0x5429E4xx = the ability-state keys,
        // r53-E) with +1.0 then -1.0: the genuine's own APPLY then REMOVE of one effect. A
        // per-cast reply writes ONTO component 602 -> it REQUIRES an open ch77 (the ship plan's
        // ordering law).
        Assert.Equal(0x5429E7C0UL, Elements[7].Subject >> 32);
        Assert.Equal(0x5429E594UL, Elements[8].Subject >> 32);
        Assert.Equal(0x3F800000u, Elements[7].ValueBits);      // +1.0f
        Assert.Equal(0xBF800000u, Elements[8].ValueBits);      // -1.0f
        // the non-spell rows are two-subject pairs: same value, same subject guid HIGH half,
        // last nibble 8/9:
        Assert.Equal(Elements[0].ValueBits, Elements[1].ValueBits);
        Assert.Equal(0x0000631FUL, Elements[0].Subject >> 32);
        Assert.Equal(8UL, Elements[0].Subject & 0xF);
        Assert.Equal(9UL, Elements[1].Subject & 0xF);
        Assert.Equal(Elements[2].ValueBits, Elements[3].ValueBits);
        Assert.Equal(0x0000634DUL, Elements[2].Subject >> 32);
        Assert.Equal(0x0000634DUL, Elements[3].Subject >> 32);
    }

    // ── the 602 block INWARD (Q2 CLOSED 2026-11-29, G2-3): block head -> property stream ──

    [Fact]
    public void Payload_of_the_602_block_is_the_r90_property_stream_to_the_block_end()
    {
        // THE 602 DELTA LAW (the r111f emitter is built on this exact walk):
        //   block   = [hasRep 0][isActor 0][raw-128 602|60|0x6EE87EE4][stably 1][SIP 1563]
        //   payload = [SerializeInt(handle, 24)][SIP(windowBits)][window] x {6, 10}, NO terminator
        //   window  = [1b =1][u32 alloc][u32 0][u32 0][u32 changed] + changed x 128-bit ops
        // The window's 1b sits BEFORE the dwords (alloc lands on 3264, ops on 3392 - the dword
        // alignment forces it; r90's "trailing delta-kind bit" is the shift-equivalent reading of
        // the SAME 129-bit header, which is why the shipped ch19 wire stays byte-valid).
        // Entry 2 (handle 10) is r90's special 112-bit member and its record is r90's OWN captured
        // h10 design key - independent confirmation of the bit model.
        byte[] f = Ch77ReplyProbe.Final.Bytes;
        Ue5BitReader r = new(f, Ch77ReplyProbe.Final.Bits);

        r.Position = 3095;
        Assert.Equal(0, r.ReadBit());                       // hasRep 0
        Assert.Equal(0, r.ReadBit());                       // isActor 0
        Assert.Equal(602UL, r.ReadUInt64());
        Assert.Equal(Srv, r.ReadUInt32());
        Assert.Equal((ulong)SessionRnd, r.ReadUInt32());
        Assert.Equal(1, r.ReadBit());                       // bStablyNamed
        Assert.Equal(1563u, r.ReadSip()!.Value);            // payload 3242..4805
        Assert.Equal(3242, r.Position);

        // entry 1: the h6 float-stat member
        Assert.Equal(6u, r.ReadSerializeInt(BaseCharacterStatOps.OrdinalBound));
        Assert.Equal(3247, r.Position);
        Assert.Equal(1281u, r.ReadSip()!.Value);
        Assert.Equal(3263, r.Position);
        Assert.Equal(1, r.ReadBit());                       // the leading window bit
        Assert.Equal(25u, r.ReadUInt32());                  // alloc (advisory)
        Assert.Equal(0UL, r.ReadUInt64());                  // B + C (rep-id table empty)
        Assert.Equal(9u, r.ReadUInt32());                   // NumChanged
        Assert.Equal(3392, r.Position);                     // = the pinned op anchor
        foreach (DeltaElement e in Elements)
        {
            Assert.Equal(e.Key, r.ReadUInt32());
            Assert.Equal(e.Subject, r.ReadUInt64());
            Assert.Equal(e.ValueBits, r.ReadUInt32());
        }
        Assert.Equal(4544, r.Position);

        // entry 2: the h10 special member (112-bit element), flush with the block end
        Assert.Equal(10u, r.ReadSerializeInt(BaseCharacterStatOps.OrdinalBound));
        Assert.Equal(241u, r.ReadSip()!.Value);
        Assert.Equal(4564, r.Position);
        Assert.Equal(1, r.ReadBit());
        Assert.Equal(3u, r.ReadUInt32());                   // alloc
        Assert.Equal(0UL, r.ReadUInt64());
        Assert.Equal(1u, r.ReadUInt32());                   // NumChanged
        Assert.Equal(3u, r.ReadUInt32());                   // key
        Assert.Equal(BaseCharacterStatOps.H10.Record, r.ReadUInt64());   // r90's captured h10 key
        Assert.Equal(BaseCharacterStatOps.H10.Tail16, r.ReadUInt16());   // u16 tail
        Assert.Equal(4805, r.Position);                     // = the 958 block head (pinned above)
    }

    // ── the closer tail: the ULevelingComponent re-create (the design-map block) ───────

    [Fact]
    public void FinalBlock_Is_The_ULevelingComponent_Recreate_Header_Exact_To_The_Bunch_End()
    {
        // The map-carrying block the dead replay dropped (r61/r62), decoded EXACT to the
        // production ContentBlockReader grammar (unconditional raw-128 guid form):
        //   [hasRep 1][isActor 0] @4805 | sub raw-128 958|60|0x6EE87EE4 @4807 | stably 0 +
        //   deleted 0 @4935 | class raw-128 0x4487050C8BBC876F|0|0 @4937 | bOuterIsActor 1 @5065
        //   | NumPayloadBits SIP = 1823 @5066 -> payload ends 6905 = THE BUNCH END (exact).
        byte[] f = Ch77ReplyProbe.Final.Bytes;
        Ue5BitReader r = new(f, Ch77ReplyProbe.Final.Bits);
        r.Position = 4805;
        Assert.Equal(1, r.ReadBit());                          // hasRep 1
        Assert.Equal(0, r.ReadBit());                          // isActor 0
        Assert.Equal(958UL, r.ReadUInt64());                   // the sub-object id
        Assert.Equal(Srv, r.ReadUInt32());                     // the GENUINE session server id 60
        Assert.Equal(SessionRnd, r.ReadUInt32());              // 0x6EE87EE4 - re-key per session!
        Assert.Equal(0, r.ReadBit());                          // stably-named 0
        Assert.Equal(0, r.ReadBit());                          // deleted 0
        Assert.Equal(Ch77ReplyEmitter.LevelingClassGuid, r.ReadUInt64());   // 0x4487050C8BBC876F
        r.Position += 64;                                      // class guid hi64 = 0
        Assert.Equal(1, r.ReadBit());                          // bOuterIsActor = TRUE (no outer guid)
        Assert.Equal(1823u, r.ReadSip()!.Value);               // NumPayloadBits
        Assert.Equal(Ch77ReplyProbe.Final.Bits, r.Position + 1823);   // the payload IS the tail
    }

    [Fact]
    public void Map_Payload_Carries_A_152bit_DesignId_Record_Family()
    {
        // Inside the 958 map payload (5082..6905): four consecutive rows of the
        // 0x5429E4B16EDx sub-family at a STRICT 152-bit stride (the r53-F keyed-record family,
        // bit-verified here independently of the unreadable STATUS round). The map-payload
        // INTERIOR law is open question #1 of the PLAN; these anchors are its fixed points.
        (ulong Guid, int Bit)[] want =
        [
            (0x5429E4B1_6ED30346UL, 5179),
            (0x5429E4B1_6ED503DEUL, 5331),
            (0x5429E4B1_6ED503B8UL, 5483),
            (0x5429E4B1_6ED60404UL, 5635),
        ];
        for (int i = 1; i < want.Length; i++)
        {
            Assert.Equal(152, want[i].Bit - want[i - 1].Bit);  // the stride law
        }
        foreach ((ulong guid, int bit) in want)
        {
            Assert.Equal(guid, ReadAt(Ch77ReplyProbe.Final.Bytes, bit, 64));
        }
    }

    [Fact]
    public void The_CrossChannel_NodeId_Connects_The_Reply_To_Our_Node_State()
    {
        // Design id 0x5429E57211280029 = WorldStateRegistry.SpawnRegionNodes[1] (the v81c spawn-
        // region node #2 register, shipped live by the r108 node push) - it also rides the ch77
        // closer at 2727: the genuine's gameplay state references THE SAME design rows we already
        // emit. An authored reply can key against WorldStateRegistry, no new id table needed.
        Assert.Equal(WorldStateRegistry.SpawnRegionNodes[1].Node,
                     ReadAt(Ch77ReplyProbe.Final.Bytes, 2727, 64));
        Assert.Equal(0x5429E572_11280029UL, ReadAt(Ch77ReplyProbe.Final.Bytes, 2727, 64));
    }
}
