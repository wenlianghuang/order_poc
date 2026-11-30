using OrderService.Application.Accounts;
using OrderService.Application.Common.Interfaces;
using OrderService.Domain.Entities;

namespace OrderService.Application.Tests.Accounts;

internal sealed class FakeUserRepository : IUserRepository
{
    private readonly List<User> _users = [];

    public IReadOnlyList<User> Users => _users;

    public bool ThrowDuplicateOnAdd { get; set; }

    public Task<User?> FindByUsernameAsync(string username, CancellationToken cancellationToken)
    {
        var normalized = username.Trim().ToUpperInvariant();
        return Task.FromResult(_users.SingleOrDefault(user => user.NormalizedUsername == normalized));
    }

    public Task AddAsync(User user, CancellationToken cancellationToken)
    {
        if (ThrowDuplicateOnAdd ||
            _users.Any(existing => existing.NormalizedUsername == user.NormalizedUsername))
        {
            throw new DuplicateUsernameException();
        }

        _users.Add(user);
        return Task.CompletedTask;
    }
}
