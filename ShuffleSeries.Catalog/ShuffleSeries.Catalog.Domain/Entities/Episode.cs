using ShuffleSeries.Catalog.Domain.Events;
using ShuffleSeries.Catalog.Domain.Exceptions;
using ShuffleSeries.Shared.Core.Domain.Primitives;
using ShuffleSeries.Shared.Core.Domain.ValueObjects;

namespace ShuffleSeries.Catalog.Domain.Entities;

public class Episode : BaseEntity, IHaveDomainEvents
{
    private readonly List<IDomainEvent> _domainEvents = [];
    private readonly List<EpisodeTranslation> _translations = [];
    private readonly List<EpisodePlatform> _episodePlatforms = [];
    private Guid? _pendingCreatedSeriesId;

    public IReadOnlyCollection<IDomainEvent> GetDomainEvents()
    {
        if (_pendingCreatedSeriesId.HasValue)
        {
            var events = new List<IDomainEvent>
            {
                new EpisodeCreatedDomainEvent(_pendingCreatedSeriesId.Value, SeasonId, Id, EpisodeNumber, IsStandalone)
            };
            events.AddRange(_domainEvents);
            return events.AsReadOnly();
        }

        return _domainEvents.AsReadOnly();
    }

    protected void RaiseDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents()
    {
        _domainEvents.Clear();
        _pendingCreatedSeriesId = null;
    }

    internal void MarkCreated(Guid seriesId) => _pendingCreatedSeriesId = seriesId;

    public Guid SeasonId { get; private set; }
    public int EpisodeNumber { get; private set; }
    public bool IsStandalone { get; private set; }
    public int? RuntimeMinutes { get; private set; }
    public double? ImdbRating { get; private set; }
    public string? ThumbnailUrl { get; private set; }

    public IReadOnlyCollection<EpisodeTranslation> Translations => _translations.AsReadOnly();
    public IReadOnlyCollection<EpisodePlatform> EpisodePlatforms => _episodePlatforms.AsReadOnly();

    private Episode() : base(Guid.Empty) { }

    internal Episode(
        Guid seasonId,
        int episodeNumber,
        bool isStandalone,
        int? runtimeMinutes = null,
        double? imdbRating = null,
        string? thumbnailUrl = null) : base(Guid.Empty)
    {
        if (episodeNumber <= 0)
            throw new ArgumentOutOfRangeException(nameof(episodeNumber), "Episode number must be greater than zero.");

        if (runtimeMinutes is <= 0)
            throw new ArgumentOutOfRangeException(nameof(runtimeMinutes), "Runtime minutes must be greater than zero.");

        if (imdbRating is < 0.0 or > 10.0)
            throw new ArgumentOutOfRangeException(nameof(imdbRating), "IMDb rating must be between 0.0 and 10.0.");

        SeasonId = seasonId;
        EpisodeNumber = episodeNumber;
        IsStandalone = isStandalone;
        RuntimeMinutes = runtimeMinutes;
        ImdbRating = imdbRating;
        ThumbnailUrl = string.IsNullOrWhiteSpace(thumbnailUrl) ? null : thumbnailUrl.Trim();
    }

    public void UpdateDetails(
        int episodeNumber,
        bool isStandalone,
        int? runtimeMinutes = null,
        double? imdbRating = null,
        string? thumbnailUrl = null)
    {
        if (episodeNumber <= 0)
            throw new ArgumentOutOfRangeException(nameof(episodeNumber), "Episode number must be greater than zero.");

        if (runtimeMinutes is <= 0)
            throw new ArgumentOutOfRangeException(nameof(runtimeMinutes), "Runtime minutes must be greater than zero.");

        if (imdbRating is < 0.0 or > 10.0)
            throw new ArgumentOutOfRangeException(nameof(imdbRating), "IMDb rating must be between 0.0 and 10.0.");

        EpisodeNumber = episodeNumber;
        IsStandalone = isStandalone;
        RuntimeMinutes = runtimeMinutes;
        ImdbRating = imdbRating;
        ThumbnailUrl = string.IsNullOrWhiteSpace(thumbnailUrl) ? null : thumbnailUrl.Trim();

        RaiseUpdatedEvent();
    }

    public EpisodeTranslation AddOrUpdateTranslation(LanguageCode languageCode, string title, string? overview = null)
    {
        ArgumentNullException.ThrowIfNull(languageCode);

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title cannot be empty.", nameof(title));

        var existing = _translations.FirstOrDefault(t => t.LanguageCode == languageCode);

        if (existing is not null)
        {
            existing.Update(title, overview);
            RaiseUpdatedEvent();
            return existing;
        }

        var translation = new EpisodeTranslation(Id, languageCode, title, overview);
        _translations.Add(translation);
        RaiseUpdatedEvent();

        return translation;
    }

    public EpisodeTranslation AddOrUpdateTranslation(string languageCode, string title, string? overview = null) =>
        AddOrUpdateTranslation(LanguageCode.From(languageCode), title, overview);

    public void RemoveTranslation(LanguageCode languageCode)
    {
        if (languageCode is null)
            return;

        foreach (var item in _translations.Where(t => t.LanguageCode == languageCode))
        {
            item.HardDelete();
        }

        var removed = _translations.RemoveAll(t => t.LanguageCode == languageCode);
        if (removed > 0)
        {
            RaiseUpdatedEvent();
        }
    }

    public void RemoveTranslation(string languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode))
            return;

        if (LanguageCode.TryFrom(languageCode, out var parsed))
            RemoveTranslation(parsed);
    }

    public EpisodePlatform AddPlatform(Guid platformId, string countryCode, string webUrl, string? appSchemeUrl = null)
    {
        var episodePlatform = new EpisodePlatform(Id, platformId, countryCode, webUrl, appSchemeUrl);
        if (_episodePlatforms.Any(p => p.PlatformId == platformId && p.CountryCode == episodePlatform.CountryCode))
            throw new DuplicateEpisodePlatformException(Id, platformId, episodePlatform.CountryCode);

        _episodePlatforms.Add(episodePlatform);
        RaiseUpdatedEvent();

        return episodePlatform;
    }

    public void RemovePlatform(Guid platformId, string countryCode)
    {
        var country = CountryCode.Normalize(countryCode);
        foreach (var item in _episodePlatforms.Where(p => p.PlatformId == platformId && p.CountryCode == country))
        {
            item.HardDelete();
        }

        var removed = _episodePlatforms.RemoveAll(p => p.PlatformId == platformId && p.CountryCode == country);
        if (removed > 0)
        {
            RaiseUpdatedEvent();
        }
    }

    public void Delete(string? deletedBy = null)
    {
        SoftDelete(deletedBy);
        foreach (var translation in _translations)
        {
            translation.SoftDelete(deletedBy);
        }
        foreach (var platform in _episodePlatforms)
        {
            platform.SoftDelete(deletedBy);
        }
        RaiseDomainEvent(new EpisodeDeletedDomainEvent(Id));
    }

    private void RaiseUpdatedEvent()
    {
        if (_pendingCreatedSeriesId.HasValue || GetDomainEvents().Any(e => e is EpisodeCreatedDomainEvent or EpisodeUpdatedDomainEvent or EpisodeDeletedDomainEvent))
            return;

        RaiseDomainEvent(new EpisodeUpdatedDomainEvent(Id, EpisodeNumber, IsStandalone, RuntimeMinutes, ImdbRating));
    }
}
