using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MasonLab.PostgresSearch.Tests;

/// <summary>
/// A fresh database on the server named by POSTGRES_SEARCH_TEST_CONNECTION, created with the test model and dropped
/// afterwards. Without the variable the tests skip locally and fail in CI.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string Variable = "POSTGRES_SEARCH_TEST_CONNECTION";

    private string? _server;

    public string? ConnectionString { get; private set; }

    public string? DefaultNamingConnectionString { get; private set; }

    public async ValueTask InitializeAsync()
    {
        _server = Environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrEmpty(_server))
        {
            if (Environment.GetEnvironmentVariable("CI") == "true")
            {
                throw new InvalidOperationException($"{Variable} is not set; the database tests must run in CI.");
            }

            return;
        }

        ConnectionString = await CreateAsync(snakeCase: true);
        DefaultNamingConnectionString = await CreateAsync(snakeCase: false);
    }

    public SearchDbContext Create(bool snakeCase = true)
    {
        Assert.SkipWhen(ConnectionString is null, $"Set {Variable} to run the database tests.");
        return new SearchDbContext(SearchDbContext.Options(snakeCase ? ConnectionString! : DefaultNamingConnectionString!, snakeCase));
    }

    public async ValueTask DisposeAsync()
    {
        if (_server is null || ConnectionString is null)
        {
            return;
        }

        NpgsqlConnection.ClearAllPools();
        await using var connection = new NpgsqlConnection(_server);
        await connection.OpenAsync();
        foreach (var cs in new[] { ConnectionString, DefaultNamingConnectionString })
        {
            var name = new NpgsqlConnectionStringBuilder(cs).Database;
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)", connection);
            await drop.ExecuteNonQueryAsync();
        }
    }

    private async Task<string> CreateAsync(bool snakeCase)
    {
        var builder = new NpgsqlConnectionStringBuilder(_server) { Database = $"pgsearch_test_{Guid.NewGuid():N}"[..30] };
        await using var context = new SearchDbContext(SearchDbContext.Options(builder.ConnectionString, snakeCase));
        await context.Database.EnsureCreatedAsync();
        return builder.ConnectionString;
    }
}

[CollectionDefinition(nameof(PostgresDatabase))]
public sealed class PostgresDatabase : ICollectionFixture<PostgresFixture>;
