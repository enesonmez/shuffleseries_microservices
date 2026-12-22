namespace ShuffleSeries.Shared.Core.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "SharedCorePostgres";
}
