using System.Reflection;
using ShuffleSeries.ArchitectureTests.Common;
using ShuffleSeries.UserLibrary.Api.Endpoints;
using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Infrastructure.Persistence;

namespace ShuffleSeries.ArchitectureTests;

/// <summary>
/// UserLibrary Bounded Context mimari kurallarını doğrular.
/// Ortak Onion, CQRS, DDD ve altyapı kurallarını <see cref="MicroserviceArchitectureTestBase"/> üzerinden miras alır.
/// </summary>
public class UserLibraryArchitectureTests : MicroserviceArchitectureTestBase
{
    protected override Assembly DomainAssembly => typeof(LibraryItem).Assembly;
    protected override Assembly ApplicationAssembly => typeof(ShuffleSeries.UserLibrary.Application.DependencyInjection).Assembly;
    protected override Assembly InfrastructureAssembly => typeof(UserLibraryDbContext).Assembly;
    protected override Assembly ApiAssembly => typeof(LibraryEndpoints).Assembly;
    protected override string ServiceNamespacePrefix => "ShuffleSeries.UserLibrary";

    protected override IEnumerable<string> ForbiddenBoundedContextPrefixes =>
    [
        "ShuffleSeries.Catalog",
        "ShuffleSeries.Identity",
        "ShuffleSeries.ShuffleEngine",
        "ShuffleSeries.Economy"
    ];

    protected override IEnumerable<Type> AggregateRootTypes => [typeof(LibraryItem)];
    protected override IEnumerable<Type> ChildEntityTypes => [typeof(MediaSnapshot)];
}
