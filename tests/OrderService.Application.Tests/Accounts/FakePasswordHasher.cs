using OrderService.Application.Common.Interfaces;

namespace OrderService.Application.Tests.Accounts;

internal sealed class FakePasswordHasher : IPasswordHasher
{
    public List<string> HashedPasswords { get; } = [];

    public string Hash(string password)
    {
        HashedPasswords.Add(password);
        return $"hash:{password}";
    }

    public bool Verify(string password, string passwordHash)
        => passwordHash == $"hash:{password}";
}
