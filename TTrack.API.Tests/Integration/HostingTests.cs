using System.Net;
using FluentAssertions;
using TTrack.API.Tests.Infrastructure;

namespace TTrack.API.Tests.Integration;

/// <summary>The API serves the built frontend from wwwroot on the same origin (DEPLOYMENT.md, home PC).</summary>
[Collection("api")]
public sealed class HostingTests(ApiFixture fx)
{
    [Fact]
    public async Task Health_is_public_and_reports_the_database()
    {
        var response = await fx.Factory.NewClient().GetAsync("/health");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("Healthy");
    }

    [Fact]
    public async Task Unknown_api_routes_never_get_the_app_html()
    {
        var response = await fx.Factory.NewClient().GetAsync("/api/v1/does-not-exist");
        response.Content.Headers.ContentType?.MediaType.Should().NotBe("text/html");
    }

    [Fact]
    public async Task A_missing_file_never_gets_the_app_html()
    {
        // Regression: the SPA fallback used to catch /assets/*.js, so a missing (or unserved) script came back as
        // index.html and the browser refused it ("Expected a JavaScript module script but got text/html").
        // (It is 401, not 404: the secure-by-default fallback policy also covers requests that match no route.)
        var response = await fx.Factory.NewClient().GetAsync("/assets/missing-file.js");
        response.IsSuccessStatusCode.Should().BeFalse();
        response.Content.Headers.ContentType?.MediaType.Should().NotBe("text/html");
    }
}
