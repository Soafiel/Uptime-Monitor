using System.Security.Cryptography;
using System.Text;

namespace Monitor.Api;

public static class ApiKey
{
    public static bool Matches(string? provided, string expected)
    {
        var a = SHA256.HashData(Encoding.UTF8.GetBytes(provided ?? ""));
        var b = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        return CryptographicOperations.FixedTimeEquals(a, b);
    }
}
