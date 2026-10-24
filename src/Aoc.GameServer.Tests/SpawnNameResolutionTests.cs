// Verifies the native-connect sequencer resolves the spawn character name from
// the persistent store (by the handshake token, then latest selection).

using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.GameServer.Net;
using Aoc.Store;
using Aoc.Protocol.Wire;
using System;
using Xunit;
using Aoc.Services.XClient;

namespace Aoc.GameServer.Tests
{
    public class SpawnNameResolutionTests : IDisposable
    {
        private readonly string _dbFile = Path.GetTempFileName();

        public void Dispose()
        {
            if (File.Exists(_dbFile))
            {
                File.Delete(_dbFile);
            }
        
            GC.SuppressFinalize(this);
        }

        private static IEmulatorStore SeededStore(string dbFile, out string token)
        {
            CharacterStore store = new CharacterStore($"Data Source={dbFile}");
            store.Initialize();
            store.UpsertCharacter(new Character
            {
                CharacterId = "cid-1",
                Name = "StevenSharif",
                WorldId = "aoc-emu-uswest0-local",
            });
            token = "tok-xyz";
            // Round 36: the resolution = the latest-played character (the timestamp the
            // game server stamps at world entry); the token map lives on the XClientEmulator.
            store.MarkPlayed("cid-1");
            return store;
        }

        [Fact]
        public void Spawn_Name_Resolves_From_Store_By_Token()
        {
            IEmulatorStore store = SeededStore(_dbFile, out string token);
            Net.GameServer server = new Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 });
            NativeConnectSequencer sequencer = new NativeConnectSequencer(server, new NetGuidAllocator(), new UdpGameTransport(server), store);

            ClientSession cs = new ClientSession { ClientKey = "127.0.0.1:5555", Token = token };
            ushort outSeqBefore = cs.OutSeq;
            PlayerPawnSequence result = sequencer.OnHandshakeComplete(cs);

            Assert.NotEmpty(cs.PendingSpawnBunches);
        
            // The NameUpdate bunch is built (accessible on the sequence) even though the
            // minimal emitted set (PC, Pawn, Possession) omits it. AllBunches order:
            // PcSpawn, PawnSpawn, PlayerStateSpawn, Possession, NameUpdate.
            // NB: OnHandshakeComplete advances cs.OutSeq (DumpSpawnState wraps each bunch
            // via BuildGamePacket), so the NameUpdate seq must be derived from the pre-call value.
            byte[] nameUpdate = result.NameUpdate;
            uint pcCh = (uint)((outSeqBefore + 1) & 0x3FF);
            byte[] expected = NameUpdateBunch.BuildBunchV2(3, pcCh + 4, "StevenSharif", 0x6A);
        
            Assert.Equal(expected, nameUpdate);
        }

        [Fact]
        public void Spawn_Name_Falls_Back_To_Latest_Selection()
        {
            IEmulatorStore store = SeededStore(_dbFile, out _);
        
            // Handshake carries NO token: should fall back to the latest selection.
            Net.GameServer server = new Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 });
            NativeConnectSequencer sequencer = new NativeConnectSequencer(server, new NetGuidAllocator(), new UdpGameTransport(server), store);

            ClientSession cs = new ClientSession { ClientKey = "127.0.0.1:6666", Token = string.Empty };
            ushort outSeqBefore = cs.OutSeq;
            PlayerPawnSequence result = sequencer.OnHandshakeComplete(cs);

            byte[] nameUpdate = result.NameUpdate;
            uint pcCh = (uint)((outSeqBefore + 1) & 0x3FF);
            byte[] expected = NameUpdateBunch.BuildBunchV2(3, pcCh + 4, "StevenSharif", 0x6A);
            Assert.Equal(expected, nameUpdate);
        }

        [Fact]
        public void Spawn_Name_Defaults_To_StevenSharif_When_No_Store()
        {
            Net.GameServer server = new Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 });
            NativeConnectSequencer sequencer = new NativeConnectSequencer(server, new NetGuidAllocator(), new UdpGameTransport(server));

            ClientSession cs = new ClientSession { ClientKey = "127.0.0.1:7777" };
            ushort outSeqBefore = cs.OutSeq;
            PlayerPawnSequence result = sequencer.OnHandshakeComplete(cs);

            byte[] nameUpdate = result.NameUpdate;
            uint pcCh = (uint)((outSeqBefore + 1) & 0x3FF);
            byte[] expected = NameUpdateBunch.BuildBunchV2(3, pcCh + 4, "StevenSharif", 0x6A);
            Assert.Equal(expected, nameUpdate);
        }

        /// <summary>
        /// Two characters, two distinct 32-char hex tokens. The handshake applies
        /// Ue5Primitives.GuidToHex to the raw 16 token bytes (byte-swapping each
        /// 4-byte group), so the store must persist the swapped form to be findable.
        /// cid-2 (Bob) is added LAST, so it is the "latest" selection — proving the
        /// token lookup WINS over the latest-selection fallback (the Prereq-B bug).
        /// </summary>
        [Fact]
        public void Spawn_Name_Resolves_Correct_Character_By_Token_Among_Two()
        {
            string dbFile = Path.GetTempFileName();
            try
            {
                CharacterStore store = new CharacterStore($"Data Source={dbFile}");
                store.Initialize();
                store.UpsertCharacter(new Character { CharacterId = "cid-1", Name = "Alice", WorldId = "aoc-emu-uswest0-local" });
                store.UpsertCharacter(new Character { CharacterId = "cid-2", Name = "Bob", WorldId = "aoc-emu-uswest0-local" });

                string tokenAlice = "00112233445566778899aabbccddeeff";
                // Wire form = the byte-swapped token the client carries into the handshake.
                string wireAlice = Ue5Primitives.GuidToHex(Convert.FromHexString(tokenAlice));

                // Round 36: the token -> character linkage = the XClientEmulator's in-memory
                // map (the Selections table retired); the map keys include the swapped form.
                XClientEmulator emu = new XClientEmulator(charactersPath: null, store: store);
                emu.RegisterPlayToken(tokenAlice, "cid-1");

                Net.GameServer server = new Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 });
                NativeConnectSequencer sequencer = new NativeConnectSequencer(server, new NetGuidAllocator(), new UdpGameTransport(server), store, emu);

                ClientSession cs = new ClientSession { ClientKey = "127.0.0.1:8888", Token = wireAlice };
                ushort outSeqBefore = cs.OutSeq;
                PlayerPawnSequence result = sequencer.OnHandshakeComplete(cs);

                byte[] nameUpdate = result.NameUpdate;
                uint pcCh = (uint)((outSeqBefore + 1) & 0x3FF);
                byte[] expected = NameUpdateBunch.BuildBunchV2(3, pcCh + 4, "Alice", 0x6A);
                Assert.Equal(expected, nameUpdate);
            }
            finally
            {
                if (File.Exists(dbFile)) { File.Delete(dbFile); }
            }
        }

        /// <summary>
        /// When the handshake token is absent/mismatched, the resolver must fall back
        /// to the latest selection AND log a warning (Prereq-B observability fix).
        /// The warning text is captured from Console.Error.
        /// </summary>
        [Fact]
        public void Spawn_Name_Fallback_Logs_Warning_When_Token_Missing()
        {
            string dbFile = Path.GetTempFileName();
            try
            {
                CharacterStore store = new CharacterStore($"Data Source={dbFile}");
                store.Initialize();
                store.UpsertCharacter(new Character { CharacterId = "cid-1", Name = "Alice", WorldId = "aoc-emu-uswest0-local" });
                store.UpsertCharacter(new Character { CharacterId = "cid-2", Name = "Bob", WorldId = "aoc-emu-uswest0-local" });
                // Round 36: the fallback = the latest-played character.
                store.MarkPlayed("cid-2");

                Net.GameServer server = new Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 });
                NativeConnectSequencer sequencer = new NativeConnectSequencer(server, new NetGuidAllocator(), new UdpGameTransport(server), store);

                TextWriter original = Console.Error;
                StringWriter captured = new StringWriter();
                Console.SetError(captured);
                try
                {
                    ClientSession cs = new ClientSession { ClientKey = "127.0.0.1:9999", Token = string.Empty };
                    ushort outSeqBefore = cs.OutSeq;
                    PlayerPawnSequence result = sequencer.OnHandshakeComplete(cs);

                    // Fallback observable: name resolves to the latest selection (Bob).
                    uint pcCh = (uint)((outSeqBefore + 1) & 0x3FF);
                    byte[] expected = NameUpdateBunch.BuildBunchV2(3, pcCh + 4, "Bob", 0x6A);
                    Assert.Equal(expected, result.NameUpdate);
                }
                finally
                {
                    Console.SetError(original);
                }

                Assert.Contains("falling back to the latest-played character", captured.ToString());
            }
            finally
            {
                if (File.Exists(dbFile)) { File.Delete(dbFile); }
            }
        }
    }
}
