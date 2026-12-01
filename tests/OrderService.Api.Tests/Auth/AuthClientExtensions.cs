using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace OrderService.Api.Tests.Auth;

internal static class AuthClientExtensions
{
    public static async Task RegisterAsync(this HttpClient client, string username, string password)
    {
        var response = await client.PostAsJsonAsync("/register", new { username, password });
        response.EnsureSuccessStatusCode();
    }

    public static async Task<string> LoginAsync(this HttpClient client, string username, string password)
    {
        var response = await client.PostAsJsonAsync("/login", new { username, password });
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync();
        using var document = await JsonDocument.ParseAsync(stream);
        return document.RootElement.GetProperty("token").GetString()
            ?? throw new InvalidOperationException("Login response did not include a token.");
    }

    public static async Task<HttpClient> CreateAuthenticatedClientAsync(
        this OrderApiFactory factory,
        string username,
        string password)
    {
        var client = factory.CreateClient();
        await client.RegisterAsync(username, password);
        var token = await client.LoginAsync(username, password);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
