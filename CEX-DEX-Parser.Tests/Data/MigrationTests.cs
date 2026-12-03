using CEX_DEX_Parser.Data;
using Microsoft.EntityFrameworkCore;

namespace CEX_DEX_Parser.Tests.Data;

public class MigrationTests
{
    [Fact]
    public void Model_HasNoPendingChanges()
    {
        // No real connection needed: EF compares the model with the latest migration snapshot
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=dummy")
            .UseSnakeCaseNamingConvention()
            .Options;

        using var db = new AppDbContext(options);

        Assert.False(db.Database.HasPendingModelChanges(),
            "Model changed without a migration. Run: dotnet ef migrations add <Name> --project CEX-DEX-Parser");
    }
}