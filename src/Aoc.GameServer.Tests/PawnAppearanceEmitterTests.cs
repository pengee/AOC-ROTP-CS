// P2 Phase C (2026-10-05/06): the appearance emitter tests. The appearance block =
// [1][0] + full128 SubGUID + [bStablyNamed=1] + SIP(payloadBits) + the IDA-pinned
// terminator-envelope property section (v2, 2026-10-06: [1][SIP 65][4B][u16 32][32 zeros]
// [SIP 0][4B]; the v1 raw morph array caused the live Handle=20 disconnect). Tests: the
// 7th export leaf, the 8th/final block round-trip through the verified parser +
// ContentBlockReader + the client-grammar self-decode, and the multi-fragment split
// (each fragment <= the BunchDataBits cap; the OFF path = the proven 2-fragment run-16 shape).
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class PawnAppearanceEmitterTests(ITestOutputHelper output)
    {
        private static (PlayerNetGuidBlock Block, SpawnProfile Profile) MakeSpawn()
        {
            NetGuidAllocator allocator = new NetGuidAllocator();
            PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("appearance-test");
            SpawnProfile profile = new()
            {
                PcChSequence = 954,
                CharacterName = "AppearanceTest",
            };
            return (block, profile);
        }

        private static List<ContentBlockReader.ContentBlock> WalkContent(byte[] content, int contentBits, out int endPos)
        {
            List<ContentBlockReader.ContentBlock> blocks = new List<ContentBlockReader.ContentBlock>();
            Ue5BitReader reader = new Ue5BitReader(content, contentBits);
            reader.SetBunchEnd(contentBits);
            // The content = SNA (384 + 296 transform bits) + the block stream; skip the SNA.
            reader.ReadBits(PawnV3BlockGenerator.SnaBits);
            while (reader.RemainingBunchBits > 1 && blocks.Count < 32)
            {
                ContentBlockReader.ContentBlock? blk;
                try
                {
                    blk = ContentBlockReader.ReadBlock(ref reader, capturePayload: true, forceUnconditionalGuid: true);
                }
                catch
                {
                    break;
                }
                if (blk is null) { break; }
                blocks.Add(blk.Value);
                if (blk.Value.HardOverflow) { break; }
            }
            endPos = reader.Position;
            return blocks;
        }

        [Fact]
        public void ExportEntries_WithAppearance_HaveCharacterAppearanceLeaf()
        {
            (PlayerNetGuidBlock block, _) = MakeSpawn();
            FIntrepidNetworkGUID pawnGuid = new()
            {
                ObjectId = block.Pawn,
                ServerId = 60,
                Randomizer = SpawnEmitters.RandomHash(block.Pawn),
            };

            List<ExportEntry> without = SpawnEmitters.BuildPawnExportEntries(pawnGuid, block, 60);
            List<ExportEntry> with = SpawnEmitters.BuildPawnExportEntries(pawnGuid, block, 60, includeAppearance: true);

            Assert.Equal(8, without.Count);
            Assert.Equal(9, with.Count);
            ExportEntry leaf = with[^1];
            Assert.True(leaf.HasPath);
            Assert.True(leaf.NoLoad);
            Assert.True(leaf.HasChecksum);
            Assert.Equal("Character Appearance", leaf.Path);
            Assert.Equal(block.Appearance, leaf.Guid.ObjectId);
            Assert.Equal(60u, leaf.Guid.ServerId);
            // 2026-10-10i: the checksum law - emitters declare 0 (the client skips
            // verification at first resolution; a nonzero declared value it cannot
            // reproduce = NetChecksumMismatch disconnect). Only the verbatim tail bytes
            // carry real checksums.
            Assert.Equal(0u, leaf.Checksum);
            // The leaf's outer = the pawn actor reference (the run-6 component-leaf form).
            Assert.NotNull(leaf.Outer);
            Assert.Equal(block.Pawn, leaf.Outer.Guid.ObjectId);
            Assert.False(leaf.Outer.HasPath);
        }

        [Fact]
        public void AppearanceBlock_RoundTrips_WithTerminatorEnvelope()
        {
            (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
            (_, _, byte[] content, int contentBits) = PawnV3BlockGenerator.BuildSplit(
                block.Pawn, profile.ServerId, SpawnEmitters.RandomHash(block.Pawn), profile, block,
                includeAppearance: true);

            List<ContentBlockReader.ContentBlock> blocks = WalkContent(content, contentBits, out int endPos);

            // The 8-block stream: the A1 + 5 stably + D + the appearance block, consumed clean.
            Assert.Equal(8, blocks.Count);
            Assert.Equal(contentBits, endPos);
            ContentBlockReader.ContentBlock appearance = blocks[^1];
            Assert.Equal(ContentBlockReader.BlockType.StablyNamedSubObject, appearance.Type);
            Assert.True(appearance.StablyNamed);
            Assert.Equal(block.Appearance, appearance.SubGuid.ObjectId);

            // v2c: the payload = the 9-bit A1 form [v30=0][SIP 0] - the proven empty
            // initial section, but NONZERO so the dispatcher's if (subReader.TotalBits != 0)
            // gate lets the apply path (sub_3F2F820 -> sub_3F2DC60) run for the appearance
            // object (v2b's 0-bit payload skipped it entirely - the v30 x64dbg trace showed
            // FH hits only for the A1-carrying pawn/PC blocks). The change loop ends on the
            // exhausted reader; sub_3F2DC60 fires and the x64dbg FH BP dumps the class's
            // RepLayout + Mode + range list for v3.
            Assert.Equal(9, appearance.PayloadBits);
            Assert.Equal(PawnV3BlockGenerator.AppearancePayloadBits, appearance.PayloadBits);
            byte[] pb = appearance.PayloadBytes!;
            Ue5BitReader r = new Ue5BitReader(pb, pb.Length * 8);
            r.SetBunchEnd(pb.Length * 8);
            Assert.Equal(0, r.ReadBit());
            Assert.Equal(0ul, r.ReadSip());
        }

        [Fact]
        public void Fragments_WithAppearance_SplitUnderCap_AndMergeToSameContent()
        {
            (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();

            // The single-content build for the merge comparison.
            (_, _, byte[] content, int contentBits) = PawnV3BlockGenerator.BuildSplit(
                block.Pawn, profile.ServerId, SpawnEmitters.RandomHash(block.Pawn), profile, block,
                includeAppearance: true);

            List<byte[]> fragments = SpawnEmitters.BuildPawnSpawnFragments(block, profile, includeAppearance: true);

            // The v2 envelope (129-bit property section) adds too little to force an extra
            // fragment: the shape stays the run-16 exports-initial + content-final pair.
            Assert.Equal(2, fragments.Count);

            // Every content fragment <= the BunchDataBits cap; fragment A = the exports only.
            int mergedBits = 0;
            for (int i = 0; i < fragments.Count; i++)
            {
                byte[] bunch = fragments[i];
                Ue5BitReader reader = new Ue5BitReader(bunch, bunch.Length * 8);
                ParsedBunch? parsed = PacketParser.ParseBunchHeader(ref reader, bunch.Length * 8, enforceChannelCap: false);
                Assert.NotNull(parsed);
                Assert.True(parsed!.IsReliable);
                Assert.True(parsed.IsPartial);
                Assert.Equal(4u, parsed.Channel);
                Assert.Equal((ushort)(954 + i), parsed.CheckSequence);
                Assert.Equal("EName[102]", parsed.ChannelName);
                if (i == 0)
                {
                    Assert.True(parsed.IsControl);
                    Assert.True(parsed.IsOpen);
                    Assert.True(parsed.PartialInitial);
                    Assert.False(parsed.PartialFinal);
                }
                else
                {
                    Assert.False(parsed.IsControl);
                    Assert.False(parsed.PartialInitial);
                    Assert.Equal(i == fragments.Count - 1, parsed.PartialFinal);
                }
                Assert.True(parsed.BunchDataBits <= 7616, $"fragment {i} BDB {parsed.BunchDataBits} > 7616");
                if (i > 0)
                {
                    mergedBits += (int)parsed.BunchDataBits;
                }
            }

            // The content fragments reassemble to exactly the single-content build.
            Assert.Equal(contentBits, mergedBits);

            // The merged content still round-trips: skip the SNA, walk the reassembled blocks.
            byte[] merged = new byte[(contentBits + 7) / 8];
            int dst = 0;
            for (int i = 1; i < fragments.Count; i++)
            {
                byte[] bunch = fragments[i];
                Ue5BitReader reader = new Ue5BitReader(bunch, bunch.Length * 8);
                PacketParser.ParseBunchHeader(ref reader, bunch.Length * 8, enforceChannelCap: false);
                int bdb = (int)(i == fragments.Count - 1 ? contentBits - dst : 7616);
                for (int b = 0; b < bdb; b++)
                {
                    if (reader.ReadBit() != 0) { merged[(dst + b) >> 3] |= (byte)(1 << ((dst + b) & 7)); }
                }
                dst += bdb;
            }
            List<ContentBlockReader.ContentBlock> blocks = WalkContent(merged, contentBits, out int endPos);
            Assert.Equal(8, blocks.Count);
            Assert.Equal(contentBits, endPos);
        }

        [Fact]
        public void Fragments_WithoutAppearance_KeepRun16_TwoFragmentShape()
        {
            (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
            List<byte[]> fragments = SpawnEmitters.BuildPawnSpawnFragments(block, profile, includeAppearance: false);

            // AOC_SEND_PAWN_APPEARANCE = the proven run-16 shape: the exports-only initial +
            // the single content final (both under the cap).
            Assert.Equal(2, fragments.Count);

            Ue5BitReader reader0 = new Ue5BitReader(fragments[0], fragments[0].Length * 8);
            ParsedBunch? a = PacketParser.ParseBunchHeader(ref reader0, fragments[0].Length * 8, enforceChannelCap: false);
            Assert.NotNull(a);
            Assert.True(a!.PartialInitial);
            Assert.False(a.PartialFinal);

            Ue5BitReader reader1 = new Ue5BitReader(fragments[1], fragments[1].Length * 8);
            ParsedBunch? b = PacketParser.ParseBunchHeader(ref reader1, fragments[1].Length * 8, enforceChannelCap: false);
            Assert.NotNull(b);
            Assert.False(b!.PartialInitial);
            Assert.True(b.PartialFinal);
        }

        [Fact]
        public void Chain_OpenExports_RegisterStorageSubObjects_AndRemapOwner()
        {
            (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
            (List<byte[]> openBunches, List<byte[]> tailBunches) = AppearanceChainEmitter.BuildChain(block, profile, 853);
            List<byte[]> bunches = [.. openBunches, .. tailBunches];
            Assert.Equal(30, bunches.Count); // the open + 4 content fragments + the 25 tail fragments (959-983)
            // Phase D-2: the tail is now SEPARATE (rides late in the sequencer) — same bytes.
            Assert.Equal(5, openBunches.Count);
            Assert.Equal(25, tailBunches.Count);

            // The open: pme=1 declared (the 2026-10-08d law) and initial.
            Ue5BitReader r = new Ue5BitReader(bunches[0], bunches[0].Length * 8);
            ParsedBunch? open = PacketParser.ParseBunchHeader(ref r, bunches[0].Length * 8, enforceChannelCap: false);
            Assert.NotNull(open);
            Assert.True(open!.HasPackageMapExports);
            Assert.True(open.PartialInitial);
            Assert.Equal(853u, open.CheckSequence);

            // The export section: [bit0][u32 count][entries]. 14 = the 5 ch19-local storage sub-objects
            // (r40: the 10341556 NoLoad entry REMOVED - ResourceStorageBind's creation
            // block is the sole binder; see Ch19StorageExports) + "Character
            // Appearance" (2026-10-11a: the component's creation OWNERSHIP moved to this
            // chain - the ch4 no longer pre-creates it, because a pre-existing object never
            // fires the initial-section notify and therefore never activates; the fresh ch19
            // creation does) + the 6 block component registrations (2026-10-11d: the chain
            // runs BEFORE the first ch4 bunch now, so the remapped content references -
            // BaseCharacterInfo 16777230, Combat 16777228, Alignment 16777226 in the live
            // run - must be registered HERE; unregistered they hit "Stably named sub-object
            // not found ... NOT_IN_CACHE" and their payloads were discarded) + the r40
            // ResourceStorage CLASS CHAIN (the module outer + the class leaf, the last two);
            // r47/v7: the archetype pair REMOVED from fragA (the r47 law: a NoLoad pair on
            // cached guids still fails the fragA walk; the r46 warm-up registers the CDO for
            // the SNA - the only fragA shape that has ever processed cleanly = 14 entries).
            Assert.Equal(0, r.ReadBit());
            uint count = r.ReadUInt32();
            Assert.Equal(14u, count);
            (ulong obj, string path)[] blockComponentExports =
            [
                (block.AlignmentComponent, "AlignmentComponent"),
                (block.InteractInfo, "InteractInfo"),
                (block.BaseCharacterInfo, "BaseCharacterInfo"),
                (block.CombatComponent, "CombatInfo"),
                (block.AbilityComponent, "AbilityComponent"),
                (block.StatsComponent, "StatsComponent"),
            ];
            for (int e = 0; e < 14; e++)
            {
                Exported eOut = ReadExported(ref r);
                Assert.NotEqual(0ul, eOut.ObjectId);
                if (e == 5)
                {
                    // The appearance registration (the per-spawn block.Appearance guid,
                    // NoLoad - the region's morph block CREATES the component).
                    Assert.Equal(block.Appearance, eOut.ObjectId);
                    Assert.Equal("Character Appearance", eOut.Path);
                    Assert.Equal(60u, eOut.ServerId);
                    Assert.True(eOut.NoLoad);
                    Assert.Equal(0u, eOut.Checksum);
                    Assert.Equal(block.Pawn, eOut.Outer.ObjectId);
                    Assert.Equal(60u, eOut.Outer.ServerId);
                    Assert.Equal(SpawnEmitters.RandomHash(block.Pawn), eOut.Outer.Randomizer);
                    Assert.False(eOut.Outer.HasPath);
                }
                else if (e <= 4)
                {
                    (ulong obj, string path, uint checksum) = AppearanceChainEmitter.Ch19StorageExports[e];
                    // r77: AOC_STORAGE_GENERATIVE default ON -> the trio registers under the MINTED
                    // block ids (ContainerObj map; Randomizer = RandomHash(minted) for the mapped
                    // three). The genuine per-class CHECKSUMS are kept (the r76 registration design).
                    Assert.Equal(StoragePayloadEmitter.ContainerObj(block, obj), eOut.ObjectId);
                    Assert.Equal(path, eOut.Path);
                    Assert.Equal(60u, eOut.ServerId);
                    Assert.True(eOut.NoLoad);
                    // 2026-10-10g: the genuine per-class checksums decoded from the
                    // GUIDExport fragments (RewardStorage has no decoded value = 0).
                    Assert.Equal(checksum, eOut.Checksum);
                    // The outer = the ch19 actor = block.Pawn (2026-10-10d: the actor guid
                    // remaps onto the possessed pawn so the parent check passes), no path.
                    Assert.Equal(block.Pawn, eOut.Outer.ObjectId);
                    Assert.Equal(60u, eOut.Outer.ServerId);
                    Assert.Equal(SpawnEmitters.RandomHash(block.Pawn), eOut.Outer.Randomizer);
                    Assert.False(eOut.Outer.HasPath);
                }
            }
            // The 6 block-component registrations ride entries 6..11 (2026-10-11d), then
            // the r40 class chain at 12/13. Re-walk the section from the top and skip ahead.
            Ue5BitReader rb = new Ue5BitReader(bunches[0], bunches[0].Length * 8);
            PacketParser.ParseBunchHeader(ref rb, bunches[0].Length * 8, enforceChannelCap: false);
            Assert.Equal(0, rb.ReadBit());
            Assert.Equal(14u, rb.ReadUInt32());
            for (int e = 0; e < 6; e++) { ReadExported(ref rb); }
            for (int e = 0; e < blockComponentExports.Length; e++)
            {
                Exported bc = ReadExported(ref rb);
                Assert.Equal(blockComponentExports[e].obj, bc.ObjectId);
                Assert.Equal(blockComponentExports[e].path, bc.Path);
                Assert.Equal(60u, bc.ServerId);
                Assert.True(bc.NoLoad);
                Assert.Equal(0u, bc.Checksum);
                Assert.Equal(block.Pawn, bc.Outer.ObjectId);
                Assert.Equal(60u, bc.Outer.ServerId);
                Assert.Equal(SpawnEmitters.RandomHash(block.Pawn), bc.Outer.Randomizer);
                Assert.False(bc.Outer.HasPath);
            }
            // The r40 class chain (the GmCommands form): the module outer, then the leaf.
            Exported moduleOuter = ReadExported(ref rb);
            Assert.Equal(SpawnEmitters.GameSystemsPluginModuleObj, moduleOuter.ObjectId);
            Assert.Equal("/Script/GameSystemsPlugin", moduleOuter.Path);
            Assert.True(moduleOuter.NoLoad);
            Exported classLeaf = ReadExported(ref rb);
            Assert.Equal(ResourceStorageBind.ClientClassObjId, classLeaf.ObjectId);
            Assert.Equal("ResourceStorageComponent", classLeaf.Path);
            Assert.False(classLeaf.NoLoad);
            Assert.Equal(moduleOuter.ObjectId, classLeaf.Outer.ObjectId);

            // The remaps (2026-10-09d/09f): the first content fragment carries the region's
            // captured guids replaced by ours - the Owner = block.PlayerController, and the
            // three data blocks = block.BaseCharacterInfo / block.CombatComponent /
            // block.Appearance, so the morphs land on the POSSESSED pawn's components.
            // (Round 40, 2026-10-24: AOC_BIND_RESOURCE_STORAGE splices a 269-bit creation
            // block after the fifth marker (bit 2245), so Character Appearance shifts to
            // 2247 + 269. The captured-form anchors: Owner @690 (inside the SNA - never
            // moves), BaseCharacterInfo @839, CombatInfo @1323, Character Appearance
            // @2516 pre-name-delta.)
            Ue5BitReader r1 = new Ue5BitReader(bunches[1], bunches[1].Length * 8);
            ParsedBunch? frag1 = PacketParser.ParseBunchHeader(ref r1, bunches[1].Length * 8, enforceChannelCap: false);
            Assert.NotNull(frag1);
            Assert.False(frag1!.PartialInitial);
            int contentStart = r1.Position; // the remap bit offsets are content-relative
            int delta = (profile.CharacterName.Length + 1 - 11) * 8;
            foreach ((int bit, ulong objId) in new[]
                     {
                         (690, block.PlayerController),
                         (839, block.BaseCharacterInfo),
                         (1323 + delta, block.CombatComponent),
                         (2247 + 269 + delta, block.Appearance),
                     })
            {
                r1.Position = contentStart + bit;
                ulong objLo = r1.ReadBits(32);
                ulong objHi = r1.ReadBits(32);
                ulong sid = r1.ReadBits(32);
                ulong rnd = r1.ReadBits(32);
                Assert.Equal(objId & 0xFFFFFFFFUL, objLo);
                Assert.Equal(objId >> 32, objHi);
                Assert.Equal(60u, sid);
                Assert.Equal(SpawnEmitters.RandomHash(objId), rnd);
            }

            // The tail (bunches 5..29 = the genuine chSeq 959-983): the export fragments
            // (959/962/967/972 = indices 5/8/12/17) = partial-initial with pme=1; 971
            // (index 16) = a FULL bunch; 983 (index 29) = the partial-final carrying the
            // AppearanceIDs delta. The captured TypeId guid must survive to the wire
            // verbatim (the remaps only touch the ch19 actor's guid family). The guid sits
            // at a non-byte-aligned bit offset behind the bunch header, so search bit-wise.
            ulong appearanceTypeId = 2616523457551378613;
            bool typeIdOnWire = false;
            for (int i = 5; i < 30; i++)
            {
                bool hit = ContainsBits(bunches[i], appearanceTypeId);
                output.WriteLine($"tail bunch[{i}] len={bunches[i].Length}B typeId={hit}");
                typeIdOnWire |= hit;
            }
            Assert.True(typeIdOnWire, "the AppearanceIDs TypeId guid must ride the emitted tail fragments");
            for (int i = 5; i < 30; i++)
            {
                Ue5BitReader rt = new Ue5BitReader(bunches[i], bunches[i].Length * 8);
                ParsedBunch? tb = PacketParser.ParseBunchHeader(ref rt, bunches[i].Length * 8, enforceChannelCap: false);
                Assert.NotNull(tb);
                output.WriteLine($"tail bunch[{i}] chSeq={tb!.CheckSequence} rel={tb.IsReliable} " +
                                 $"partial={tb.IsPartial} init={tb.PartialInitial} final={tb.PartialFinal} " +
                                 $"pme={tb.HasPackageMapExports} bdb={tb.BunchDataBits}");
                Assert.Equal((ushort)(853 + i), tb!.CheckSequence);
                Assert.True(tb.IsReliable);
                if (i == 17)
                {
                    Assert.False(tb.IsPartial); // chSeq 971 = the full reliable bunch (the 13th tail fragment)
                }
                else
                {
                    Assert.True(tb.IsPartial);
                    // The tail's final fragments = the chSeq 961/966/970/983 region ends
                    // (the bunches 7/12/16/29); everything else = a middle continuation.
                    Assert.Equal(i is 7 or 12 or 16 or 29, tb.PartialFinal);
                }
            }
        }

        /// <summary>
        /// 2026-10-10g: the tail-972 fragment (bunch[18]) carries the genuine 8-export
        /// bundle verbatim with the guid remaps applied. After A1/A2 the bundle must land
        /// ENTIRELY in the pawn guid space: the seven component entries resolve to the
        /// ch4-registered block.* guids (OwnerInfo stays ch19-local raw) with every outer
        /// = block.Pawn, and the genuine per-class checksums survive. Plus the chain-wide
        /// guarantee: NO raw captured guid from a remapped family may survive anywhere in
        /// the emitted chain (the first-match-only RemapGuid bug left 7 of 8 outers raw).
        /// </summary>
        [Fact]
        public void Chain_Tail972_ExportBundle_LandsInPawnGuidSpace()
        {
            (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
            (List<byte[]> openBunches, List<byte[]> tailBunches) = AppearanceChainEmitter.BuildChain(block, profile, 853);
            List<byte[]> bunches = [.. openBunches, .. tailBunches];

            // The 972 fragment = tail index 13 = bunch 5 + 13 = 18.
            Ue5BitReader r = new Ue5BitReader(bunches[18], bunches[18].Length * 8);
            ParsedBunch? frag = PacketParser.ParseBunchHeader(ref r, bunches[18].Length * 8, enforceChannelCap: false);
            Assert.NotNull(frag);
            Assert.True(frag!.HasPackageMapExports);

            Assert.Equal(0, r.ReadBit());
            uint count = r.ReadUInt32();
            Assert.Equal(8u, count);

            // The genuine bundle order (p2_ch19_open_exports.txt chSeq=972): the guid
            // column remaps, the path + checksum columns survive verbatim.
            (ulong objId, string path, uint checksum)[] expected =
            [
                (block.AlignmentComponent, "AlignmentComponent", 0x3FBD829C),
                (block.BaseCharacterInfo, "BaseCharacterInfo", 0xAFF9746F),
                (block.CombatComponent, "CombatInfo", 0xB9F1A7BC),
                (block.AbilityComponent, "AbilityComponent", 0x9E63AE5C),
                (block.StatsComponent, "StatsComponent", 0xF04938D2),
                (10341544, "OwnerInfo", 0xF05C630D), // ch19-local: no block.* slot, stays raw
                (block.Appearance, "Character Appearance", 0x864DDE37),
                (0x9AA9372C55719A2DUL, "", 0), // the trailing static class-guid entry
            ];
            for (int e = 0; e < 8; e++)
            {
                Exported eOut = ReadExported(ref r);
                Assert.Equal(expected[e].objId, eOut.ObjectId);
                if (expected[e].path.Length > 0)
                {
                    Assert.Equal(60u, eOut.ServerId);
                    Assert.Equal(expected[e].path, eOut.Path);
                    Assert.Equal(expected[e].checksum, eOut.Checksum);
                    // EVERY component outer = block.Pawn (the all-occurrences remap).
                    Assert.NotNull(eOut.Outer);
                    Assert.Equal(block.Pawn, eOut.Outer.ObjectId);
                    Assert.Equal(60u, eOut.Outer.ServerId);
                    Assert.Equal(SpawnEmitters.RandomHash(block.Pawn), eOut.Outer.Randomizer);
                }
            }

            // No raw captured guid from a remapped family survives anywhere in the chain
            // (the open, the region fragments, and all 25 tail fragments).
            (ulong obj, uint sid, uint rnd)[] remappedFamilies =
            [
                (10341538, 60, 1860730596), // the ch19 actor
                (10341530, 60, 1860730596), // the capture's PC (the Owner)
                (10341528, 60, 1860730596), // the capture's PLAYERSTATE (r52: the 972 root-chain's
                                            // pawn.PlayerState ref — unremapped it pointed at a guid
                                            // our client never registered)
                (10341540, 60, 1860730596), // BaseCharacterInfo
                (10341542, 60, 1860730596), // CombatInfo
                (10341554, 60, 1860730596), // Character Appearance
                (10341560, 60, 1860730596), // AlignmentComponent
                (10341564, 60, 1860730596), // AbilityComponent
                (10341566, 60, 1860730596), // StatsComponent
            ];
            for (int i = 0; i < bunches.Count; i++)
            {
                foreach ((ulong obj, uint sid, uint rnd) in remappedFamilies)
                {
                    Assert.False(ContainsGuid128(bunches[i], obj, sid, rnd),
                        $"bunch[{i}] still carries the raw captured guid {obj}");
                }
            }

            // The positive side (r52): the 972 root chain writes the pawn's PlayerState ref —
            // OUR block.PlayerState guid must appear somewhere in the TAIL (the 972 window
            // spans several 7616-bit fragments; the [1][1] root block rides one of them).
            bool ourPsInTail = tailBunches.Any(b =>
                ContainsGuid128(b, block.PlayerState, 60, SpawnEmitters.RandomHash(block.PlayerState)));
            Assert.True(ourPsInTail,
                "the 972 root-chain's pawn.PlayerState reference must carry OUR PlayerState guid");
        }

        /// <summary>
        /// Bit-level search for a full 128-bit Intrepid guid [objLo][objHi=0][sid][rnd]
        /// at ANY bit offset (the export sections sit behind non-byte-aligned headers).
        /// </summary>
        private static bool ContainsGuid128(byte[] data, ulong objId, uint sid, uint rnd)
        {
            ulong[] words = [objId & 0xFFFFFFFFUL, objId >> 32, sid, rnd];
            int totalBits = data.Length * 8;
            for (int start = 0; start + 128 <= totalBits; start++)
            {
                bool match = true;
                for (int w = 0; w < 4 && match; w++)
                {
                    ulong v = 0;
                    for (int i = 0; i < 32; i++)
                    {
                        v |= (ulong)((data[(start + w * 32 + i) >> 3] >> ((start + w * 32 + i) & 7)) & 1) << i;
                    }
                    if (v != words[w]) { match = false; }
                }
                if (match) { return true; }
            }
            return false;
        }

        private static int IndexOf(byte[] haystack, byte[] needle)
        {
            for (int i = 0; i + needle.Length <= haystack.Length; i++)
            {
                bool m = true;
                for (int j = 0; j < needle.Length; j++) { if (haystack[i + j] != needle[j]) { m = false; break; } }
                if (m) { return i; }
            }
            return -1;
        }

        /// <summary>
        /// Bit-level search for a 64-bit LSB-first value anywhere in the byte array
        /// (property values sit at non-byte-aligned bit offsets behind the bunch header).
        /// </summary>
        private static bool ContainsBits(byte[] data, ulong value)
        {
            int totalBits = data.Length * 8;
            for (int start = 0; start + 64 <= totalBits; start++)
            {
                ulong v = 0;
                for (int i = 0; i < 64; i++)
                {
                    v |= (ulong)((data[(start + i) >> 3] >> ((start + i) & 7)) & 1) << i;
                }
                if (v == value) { return true; }
            }
            return false;
        }

        // One decoded export entry (the PackageMapExporter recursive form).
        private sealed record Exported
        {
            public ulong ObjectId;
            public uint ServerId;
            public uint Randomizer;
            public bool NoLoad;
            public bool HasPath;
            public string Path = "";
            public uint Checksum;
            public Exported? Outer;
        }

        private static Exported ReadExported(ref Ue5BitReader r)
        {
            FIntrepidNetworkGUID guid = IntrepidNetGuid.Read(ref r);
            Exported e = new()
            {
                ObjectId = guid.ObjectId,
                ServerId = guid.ServerId,
                Randomizer = guid.Randomizer,
            };
            if (guid.ObjectId == 0) { return e; }
            byte flags = r.ReadUInt8();
            e.NoLoad = (flags & 0x02) != 0;
            if ((flags & 0x01) == 0) { return e; }
            e.HasPath = true;
            ulong o0 = r.ReadBits(32);
            ulong o1 = r.ReadBits(32);
            ulong o2 = r.ReadBits(32);
            ulong o3 = r.ReadBits(32);
            if (o0 == 0 && o1 == 0 && o2 == 0 && o3 == 0)
            {
                // Explicit null outer terminator (128 zero bits).
            }
            else
            {
                r.Position -= 128;
                e.Outer = ReadExported(ref r);
            }
            e.Path = r.ReadFString();
            if ((flags & 0x04) != 0) { e.Checksum = (uint)r.ReadBits(32); }
            return e;
        }
    }
}
