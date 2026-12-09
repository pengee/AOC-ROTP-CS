namespace Aoc.Store
{
    /// <summary>
    /// Abstraction over the persistent emulator store. Implemented by CharacterStore
    /// (EF Core + SQLite). Kept dependency-free so both Aoc.Services (XClient writes)
    /// and Aoc.GameServer (spawn reads) can consume it without pulling in EF Core
    /// directly.
    /// </summary>
    public interface IEmulatorStore
    {
        /// <summary>
        /// Creates the database schema (EnsureCreated) and seeds the default world.
        /// Safe to call multiple times — idempotent after the first successful call.
        /// </summary>
        void Initialize();

        #region Worlds
        /// <summary>
        /// Retrieves all worlds.
        /// </summary>
        /// <returns>A read-only list of all worlds</returns>
        IReadOnlyList<World> GetWorlds();

        /// <summary>
        /// Updates the character count on a world.
        /// </summary>
        /// <param name="worldId">The world ID to update</param>
        /// <param name="count">The new character count</param>
        void SetWorldCharacterCount(string worldId, int count);
        #endregion
    
        #region Characters
        /// <summary>
        /// Inserts a new character or updates an existing one by CharacterId.
        /// </summary>
        /// <param name="character">The character data to insert or update</param>
        void UpsertCharacter(Character character);

        /// <summary>
        /// Retrieves a single character by its unique CharacterId.
        /// </summary>
        /// <param name="characterId">The unique character ID</param>
        /// <returns>The Character, or null if not found</returns>
        Character? GetCharacter(string characterId);

        /// <summary>
        /// Retrieves all characters in the store.
        /// </summary>
        /// <returns>A read-only list of all characters</returns>
        IReadOnlyList<Character> GetAllCharacters();

        /// <summary>
        /// Retrieves all characters belonging to a specific world.
        /// </summary>
        /// <param name="worldId">The world ID to filter by</param>
        /// <returns>A read-only list of characters in the specified world</returns>
        IReadOnlyList<Character> GetCharacters(string worldId);

        /// <summary>
        /// Returns true if the store contains at least one character.
        /// </summary>
        /// <returns>True if any characters exist</returns>
        bool HasAnyCharacter();

        /// <summary>
        /// Deletes a character by its unique CharacterId.
        /// </summary>
        /// <param name="characterId">The unique character ID to delete</param>
        void DeleteCharacter(string characterId);

        /// <summary>
        /// Counts the number of characters in a specific world.
        /// </summary>
        /// <param name="worldId">The world ID to count characters for</param>
        /// <returns>The character count for the specified world</returns>
        int CountInWorld(string worldId);

        /// <summary>
        /// Inserts the archetype lookup row (or updates its name) - called at character
        /// creation with the wire id + the class display name.
        /// </summary>
        void UpsertArchetype(ulong archetypeId, string name);

        /// <summary>
        /// Inserts the race lookup row (or updates its name) - called at character
        /// creation with the wire id + the race display name.
        /// </summary>
        void UpsertRace(ulong raceId, string name);

        /// <summary>
        /// Retrieves all archetype lookup rows.
        /// </summary>
        IReadOnlyList<Archetype> GetArchetypes();

        /// <summary>
        /// Retrieves all race lookup rows.
        /// </summary>
        IReadOnlyList<Race> GetRaces();
        #endregion

        #region Abilities (round 121 - the generic ability catalog)
        /// <summary>
        /// Inserts or updates ability design rows keyed by RecordName (batch upsert - the
        /// host's ONE-SHOT `import-abilities` command calls it from SeedData/abilities.json,
        /// r121b; re-import is idempotent).
        /// </summary>
        /// <param name="abilities">The rows to insert or update</param>
        void UpsertAbilities(IEnumerable<Ability> abilities);

        /// <summary>
        /// Retrieves all ability design rows (ordered by RecordName). The consumers build
        /// in-memory indexes over this once (the AbilityCatalog); nobody hits SQLite per cast.
        /// </summary>
        IReadOnlyList<Ability> GetAbilities();
        #endregion

        #region Played
        /// <summary>
        /// Marks the character as played NOW (Unix ms). Written when the player enters the
        /// world with the character (the game-server session establishment) - the timestamp
        /// drives the character-select preselect ordering (round 36).
        /// </summary>
        /// <param name="characterId">The character that entered the world.</param>
        void MarkPlayed(string characterId);

        /// <summary>
        /// Retrieves the character with the latest LastPlayedMs (the most recently played),
        /// or null when no character has been played yet.
        /// </summary>
        /// <returns>The most recently played Character, or null.</returns>
        Character? GetLatestPlayedCharacter();
        #endregion
    }
}
