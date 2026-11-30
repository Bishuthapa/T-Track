using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using TTrack.API.Platform.Auth;

namespace TTrack.API.Tests.Unit;

/// <summary>Review finding: behind `tailscale serve` every family member used to share the 127.0.0.1 bucket.</summary>
public sealed class RateLimitPartitionTests
{
    private static HttpContext Request(string ip, string? tailscaleLogin = null)
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        if (tailscaleLogin is not null) http.Request.Headers["Tailscale-User-Login"] = tailscaleLogin;
        return http;
    }

    [Fact]
    public void Direct_clients_are_counted_by_ip() =>
        RateLimits.PartitionKey(Request("100.64.0.7")).Should().Be("100.64.0.7");

    [Fact]
    public void Requests_through_tailscale_serve_are_counted_per_tailnet_person() =>
        RateLimits.PartitionKey(Request("127.0.0.1", "mum@example.com")).Should().Be("tailscale:mum@example.com");

    [Fact]
    public void The_tailscale_header_is_ignored_from_anywhere_but_loopback() =>
        RateLimits.PartitionKey(Request("100.64.0.7", "someone-else@example.com")).Should().Be("100.64.0.7");
}
