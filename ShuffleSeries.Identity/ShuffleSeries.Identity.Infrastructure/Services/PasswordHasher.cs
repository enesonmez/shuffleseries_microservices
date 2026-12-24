using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using NSec.Cryptography;
using ShuffleSeries.Identity.Application.Common.Interfaces;

namespace ShuffleSeries.Identity.Infrastructure.Services;

/// <summary>Argon2id; hash standart PHC biçiminde, maliyetiyle birlikte saklanır.</summary>
internal sealed partial class PasswordHasher : IPasswordHasher
{
    private const int SaltSize = 16; // 128 bit
    private const int KeySize = 32;  // 256 bit

    // OWASP Password Storage Cheat Sheet: Argon2id, m=19 MiB, t=2, p=1
    // shortcut: maliyet artarsa eski hash daha çabuk reddedilir ve süreden ayırt edilir; o gün eski hash'ler sıfırlanmalı
    private const int MemoryKiB = 19_456;
    private const int Passes = 2;

    private static string CurrentPrefix => $"$argon2id$v=19$m={MemoryKiB},t={Passes},p=1$";

    public string DummyPasswordHash { get; } = Format(new byte[SaltSize], new byte[KeySize]);

    public string HashPassword(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        return Format(salt, DeriveKey(password, salt, MemoryKiB, Passes));
    }

    public bool VerifyPassword(string password, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(password) || PhcFormat().Match(passwordHash) is not { Success: true } phc)
        {
            return false;
        }

        try
        {
            var memoryKiB = int.Parse(phc.Groups["m"].Value, CultureInfo.InvariantCulture);
            var passes = int.Parse(phc.Groups["t"].Value, CultureInfo.InvariantCulture);

            return CryptographicOperations.FixedTimeEquals(
                DeriveKey(password, FromBase64(phc.Groups["salt"].Value), memoryKiB, passes),
                FromBase64(phc.Groups["key"].Value));
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            return false;
        }
    }

    public bool NeedsRehash(string passwordHash) => !passwordHash.StartsWith(CurrentPrefix, StringComparison.Ordinal);

    private static byte[] DeriveKey(string password, byte[] salt, int memoryKiB, int passes) =>
        PasswordBasedKeyDerivationAlgorithm
            .Argon2id(new Argon2Parameters { DegreeOfParallelism = 1, MemorySize = memoryKiB, NumberOfPasses = passes })
            .DeriveBytes(Encoding.UTF8.GetBytes(password), salt, KeySize); // string alan aşırı yükleme UTF-16 kullanır, standart UTF-8'dir

    private static string Format(byte[] salt, byte[] key) => $"{CurrentPrefix}{ToBase64(salt)}${ToBase64(key)}";

    // PHC, dolgusuz (= işaretsiz) Base64 kullanır.
    private static string ToBase64(byte[] value) => Convert.ToBase64String(value).TrimEnd('=');

    private static byte[] FromBase64(string value) => Convert.FromBase64String(value.PadRight((value.Length + 3) / 4 * 4, '='));

    [GeneratedRegex(
        @"^\$argon2id\$v=19\$m=(?<m>[0-9]{1,6}),t=(?<t>[0-9]{1,2}),p=1\$(?<salt>[A-Za-z0-9+/]+)\$(?<key>[A-Za-z0-9+/]+)$",
        RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 250)]
    private static partial Regex PhcFormat();
}
