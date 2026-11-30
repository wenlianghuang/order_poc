using OrderService.Application.Accounts;
using OrderService.Domain.Entities;

namespace OrderService.Application.Tests.Accounts;

public sealed class AccountServiceTests
{
    private readonly FakeUserRepository _users = new();
    private readonly FakePasswordHasher _passwords = new();
    private readonly AccountService _service;

    public AccountServiceTests()
    {
        _service = new AccountService(_users, _passwords);
    }

    [Fact]
    public async Task RegisterAsync_saves_a_trimmed_user_with_a_hashed_password()
    {
        var result = await _service.RegisterAsync(
            new RegisterCommand("  ada  ", "password1"),
            CancellationToken.None);

        var success = Assert.IsType<RegisterResult.Success>(result);
        var user = Assert.Single(_users.Users);
        Assert.Equal(success.Id, user.Id);
        Assert.Equal("ada", success.Username);
        Assert.Equal("ada", user.Username);
        Assert.Equal("ADA", user.NormalizedUsername);
        Assert.Equal("hash:password1", user.PasswordHash);
        Assert.Equal("password1", Assert.Single(_passwords.HashedPasswords));
    }

    [Fact]
    public async Task RegisterAsync_rejects_incomplete_input_without_saving()
    {
        var result = await _service.RegisterAsync(
            new RegisterCommand("  ", null),
            CancellationToken.None);

        var invalid = Assert.IsType<RegisterResult.InvalidInput>(result);
        Assert.Equal("Username is required.", Assert.Single(invalid.Errors["username"]));
        Assert.Equal("Password is required.", Assert.Single(invalid.Errors["password"]));
        Assert.Empty(_users.Users);
        Assert.Empty(_passwords.HashedPasswords);
    }

    [Fact]
    public async Task RegisterAsync_rejects_a_username_that_is_too_long()
    {
        var result = await _service.RegisterAsync(
            new RegisterCommand(new string('a', User.UsernameMaxLength + 1), "password1"),
            CancellationToken.None);

        var invalid = Assert.IsType<RegisterResult.InvalidInput>(result);
        Assert.Equal(
            $"Username must be {User.UsernameMaxLength} characters or fewer.",
            Assert.Single(invalid.Errors["username"]));
        Assert.Empty(_users.Users);
    }

    [Fact]
    public async Task RegisterAsync_rejects_a_password_that_is_too_short()
    {
        var result = await _service.RegisterAsync(
            new RegisterCommand("ada", "short"),
            CancellationToken.None);

        var invalid = Assert.IsType<RegisterResult.InvalidInput>(result);
        Assert.Equal(
            $"Password must be at least {AccountService.PasswordMinLength} characters.",
            Assert.Single(invalid.Errors["password"]));
        Assert.Empty(_users.Users);
    }

    [Fact]
    public async Task RegisterAsync_rejects_a_password_that_is_too_long()
    {
        var result = await _service.RegisterAsync(
            new RegisterCommand("ada", new string('x', AccountService.PasswordMaxLength + 1)),
            CancellationToken.None);

        var invalid = Assert.IsType<RegisterResult.InvalidInput>(result);
        Assert.Equal(
            $"Password must be {AccountService.PasswordMaxLength} characters or fewer.",
            Assert.Single(invalid.Errors["password"]));
        Assert.Empty(_users.Users);
    }

    [Fact]
    public async Task RegisterAsync_returns_username_taken_when_the_user_already_exists()
    {
        await _service.RegisterAsync(new RegisterCommand("Ada", "password1"), CancellationToken.None);

        var result = await _service.RegisterAsync(
            new RegisterCommand("ada", "password2"),
            CancellationToken.None);

        Assert.IsType<RegisterResult.UsernameTaken>(result);
        Assert.Single(_users.Users);
        Assert.Equal(["password1"], _passwords.HashedPasswords);
    }

    [Fact]
    public async Task RegisterAsync_returns_username_taken_when_add_hits_a_duplicate()
    {
        _users.ThrowDuplicateOnAdd = true;

        var result = await _service.RegisterAsync(
            new RegisterCommand("ada", "password1"),
            CancellationToken.None);

        Assert.IsType<RegisterResult.UsernameTaken>(result);
        Assert.Empty(_users.Users);
        Assert.Equal("password1", Assert.Single(_passwords.HashedPasswords));
    }

    [Fact]
    public async Task AuthenticateAsync_returns_the_user_id_for_a_valid_password()
    {
        var registered = Assert.IsType<RegisterResult.Success>(
            await _service.RegisterAsync(new RegisterCommand("ada", "password1"), CancellationToken.None));

        var userId = await _service.AuthenticateAsync("ADA", "password1", CancellationToken.None);

        Assert.Equal(registered.Id, userId);
    }

    [Fact]
    public async Task AuthenticateAsync_returns_null_for_an_unknown_user()
    {
        var userId = await _service.AuthenticateAsync("ada", "password1", CancellationToken.None);

        Assert.Null(userId);
    }

    [Fact]
    public async Task AuthenticateAsync_returns_null_for_a_wrong_password()
    {
        await _service.RegisterAsync(new RegisterCommand("ada", "password1"), CancellationToken.None);

        var userId = await _service.AuthenticateAsync("ada", "password2", CancellationToken.None);

        Assert.Null(userId);
    }
}
