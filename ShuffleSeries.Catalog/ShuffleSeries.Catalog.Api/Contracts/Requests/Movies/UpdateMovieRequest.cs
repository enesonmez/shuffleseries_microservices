namespace ShuffleSeries.Catalog.Api.Contracts.Requests.Movies;

public sealed record UpdateMovieRequest(
    int TmdbId,
    string ImdbId,
    int ReleaseYear,
    int RuntimeMinutes,
    string? Director = null,
    double? Rating = null,
    int? VoteCount = null,
    string? PosterUrl = null,
    string? BackdropUrl = null);
