using FluentValidation.TestHelper;
using ShuffleSeries.UserLibrary.Application.Features.Library.Queries.GetLibrary;
using ShuffleSeries.UserLibrary.Domain.Enums;

namespace ShuffleSeries.UserLibrary.Tests.Application.Features.Library.Queries.GetLibrary;

public class GetLibraryQueryValidatorTests
{
    private readonly GetLibraryQueryValidator _validator = new();

    [Theory]
    [InlineData(null)]
    [InlineData(LibraryMediaKind.StandaloneEpisode)]
    public void ValidQuery_ShouldPass(LibraryMediaKind? kind) =>
        _validator.TestValidate(new GetLibraryQuery(Guid.NewGuid(), LibraryStatus.Watchlist, "tr", "TR") { Kind = kind })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void EmptyUserAndUnknownListOrKind_ShouldFail()
    {
        var result = _validator.TestValidate(new GetLibraryQuery(Guid.Empty, 0, "tr", "TR") { Kind = (LibraryMediaKind)7 });

        result.ShouldHaveValidationErrorFor(x => x.UserId);
        result.ShouldHaveValidationErrorFor(x => x.Status);
        result.ShouldHaveValidationErrorFor(x => x.Kind);
    }
}
