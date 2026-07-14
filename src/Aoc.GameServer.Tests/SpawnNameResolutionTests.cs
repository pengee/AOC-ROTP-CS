// Verifies the native-connect sequencer resolves the spawn character name from
// the persistent store (by the handshake token, then latest selection).

using System.IO;
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Store;
using Xunit;

namespace Aoc.GameServer.Tests;

public class SpawnNameResolutionTests : IDisposable
{
    private readonly string _dbFile = Path.GetTempFileName();

    public void Dispose()
    {
        if (File.Exists(_dbFile)) File.Delete(_dbFile);
        GC.SuppressFinalize(this);
    }

    private static IEmulatorStore SeededStore(string dbFile, out string token)
    {
        var store = new CharacterStore($"Data Source={dbFile}");
        store.Initialize();
        store.UpsertCharacter(new Character
        {
            CharacterId = "cid-1",
            Name = "Dobby",
            WorldId = "aoc-emu-uswest0-local",
        });
        token = "tok-xyz";
        store.AddSelection("cid-1", token);
        return store;
    }

    [Fact]
    public void Spawn_Name_Resolves_From_Store_By_Token()
    {
        var store = SeededStore(_dbFile, out var token);
        var server = new Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 });
        var sequencer = new NativeConnectSequencer(server, new NetGuidAllocator(), new UdpGameTransport(server), store);

        var cs = new ClientSession { ClientKey = "127.0.0.1:5555", Token = token };
        var result = sequencer.OnHandshakeComplete(cs);

        Assert.NotEmpty(cs.PendingSpawnBunches);
        // The NameUpdate bunch is built (accessible on the sequence) even though the
        // minimal emitted set (PC, Pawn, Possession) omits it. AllBunches order:
        // PcSpawn, PawnSpawn, PlayerStateSpawn, Possession, NameUpdate.
        var nameUpdate = result.NameUpdate;
        var expected = NameUpdateBunch.BuildBunchV2(3, 956, "Dobby", 0x6A);
        Assert.Equal(expected, nameUpdate);
    }

    [Fact]
    public void Spawn_Name_Falls_Back_To_Latest_Selection()
    {
        var store = SeededStore(_dbFile, out _);
        // Handshake carries NO token: should fall back to the latest selection.
        var server = new Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 });
        var sequencer = new NativeConnectSequencer(server, new NetGuidAllocator(), new UdpGameTransport(server), store);

        var cs = new ClientSession { ClientKey = "127.0.0.1:6666", Token = "" };
        var result = sequencer.OnHandshakeComplete(cs);

        var nameUpdate = result.NameUpdate;
        var expected = NameUpdateBunch.BuildBunchV2(3, 956, "Dobby", 0x6A);
        Assert.Equal(expected, nameUpdate);
    }

    [Fact]
    public void Spawn_Name_Defaults_To_MyHero_When_No_Store()
    {
        var server = new Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 });
        var sequencer = new NativeConnectSequencer(server, new NetGuidAllocator(), new UdpGameTransport(server));

        var cs = new ClientSession { ClientKey = "127.0.0.1:7777" };
        var result = sequencer.OnHandshakeComplete(cs);

        var nameUpdate = result.NameUpdate;
        var expected = NameUpdateBunch.BuildBunchV2(3, 956, "MyHero", 0x6A);
        Assert.Equal(expected, nameUpdate);
    }
}
