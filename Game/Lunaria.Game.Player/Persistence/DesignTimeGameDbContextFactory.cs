using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Lunaria.Game.Player.Persistence;

public sealed class DesignTimeGameDbContextFactory : IDesignTimeDbContextFactory<GameDbContext>
{
    public GameDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<GameDbContext>();
        if (args.Contains("--postgres"))
            options.UseNpgsql("Host=localhost;Database=lunaria_game", pg => pg.MigrationsAssembly("Lunaria.GameServer"));
        else
            options.UseSqlite("Data Source=game_server.db");
        return new GameDbContext(options.Options);
    }
}
