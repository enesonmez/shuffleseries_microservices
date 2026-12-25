using System.Diagnostics.CodeAnalysis;
using ShuffleSeries.Catalog.Domain.Enums;
using ShuffleSeries.Catalog.Domain.Events;

namespace ShuffleSeries.Catalog.Domain.Entities;

public class Movie : Media
{
    public int RuntimeMinutes { get; private set; }
    public string? Director { get; private set; }

    private Movie() : base(MediaType.Movie) { }

    private Movie(
        Guid id,
        int tmdbId,
        string imdbId,
        double? rating,
        int? voteCount,
        int releaseYear,
        int runtimeMinutes,
        string? director,
        string posterUrl,
        string? backdropUrl)
        : base(id, MediaType.Movie, tmdbId, imdbId, rating, voteCount, releaseYear, posterUrl, backdropUrl)
    {
        if (runtimeMinutes <= 0)
            throw new ArgumentOutOfRangeException(nameof(runtimeMinutes), "Runtime minutes must be greater than zero.");

        RuntimeMinutes = runtimeMinutes;
        Director = string.IsNullOrWhiteSpace(director) ? null : director.Trim();
    }

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "Domain factory preserves explicit parameter list without an intermediate parameter object.")]
    public static Movie Create(
        int tmdbId,
        string imdbId,
        int releaseYear,
        int runtimeMinutes,
        string posterUrl,
        string? backdropUrl = null,
        double? rating = null,
        int? voteCount = null,
        string? director = null)
    {
        var movie = new Movie(
            Guid.NewGuid(),
            tmdbId,
            imdbId,
            rating,
            voteCount,
            releaseYear,
            runtimeMinutes,
            director,
            posterUrl,
            backdropUrl);

        movie.RaiseDomainEvent(new MediaCreatedDomainEvent(movie.Id, MediaType.Movie));

        return movie;
    }

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "Domain aggregate update method preserves explicit invariant arguments for readability and handler clarity.")]
    public void UpdateDetails(
        int tmdbId,
        string imdbId,
        int releaseYear,
        int runtimeMinutes,
        string? director,
        double? rating,
        int? voteCount,
        string? posterUrl = null,
        string? backdropUrl = null)
    {
        if (tmdbId <= 0)
            throw new ArgumentOutOfRangeException(nameof(tmdbId), "TMDb ID must be greater than zero.");

        if (string.IsNullOrWhiteSpace(imdbId))
            throw new ArgumentException("IMDb ID cannot be empty.", nameof(imdbId));

        if (runtimeMinutes <= 0)
            throw new ArgumentOutOfRangeException(nameof(runtimeMinutes), "Runtime minutes must be greater than zero.");

        ValidateReleaseYear(releaseYear);
        ValidateRatings(rating, voteCount);

        TmdbId = tmdbId;
        ImdbId = imdbId.Trim();
        ReleaseYear = releaseYear;
        RuntimeMinutes = runtimeMinutes;
        Director = string.IsNullOrWhiteSpace(director) ? null : director.Trim();
        Rating = rating;
        VoteCount = voteCount;

        if (!string.IsNullOrWhiteSpace(posterUrl))
            PosterUrl = posterUrl.Trim();

        if (backdropUrl is not null)
            BackdropUrl = string.IsNullOrWhiteSpace(backdropUrl) ? null : backdropUrl.Trim();

        RaiseUpdatedEvent();
    }
}
