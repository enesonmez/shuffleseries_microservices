using System.Collections.Frozen;
using System.Text.RegularExpressions;
using FluentValidation;
using ShuffleSeries.Shared.Core.Domain.ValueObjects;

namespace ShuffleSeries.Shared.Core.Application.Validators;

public static partial class RuleBuilderExtensions
{
    [GeneratedRegex(@"^tt\d{7,10}$", RegexOptions.None, matchTimeoutMilliseconds: 250)]
    private static partial Regex ImdbIdRegex();

    private static readonly FrozenSet<string> _disallowedCustomSchemes = new[]
    {
        "http",
        "https",
        "ws",
        "wss",
        "ftp",
        "ftps",
        "sftp",
        "intent",
        "mailto",
        "tel",
        "sms",
        "urn",
        "javascript",
        "data",
        "file",
        "vbscript",
        "about",
        "blob",
        "jar"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Validates that the string property is a valid absolute HTTP or HTTPS URL.
    /// Null or empty/whitespace values are treated as valid (use .NotEmpty() for required fields).
    /// </summary>
    public static IRuleBuilderOptions<T, string?> MustBeHttpUrl<T>(this IRuleBuilder<T, string?> ruleBuilder)
    {
        return ruleBuilder
            .Must(url => string.IsNullOrWhiteSpace(url) || IsValidHttpUrl(url))
            .WithMessage("'{PropertyName}' must be a valid HTTP or HTTPS URL.");
    }

    /// <summary>
    /// Accepts an HTTP(S) URL or a path of a file this system serves itself ("/assets/..."), which clients resolve
    /// against the address of the Gateway.
    /// Null or empty/whitespace values are treated as valid (use .NotEmpty() for required fields).
    /// </summary>
    public static IRuleBuilderOptions<T, string?> MustBeHttpUrlOrAssetPath<T>(this IRuleBuilder<T, string?> ruleBuilder)
    {
        return ruleBuilder
            .Must(url => string.IsNullOrWhiteSpace(url) || url.StartsWith("/assets/", StringComparison.Ordinal) || IsValidHttpUrl(url))
            .WithMessage("'{PropertyName}' must be an HTTP or HTTPS URL, or a path that starts with '/assets/'.");
    }

    /// <summary>
    /// Validates that the string property is a valid custom deep-link scheme (e.g. 'netflix://', 'primevideo://')
    /// and excludes dangerous protocols like 'javascript:', 'data:', 'file:', or 'blob:'.
    /// Null or empty/whitespace values are treated as valid (use .NotEmpty() for required fields).
    /// </summary>
    public static IRuleBuilderOptions<T, string?> MustBeCustomAppScheme<T>(this IRuleBuilder<T, string?> ruleBuilder)
    {
        return ruleBuilder
            .Must(scheme => string.IsNullOrWhiteSpace(scheme) || IsValidCustomAppScheme(scheme))
            .WithMessage("'{PropertyName}' must be a valid custom application scheme (e.g. 'netflix://').");
    }

    /// <summary>
    /// Validates that the string property matches standard IMDb ID format ('tt' followed by 7-10 digits).
    /// Protected against ReDoS via [GeneratedRegex] with 250ms timeout.
    /// Null or empty/whitespace values are treated as valid (use .NotEmpty() for required fields).
    /// </summary>
    public static IRuleBuilderOptions<T, string?> MustBeImdbId<T>(this IRuleBuilder<T, string?> ruleBuilder)
    {
        return ruleBuilder
            .Must(id => string.IsNullOrWhiteSpace(id) || ImdbIdRegex().IsMatch(id))
            .WithMessage("'{PropertyName}' must follow the standard IMDb ID format (e.g. 'tt0111161').");
    }

    /// <summary>
    /// Requires a two-letter ISO 3166-1 country code (e.g. 'TR'). A missing value fails too: guessing a country would
    /// show titles the user cannot watch.
    /// </summary>
    public static IRuleBuilderOptions<T, string?> MustBeCountryCode<T>(this IRuleBuilder<T, string?> ruleBuilder)
    {
        return ruleBuilder
            .Must(CountryCode.IsValid)
            .WithMessage("'{PropertyName}' must be a two-letter ISO 3166-1 country code (e.g. 'TR').");
    }

    public static bool IsValidHttpUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        return Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    public static bool IsValidCustomAppScheme(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            return false;
        }

        return !string.IsNullOrWhiteSpace(uri.Scheme) && !_disallowedCustomSchemes.Contains(uri.Scheme);
    }
}
