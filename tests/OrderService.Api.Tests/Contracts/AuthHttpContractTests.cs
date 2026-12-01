using System.Net;
using System.Net.Http.Json;
using OrderService.Application.Accounts;
using OrderService.Api.Tests.Support;

namespace OrderService.Api.Tests.Contracts;

public sealed class AuthHttpContractTests : IClassFixture<OrderApiFactory>
{
    private readonly OrderApiFactory _factory;

    public AuthHttpContractTests(OrderApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Register_returns_400_with_field_errors_for_incomplete_input()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/register", new { username = "  ", password = (string?)null });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await HttpProblemAssertions.ReadJsonAsync(response);
        Assert.Equal("One or more validation errors occurred.", body.GetProperty("title").GetString());
        Assert.Equal("Username is required.", Assert.Single(body.GetProperty("errors").GetProperty("username").EnumerateArray()).GetString());
        Assert.Equal("Password is required.", Assert.Single(body.GetProperty("errors").GetProperty("password").EnumerateArray()).GetString());
    }

    [Fact]
    public async Task Register_returns_400_when_password_is_too_short()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/register", new { username = "short-pass", password = "short" });

        await HttpProblemAssertions.AssertValidationErrorAsync(
            response,
            "password",
            $"Password must be at least {AccountService.PasswordMinLength} characters.");
    }

    [Fact]
    public async Task Register_returns_409_when_username_is_taken()
    {
        var client = _factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/register", new { username = "taken-user", password = "password1" })).StatusCode);

        var response = await client.PostAsJsonAsync("/register", new { username = "taken-user", password = "password1" });

        await HttpProblemAssertions.AssertProblemAsync(
            response,
            HttpStatusCode.Conflict,
            "Username is already taken.");
    }

    [Fact]
    public async Task Login_returns_400_for_blank_fields_and_401_for_bad_credentials()
    {
        var client = _factory.CreateClient();

        var invalid = await client.PostAsJsonAsync("/login", new { username = "", password = "" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var errors = (await HttpProblemAssertions.ReadJsonAsync(invalid)).GetProperty("errors");
        Assert.Equal("Username is required.", Assert.Single(errors.GetProperty("username").EnumerateArray()).GetString());
        Assert.Equal("Password is required.", Assert.Single(errors.GetProperty("password").EnumerateArray()).GetString());

        var unauthorized = await client.PostAsJsonAsync("/login", new { username = "nobody", password = "password1" });
        await HttpProblemAssertions.AssertProblemAsync(
            unauthorized,
            HttpStatusCode.Unauthorized,
            "Invalid credentials");
    }
}
