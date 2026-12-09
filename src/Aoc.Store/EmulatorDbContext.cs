using Microsoft.EntityFrameworkCore;

namespace Aoc.Store
{
    /// <summary>
    /// EF Core context for the emulator's permanent SQLite store. A single file
    /// (data/emulator.db) is the source of truth for characters, worlds and the
    /// active selection, shared by the XClient gRPC service (writes) and the UDP
    /// game server (reads at spawn).
    /// </summary>
    public sealed class EmulatorDbContext : DbContext
    {
        /// <summary>
        /// Creates an EmulatorDbContext with the given options.
        /// </summary>
        /// <param name="options">The DbContextOptions configuring the SQLite connection</param>
        public EmulatorDbContext(DbContextOptions<EmulatorDbContext> options) : base(options) { }

        // DbSet for Character entities — characters created and selected by players.
        public DbSet<Character> Characters => Set<Character>();

        // DbSet for World entities — available game worlds (seeded on Initialize).
        public DbSet<World> Worlds => Set<World>();

        // Lookup tables for the character references (round 37): the display names live
        // here, keyed by the wire ids the character proto encodes.
        public DbSet<Archetype> Archetypes => Set<Archetype>();
        public DbSet<Race> Races => Set<Race>();

        // The generic ABILITY DESIGN catalog (round 121): one row per CacheDB record,
        // seeded by the host from SeedData/abilities.json; the wire emitters read it through
        // the Aoc.GameServer AbilityCatalog snapshot.
        public DbSet<Ability> Abilities => Set<Ability>();


        /// <summary>
        /// Configures the database schema: unique index on Character.CharacterId,
        /// the natural-text-PK + unique nullable DesignGuid on Ability.
        /// </summary>
        /// <param name="builder">The ModelBuilder to configure</param>
        protected override void OnModelCreating(ModelBuilder builder)
        {
            builder.Entity<Character>().HasIndex(c => c.CharacterId).IsUnique();
            // The ability row is keyed by the design record name (no surrogate id - the
            // record name IS the stable design key). DesignGuid is unique WHEN PRESENT
            // (SQLite treats the NULLs as distinct - the unresolved rows coexist).
            builder.Entity<Ability>().HasKey(a => a.RecordName);
            builder.Entity<Ability>().HasIndex(a => a.DesignGuid).IsUnique();
        }
    }
}
