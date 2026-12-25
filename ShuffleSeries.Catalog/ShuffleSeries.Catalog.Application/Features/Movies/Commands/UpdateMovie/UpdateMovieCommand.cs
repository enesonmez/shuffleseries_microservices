namespace ShuffleSeries.Catalog.Application.Features.Movies.Commands.UpdateMovie;

public sealed record UpdateMovieCommand(
    Guid Id,
    int TmdbId,
    string ImdbId,
    int ReleaseYear,
    int RuntimeMinutes,
    string? Director = null,
    double? Rating = null,
    int? VoteCount = null,
    string? PosterUrl = null,
    string? BackdropUrl = null);
