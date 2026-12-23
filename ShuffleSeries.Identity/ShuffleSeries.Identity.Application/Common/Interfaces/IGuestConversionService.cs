using ShuffleSeries.Identity.Application.Features.Auth.Responses;
using ShuffleSeries.Identity.Domain.Entities;

namespace ShuffleSeries.Identity.Application.Common.Interfaces;

/// <summary>
/// Kalıcı hesaba yükseltilmiş misafirin rolünü değiştiren, yeni oturumunu açan ve
/// misafirken alınmış tüm erişim token'larını iptal eden ortak son adım.
/// </summary>
public interface IGuestConversionService
{
    Task<AuthResponse> CompleteConversionAsync(
        User user,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
