using System.Text.RegularExpressions;
using FluentValidation;
using ShuffleSeries.Shared.Core.Application.Validators;

namespace ShuffleSeries.Catalog.Application.Common.Validators;

public static partial class CatalogRuleBuilderExtensions
{
    [GeneratedRegex(@"^tt\d{7,10}$", RegexOptions.None, matchTimeoutMilliseconds: 250)]
    private static partial Regex ImdbIdRegex();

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
    /// Accepts an HTTP(S) URL or the path of a file that Catalog serves itself ("/assets/..."), which clients resolve
    /// against the address of the Gateway.
    /// Null or empty/whitespace values are treated as valid (use .NotEmpty() for required fields).
    /// </summary>
    public static IRuleBuilderOptions<T, string?> MustBeHttpUrlOrAssetPath<T>(this IRuleBuilder<T, string?> ruleBuilder)
    {
        return ruleBuilder
            .Must(url => string.IsNullOrWhiteSpace(url) || url.StartsWith("/assets/", StringComparison.Ordinal) || RuleBuilderExtensions.IsValidHttpUrl(url))
            .WithMessage("'{PropertyName}' must be an HTTP or HTTPS URL, or a path that starts with '/assets/'.");
    }
}
