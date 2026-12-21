using CEX_DEX_Parser.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CEX_DEX_Parser.Tests.Security;

// Runs a tiny app on a real Kestrel port with the same pipeline order as Program.cs
public class ApiHardeningTests : IAsyncLifetime
{
    private const string Secret = "do-not-leak-this-message";
    private WebApplication _app = null!;
    private HttpClient _http = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.ForwardLimit = 1;
            o.KnownIPNetworks.Clear();
            o.KnownProxies.Clear();
        });
        builder.Services.AddApiHardening();

        _app = builder.Build();
        _app.UseForwardedHeaders();
        _app.UseApiHardening();
        _app.MapGet("/ok", () => Results.Ok(new { status = "fine" }));
        _app.MapGet("/boom", (Func<IResult>)(() => throw new InvalidOperationException(Secret)));

        await _app.StartAsync();
        var address = _app.Services.GetRequiredService<IServer>().Features
            .Get<IServerAddressesFeature>()!.Addresses.First();
        _http = new HttpClient { BaseAddress = new Uri(address) };
    }

    public async Task DisposeAsync()
    {
        _http.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task NormalResponse_HasSecurityHeaders()
    {
        var res = await _http.GetAsync("/ok");

        Assert.Equal(System.Net.HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("nosniff", Header(res, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(res, "X-Frame-Options"));
        Assert.Equal("no-referrer", Header(res, "Referrer-Policy"));
    }

    [Fact]
    public async Task UnhandledException_ReturnsProblemDetailsWithoutDetails()
    {
        var res = await _http.GetAsync("/boom");
        var body = await res.Content.ReadAsStringAsync();

        Assert.Equal(System.Net.HttpStatusCode.InternalServerError, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain(Secret, body);
        Assert.DoesNotContain("InvalidOperationException", body);
        Assert.Equal("nosniff", Header(res, "X-Content-Type-Options"));   // headers survive the error path
    }

    [Fact]
    public async Task HttpsViaIngress_GetsHsts()
    {
        var req = new HttpRequestMessage(HttpMethod.Get, "/ok");
        req.Headers.Host = "api.example.test";                 // HSTS is never sent to localhost
        req.Headers.Add("X-Forwarded-Proto", "https");          // what the ACA ingress adds after TLS

        var res = await _http.SendAsync(req);

        Assert.Equal("max-age=31536000", Header(res, "Strict-Transport-Security"));
    }

    [Fact]
    public async Task PlainHttp_NoHsts()
    {
        var req = new HttpRequestMessage(HttpMethod.Get, "/ok");
        req.Headers.Host = "api.example.test";

        var res = await _http.SendAsync(req);

        Assert.Null(Header(res, "Strict-Transport-Security"));
    }

    [Fact]
    public void ApplySecurityHeaders_KeepsAnEndpointsOwnValue()
    {
        var headers = new HeaderDictionary { ["X-Frame-Options"] = "SAMEORIGIN" };

        ApiHardening.ApplySecurityHeaders(headers);

        Assert.Equal("SAMEORIGIN", headers["X-Frame-Options"]);
        Assert.Equal("nosniff", headers["X-Content-Type-Options"]);
    }

    private static string? Header(HttpResponseMessage res, string name) =>
        res.Headers.TryGetValues(name, out var v) ? string.Join(",", v) : null;
}
