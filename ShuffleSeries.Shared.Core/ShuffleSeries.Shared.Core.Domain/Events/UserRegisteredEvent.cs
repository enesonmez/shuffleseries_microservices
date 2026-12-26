using ShuffleSeries.Shared.Core.Domain.Primitives;

namespace ShuffleSeries.Shared.Core.Domain.Events;

/// <summary>
/// Yeni bir kullanıcı (Standart veya Misafir) kaydolduğunda mikroservis ekosistemine fırlatılan entegrasyon olayı.
/// Tüketenler:
/// - Notification Service: Hoş geldin e-postası gönderimi.
/// - Economy: Streak/XP profilini ilklendirme (Task 8.2). Biletler bu olayı beklemez, token'a bakar.
/// - Profile Service: Başlangıç kullanıcı profil kaydı ve varsayılan ayarların oluşturulması.
/// </summary>
public sealed record UserRegisteredEvent(
    Guid Id,
    Guid UserId,
    string Email,
    bool IsGuest,
    DateTime OccurredOnUtc,
    string? CorrelationId = null) : IIntegrationEvent
{
    public string EventType => nameof(UserRegisteredEvent);
}
