using System.Globalization;
using System.Security.Cryptography;
using ShuffleSeries.Identity.Application.Common.Interfaces;

namespace ShuffleSeries.Identity.Infrastructure.Services;

internal sealed class PasswordHasher : IPasswordHasher
{
    private const int SaltSize = 16; // 128 bit
    private const int KeySize = 32;  // 256 bit
    private const int IterationCount = 220_000; // OWASP Password Storage Cheat Sheet, PBKDF2-HMAC-SHA512
    private const int LegacyIterationCount = 100_000; // Yineleme sayısı taşımayan eski "salt:hash" biçimi

    public string DummyPasswordHash { get; } = Format(new byte[SaltSize], new byte[KeySize]);

    public string HashPassword(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        return Format(salt, DeriveKey(password, salt, IterationCount));
    }

    public bool VerifyPassword(string password, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(passwordHash))
        {
            return false;
        }

        var parts = passwordHash.Split(':');
        var iterations = ReadIterationCount(parts);
        if (iterations <= 0)
        {
            return false;
        }

        try
        {
            var salt = Convert.FromBase64String(parts[^2]);
            var expectedKey = Convert.FromBase64String(parts[^1]);

            if (CryptographicOperations.FixedTimeEquals(DeriveKey(password, salt, iterations), expectedKey))
            {
                return true;
            }

            // Ucuz eski hash daha çabuk reddedilirse yanıt süresi hesabın var olduğunu gösterir; eksik iş tamamlanır.
            if (iterations < IterationCount)
            {
                DeriveKey(password, salt, IterationCount - iterations);
            }

            return false;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            return false;
        }
    }

    public bool NeedsRehash(string passwordHash) => ReadIterationCount(passwordHash.Split(':')) < IterationCount;

    private static byte[] DeriveKey(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA512, KeySize);

    private static string Format(byte[] salt, byte[] key) =>
        $"{IterationCount}:{Convert.ToBase64String(salt)}:{Convert.ToBase64String(key)}";

    private static int ReadIterationCount(string[] parts) => parts switch
    {
        [_, _] => LegacyIterationCount,
        [var count, _, _] when int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out var iterations) => iterations,
        _ => 0
    };
}
