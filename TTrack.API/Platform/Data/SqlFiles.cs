using Microsoft.EntityFrameworkCore.Migrations;

namespace TTrack.API.Platform.Data;

public static class SqlFiles
{
    /// <summary>
    /// Runs an embedded file from Database/Views in a migration. Wrapped in EXEC because CREATE VIEW / CREATE FUNCTION
    /// must be alone in their batch, and the idempotent deploy script puts every step inside an IF block.
    /// </summary>
    public static void RunSqlFile(this MigrationBuilder migration, string fileName) =>
        migration.Sql($"EXEC(N'{Read(fileName).Replace("'", "''")}');");

    private static string Read(string fileName)
    {
        using var stream = typeof(SqlFiles).Assembly.GetManifestResourceStream($"TTrack.API.Database.Views.{fileName}")
            ?? throw new InvalidOperationException($"Embedded SQL file {fileName} not found in Database/Views.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
