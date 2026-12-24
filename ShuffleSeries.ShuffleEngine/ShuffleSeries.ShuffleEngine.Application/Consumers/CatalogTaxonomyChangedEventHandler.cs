using ShuffleSeries.Shared.Core.Domain.Events;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;

namespace ShuffleSeries.ShuffleEngine.Application.Consumers;

public sealed class CatalogTaxonomyChangedEventHandler(
    IInboxIdempotencyService inboxService,
    IShufflePoolStore poolStore)
{
    public async Task Handle(CatalogTaxonomyChangedEvent integrationEvent, CancellationToken cancellationToken)
    {
        await inboxService.ExecuteIdempotentAsync(
            integrationEvent,
            async ct =>
            {
                if (string.Equals(integrationEvent.Action, "Deleted", StringComparison.OrdinalIgnoreCase))
                {
                    await poolStore.RemoveTaxonomyIndexAsync(integrationEvent.TaxonomyType, integrationEvent.ItemId, ct);
                    // Öneri motoru kimlikleri içerik kayıtlarından okur; silinen kimlik oradan ancak yeniden kurulumla çıkar.
                    await poolStore.ClearWarmMarkerAsync(ct);
                    return;
                }

                // Havuz anlık görüntüsü yalnız Platform verisini (ad, logo) gömer; Mood/Genre için sadece kimlik tutulur.
                // Tam yeniden kurulum yerine ısınma işareti silinir: art arda gelen güncellemeler, periyodik
                // EnsureShuffleCacheWarmJob tarafından tek bir yeniden kurulumda birleştirilir.
                if (string.Equals(integrationEvent.TaxonomyType, "Platform", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(integrationEvent.Action, "Updated", StringComparison.OrdinalIgnoreCase))
                {
                    await poolStore.ClearWarmMarkerAsync(ct);
                }
            },
            cancellationToken);
    }
}
