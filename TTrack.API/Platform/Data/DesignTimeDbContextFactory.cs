using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TTrack.API.Platform.Household;
using TTrack.API.Platform.Time;

namespace TTrack.API.Platform.Data;

/// <summary>Used by <c>dotnet ef</c> only. Connection from TTRACK_DESIGN_CONNECTION, else local dev LocalDB.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("TTRACK_DESIGN_CONNECTION")
            ?? @"Server=(localdb)\MSSQLLocalDB;Database=TTrack_Dev;Trusted_Connection=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection).Options;
        return new AppDbContext(options, NoCurrentMember.Instance, new SystemClock());
    }
}
