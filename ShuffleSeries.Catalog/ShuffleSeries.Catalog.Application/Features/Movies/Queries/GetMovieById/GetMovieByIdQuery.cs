namespace ShuffleSeries.Catalog.Application.Features.Movies.Queries.GetMovieById;

public sealed record GetMovieByIdQuery(Guid Id, string Country, string? Language = null);
