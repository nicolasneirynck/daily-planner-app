namespace Planning.Services.Tests.Fixtures;

[CollectionDefinition("PlanningDatabase")]
public sealed class PlanningDatabaseCollection
    : ICollectionFixture<PostgreSqlFixture>
{
}
