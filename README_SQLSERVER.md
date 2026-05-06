# MCP Server POC with LocalHost SQLExpress

A Model Context Protocol (MCP) server implementation that enables querying a local SQL Server Express database through MCP tools, with integration support for GitHub Copilot.

## Overview

This project demonstrates a proof-of-concept MCP server that connects to a local SQL Server Express database and exposes powerful query tools via the Model Context Protocol. It allows AI assistants like GitHub Copilot to interact with your SQL database naturally.

## Features

- **SQL Query Tools**: 8 MCP-compliant tools for database operations
- **Local Database Access**: Connects to SQL Server Express (localhost\SQLEXPRESS)
- **Sample Data**: Pre-configured Car table with sample automotive data
- **GitHub Copilot Compatible**: Use natural language to query your database
- **Type-Safe**: Built with C# and the official MCP C# SDK
- **Minimal Dependencies**: Runs as a file-based .NET application

## Database Setup

### SQL Server Express Requirements

- **Server**: SQL Server Express 2019 or later
- **Instance**: SQLEXPRESS (default)
- **Authentication**: Windows Authentication
- **Database**: MCPSQLServerSample (auto-created)

### Connection String

```
Server=localhost\SQLEXPRESS;Database=MCPSQLServerSample;Trusted_Connection=True;Encrypt=False;TrustServerCertificate=True;
```

## Database Schema

### Tables

#### dbo.ExampleData
Sample table with basic schema:
- `Id` (INT IDENTITY PRIMARY KEY)
- `CreatedUtc` (DATETIME2)
- `Message` (NVARCHAR(4000))

#### dbo.Car
Automotive data table:
- `Id` (INT IDENTITY PRIMARY KEY)
- `Name` (NVARCHAR(255) NOT NULL) - Car model name
- `Company` (NVARCHAR(255) NOT NULL) - Car manufacturer
- `car_url` (NVARCHAR(MAX) NULL) - URL reference to car details

**Sample Data** (6 cars):
```
1 | Tesla Model S | Tesla | https://example.com/tesla-model-s
2 | BMW X5 | BMW | https://example.com/bmw-x5
3 | Mercedes C-Class | Mercedes | https://example.com/mercedes-c-class
4 | Audi A4 | Audi | http://sample_url
5 | Toyota Camry | Toyota | NULL
6 | swift Dezire | Maruti | http://url2
```

## MCP Tools

The server exposes 8 MCP tools for database interaction:

### 1. sql-get-server-version
Returns the SQL Server version information.
- **Parameters**: None
- **Returns**: Server version string

### 2. sql-list-tables
Lists all user-defined tables in the MCPSQLServerSample database.
- **Parameters**: None
- **Returns**: List of table names

### 3. sql-get-table-row-count
Returns the row count for a specified table.
- **Parameters**: 
  - `tableName` (string): Name of the table (e.g., "dbo.Car")
- **Returns**: Row count as integer

### 4. sql-preview-table
Returns a preview of table rows with field=value format.
- **Parameters**:
  - `tableName` (string): Name of the table
  - `maxRows` (integer): Maximum rows to return (default: 10)
- **Returns**: Formatted row data

### 5. sql-find-tables-by-name
Searches for a value across all tables with a 'name' or 'Name' column.
- **Parameters**:
  - `nameValue` (string): Value to search for
- **Returns**: Matching records from all tables

### 6. sql-get-connection
Shows the current database connection information.
- **Parameters**: None
- **Returns**: Connection string (with sensitive data masked)

### 7. sql-create-example-table
Creates the dbo.ExampleData table with sample data.
- **Parameters**: None
- **Returns**: Confirmation with row count

### 8. sql-create-car-table
Creates the dbo.Car table with 6 sample car records.
- **Parameters**: None
- **Returns**: Confirmation with row count

## Installation & Setup

### Prerequisites

- .NET 10 SDK or later
- SQL Server Express 2019+ running as SQLEXPRESS service
- Windows with local SQL Server instance access

### Running the Server

```bash
cd samples/FileBasedMcpServer
dotnet build .\Program.cs
dotnet .\Program.cs
```

The server will start on stdio and wait for MCP client connections.

## Usage with GitHub Copilot

1. Configure your MCP client to use this server
2. Ask Copilot questions like:
   - "List all tables in my database"
   - "Show me all cars from Maruti"
   - "Find which table contains 'Tesla'"
   - "How many rows are in the Car table?"

Copilot will automatically select and execute the appropriate MCP tools.

## Example Queries

### List all tables
```
Tool: sql-list-tables
Parameters: {}
Response: dbo.ExampleData, dbo.Car
```

### Preview the Car table
```
Tool: sql-preview-table
Parameters: { "tableName": "dbo.Car", "maxRows": 10 }
Response: 
  Id=1, Name=Tesla Model S, Company=Tesla, car_url=https://example.com/tesla-model-s
  Id=2, Name=BMW X5, Company=BMW, car_url=https://example.com/bmw-x5
  ...
```

### Search for a car by name
```
Tool: sql-find-tables-by-name
Parameters: { "nameValue": "Maruti" }
Response: Found in dbo.Car: swift Dezire | Maruti | http://url2
```

## Project Structure

```
samples/FileBasedMcpServer/
├── Program.cs              # Main MCP server implementation
├── PACKAGE.md              # Package documentation
└── README_SQLSERVER.md     # This file
```

## Code Architecture

### SqlTool Class
Decorated with `[McpServerToolType]` attribute, containing 8 MCP tool methods using:
- `[McpServerTool]` attribute for each tool
- `[Description()]` for parameter documentation
- SQL parameterized queries for security
- Async/await patterns with CancellationToken

### SqlService Class
Handles all SQL operations:
- Connection pooling via SqlConnection
- Query execution and result formatting
- SQL identifier validation
- Error handling with detailed messages

### EchoTool Class
Original file-based sample tool (demonstrates basic MCP tool pattern).

## Security Considerations

- **Parameterized Queries**: All SQL queries use parameterized statements to prevent SQL injection
- **SQL Identifier Validation**: Table and column names are validated before use
- **Windows Authentication**: Uses integrated Windows security, no hardcoded credentials
- **Local-Only**: Connects to localhost SQL Server instance only
- **Read/Write Operations**: Supports both SELECT and INSERT/UPDATE/DELETE operations

## Building & Testing

```bash
# Build the project
dotnet build .\Program.cs

# Run tests (if tests are added)
dotnet test

# Clean build artifacts
dotnet clean
```

## Troubleshooting

### Connection Refused
- Verify SQL Server Express is running: `Get-Service -Name "MSSQL$SQLEXPRESS"`
- Check connection string: `Server=localhost\SQLEXPRESS`
- Ensure Windows Authentication is enabled

### Database Not Found
- The MCPSQLServerSample database will be auto-created on first connection
- Verify SQL Server permissions for the logged-in user

### SSL/Certificate Errors
- Connection string includes: `Encrypt=False;TrustServerCertificate=True`
- Required for local SQL Server Express instances

## Dependencies

- **ModelContextProtocol**: Official MCP C# SDK
- **Microsoft.Data.SqlClient**: SQL Server database driver
- **Microsoft.Extensions.Hosting**: Dependency injection and hosting
- **Microsoft.Extensions.DependencyInjection**: Service container
- **.NET 10 / .NET Standard 2.0**: Target frameworks

## License

This project is part of the Model Context Protocol C# SDK ecosystem. See LICENSE file for details.

## Contributing

This is a proof-of-concept implementation. Contributions and improvements are welcome:
- Additional SQL tools
- Query optimization
- Performance improvements
- Documentation enhancements

## References

- [Model Context Protocol Specification](https://spec.modelcontextprotocol.io/)
- [MCP C# SDK](https://github.com/modelcontextprotocol/csharp-sdk)
- [SQL Server Express Documentation](https://learn.microsoft.com/en-us/sql/sql-server/editions-and-components-of-sql-server-express)
- [GitHub Copilot Documentation](https://docs.github.com/en/copilot)

## Author

Created as a proof-of-concept for integrating MCP with local SQL Server Express databases.

---

**Last Updated**: May 6, 2026
