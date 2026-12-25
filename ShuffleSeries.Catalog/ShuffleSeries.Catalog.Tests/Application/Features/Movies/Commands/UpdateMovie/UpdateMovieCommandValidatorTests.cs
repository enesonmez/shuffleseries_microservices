using FluentValidation.TestHelper;
using ShuffleSeries.Catalog.Application.Features.Movies.Commands.UpdateMovie;

namespace ShuffleSeries.Catalog.Tests.Application.Features.Movies.Commands.UpdateMovie;

public class UpdateMovieCommandValidatorTests
{
    private readonly UpdateMovieCommandValidator _validator = new();

    [Fact]
    public void Should_Pass_When_ValidCommand()
    {
        var command = new UpdateMovieCommand(
            Id: Guid.NewGuid(),
            TmdbId: 550,
            ImdbId: "tt1234567",
            ReleaseYear: 2022,
            RuntimeMinutes: 120,
            Director: "Christopher Nolan",
            Rating: 8.8,
            VoteCount: 10000);

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_Fail_When_IdIsEmpty()
    {
        var command = new UpdateMovieCommand(
            Id: Guid.Empty,
            TmdbId: 550,
            ImdbId: "tt1234567",
            ReleaseYear: 2022,
            RuntimeMinutes: 120,
            Director: null,
            Rating: null,
            VoteCount: null);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Id);
    }

    [Fact]
    public void Should_Fail_When_TmdbIdIsZeroOrNegative()
    {
        var command = new UpdateMovieCommand(
            Id: Guid.NewGuid(),
            TmdbId: 0,
            ImdbId: "tt1234567",
            ReleaseYear: 2022,
            RuntimeMinutes: 120);

        var result = _validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.TmdbId);
    }

    [Fact]
    public void Should_Fail_When_ImdbIdIsInvalid()
    {
        var command = new UpdateMovieCommand(
            Id: Guid.NewGuid(),
            TmdbId: 550,
            ImdbId: "invalid",
            ReleaseYear: 2022,
            RuntimeMinutes: 120);

        var result = _validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.ImdbId);
    }

    [Theory]
    [InlineData(1800)]
    [InlineData(2101)]
    public void Should_Fail_When_ReleaseYearIsOutOfBounds(int year)
    {
        var command = new UpdateMovieCommand(
            Id: Guid.NewGuid(),
            TmdbId: 550,
            ImdbId: "tt1234567",
            ReleaseYear: year,
            RuntimeMinutes: 120,
            Director: null,
            Rating: null,
            VoteCount: null);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.ReleaseYear);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Should_Fail_When_RuntimeMinutesIsZeroOrNegative(int runtime)
    {
        var command = new UpdateMovieCommand(
            Id: Guid.NewGuid(),
            TmdbId: 550,
            ImdbId: "tt1234567",
            ReleaseYear: 2020,
            RuntimeMinutes: runtime,
            Director: null,
            Rating: null,
            VoteCount: null);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.RuntimeMinutes);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(10.1)]
    public void Should_Fail_When_RatingIsOutOfBounds(double rating)
    {
        var command = new UpdateMovieCommand(
            Id: Guid.NewGuid(),
            TmdbId: 550,
            ImdbId: "tt1234567",
            ReleaseYear: 2020,
            RuntimeMinutes: 100,
            Director: null,
            Rating: rating,
            VoteCount: null);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Rating);
    }

    [Fact]
    public void Should_Fail_When_VoteCountIsNegative()
    {
        var command = new UpdateMovieCommand(
            Id: Guid.NewGuid(),
            TmdbId: 550,
            ImdbId: "tt1234567",
            ReleaseYear: 2020,
            RuntimeMinutes: 100,
            Director: null,
            Rating: 8.0,
            VoteCount: -1);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.VoteCount);
    }

    [Theory]
    [InlineData("not-a-url")]
    [InlineData("javascript:alert(1)")]
    public void Should_Fail_When_PosterUrl_IsInvalid(string invalidUrl)
    {
        var command = new UpdateMovieCommand(
            Id: Guid.NewGuid(),
            TmdbId: 550,
            ImdbId: "tt1234567",
            ReleaseYear: 2020,
            RuntimeMinutes: 100,
            PosterUrl: invalidUrl);

        var result = _validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.PosterUrl);
    }

    [Theory]
    [InlineData("not-a-url")]
    [InlineData("javascript:alert(1)")]
    public void Should_Fail_When_BackdropUrl_IsInvalid(string invalidUrl)
    {
        var command = new UpdateMovieCommand(
            Id: Guid.NewGuid(),
            TmdbId: 550,
            ImdbId: "tt1234567",
            ReleaseYear: 2020,
            RuntimeMinutes: 100,
            BackdropUrl: invalidUrl);

        var result = _validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.BackdropUrl);
    }

    [Fact]
    public void Should_Fail_When_Director_Exceeds150Characters()
    {
        var command = new UpdateMovieCommand(
            Id: Guid.NewGuid(),
            TmdbId: 550,
            ImdbId: "tt1234567",
            ReleaseYear: 2020,
            RuntimeMinutes: 100,
            Director: new string('a', 151));

        var result = _validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.Director);
    }
}
