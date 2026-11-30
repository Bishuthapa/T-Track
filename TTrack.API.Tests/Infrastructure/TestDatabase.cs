using Microsoft.Data.SqlClient;

namespace TTrack.API.Tests.Infrastructure;

/// <summary>
/// Test databases live on the server in TTRACK_TEST_SQL (a connection string without a database — CI points it at a
/// SQL Server container), or on local LocalDB by default.
/// </summary>
public static class TestDatabase
{
    private const string LocalDb = @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True";

    public static string ConnectionString(string database)
    {
        var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("TTRACK_TEST_SQL") ?? LocalDb)
        {
            InitialCatalog = database,
        };
        return builder.ConnectionString;
    }
}
