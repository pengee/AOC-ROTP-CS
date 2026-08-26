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
        #endregion

        #region Selection
        /// <summary>
        /// Adds a character selection record with the current UTC timestamp.
        /// </summary>
        /// <param name="characterId">The selected character's ID</param>
        /// <param name="token">A unique token for this selection</param>
        /// <param name="clientKey">Optional client key</param>
        /// <param name="charId">Optional char ID</param>
        void AddSelection(string characterId, string token, string clientKey = "", string charId = "");

        /// <summary>
        /// Retrieves the selection with the given token, returning the most recent entry.
        /// </summary>
        /// <param name="token">The selection token to look up</param>
        /// <returns>The Selection, or null if not found</returns>
        Selection? GetSelectionByToken(string token);

        /// <summary>
        /// Retrieves the most recent selection record.
        /// </summary>
        /// <returns>The latest Selection, or null if none exist</returns>
        Selection? GetLatestSelection();
        #endregion
    }
}
