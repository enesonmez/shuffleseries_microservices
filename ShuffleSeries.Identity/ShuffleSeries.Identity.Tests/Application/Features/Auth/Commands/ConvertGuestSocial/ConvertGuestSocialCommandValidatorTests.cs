using FluentValidation.TestHelper;
using ShuffleSeries.Identity.Application.Features.Auth.Commands.ConvertGuestSocial;

namespace ShuffleSeries.Identity.Tests.Application.Features.Auth.Commands.ConvertGuestSocial;

public class ConvertGuestSocialCommandValidatorTests
{
    private readonly ConvertGuestSocialCommandValidator _validator = new();

    [Theory]
    [InlineData("Google")]
    [InlineData("apple")]
    public void Should_Pass_When_Provider_IsSupported(string provider) =>
        _validator.TestValidate(new ConvertGuestSocialCommand(Guid.NewGuid(), provider, "id-token", "127.0.0.1"))
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Should_Fail_When_UserId_IsEmpty() =>
        _validator.TestValidate(new ConvertGuestSocialCommand(Guid.Empty, "Google", "id-token"))
            .ShouldHaveValidationErrorFor(x => x.UserId);

    [Theory]
    [InlineData("Facebook")]
    [InlineData("")]
    [InlineData(null)]
    public void Should_Fail_When_Provider_IsNotSupported(string? provider) =>
        _validator.TestValidate(new ConvertGuestSocialCommand(Guid.NewGuid(), provider!, "id-token"))
            .ShouldHaveValidationErrorFor(x => x.Provider);

    [Fact]
    public void Should_Fail_When_IdToken_IsEmptyOrTooLong()
    {
        _validator.TestValidate(new ConvertGuestSocialCommand(Guid.NewGuid(), "Google", ""))
            .ShouldHaveValidationErrorFor(x => x.IdToken);
        _validator.TestValidate(new ConvertGuestSocialCommand(Guid.NewGuid(), "Google", new string('t', 8193)))
            .ShouldHaveValidationErrorFor(x => x.IdToken);
    }

    [Fact]
    public void Should_Fail_When_IpAddress_IsTooLong() =>
        _validator.TestValidate(new ConvertGuestSocialCommand(Guid.NewGuid(), "Google", "id-token", new string('1', 46)))
            .ShouldHaveValidationErrorFor(x => x.IpAddress);
}
