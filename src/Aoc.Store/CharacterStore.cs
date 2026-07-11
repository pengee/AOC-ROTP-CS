// EF Core + SQLite implementation of IEmulatorStore. Each operation opens a
// short-lived EmulatorDbContext from the shared options, so the repository is
// safe to register as a singleton and call concurrently from the XClient gRPC
// service, the handshake path and the 20 Hz replication tick.

using Microsoft.EntityFrameworkCore;

namespace Aoc.Store;

public sealed class CharacterStore : IEmulatorStore
{
    private readonly DbContextOptions<EmulatorDbContext> _options;
    private readonly object _initLock = new();

    /// <summary>
    /// Pooling=false so each operation's connection is truly closed and its
    /// lock released (the pooled default keeps connections alive and can deadlock
    /// the sequential EnsureCreated + seed writes at startup). busy_timeout is
    /// set per-connection in Open().
    /// </summary>
    /// <param name="connectionString"></param>
    public CharacterStore(string connectionString)
    {
        string terminatedConnectionString = connectionString.Contains(";") ? connectionString : connectionString + ";Pooling=false";
        _options = new DbContextOptionsBuilder<EmulatorDbContext>().UseSqlite(terminatedConnectionString).Options;
    }

    /// <summary>
    /// Make writers wait (10s) instead of immediately failing with
    /// "database is locked" under concurrent access.
    /// </summary>
    /// <returns></returns>
    private EmulatorDbContext Open()
    {
        EmulatorDbContext context = new EmulatorDbContext(_options);
        context.Database.ExecuteSqlRaw("PRAGMA busy_timeout = 10000;");
        return context;
    }

    /// <summary>
    /// Guard against double-init if the singleton is resolved on more than one
    /// thread during host startup.
    /// </summary>
    public void Initialize()
    {
        lock (_initLock)
        {
            using EmulatorDbContext db = Open();
            db.Database.EnsureCreated();
            if (db.Worlds.Any()) { return; }
            
            db.Worlds.Add(new World
            {
                WorldId = "aoc-emu-useast2-local",
                DisplayName = "[EMU] Local Server",
                Available = true,
            });
            
            db.SaveChanges();
        }
    }

    // ── Characters ──

    public void UpsertCharacter(Character character)
    {
        using EmulatorDbContext context = Open();
        Character? existing = context.Characters.FirstOrDefault(x => x.CharacterId == character.CharacterId);
        if (existing == null)
        {
            context.Characters.Add(character);
        }
        else
        {
            // keep the primary key stable before copying values
            character.Id = existing.Id;
            context.Entry(existing).CurrentValues.SetValues(character);
            existing.RawProfileBytes = character.RawProfileBytes;
        }
        context.SaveChanges();
    }

    public Character? GetCharacter(string characterId)
    {
        using EmulatorDbContext context = Open();
        return context.Characters.FirstOrDefault(x => x.CharacterId == characterId);
    }

    public IReadOnlyList<Character> GetAllCharacters()
    {
        using EmulatorDbContext context = Open();
        return context.Characters.AsNoTracking().ToList();
    }

    public IReadOnlyList<Character> GetCharacters(string worldId)
    {
        using EmulatorDbContext context = Open();
        return context.Characters.AsNoTracking().Where(x => x.WorldId == worldId).ToList();
    }

    public bool HasAnyCharacter()
    {
        using EmulatorDbContext context = Open();
        return context.Characters.Any();
    }

    public void DeleteCharacter(string characterId)
    {
        using EmulatorDbContext context = Open();
        Character? character = context.Characters.FirstOrDefault(x => x.CharacterId == characterId);
        
        if (character == null) { return; }
        
        context.Characters.Remove(character);
        context.SaveChanges();
    }

    public int CountInWorld(string worldId)
    {
        using EmulatorDbContext context = Open();
        return context.Characters.Count(x => x.WorldId == worldId);
    }

    // ── Worlds ──

    public IReadOnlyList<World> GetWorlds()
    {
        using EmulatorDbContext dbContext = Open();
        return dbContext.Worlds.AsNoTracking().ToList();
    }

    public void SetWorldCharacterCount(string worldId, int count)
    {
        using EmulatorDbContext context = Open();
        World? world = context.Worlds.FirstOrDefault(x => x.WorldId == worldId);
        
        if (world == null) { return; }
        
        world.CharacterCount = count;
        context.SaveChanges();
    }

    // ── Selections ──

    public void AddSelection(string characterId, string token, string clientKey = "", string charId = "")
    {
        using EmulatorDbContext context = Open();
        
        context.Selections.Add(new Selection
        {
            CharacterId = characterId,
            Token = token,
            ClientKey = clientKey,
            CharId = charId,
            CreatedAtMs = (ulong)DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        });
        
        context.SaveChanges();
    }

    public Selection? GetSelectionByToken(string token)
    {
        if (string.IsNullOrEmpty(token)) { return null; }
        
        using EmulatorDbContext context = Open();
        
        return context.Selections.AsNoTracking().OrderByDescending(s => s.Id).FirstOrDefault(s => s.Token == token);
    }

    public Selection? GetLatestSelection()
    {
        using EmulatorDbContext context = Open();
        
        return context.Selections.AsNoTracking().OrderByDescending(s => s.Id).FirstOrDefault();
    }
}
