using ShuffleSeries.Economy.Domain.Entities;
using ShuffleSeries.Shared.Core.Domain.Repositories;

namespace ShuffleSeries.Economy.Domain.Repositories;

public interface ITicketRulesRepository : IRepository
{
    /// <summary>The rules in force now. A new row takes up to a minute to be seen.</summary>
    Task<TicketRules> GetCurrentAsync(CancellationToken cancellationToken = default);
}
