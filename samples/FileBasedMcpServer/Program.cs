#!/usr/bin/env dotnet
#:package Microsoft.Extensions.Hosting
#:package Microsoft.Data.SqlClient
#:project ../../src/ModelContextProtocol/ModelContextProtocol.csproj

using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using System.ComponentModel;

const string SqlConnectionString = "Server=localhost\\SQLEXPRESS;Database=MCPSQLServerSample;Trusted_Connection=True;Encrypt=False;TrustServerCertificate=True;";

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton(new SqlService(SqlConnectionString));
builder.Services.AddMcpServer()
    .WithStdioServerTransport()
    .WithTools<EchoTool>()
    .WithTools<SqlTool>();

builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Trace;
});

var app = builder.Build();

var sqlService = app.Services.GetRequiredService<SqlService>();
await sqlService.EnsureDatabaseAsync(CancellationToken.None);

await app.RunAsync();

[McpServerToolType]
file class EchoTool
{
    [McpServerTool(Name = "echo"), Description("Echoes the message back to the client.")]
    public static string Echo([Description("The message to echo back.")] string message) => $"Echo: {message}";
}

[McpServerToolType]
public sealed class SqlTool
{
    private readonly SqlService _sqlService;

    public SqlTool(SqlService sqlService) => _sqlService = sqlService;

    [McpServerTool(Name = "sql-get-server-version"), Description("Get the SQL Server version for the configured local database.")]
    public Task<string> GetServerVersionAsync(CancellationToken cancellationToken) =>
        _sqlService.GetServerVersionAsync(cancellationToken);

    [McpServerTool(Name = "sql-create-example-table"), Description("Create an example table and insert sample data in the configured database.")]
    public Task<string> CreateExampleTableAsync(CancellationToken cancellationToken) =>
        _sqlService.CreateExampleTableAsync(cancellationToken);

    [McpServerTool(Name = "sql-create-car-table"), Description("Create a Car table with Name, Company, and car_url columns, and insert 5 sample rows.")]
    public Task<string> CreateCarTableAsync(CancellationToken cancellationToken) =>
        _sqlService.CreateCarTableAsync(cancellationToken);

    [McpServerTool(Name = "sql-get-table-row-count"), Description("Get the row count for a specified table.")]
    public Task<int> GetTableRowCountAsync([Description("The table name to query.")] string tableName, CancellationToken cancellationToken) =>
        _sqlService.GetTableRowCountAsync(tableName, cancellationToken);

    [McpServerTool(Name = "sql-find-tables-by-name"), Description("Find all tables that contain a row where the name column equals the specified value.")]
    public Task<string[]> FindTablesByNameAsync([Description("The name value to search for.")] string nameValue, CancellationToken cancellationToken) =>
        _sqlService.FindTablesByNameAsync(nameValue, cancellationToken);

    [McpServerTool(Name = "sql-list-tables"), Description("List all user tables in the configured database.")]
    public Task<string[]> ListTablesAsync(CancellationToken cancellationToken) =>
        _sqlService.ListTablesAsync(cancellationToken);

    [McpServerTool(Name = "sql-preview-table"), Description("Return up to 10 rows from a specified table.")]
    public Task<string[]> PreviewTableRowsAsync(
        [Description("The table name to preview.")] string tableName,
        [Description("Maximum number of rows to return.")] int maxRows,
        CancellationToken cancellationToken) =>
        _sqlService.GetTableRowsAsync(tableName, maxRows, cancellationToken);

    [McpServerTool(Name = "sql-get-connection"), Description("Show the local SQL Server connection target.")]
    public string GetConnectionString() => _sqlService.GetConnectionDescription();
}

public sealed class SqlService
{
    private readonly string _connectionString;

    public SqlService(string connectionString) => _connectionString = connectionString;

    public string GetConnectionDescription()
    {
        var builder = new SqlConnectionStringBuilder(_connectionString);
        return $"Server={builder.DataSource}; Database={builder.InitialCatalog}; TrustedConnection={builder.IntegratedSecurity}";
    }

    public async Task EnsureDatabaseAsync(CancellationToken cancellationToken)
    {
        var builder = new SqlConnectionStringBuilder(_connectionString);
        var databaseName = builder.InitialCatalog;

        if (string.IsNullOrWhiteSpace(databaseName))
        {
            throw new InvalidOperationException("The SQL connection string must include a database name.");
        }

        builder.InitialCatalog = "master";

        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = $@"
            IF DB_ID(N'{databaseName}') IS NULL
            BEGIN
                CREATE DATABASE [{databaseName}];
            END";

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<string> GetServerVersionAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT @@VERSION";

        var version = (string?)await command.ExecuteScalarAsync(cancellationToken);
        return version ?? "Unknown SQL Server version";
    }


    public async Task<int> GetTableRowCountAsync(string tableName, CancellationToken cancellationToken)
    {
        ValidateSqlIdentifier(tableName);

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM [{tableName}]";

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(result);
    }

    public async Task<string[]> FindTablesByNameAsync(string nameValue, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(nameValue))
        {
            throw new ArgumentException("Name value must not be empty.", nameof(nameValue));
        }

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT TABLE_SCHEMA, TABLE_NAME
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE COLUMN_NAME = 'name'
              AND TABLE_SCHEMA NOT IN ('sys', 'INFORMATION_SCHEMA')
            ORDER BY TABLE_SCHEMA, TABLE_NAME";

        var tableNames = new List<(string Schema, string Table)>();
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                tableNames.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        var result = new List<string>();
        foreach (var (schema, table) in tableNames)
        {
            await using var searchCommand = connection.CreateCommand();
            searchCommand.CommandText = $"SELECT TOP (1) 1 FROM [{schema}].[{table}] WHERE [name] = @nameValue";
            searchCommand.Parameters.AddWithValue("@nameValue", nameValue);

            var found = await searchCommand.ExecuteScalarAsync(cancellationToken);
            if (found != null)
            {
                result.Add($"{schema}.{table}");
            }
        }

        if (result.Count == 0)
        {
            return new[] { $"No tables found containing name = '{nameValue}'." };
        }

        return result.ToArray();
    }

    public async Task<string[]> ListTablesAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT TABLE_SCHEMA + '.' + TABLE_NAME
            FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_TYPE = 'BASE TABLE'
              AND TABLE_SCHEMA NOT IN ('sys', 'INFORMATION_SCHEMA')
            ORDER BY TABLE_SCHEMA, TABLE_NAME";

        var tables = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            tables.Add(reader.GetString(0));
        }

        return tables.ToArray();
    }

    public async Task<string[]> GetTableRowsAsync(string tableName, int maxRows, CancellationToken cancellationToken)
    {
        ValidateSqlIdentifier(tableName);

        if (maxRows <= 0)
        {
            maxRows = 10;
        }

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT TOP (@maxRows) * FROM [{tableName}]";
        command.Parameters.AddWithValue("@maxRows", maxRows);

        var rows = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var columns = Enumerable.Range(0, reader.FieldCount)
            .Select(i => reader.GetName(i))
            .ToArray();

        while (await reader.ReadAsync(cancellationToken) && rows.Count < maxRows)
        {
            var rowValues = new string[columns.Length];
            for (var i = 0; i < columns.Length; i++)
            {
                var value = reader.IsDBNull(i) ? "NULL" : reader.GetValue(i)?.ToString();
                rowValues[i] = $"{columns[i]}={value}";
            }

            rows.Add(string.Join(", ", rowValues));
        }

        if (rows.Count == 0)
        {
            rows.Add("No rows returned.");
        }

        return rows.ToArray();
    }

    private static void ValidateSqlIdentifier(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier) || !identifier.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '.'))
        {
            throw new ArgumentException("Table names may only contain letters, digits, underscores, and dot separators.", nameof(identifier));
        }
    }

    public async Task<string> CreateExampleTableAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = @"
            IF OBJECT_ID(N'dbo.ExampleData', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.ExampleData (
                    Id INT IDENTITY PRIMARY KEY,
                    CreatedUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
                    Message NVARCHAR(4000) NOT NULL
                );
            END
            INSERT INTO dbo.ExampleData (Message) VALUES (N'Hello from MCP LocalDB sample');
            SELECT COUNT(*) FROM dbo.ExampleData;";

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return $"Example table ready. Row count = {Convert.ToInt32(result)}.";
    }

    public async Task<string> CreateCarTableAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = @"
            IF OBJECT_ID(N'dbo.Car', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Car (
                    Id INT IDENTITY PRIMARY KEY,
                    [Name] NVARCHAR(255) NOT NULL,
                    Company NVARCHAR(255) NOT NULL,
                    car_url NVARCHAR(MAX) NULL
                );
            END
            ELSE
            BEGIN
                DELETE FROM dbo.Car;
            END
            INSERT INTO dbo.Car ([Name], Company, car_url) VALUES (N'Tesla Model S', N'Tesla', N'https://example.com/tesla-model-s');
            INSERT INTO dbo.Car ([Name], Company, car_url) VALUES (N'BMW X5', N'BMW', N'https://example.com/bmw-x5');
            INSERT INTO dbo.Car ([Name], Company, car_url) VALUES (N'Mercedes C-Class', N'Mercedes', N'https://example.com/mercedes-c-class');
            INSERT INTO dbo.Car ([Name], Company, car_url) VALUES (N'Audi A4', N'Audi', NULL);
            INSERT INTO dbo.Car ([Name], Company, car_url) VALUES (N'Toyota Camry', N'Toyota', NULL);
            SELECT COUNT(*) FROM dbo.Car;";

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return $"Car table created. Row count = {Convert.ToInt32(result)}.";
    }
}
