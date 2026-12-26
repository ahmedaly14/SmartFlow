using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SmartFlow.Infrastructure.Persistence;

/// <summary>Lets `dotnet ef` create migrations without starting the whole web host (and without needing Jwt:Key).</summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("SMARTFLOW_CONNECTION")
                         ?? "Server=localhost;Database=SmartFlowDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";
        return new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
    }
}
