namespace ShuffleSeries.Economy.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public class EconomyCollectionFixture : ICollectionFixture<EconomyApiFactory>
{
    public const string Name = "EconomyIntegrationCollection";
}
