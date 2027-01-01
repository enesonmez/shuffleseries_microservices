using Microsoft.EntityFrameworkCore;
using ShuffleSeries.Shared.Core.Infrastructure.Extensions;
using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Domain.Enums;
using ShuffleSeries.UserLibrary.Domain.Repositories;

namespace ShuffleSeries.UserLibrary.Infrastructure.Persistence.Repositories;

internal sealed class LibraryItemRepository(UserLibraryDbContext context) : ILibraryItemRepository
{
    public void Add(LibraryItem item) => context.LibraryItems.Add(item);

    public Task<LibraryItem?> GetAsync(Guid userId, Guid mediaId, CancellationToken cancellationToken = default) =>
        context.LibraryItems.FirstOrDefaultAsync(x => x.UserId == userId && x.MediaId == mediaId, cancellationToken);

    public async Task<(IReadOnlyList<LibraryEntry> Entries, int TotalCount)> GetPageAsync(
        Guid userId,
        LibraryStatus status,
        LibraryMediaKind? kind,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        // The soft-delete filter of MediaSnapshots drops titles that left Catalog
        var query =
            from item in context.LibraryItems.AsNoTracking()
            join media in context.MediaSnapshots.AsNoTracking() on item.MediaId equals media.Id
            where item.UserId == userId && item.Status == status && (kind == null || media.Kind == kind)
            select new { Item = item, Media = media };

        var totalCount = await query.CountAsync(cancellationToken);
        if (totalCount == 0)
        {
            return ([], 0);
        }

        var rows = await query
            .OrderByDescending(x => x.Item.ListedAtUtc)
            .ThenBy(x => x.Item.Id)
            .ApplyPagination(page, pageSize)
            .ToListAsync(cancellationToken);

        return ([.. rows.Select(x => new LibraryEntry(x.Item, x.Media))], totalCount);
    }

    // shortcut: reads the whole library for every deck of cards, fine for thousands of titles. Cache it in the caller if users save more.
    public async Task<IReadOnlyList<(Guid MediaId, LibraryStatus Status)>> GetMediaIdsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var rows = await context.LibraryItems.AsNoTracking()
            .Where(x => x.UserId == userId)
            .Select(x => new { x.MediaId, x.Status })
            .ToListAsync(cancellationToken);

        return rows.ConvertAll(x => (x.MediaId, x.Status));
    }

    public Task RemoveAsync(Guid userId, Guid mediaId, LibraryStatus status, CancellationToken cancellationToken = default) =>
        context.LibraryItems
            .Where(x => x.UserId == userId && x.MediaId == mediaId && x.Status == status)
            .ExecuteDeleteAsync(cancellationToken);

    public Task RemoveAllAsync(Guid userId, CancellationToken cancellationToken = default) =>
        context.LibraryItems
            .Where(x => x.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
}
