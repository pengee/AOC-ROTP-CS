// EF Core + SQLite implementation of IEmulatorStore. Each operation opens a
// short-lived EmulatorDbContext from the shared options, so the repository is
// safe to register as a singleton and call concurrently from the XClient gRPC
// service, the handshake path and the 20 Hz replication tick.
using Microsoft.EntityFrameworkCore;
using System.Buffers.Binary;

namespace Aoc.Store
{
    public sealed class CharacterStore : IEmulatorStore
    {
        // EF Core DbContext options — shared across all short-lived context instances.
        private readonly DbContextOptions<EmulatorDbContext> _options;

        // Lock object protecting the Initialize method against double-init on concurrent threads.
        private readonly Lock _initLock = new();

        /// <summary>
        /// Creates a CharacterStore backed by the given SQLite connection string.
        /// Pooling is disabled automatically to prevent deadlocks during EnsureCreated + seed writes.
        /// </summary>
        /// <param name="connectionString">SQLite connection string (semicolon appended if omitted)</param>
        public CharacterStore(string connectionString)
        {
            string terminatedConnectionString = connectionString.Contains(";") ? connectionString : connectionString + ";Pooling=false";
            _options = new DbContextOptionsBuilder<EmulatorDbContext>().UseSqlite(terminatedConnectionString).Options;
        }

        /// <summary>
        /// Opens a new EmulatorDbContext with PRAGMA busy_timeout=10000 set per-connection,
        /// making writers wait 10 seconds instead of immediately failing with "database is locked".
        /// </summary>
        /// <returns>A new configured EmulatorDbContext instance</returns>
        private EmulatorDbContext Open()
        {
            EmulatorDbContext context = new EmulatorDbContext(_options);
            context.Database.ExecuteSqlRaw("PRAGMA busy_timeout = 10000;");
            return context;
        }

        /// <summary>
        /// Initializes the database schema (EnsureCreated) and seeds the default world.
        /// Guarded by a lock to prevent double-init when the singleton is resolved on multiple threads.
        /// </summary>
        public void Initialize()
        {
            lock (_initLock)
            {
                using EmulatorDbContext dbContext = Open();
                dbContext.Database.EnsureCreated();
                if (dbContext.Worlds.Any()) { return; }

                dbContext.Worlds.Add(new World
                {
                    WorldId = "aoc-emu-uswest0-local",
                    DisplayName = "[EMU] Ashes of Mismanagement",
                    Available = true,
                });

                dbContext.SaveChanges();
            }
        }

        // ── Characters ──

        /// <summary>
        /// Upserts a character: inserts if not found by CharacterId, or updates existing fields
        /// (preserving the EF Core primary key and RawProfileBytes) if it already exists.
        /// </summary>
        /// <param name="character">The character data to insert or update</param>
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
                // Keep the EF Core primary key stable before copying values from the incoming character.
                character.Id = existing.Id;
                context.Entry(existing).CurrentValues.SetValues(character);
                existing.RawProfileBytes = character.RawProfileBytes;
            }
            context.SaveChanges();
        }

        /// <summary>
        /// Retrieves a single character by its CharacterId. Returns null if not found.
        /// </summary>
        /// <param name="characterId">The unique character ID</param>
        /// <returns>The Character, or null</returns>
        public Character? GetCharacter(string characterId)
        {
            using EmulatorDbContext context = Open();
            return context.Characters.FirstOrDefault(x => x.CharacterId == characterId);
        }

        /// <summary>
        /// Retrieves all characters in the store with no-tracking for read-only performance.
        /// </summary>
        /// <returns>A read-only list of all characters</returns>
        public IReadOnlyList<Character> GetAllCharacters()
        {
            using EmulatorDbContext context = Open();
            return context.Characters.AsNoTracking().ToList();
        }

        /// <summary>
        /// Retrieves all characters belonging to a specific world with no-tracking.
        /// </summary>
        /// <param name="worldId">The world ID to filter by</param>
        /// <returns>A read-only list of characters in the specified world</returns>
        public IReadOnlyList<Character> GetCharacters(string worldId)
        {
            using EmulatorDbContext context = Open();
            return context.Characters.AsNoTracking().Where(x => x.WorldId == worldId).ToList();
        }

        /// <summary>
        /// Returns true if the store contains at least one character.
        /// </summary>
        /// <returns>True if any characters exist</returns>
        public bool HasAnyCharacter()
        {
            using EmulatorDbContext context = Open();
            return context.Characters.Any();
        }

        /// <summary>
        /// Deletes a character by its CharacterId. Silently does nothing if not found.
        /// </summary>
        /// <param name="characterId">The unique character ID to delete</param>
        public void DeleteCharacter(string characterId)
        {
            using EmulatorDbContext context = Open();
            Character? character = context.Characters.FirstOrDefault(x => x.CharacterId == characterId);

            if (character == null) { return; }

            context.Characters.Remove(character);
            context.SaveChanges();
        }

        /// <summary>
        /// Counts the number of characters in a specific world.
        /// </summary>
        /// <param name="worldId">The world ID to count characters for</param>
        /// <returns>The character count for the specified world</returns>
        public int CountInWorld(string worldId)
        {
            using EmulatorDbContext context = Open();
            return context.Characters.Count(x => x.WorldId == worldId);
        }

        // ── Worlds ──

        /// <summary>
        /// Retrieves all worlds with no-tracking.
        /// </summary>
        /// <returns>A read-only list of all worlds</returns>
        public IReadOnlyList<World> GetWorlds()
        {
            using EmulatorDbContext dbContext = Open();
            return dbContext.Worlds.AsNoTracking().ToList();
        }

        /// <summary>
        /// Updates the character count on a world. Silently does nothing if the world is not found.
        /// </summary>
        /// <param name="worldId">The world ID to update</param>
        /// <param name="count">The new character count</param>
        public void SetWorldCharacterCount(string worldId, int count)
        {
            using EmulatorDbContext context = Open();
            World? world = context.Worlds.FirstOrDefault(x => x.WorldId == worldId);

            if (world == null) { return; }

            world.CharacterCount = count;
            context.SaveChanges();
        }

        // ── Selections ──

        /// <summary>
        /// Adds a character selection record. Each call creates a new entry with the current
        /// UTC timestamp — selections are not updated, only appended.
        /// </summary>
        /// <param name="characterId">The selected character's ID</param>
        /// <param name="token">A unique token for this selection</param>
        /// <param name="clientKey">Optional client key</param>
        /// <param name="charId">Optional char ID</param>
        public void AddSelection(string characterId, string token, string clientKey = "", string charId = "")
        {
            using EmulatorDbContext context = Open();

            context.Selections.Add(new Selection
            {
                CharacterId = characterId,
                Token = NormalizeToken(token),
                ClientKey = clientKey,
                CharId = charId,
                CreatedAtMs = (ulong)DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            });

            context.SaveChanges();
        }

        /// <summary>
        /// Canonicalize a selection token to the form the game client carries into the
        /// StatelessConnect handshake. The store is written <c>RandomHex(32)</c> — a 32-char
        /// hex string encoding 16 little-endian bytes — but <c>HandshakePacket</c> applies
        /// <c>Ue5Primitives.GuidToHex</c> to those 16 raw bytes, byte-swapping each 4-byte
        /// group. Storing the swapped form makes <c>GetSelectionByToken(session.Token)</c> hit
        /// instead of silently falling back to the latest selection (the character-selection
        /// linkage bug). Tokens that are not valid 32-char hex (legacy/test tokens) are stored
        /// verbatim so existing callers/tests are unaffected.
        /// </summary>
        private static string NormalizeToken(string token)
        {
            if (string.IsNullOrEmpty(token) || token.Length != 32)
            {
                return token;
            }
            
            Span<byte> raw = stackalloc byte[16];

            if (!TryHexToBytes(token, raw))
            {
                return token;
            }
            
            uint a = BinaryPrimitives.ReadUInt32LittleEndian(raw[..4]);
            uint b = BinaryPrimitives.ReadUInt32LittleEndian(raw[4..8]);
            uint c = BinaryPrimitives.ReadUInt32LittleEndian(raw[8..12]);
            uint d = BinaryPrimitives.ReadUInt32LittleEndian(raw[12..16]);
            
            return $"{a:x8}{b:x8}{c:x8}{d:x8}";
        }

        /// <summary>
        /// Parse a 32-char lowercase/uppercase hex string into 16 bytes without throwing.
        /// Returns false on any non-hex character or wrong length.
        /// </summary>
        private static bool TryHexToBytes(string hex, Span<byte> outBytes)
        {
            if (hex.Length != outBytes.Length * 2) { return false; }

            for (int i = 0; i < outBytes.Length; i++)
            {
                int hi = HexVal(hex[2 * i]);
                int lo = HexVal(hex[2 * i + 1]);
                if (hi < 0 || lo < 0) { return false; }
                outBytes[i] = (byte)((hi << 4) | lo);
            }

            return true;
        }

        private static int HexVal(char c) => c is >= '0' and <= '9' ? c - '0' : c is >= 'a' and <= 'f' ? c - 'a' + 10 : c is >= 'A' and <= 'F' ? c - 'A' + 10 : -1;

        /// <summary>
        /// Retrieves the selection with the given token, returning the most recent entry
        /// ordered by descending Id. Returns null for empty/missing tokens.
        /// </summary>
        /// <remarks>
        /// The store persists the <c>GuidToHex</c>-swapped form of the token (see
        /// <see cref="AddSelection"/> / <see cref="NormalizeToken"/>): the game client carries the
        /// raw <c>PlayReply.game_connection_token</c> into the StatelessConnect handshake, where
        /// <c>HandshakePacket</c> applies <c>GuidToHex</c> (a per-4-byte-group little-endian swap) and
        /// the game server looks it up via <c>session.Token</c> — the swapped form. To stay robust to
        /// both paths the match is tried against the supplied token AND its swapped form, so a direct
        /// PlayReply-token lookup (raw) and the live handshake lookup (swapped) both hit. This is the
        /// read-side half of the character-selection linkage fix (Prereq B); the write side
        /// (<see cref="NormalizeToken"/> in <see cref="AddSelection"/>) makes the runtime path hit.
        /// </remarks>
        /// <param name="token">The selection token to look up</param>
        /// <returns>The Selection, or null</returns>
        public Selection? GetSelectionByToken(string token)
        {
            if (string.IsNullOrEmpty(token)) { return null; }

            // Match the raw token OR its byte-swapped form (see remarks).
            string swapped = NormalizeToken(token);
            using EmulatorDbContext context = Open();

            return context.Selections.AsNoTracking().OrderByDescending(s => s.Id).FirstOrDefault(s => s.Token == token || s.Token == swapped);
        }

        /// <summary>
        /// Retrieves the most recent selection record ordered by descending Id.
        /// </summary>
        /// <returns>The latest Selection, or null if none exist</returns>
        public Selection? GetLatestSelection()
        {
            using EmulatorDbContext context = Open();
            return context.Selections.AsNoTracking().OrderByDescending(s => s.Id).FirstOrDefault();
        }
    }
}