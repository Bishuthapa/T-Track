using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Respawn;
using Respawn.Graph;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Time;

namespace TTrack.API.Tests.Infrastructure;

/// <summary>
/// One API + one migrated test database for the whole "api" collection. Each test class resets the data with
/// Respawn in InitializeAsync, so tests start from an empty database.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public static readonly string ConnectionString = TestDatabase.ConnectionString("TTrack_Test");

    public TestClock Clock { get; } = new();
    public ApiFactory Factory { get; private set; } = null!;
    private Respawner _respawner = null!;

    public async Task InitializeAsync()
    {
        Factory = new ApiFactory(Clock);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.EnsureDeletedAsync();
            await db.Database.MigrateAsync();
        }

        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.SqlServer,
            SchemasToInclude = ["dbo", "auth", "money"],
            TablesToIgnore = [new Table("__EFMigrationsHistory")],
        });
    }

    public async Task ResetAsync()
    {
        Clock.Reset();
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await _respawner.ResetAsync(connection);
    }

    public Task DisposeAsync()
    {
        Factory.Dispose();
        return Task.CompletedTask;
    }
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>;

public sealed class ApiFactory(TestClock clock) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", ApiFixture.ConnectionString);
        builder.UseSetting("Jwt:SigningKey", "test-signing-key-that-is-long-enough-1234567890");
        builder.UseSetting("Auth:RateLimitPerMinute", "100000");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(clock);
        });
    }

    /// <summary>A browser-like client: https (so Secure cookies flow) with its own cookie jar.</summary>
    public HttpClient NewClient() => NewBrowser().Client;

    /// <summary>Same as <see cref="NewClient"/>, but also hands back the cookie jar so tests can read the refresh token.</summary>
    public (HttpClient Client, CookieContainer Cookies) NewBrowser()
    {
        var cookies = new CookieContainer();
        var client = CreateDefaultClient(new Uri("https://localhost"), new CookieContainerHandler(cookies));
        return (client, cookies);
    }
}
