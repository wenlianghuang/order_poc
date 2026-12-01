using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Services.Integration.Tests.Support;

internal static class AuthClientExtensions
{
    public static async Task<HttpClient> CreateAuthenticatedClientAsync(
        this LinkedServiceFixture fixture,
        string username,
        string password)
    {
        var client = fixture.Orders.CreateClient();
        var register = await client.PostAsJsonAsync("/register", new { username, password });
        register.EnsureSuccessStatusCode();

        var login = await client.PostAsJsonAsync("/login", new { username, password });
        login.EnsureSuccessStatusCode();

        await using var stream = await login.Content.ReadAsStreamAsync();
        using var document = await JsonDocument.ParseAsync(stream);
        var token = document.RootElement.GetProperty("token").GetString()
            ?? throw new InvalidOperationException("Login response did not include a token.");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
