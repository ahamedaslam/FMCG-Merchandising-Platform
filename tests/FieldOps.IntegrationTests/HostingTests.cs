using System.Net;
using FieldOps.Api.Common;
using FieldOps.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;

namespace FieldOps.IntegrationTests;

/// <summary>The API also serves the built React app (one origin). The two must not be confused.</summary>
[Collection(ApiCollection.Name)]
public class HostingTests(ApiFactory factory)
{
    [Theory]
    [InlineData("/")]
    [InlineData("/dashboard")]
    [InlineData("/my/visits/42")]
    public async Task Client_side_routes_serve_the_React_app(string path)
    {
        var response = await factory.CreateApiClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("FieldOps SPA", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("GET", "/api/does-not-exist")]
    [InlineData("GET", "/api/stores/1/nonsense")]
    [InlineData("POST", "/api/nothing")]
    public async Task Unknown_API_addresses_are_404_problem_details_not_the_React_app(string method, string path)
    {
        var manager = await factory.LoggedInAsManagerAsync();

        var response = await manager.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("FieldOps SPA", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Real_API_routes_still_win_over_the_catch_all()
    {
        var manager = await factory.LoggedInAsManagerAsync();

        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync("/api/stores")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync("/api/auth/me")).StatusCode);
    }

    // ── Deployment settings ──

    [Fact]
    public async Task With_a_keys_folder_the_cookie_keys_are_stored_there_and_survive_a_restart()
    {
        var keys = Directory.CreateTempSubdirectory("fieldops-keys-").FullName;
        WebApplicationFactory<Program> Server() => factory.WithWebHostBuilder(b => b.UseSetting("DataProtection:KeysPath", keys));

        // Sign in on one server instance…
        using var first = Server();
        var login = await LoginAsync(first.CreateClient());
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.NotEmpty(Directory.GetFiles(keys, "key-*.xml"));
        var cookie = SessionCookie(login);

        // …and the same cookie is still valid on a brand-new instance (as after a container redeploy).
        using var second = Server();
        var me = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        me.Headers.Add("Cookie", cookie);
        Assert.Equal(HttpStatusCode.OK, (await second.CreateClient().SendAsync(me)).StatusCode);
    }

    [Theory]
    [InlineData(true, true)]   // behind a proxy that says the user's request was HTTPS → Secure cookie
    [InlineData(false, false)] // setting off (default): the header is ignored
    public async Task Forwarded_proto_is_trusted_only_when_enabled(bool enabled, bool expectSecureCookie)
    {
        using var server = factory.WithWebHostBuilder(b => b.UseSetting("ForwardedHeaders:Enabled", enabled.ToString()));
        var client = server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        var login = await LoginAsync(client);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(expectSecureCookie, SessionCookieHeader(login).Contains("secure", StringComparison.OrdinalIgnoreCase));
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client)
    {
        client.DefaultRequestHeaders.Add(CsrfHeaderMiddleware.HeaderName, "tests");
        return client.LoginAsync(ApiFactory.ManagerEmail, ApiFactory.ManagerPassword);
    }

    private static string SessionCookieHeader(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("fieldops.auth="));

    /// <summary>"fieldops.auth=…" without the attributes, ready to send back in a Cookie header.</summary>
    private static string SessionCookie(HttpResponseMessage response) => SessionCookieHeader(response).Split(';')[0];
}
