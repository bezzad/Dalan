using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(Dalan.Testing.PostgresServer))]

namespace Dalan.Testing;

/// <summary>
/// One real PostgreSQL server for all tests of an assembly (docs/TESTING.md section 3).
/// It starts a container, or uses the server named in DALAN_TEST_POSTGRES when Docker is not there.
/// </summary>
public sealed class PostgresServer : IAsyncLifetime
{
    private PostgreSqlContainer? _container;
    private string _server = "";

    public async ValueTask InitializeAsync()
    {
        _server = Environment.GetEnvironmentVariable("DALAN_TEST_POSTGRES") ?? "";
        if (_server.Length > 0) return;

        // Test data is thrown away, so it lives in memory and never waits for the disk. On a busy disk every
        // test was slow and the container hard to stop (a process waiting on the disk cannot be killed).
        _container = new PostgreSqlBuilder("postgres:18-alpine")
            .WithTmpfsMount("/var/lib/postgresql")
            .WithCommand("-c", "fsync=off", "-c", "synchronous_commit=off", "-c", "full_page_writes=off")
            .Build();
        await _container.StartAsync();
        _server = _container.GetConnectionString();
    }

    /// <summary>
    /// Creates a database with every service's migrations applied and returns its connection string. Every test gets
    /// its own. It is a copy of one template database that was migrated once, so a test does not pay for the
    /// migrations (about 4 of a test's 5 seconds); the server's start-up finds nothing left to apply.
    /// </summary>
    public async Task<string> NewDatabaseAsync()
    {
        var template = await TemplateAsync();
        var name = $"dalan_test_{Guid.NewGuid():N}";
        await ExecuteAsync(_server, $"CREATE DATABASE {name} TEMPLATE {template}");
        return Database(name);
    }

    /// <summary>Creates an empty database (no schema), for the tests of the migrations themselves.</summary>
    public async Task<string> NewEmptyDatabaseAsync()
    {
        var name = $"dalan_test_{Guid.NewGuid():N}";
        await ExecuteAsync(_server, $"CREATE DATABASE {name}");
        return Database(name);
    }

    // No pooling: hundreds of short-lived test databases must not keep idle connections open, and a template may
    // have no open connection while it is copied.
    private string Database(string name) =>
        new NpgsqlConnectionStringBuilder(_server) { Database = name, Pooling = false, IncludeErrorDetail = true }.ConnectionString;

    private readonly SemaphoreSlim _templateLock = new(1, 1);
    private string? _template;

    // The server itself migrates the template once (the same start-up work as production), then it is closed.
    private async Task<string> TemplateAsync()
    {
        if (_template is not null) return _template;
        await _templateLock.WaitAsync();
        try
        {
            if (_template is not null) return _template;
            var name = $"dalan_template_{Guid.NewGuid():N}";
            await ExecuteAsync(_server, $"CREATE DATABASE {name}");
            await using (var app = new DalanApp(Database(name)))
                await app.Services.GetRequiredService<Dalan.Host.Startup>().Done.WaitAsync(TimeSpan.FromMinutes(3));
            return _template = name;
        }
        finally
        {
            _templateLock.Release();
        }
    }

    public static async Task<T> ScalarAsync<T>(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    public static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public async ValueTask DisposeAsync()
    {
        // On a shared DALAN_TEST_POSTGRES server the template would stay; the test databases are left as before.
        if (_container is null && _template is not null) await ExecuteAsync(_server, $"DROP DATABASE IF EXISTS {_template}");
        if (_container is not null) await _container.DisposeAsync();
    }
}
