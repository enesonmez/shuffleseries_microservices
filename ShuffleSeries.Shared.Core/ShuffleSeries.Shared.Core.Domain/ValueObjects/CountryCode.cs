namespace ShuffleSeries.Shared.Core.Domain.ValueObjects;

/// <summary>
/// ISO 3166-1 alpha-2 country codes. Only the format is checked: which countries are served is catalog data, not code.
/// </summary>
public static class CountryCode
{
    public const int Length = 2;

    public static bool IsValid(string? code) =>
        code is { Length: Length } && char.IsAsciiLetter(code[0]) && char.IsAsciiLetter(code[1]);

    /// <summary>Returns the upper-case code ("tr" becomes "TR").</summary>
    public static string Normalize(string? code) =>
        IsValid(code)
            ? code!.ToUpperInvariant()
            : throw new ArgumentException($"'{code}' is not a two-letter country code.", nameof(code));
}
