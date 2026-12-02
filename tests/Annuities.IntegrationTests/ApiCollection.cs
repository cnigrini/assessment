namespace Annuities.IntegrationTests;

// All API tests share one running API and one PostgreSQL container.
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}
