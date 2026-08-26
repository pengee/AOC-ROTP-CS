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

        // DbSet for Selection entities — character selection records with tokens.
        public DbSet<Selection> Selections => Set<Selection>();

        /// <summary>
        /// Configures the database schema: unique index on Character.CharacterId,
        /// indexes on Selection.Token and Selection.CreatedAtMs.
        /// </summary>
        /// <param name="builder">The ModelBuilder to configure</param>
        protected override void OnModelCreating(ModelBuilder builder)
        {
            builder.Entity<Character>().HasIndex(c => c.CharacterId).IsUnique();
            builder.Entity<Selection>().HasIndex(s => s.Token);
            builder.Entity<Selection>().HasIndex(s => s.CreatedAtMs);
        }
    }
}
