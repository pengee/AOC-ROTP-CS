// EF Core context for the emulator's permanent SQLite store. A single file
// (data/emulator.db) is the source of truth for characters, worlds and the
// active selection, shared by the XClient gRPC service (writes) and the UDP
// game server (reads at spawn).

using Microsoft.EntityFrameworkCore;

namespace Aoc.Store;

public sealed class EmulatorDbContext : DbContext
{
    public EmulatorDbContext(DbContextOptions<EmulatorDbContext> options) : base(options) { }

    public DbSet<Character> Characters => Set<Character>();
    
    public DbSet<World> Worlds => Set<World>();
    
    public DbSet<Selection> Selections => Set<Selection>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Character>().HasIndex(c => c.CharacterId).IsUnique();
        b.Entity<Selection>().HasIndex(s => s.Token);
        b.Entity<Selection>().HasIndex(s => s.CreatedAtMs);
    }
}
