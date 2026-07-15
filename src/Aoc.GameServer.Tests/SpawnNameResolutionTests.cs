// Verifies the native-connect sequencer resolves the spawn character name from
// the persistent store (by the handshake token, then latest selection).

using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.GameServer.Net;
using Aoc.Store;
using Xunit;

namespace Aoc.GameServer.Tests;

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
        store.AddSelection("cid-1", token);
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
        byte[] expected = NameUpdateBunch.BuildBunchV2(3, pcCh + 2, "StevenSharif", 0x6A);
        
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
        byte[] expected = NameUpdateBunch.BuildBunchV2(3, pcCh + 2, "StevenSharif", 0x6A);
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
        byte[] expected = NameUpdateBunch.BuildBunchV2(3, pcCh + 2, "StevenSharif", 0x6A);
        Assert.Equal(expected, nameUpdate);
    }
}
