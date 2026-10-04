using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Emits the world-streaming channel (ch14) open bunch — THE streaming gate.
    ///
    /// Ground truth (S2 decode pass 4-5, 2026-10-01; Debugging/sulv_s2c_capture_notes.md,
    /// Debugging/output/s2_export_full.txt): the July capture's ch14 open (pkt#62) is an
    /// ACTOR-OPEN carrying ONLY the package-map export section (bdb = the export section
    /// exactly; no content blocks). The export section = OUR EXACT
    /// <see cref="PackageMapExporter.WriteExportEntry"/> form, IDA-confirmed against
    /// sub_42740F0 (UPackageMapClient::InternalLoadObject — the sole caller of
    /// RegisterNetGUIDFromPath_Client sub_427EF30).
    ///
    /// Wire shape (capture-exact, 7380 bits = 51-bit header + 7329-bit export section):
    ///   [ctrl=1][open=1][close=0][paused=0][rel=1][SIP(14)][pme=1][mbg=0][partial=1]
    ///   [chSeq SI(1024)][initial=1][cef=0][final=0][name: hardcoded SIP(102)=Actor]
    ///   [bdb SI(8224)]  +  [bHasRepLayoutExport=0][count=7][7 export entries]
    ///
    /// The 7 entries (capture-derived VALUES — Option-2 synthetic data tables, zero captured
    /// bytes): the Goblin CDO pair (the sub-level actor's archetype, with its real
    /// DesignAssets paths), the persistent-level map chain, the _Generated_ sub-level actor
    /// chain (the sub-level's REAL cooked package path), and FOUR AoC components of the
    /// sub-level actor 0x92610 (AlignmentComponent / InteractInfo / BaseCharacterInfo /
    /// CombatInfo) whose owner entry rides as a bNoLoad outer reference (no path — it was
    /// registered earlier in the session).
    ///
    /// The client validates each entry through InternalLoadObject (path match or fault 9;
    /// checksum mismatch on a default object = fault 10) and registers the sub-level
    /// packages — what the World Partition loader needs to stream terrain.
    /// </summary>
    public static class WorldStreamingEmitter
    {
        // The world-streaming channel index (capture: every streaming bunch rides ch14).
        public const uint WorldStreamingChannel = 14;

        // Sub-level actor identity (capture: ObjectId 599568, ServerId 61, Randomizer 961225289).
        private const ulong SubLevelActorObjectId = 0x92610;
        private const uint SubLevelActorServerId = 61;
        private const uint SubLevelActorRandomizer = 961225289;

        /// <summary>
        /// The 7 capture-derived export entries in capture order. Each entry is
        /// [GUID 128b][flags byte][recursive outer (deepest-first)][path FStringAnsi][checksum u32].
        /// </summary>
        public static ExportEntry[] BuildExportEntries()
        {
            // Entry 0 — the Goblin CDO pair (the sub-level actor's archetype).
            ExportEntry goblinPackage = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = 0x80174AE97588A7F3 },
                HasPath = true,
                HasChecksum = true,
                Path = "/Game/DesignAssets/Population/NPC/Humanoid/Goblin/Goblin_LanguidGoblin",
                Checksum = 0,
            };
            ExportEntry goblinCdo = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = 0x6D5B8B6E7A3DDD97 },
                HasPath = true,
                HasChecksum = true,
                Path = "Default__Goblin_LanguidGoblin_C",
                Checksum = 0x02CDC5B6,
                Outer = goblinPackage,
            };

            // Entry 1 — the persistent-level map chain.
            ExportEntry mapPackage = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = 0xB359315214B240A7 },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = "/Game/Levels/Verra_World_Master/Verra_World_Master",
            };
            ExportEntry mapWorld = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = 0xE66EEA9DCF2327D1 },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = "Verra_World_Master",
                Outer = mapPackage,
            };
            ExportEntry mapPersistent = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = 0xE42F6AFE6AC5E219 },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = "PersistentLevel",
                Outer = mapWorld,
            };

            // Entry 2 — the _Generated_ sub-level actor chain.
            ExportEntry subLevelPackage = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = 0xD89A8330DDB3D3C3 },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = "/Game/Levels/Verra_World_Master/Verra_World_Master/_Generated_/8QBJMDQKE4BW37Y72ZP3JC8D6",
            };
            ExportEntry subLevelWorld = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = 0xF2CFD41AEFDC5F4B },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = "Verra_World_Master",
                Outer = subLevelPackage,
            };
            ExportEntry subLevelPersistent = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = 0x7DC225815CC1BAB1 },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = "PersistentLevel",
                Outer = subLevelWorld,
            };
            ExportEntry subLevelActor = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = 0x5FFB31FCA65EB43F },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = "StaticMeshActor_UAID_10FFE031F22CCF2E02_1133202162",
                Checksum = 0xAC6F1251,
                Outer = subLevelPersistent,
            };
            ExportEntry staticMeshComponent = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = 0xB696FF7ADC050CCF },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = "StaticMeshComponent0",
                Checksum = 0x4EB8F256,
                Outer = subLevelActor,
            };

            // The bNoLoad owner reference shared by entries 3-6 (no path, no outer: it was
            // registered earlier in the session; the flags byte 0x06 = bNoLoad|bHasChecksum).
            ExportEntry componentOwner = new()
            {
                Guid = new FIntrepidNetworkGUID
                {
                    ObjectId = SubLevelActorObjectId,
                    ServerId = SubLevelActorServerId,
                    Randomizer = SubLevelActorRandomizer,
                },
                NoLoad = true,
                HasChecksum = true,
            };

            // Entries 3-6 — the four AoC components of the sub-level actor.
            ExportEntry alignmentComponent = ComponentEntry(0x92616, "AlignmentComponent", 0x3FBD829C, componentOwner);
            ExportEntry interactInfo = ComponentEntry(0x92618, "InteractInfo", 0xE2E9AD91, componentOwner);
            ExportEntry baseCharacterInfo = ComponentEntry(0x9261A, "BaseCharacterInfo", 0xCC5F18A9, componentOwner);
            ExportEntry combatInfo = ComponentEntry(0x9261C, "CombatInfo", 0x38E78C41, componentOwner);

            return
            [
                goblinCdo,
                mapPersistent,
                staticMeshComponent,
                alignmentComponent,
                interactInfo,
                baseCharacterInfo,
                combatInfo,
            ];
        }

        /// <summary>One AoC component entry: flags 0x07 (path + noLoad + checksum).</summary>
        private static ExportEntry ComponentEntry(ulong objectId, string path, uint checksum, ExportEntry outer) => new()
        {
            Guid = new FIntrepidNetworkGUID
            {
                ObjectId = objectId,
                ServerId = SubLevelActorServerId,
                Randomizer = SubLevelActorRandomizer,
            },
            HasPath = true,
            NoLoad = true,
            HasChecksum = true,
            Path = path,
            Checksum = checksum,
            Outer = outer,
        };

        /// <summary>
        /// Build the ch14 open bunch (bunch header + export section, no packet framing).
        /// Bit-exact vs the capture's pkt#62 bunch region [bsb=162, bsb+7380) when
        /// <paramref name="chSeq"/> is the capture's 954 (BitDiff-gated by WorldStreamingEmitterTests).
        /// </summary>
        /// <param name="chSeq">The reliable chSeq (live: the S1 tracker's NextReliableChSeq(14)).</param>
        /// <returns>The bunch bytes (byte-rounded; the bunch is 7380 bits).</returns>
        public static byte[] BuildCh14OpenBunch(ushort chSeq)
        {
            ExportEntry[] entries = BuildExportEntries();

            Ue5BitWriter data = new(2048);
            PackageMapExporter.WriteExportSection(data, entries);
            uint dataBits = (uint)data.BitPosition;

            EmitContext context = new()
            {
                Channel = WorldStreamingChannel,
                ChSequence = chSeq,
                IsReliable = true,
                IsControl = true,
                BOpen = true,
                BClose = false,
                IsPartial = true,
                PartialInitial = true,
                PartialCustomExportsFinal = false,
                PartialFinal = false,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102, // Actor
                PackageMapExports = [.. entries], // drives the pme bit (capture: 1)
            };

            Ue5BitWriter writer = new(data.ByteLength + 64);
            ActorBuilder.WriteBunchHeader(writer, context, dataBits);
            for (int i = 0; i < (int)dataBits; i++)
            {
                int bit = (data.RawBytes[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
        }

        /// <summary>
        /// Build the ch14 partial-FINAL continuation bunch: completes the open chain
        /// (the capture's own chain never completes — the final fragment never appears in
        /// replay_data.bin — so this is a first-principles synthesis from capture-registered
        /// GUIDs). Carries ONLY the SerializeNewActor of the channel actor:
        /// actor 0x92610 (ObjectId 599568, sid 61, rnd 961225289 — the AoC actor whose four
        /// components ride the export section), archetype = the Goblin CDO
        /// 0x6D5B8B6E7A3DDD97 (Default__Goblin_LanguidGoblin_C, registered by entry 0),
        /// level = PersistentLevel 0xE42F6AFE6AC5E219 (registered by entry 1). No transform
        /// (all has-bits 0), no properties — the deltas (handle 85 etc., the
        /// ReadFieldHeaderAndPayload form) can be streamed later once the class binds.
        /// </summary>
        /// <param name="chSeq">The next reliable chSeq on ch14 (open chSeq + 1).</param>
        /// <returns>The bunch bytes (header + SNA, byte-rounded).</returns>
        public static byte[] BuildCh14FinalBunch(ushort chSeq)
        {
            ActorRuntime runtime = new()
            {
                ActorNetGuid = SubLevelActorObjectId,
                ActorServerId = SubLevelActorServerId,
                ActorRandomizer = SubLevelActorRandomizer,
                ArchetypeNetGuid = 0x6D5B8B6E7A3DDD97,
                LevelNetGuid = 0xE42F6AFE6AC5E219,
            };

            Ue5BitWriter data = new(256);
            ActorBuilder.WriteSerializeNewActor(data, runtime);
            uint dataBits = (uint)data.BitPosition;

            EmitContext context = new()
            {
                Channel = WorldStreamingChannel,
                ChSequence = chSeq,
                IsReliable = true,
                IsControl = false,
                IsPartial = true,
                PartialInitial = false,
                PartialCustomExportsFinal = false,
                PartialFinal = true,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102, // Actor
            };

            Ue5BitWriter writer = new(data.ByteLength + 64);
            ActorBuilder.WriteBunchHeader(writer, context, dataBits);
            for (int i = 0; i < (int)dataBits; i++)
            {
                int bit = (data.RawBytes[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
        }

        // ── ch114: the LandscapeStreamingProxy terrain cell ────────────────────────────
        //
        // Ground truth (Phase A, 2026-10-04: Ch114OpenDecode -> Debugging/output/
        // ch114_open_decode.txt): the genuine capture's ch114 open (pkt#680, chSeq 954,
        // BDB 6985 bits) is an EXPORTS-ONLY partial-initial — [51-bit header][export
        // section] with ZERO leftover bits, exactly the ch14 shape. 8 entries:
        // (0) the Guard_Soldier CDO pair (the channel actor's archetype, NoLoad=false),
        // (1) the terrain chain — LandscapeHeightfieldCollisionComponent_10584 <-
        //     LandscapeStreamingProxy_..._1_12_26_0 <- PersistentLevel <- Verra_World_Master
        //     <- _Generated_/0SCCYK8PS0M23WC7XLY6GA1AX <- NULL, NoLoad=TRUE on every link
        //     (the capture's own flags), (2-7) six AoC components of the channel actor
        //     0xD16 (sid 60): Alignment/InteractInfo/BaseCharacterInfo/CombatInfo/
        //     Ability/Stats. All 15 ch114 opens decoded clean; the cell re-opens as the
        //     player moves (13 opens / 12 closes). Total ch114 traffic ~33 KB -> the
        //     heightfield data is cooked client-side; replication only triggers the load.

        /// <summary>The terrain-cell channel index (capture: every terrain bunch rides ch114).</summary>
        public const uint TerrainChannel = 114;

        // The ch114 channel actor (capture: the no-path outer owner of the 6 component exports).
        private const ulong TerrainActorObjectId = 0xD16;
        private const uint TerrainActorServerId = 60;
        private const uint TerrainActorRandomizer = 1860730596;

        // The channel actor's archetype: Default__Guard_Soldier_C (entry 0's CDO GUID).
        private const ulong GuardSoldierCdoObjectId = 0xB12608D661943D8B;

        // The terrain chain's own PersistentLevel GUID (the SNA's level reference must be
        // THIS instance, not ch14's - the capture registers a fresh mapping per sub-level).
        private const ulong TerrainPersistentLevelObjectId = 0xEE1853A542BF5F99;

        /// <summary>
        /// The 8 capture-derived ch114 export entries in capture order (the flags per link
        /// are the capture's own, decoded by <see cref="Aoc.GameServer.Tests.Ch114OpenDecode"/>).
        /// </summary>
        public static ExportEntry[] BuildCh114ExportEntries()
        {
            // Entry 0 — the Guard_Soldier CDO pair (the channel actor's archetype).
            // The capture's flags: NoLoad=FALSE on both links.
            ExportEntry guardPackage = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = 0xB8DB3C5D45CFAFE9 },
                HasPath = true,
                HasChecksum = true,
                Path = "/Game/DesignAssets/Population/NPC/PCRaces/Guards/Guard_Soldier",
                Checksum = 0,
            };
            ExportEntry guardCdo = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = GuardSoldierCdoObjectId },
                HasPath = true,
                HasChecksum = true,
                Path = "Default__Guard_Soldier_C",
                Checksum = 0x2CDC5B6,
                Outer = guardPackage,
            };

            // Entry 1 — the terrain chain (NoLoad=TRUE on every link, capture-faithful).
            ExportEntry subLevelPackage = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = 0x49CB1191590B31E3 },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = "/Game/Levels/Verra_World_Master/Verra_World_Master/_Generated_/0SCCYK8PS0M23WC7XLY6GA1AX",
            };
            ExportEntry mapWorld = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = 0xCFE3B8A50319E713 },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = "Verra_World_Master",
                Outer = subLevelPackage,
            };
            ExportEntry mapPersistent = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = TerrainPersistentLevelObjectId },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = "PersistentLevel",
                Outer = mapWorld,
            };
            ExportEntry landscapeProxy = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = 0x6A32BDD4958C25A9 },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = "LandscapeStreamingProxy_F031I1MYMUUQ78ZGOAN3J2L1U_1_12_26_0",
                Checksum = 0xAC6F1251,
                Outer = mapPersistent,
            };
            ExportEntry heightfieldComponent = new()
            {
                Guid = new FIntrepidNetworkGUID { ObjectId = 0xCEAB8A138FA87AEF },
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = "LandscapeHeightfieldCollisionComponent_10584",
                Checksum = 0xB876932F,
                Outer = landscapeProxy,
            };

            // The bNoLoad owner reference shared by entries 2-7 (no path; the flags byte
            // 0x06 = bNoLoad|bHasChecksum, the ch14 IDA-verified form).
            ExportEntry componentOwner = new()
            {
                Guid = new FIntrepidNetworkGUID
                {
                    ObjectId = TerrainActorObjectId,
                    ServerId = TerrainActorServerId,
                    Randomizer = TerrainActorRandomizer,
                },
                NoLoad = true,
                HasChecksum = true,
            };

            // Entries 2-7 — the six AoC components of the channel actor.
            ExportEntry alignmentComponent = TerrainComponentEntry(0xD1C, "AlignmentComponent", 0x3FBD829C, componentOwner);
            ExportEntry interactInfo = TerrainComponentEntry(0xD1E, "InteractInfo", 0xE2E9AD91, componentOwner);
            ExportEntry baseCharacterInfo = TerrainComponentEntry(0xD20, "BaseCharacterInfo", 0xCC5F18A9, componentOwner);
            ExportEntry combatInfo = TerrainComponentEntry(0xD22, "CombatInfo", 0x38E78C41, componentOwner);
            ExportEntry abilityComponent = TerrainComponentEntry(0xD24, "AbilityComponent", 0x9E63AE5C, componentOwner);
            ExportEntry statsComponent = TerrainComponentEntry(0xD26, "StatsComponent", 0xF04938D2, componentOwner);

            return
            [
                guardCdo,
                heightfieldComponent,
                alignmentComponent,
                interactInfo,
                baseCharacterInfo,
                combatInfo,
                abilityComponent,
                statsComponent,
            ];
        }

        /// <summary>One ch114 AoC component entry: flags 0x07 (path + noLoad + checksum).</summary>
        private static ExportEntry TerrainComponentEntry(ulong objectId, string path, uint checksum, ExportEntry outer) => new()
        {
            Guid = new FIntrepidNetworkGUID
            {
                ObjectId = objectId,
                ServerId = TerrainActorServerId,
                Randomizer = TerrainActorRandomizer,
            },
            HasPath = true,
            NoLoad = true,
            HasChecksum = true,
            Path = path,
            Checksum = checksum,
            Outer = outer,
        };

        /// <summary>
        /// Build the ch114 open bunch (bunch header + export section, no packet framing) —
        /// the capture's pkt#680 shape: exports-only partial-initial, no SNA, no content
        /// blocks (the genuine content = the export section exactly).
        /// </summary>
        /// <param name="chSeq">The reliable chSeq (live: the S1 tracker's NextReliableChSeq(114)).</param>
        /// <returns>The bunch bytes (byte-rounded).</returns>
        public static byte[] BuildCh114OpenBunch(ushort chSeq)
        {
            ExportEntry[] entries = BuildCh114ExportEntries();

            Ue5BitWriter data = new(2048);
            PackageMapExporter.WriteExportSection(data, entries);
            uint dataBits = (uint)data.BitPosition;

            EmitContext context = new()
            {
                Channel = TerrainChannel,
                ChSequence = chSeq,
                IsReliable = true,
                IsControl = true,
                BOpen = true,
                BClose = false,
                IsPartial = true,
                PartialInitial = true,
                PartialCustomExportsFinal = false,
                PartialFinal = false,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102, // Actor
                PackageMapExports = [.. entries], // drives the pme bit (capture: 1)
            };

            Ue5BitWriter writer = new(data.ByteLength + 64);
            ActorBuilder.WriteBunchHeader(writer, context, dataBits);
            for (int i = 0; i < (int)dataBits; i++)
            {
                int bit = (data.RawBytes[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
        }

        /// <summary>
        /// Build the ch114 partial-FINAL continuation bunch: completes the open chain the
        /// same way the live-proven ch14 pair does (the genuine ch114 open is partial-initial
        /// with the continuation riding the capture's PartialCont fragments). Carries ONLY
        /// the SerializeNewActor of the channel actor 0xD16: archetype = the Guard_Soldier
        /// CDO 0xB12608D661943D8B (entry 0), level = the terrain chain's own PersistentLevel
        /// 0xEE1853A542BF5F99 (entry 1's chain — NOT ch14's instance). No transform (all
        /// has-bits 0), no properties.
        /// </summary>
        /// <param name="chSeq">The next reliable chSeq on ch114 (open chSeq + 1).</param>
        /// <returns>The bunch bytes (header + SNA, byte-rounded).</returns>
        public static byte[] BuildCh114FinalBunch(ushort chSeq)
        {
            ActorRuntime runtime = new()
            {
                ActorNetGuid = TerrainActorObjectId,
                ActorServerId = TerrainActorServerId,
                ActorRandomizer = TerrainActorRandomizer,
                ArchetypeNetGuid = GuardSoldierCdoObjectId,
                LevelNetGuid = TerrainPersistentLevelObjectId,
            };

            Ue5BitWriter data = new(256);
            ActorBuilder.WriteSerializeNewActor(data, runtime);
            uint dataBits = (uint)data.BitPosition;

            EmitContext context = new()
            {
                Channel = TerrainChannel,
                ChSequence = chSeq,
                IsReliable = true,
                IsControl = false,
                IsPartial = true,
                PartialInitial = false,
                PartialCustomExportsFinal = false,
                PartialFinal = true,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102, // Actor
            };

            Ue5BitWriter writer = new(data.ByteLength + 64);
            ActorBuilder.WriteBunchHeader(writer, context, dataBits);
            for (int i = 0; i < (int)dataBits; i++)
            {
                int bit = (data.RawBytes[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
        }
    }
}
