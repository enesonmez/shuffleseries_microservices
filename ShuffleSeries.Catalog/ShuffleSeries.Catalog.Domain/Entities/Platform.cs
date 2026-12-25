using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using ShuffleSeries.Catalog.Domain.Events;
using ShuffleSeries.Catalog.Domain.Exceptions;
using ShuffleSeries.Shared.Core.Domain.Primitives;
using ShuffleSeries.Shared.Core.Domain.ValueObjects;

namespace ShuffleSeries.Catalog.Domain.Entities;

public partial class Platform : AggregateRoot
{
    [GeneratedRegex(@"^#[A-Fa-f0-9]{6}\z", RegexOptions.None, matchTimeoutMilliseconds: 250)]
    private static partial Regex BrandColorRegex();

    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public string LogoUrl { get; private set; } = string.Empty;
    public string InactiveLogoUrl { get; private set; } = string.Empty;
    public string BaseWebUrl { get; private set; } = string.Empty;
    public string? BaseAppSchemeUrl { get; private set; }

    /// <summary>Countries where the platform can be subscribed to. The platform itself is one global brand.</summary>
    public IReadOnlyList<string> CountryCodes { get; private set; } = [];

    /// <summary>Brand color as #RRGGBB. The same in every country.</summary>
    public string? BrandColorHex { get; private set; }

    public bool IsActive { get; private set; } = true;
    public int DisplayOrder { get; private set; }

    private Platform() : base(Guid.NewGuid()) { }

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "Domain aggregate private constructor initializes all persisted invariant fields atomically.")]
    private Platform(
        Guid id,
        string name,
        string slug,
        string logoUrl,
        string inactiveLogoUrl,
        string baseWebUrl,
        IReadOnlyList<string> countryCodes,
        string? baseAppSchemeUrl,
        int displayOrder,
        bool isActive,
        string? brandColorHex) : base(id)
    {
        Name = name.Trim();
        Slug = slug.Trim().ToLowerInvariant();
        LogoUrl = logoUrl.Trim();
        InactiveLogoUrl = inactiveLogoUrl.Trim();
        BaseWebUrl = baseWebUrl.Trim();
        CountryCodes = countryCodes;
        BaseAppSchemeUrl = string.IsNullOrWhiteSpace(baseAppSchemeUrl) ? null : baseAppSchemeUrl.Trim();
        DisplayOrder = displayOrder;
        IsActive = isActive;
        BrandColorHex = NormalizeColor(brandColorHex);
    }

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "Domain factory preserves explicit parameter list without an intermediate parameter object.")]
    public static Platform Create(
        string name,
        string slug,
        string logoUrl,
        string inactiveLogoUrl,
        string baseWebUrl,
        IEnumerable<string> countryCodes,
        string? baseAppSchemeUrl = null,
        int displayOrder = 0,
        bool isActive = true,
        string? brandColorHex = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Platform name cannot be empty.", nameof(name));

        if (string.IsNullOrWhiteSpace(slug))
            throw new ArgumentException("Platform slug cannot be empty.", nameof(slug));

        if (string.IsNullOrWhiteSpace(logoUrl))
            throw new ArgumentException("Logo URL cannot be empty.", nameof(logoUrl));

        if (string.IsNullOrWhiteSpace(inactiveLogoUrl))
            throw new ArgumentException("Inactive logo URL cannot be empty.", nameof(inactiveLogoUrl));

        if (string.IsNullOrWhiteSpace(baseWebUrl))
            throw new ArgumentException("Base web URL cannot be empty.", nameof(baseWebUrl));

        var platform = new Platform(
            Guid.NewGuid(),
            name,
            slug,
            logoUrl,
            inactiveLogoUrl,
            baseWebUrl,
            NormalizeCountries(countryCodes),
            baseAppSchemeUrl,
            displayOrder,
            isActive,
            brandColorHex);

        platform.RaiseDomainEvent(new PlatformCreatedDomainEvent(platform.Id));

        return platform;
    }

    public void Update(
        string name,
        string slug,
        string logoUrl,
        string inactiveLogoUrl,
        string baseWebUrl,
        IEnumerable<string> countryCodes,
        string? baseAppSchemeUrl = null,
        int displayOrder = 0,
        string? brandColorHex = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Platform name cannot be empty.", nameof(name));

        if (string.IsNullOrWhiteSpace(slug))
            throw new ArgumentException("Platform slug cannot be empty.", nameof(slug));

        if (string.IsNullOrWhiteSpace(logoUrl))
            throw new ArgumentException("Logo URL cannot be empty.", nameof(logoUrl));

        if (string.IsNullOrWhiteSpace(inactiveLogoUrl))
            throw new ArgumentException("Inactive logo URL cannot be empty.", nameof(inactiveLogoUrl));

        if (string.IsNullOrWhiteSpace(baseWebUrl))
            throw new ArgumentException("Base web URL cannot be empty.", nameof(baseWebUrl));

        Name = name.Trim();
        Slug = slug.Trim().ToLowerInvariant();
        LogoUrl = logoUrl.Trim();
        InactiveLogoUrl = inactiveLogoUrl.Trim();
        BaseWebUrl = baseWebUrl.Trim();
        CountryCodes = NormalizeCountries(countryCodes);
        BaseAppSchemeUrl = string.IsNullOrWhiteSpace(baseAppSchemeUrl) ? null : baseAppSchemeUrl.Trim();
        DisplayOrder = displayOrder;
        BrandColorHex = NormalizeColor(brandColorHex);

        RaiseUpdatedEvent();
    }

    /// <summary>Guards title links: a link to a country the platform does not serve would never be shown.</summary>
    public void EnsureServes(string countryCode)
    {
        var country = CountryCode.Normalize(countryCode);
        if (!CountryCodes.Contains(country))
            throw new PlatformNotInCountryException(Slug, country);
    }

    public void Delete(string? deletedBy = null)
    {
        SoftDelete(deletedBy);
        RaiseDomainEvent(new PlatformDeletedDomainEvent(Id));
    }

    private static string? NormalizeColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return null;

        return BrandColorRegex().IsMatch(hex)
            ? hex.ToUpperInvariant()
            : throw new ArgumentException($"'{hex}' is not a #RRGGBB color.", nameof(hex));
    }

    private static List<string> NormalizeCountries(IEnumerable<string> countryCodes)
    {
        ArgumentNullException.ThrowIfNull(countryCodes);

        var normalized = countryCodes.Select(CountryCode.Normalize).Distinct().Order(StringComparer.Ordinal).ToList();
        return normalized.Count > 0
            ? normalized
            : throw new ArgumentException("A platform needs at least one country.", nameof(countryCodes));
    }

    private void RaiseUpdatedEvent()
    {
        if (GetDomainEvents().Any(e => e is PlatformCreatedDomainEvent or PlatformUpdatedDomainEvent))
            return;

        RaiseDomainEvent(new PlatformUpdatedDomainEvent(Id));
    }
}
