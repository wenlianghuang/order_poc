using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace OrderService.Infrastructure.Security;

public static class ServiceApiKey
{
    public const string HeaderName = "X-Api-Key";
    public const string ConfigurationKey = "ServiceAuth:ApiKey";

    public static string ReadRequired(IConfiguration configuration)
    {
        var apiKey = configuration[ConfigurationKey];
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException($"{ConfigurationKey} is required.");

        return apiKey;
    }

    public static bool Matches(string? provided, string expected)
    {
        if (string.IsNullOrEmpty(provided) || string.IsNullOrEmpty(expected))
            return false;

        var providedBytes = Encoding.UTF8.GetBytes(provided);
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        if (providedBytes.Length != expectedBytes.Length)
            return false;

        return CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes);
    }
}
