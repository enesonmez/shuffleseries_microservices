namespace ShuffleSeries.UserLibrary.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public class UserLibraryCollectionFixture : ICollectionFixture<UserLibraryApiFactory>
{
    public const string Name = "UserLibraryIntegrationCollection";
}
