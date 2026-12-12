using Xunit;
using Testcontainers.PostgreSql;

namespace Quartz.Demo.Tests;

public sealed class PostgresFixture : IAsyncLifetime
{
    public PostgreSqlContainer Container { get; } = new PostgreSqlBuilder("postgres:18-alpine")
        .WithDatabase("quartz_demo")
        .WithUsername("quartz")
        .WithPassword("quartz-demo-only")
        .Build();

    public string ConnectionString => Container.GetConnectionString();

    public Task InitializeAsync() => Container.StartAsync();

    public Task DisposeAsync() => Container.DisposeAsync().AsTask();
}
