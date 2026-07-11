// Abstraction over the persistent emulator store. Implemented by CharacterStore
// (EF Core + SQLite). Kept dependency-free so both Aoc.Services (XClient writes)
// and Aoc.GameServer (spawn reads) can consume it without pulling in EF Core
// directly.

namespace Aoc.Store;

public interface IEmulatorStore
{
    /// <summary>Create the schema (EnsureCreated) and seed the default world.</summary>
    void Initialize();

    // ── Characters ──
    void UpsertCharacter(Character character);
    Character? GetCharacter(string characterId);
    IReadOnlyList<Character> GetAllCharacters();
    IReadOnlyList<Character> GetCharacters(string worldId);
    bool HasAnyCharacter();
    void DeleteCharacter(string characterId);
    int CountInWorld(string worldId);

    // ── Worlds ──
    IReadOnlyList<World> GetWorlds();
    void SetWorldCharacterCount(string worldId, int count);

    // ── Selections ──
    void AddSelection(string characterId, string token, string clientKey = "", string charId = "");
    Selection? GetSelectionByToken(string token);
    Selection? GetLatestSelection();
}
