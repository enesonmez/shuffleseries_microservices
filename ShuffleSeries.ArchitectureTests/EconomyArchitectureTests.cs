using System.Reflection;
using ShuffleSeries.ArchitectureTests.Common;
using ShuffleSeries.Economy.Domain.Entities;

namespace ShuffleSeries.ArchitectureTests;

/// <summary>
/// Economy Bounded Context mimari kurallarını doğrular.
/// Ortak Onion, CQRS, DDD ve altyapı kurallarını <see cref="MicroserviceArchitectureTestBase"/> üzerinden miras alır.
/// </summary>
public class EconomyArchitectureTests : MicroserviceArchitectureTestBase
{
    protected override Assembly DomainAssembly => typeof(TicketWallet).Assembly;
    protected override Assembly ApplicationAssembly => typeof(ShuffleSeries.Economy.Application.DependencyInjection).Assembly;
    protected override Assembly InfrastructureAssembly => typeof(ShuffleSeries.Economy.Infrastructure.DependencyInjection).Assembly;
    protected override Assembly ApiAssembly => typeof(ShuffleSeries.Economy.Api.Endpoints.TicketEndpoints).Assembly;
    protected override string ServiceNamespacePrefix => "ShuffleSeries.Economy";

    protected override IEnumerable<string> ForbiddenBoundedContextPrefixes =>
    [
        "ShuffleSeries.Catalog",
        "ShuffleSeries.Identity",
        "ShuffleSeries.ShuffleEngine",
        "ShuffleSeries.UserLibrary"
    ];

    protected override IEnumerable<string> CompositeKeyEntityExclusionNames => [nameof(TicketSpend), nameof(RatedMedia)];

    protected override IEnumerable<Type> AggregateRootTypes => [typeof(TicketWallet)];
    protected override IEnumerable<Type> ChildEntityTypes => [typeof(TicketRules), typeof(TicketSpend), typeof(RatedMedia)];
}
