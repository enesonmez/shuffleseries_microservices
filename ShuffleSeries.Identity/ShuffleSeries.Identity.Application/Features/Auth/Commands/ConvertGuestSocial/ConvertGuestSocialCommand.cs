using ShuffleSeries.Shared.Core.Domain.Attributes;

namespace ShuffleSeries.Identity.Application.Features.Auth.Commands.ConvertGuestSocial;

public sealed record ConvertGuestSocialCommand(
    Guid UserId,
    string Provider,
    [property: MaskSensitiveData] string IdToken,
    string? IpAddress = null
);
