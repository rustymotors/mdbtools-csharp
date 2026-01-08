# MdbTools C#

A cross-platform C# library for reading and writing Microsoft Access database files (.mdb) on Linux, macOS, and Windows.

This is a C# port of the excellent [mdbtools](https://github.com/mdbtools/mdbtools) library, which provides the ability to work with Access databases without requiring Microsoft Access or Windows.

## Features

- **Read JET3 databases** (Access 97 .mdb files)
- **Read JET4+ databases** (Access 2000 and later .mdb/.accdb files)
- **Write support for JET3** - Update existing rows and insert new rows
- **Cross-platform** - Works on Linux, macOS, and Windows
- **No dependencies** - Pure C# implementation with no native dependencies

## Installation

Add the `MdbTools.Core` project to your solution, or build and reference the DLL.

```bash
dotnet build MdbTools.Core
```

## Command-Line Interface

A CLI tool is included for testing and quick access to MDB files without writing code.

### Build the CLI

```bash
dotnet build MdbTools.Cli
```

### CLI Commands

```bash
# Show database info
dotnet run --project MdbTools.Cli -- info database.mdb

# List all tables
dotnet run --project MdbTools.Cli -- tables database.mdb

# List all stored queries
dotnet run --project MdbTools.Cli -- queries database.mdb

# Show table schema
dotnet run --project MdbTools.Cli -- schema database.mdb Customers

# Export table data as CSV
dotnet run --project MdbTools.Cli -- export database.mdb Orders

# Show SQL for a stored query
dotnet run --project MdbTools.Cli -- query database.mdb "Current Product List"

# Execute a stored query and get results
dotnet run --project MdbTools.Cli -- exec database.mdb "Current Product List"

# Execute custom SQL
dotnet run --project MdbTools.Cli -- sql database.mdb "SELECT CustomerID, CompanyName FROM Customers WHERE Country = 'Germany'"

# List forms and reports
dotnet run --project MdbTools.Cli -- forms database.mdb
dotnet run --project MdbTools.Cli -- reports database.mdb

# Show table relationships (foreign keys)
dotnet run --project MdbTools.Cli -- relationships database.mdb
dotnet run --project MdbTools.Cli -- relationships database.mdb Player  # For a specific table
```

### Example Output

```
$ dotnet run --project MdbTools.Cli -- info nwind.mdb
File: nwind.mdb
Version: Jet3
Page Size: 2048 bytes
Tables: 9
Queries: 22

$ dotnet run --project MdbTools.Cli -- schema nwind.mdb Customers
Table: Customers
Rows: 91
Columns: 11

Name                           Type            Size     Nullable  
-----------------------------------------------------------------
CustomerID                     Text            5        No        
CompanyName                    Text            40       No        
...
```

## Quick Start

### Reading a Database

```csharp
using MdbTools.Core.Services;

// Open a database file
using var mdbFile = MdbFile.Open("path/to/database.mdb");

// Get version info
Console.WriteLine($"Version: {mdbFile.Version}");
Console.WriteLine($"Page Size: {mdbFile.PageSize}");

// List all tables
var tableNames = mdbFile.GetTableNames();
foreach (var name in tableNames)
{
    Console.WriteLine($"Table: {name}");
}

// Read table metadata
var table = mdbFile.ReadTable("Customers");
Console.WriteLine($"Row count: {table.RowCount}");
Console.WriteLine($"Columns: {table.Columns.Count}");

// List columns
foreach (var col in table.Columns)
{
    Console.WriteLine($"  {col.Name} ({col.ColumnType})");
}

// Read all rows
foreach (var row in mdbFile.ReadRows(table))
{
    // Access by column name
    var customerId = row["CustomerID"];
    var companyName = row["CompanyName"];
    
    // Or by index
    var firstColumn = row[0];
    
    // Or with type conversion
    var id = row.GetValue<int>("ID");
    var name = row.GetValue<string>("Name");
    
    Console.WriteLine($"{customerId}: {companyName}");
}
```

### Writing to a Database (JET3 only)

```csharp
using MdbTools.Core.Services;

// Open for writing (JET3 databases only)
using var mdbFile = MdbFile.OpenForWriting("path/to/database.mdb");

var table = mdbFile.ReadTable("Players");

// Update an existing row
mdbFile.UpdateRow(table, rowIndex: 0, new Dictionary<string, object?>
{
    { "BankBalance", 999999 },
    { "Persona", "Updated Name" }
});

// Insert a new row
mdbFile.InsertRow(table, new Dictionary<string, object?>
{
    { "PlayerID", 100 },
    { "Persona", "New Player" },
    { "BankBalance", 50000 }
});

// Delete a row
mdbFile.DeleteRow(table, rowIndex: 1);
```

### Reading Stored Queries

```csharp
using MdbTools.Core.Services;

using var mdbFile = MdbFile.Open("path/to/database.mdb");

// List all queries
var queryNames = mdbFile.GetQueryNames();
foreach (var name in queryNames)
{
    Console.WriteLine($"Query: {name}");
}

// Get the SQL for a specific query
var sql = mdbFile.GetQuerySql("Current Product List");
Console.WriteLine(sql);
// Output: SELECT [Product List].ProductID, [Product List].ProductName FROM [Products] ...
```

### Executing Queries

```csharp
using MdbTools.Core.Services;

using var mdbFile = MdbFile.Open("path/to/database.mdb");

// Execute a stored query
var result = mdbFile.ExecuteQuery("Current Product List");
if (result != null)
{
    Console.WriteLine($"Columns: {string.Join(", ", result.Columns)}");
    Console.WriteLine($"Rows: {result.RowCount}");
    
    foreach (var row in result.Rows)
    {
        Console.WriteLine(string.Join(", ", row));
    }
}

// Execute custom SQL
var customResult = mdbFile.ExecuteSql("SELECT CustomerID, CompanyName FROM Customers WHERE Country = 'Germany'");
Console.WriteLine(customResult.ToTableString());
```

**Note:** The query executor supports SELECT with WHERE, ORDER BY, and multi-table JOINs. 
Complex queries with large tables may hit the 100,000 row safety limit.

**With parameters:**
```csharp
// Execute query with parameters
var result = mdb.ExecuteQuery("Part_SelectAllChildren", 
    new Dictionary<string, object?> { { "curPart", 123 } });

// Or with SQL
var filtered = mdb.ExecuteSql(
    "SELECT * FROM Customers WHERE Country = [country]",
    new Dictionary<string, object?> { { "country", "Germany" } });
```

## Supported Column Types

| Type | C# Type | Read | Write |
|------|---------|------|-------|
| Boolean | `bool` | ✅ | ✅ |
| Byte | `byte` | ✅ | ✅ |
| Int (16-bit) | `short` | ✅ | ✅ |
| LongInt (32-bit) | `int` | ✅ | ✅ |
| Float | `float` | ✅ | ✅ |
| Double | `double` | ✅ | ✅ |
| DateTime | `DateTime` | ✅ | ✅ |
| Money | `decimal` | ✅ | ✅ |
| Text | `string` | ✅ | ✅ |
| Memo | `string` | ✅ | ✅ |
| GUID | `Guid` | ✅ | ❌ |
| Binary/OLE | `byte[]` | ✅ | ❌ |

## API Reference

### MdbFile

The main class for interacting with MDB files.

#### Static Methods

- `Open(string filePath)` - Opens a database file for reading
- `OpenForWriting(string filePath)` - Opens a database file for reading and writing (JET3 only)

#### Properties

- `FilePath` - The path to the opened file
- `Version` - The detected file version (Jet3, Jet4, Access2007, etc.)
- `PageSize` - The page size in bytes (2048 for JET3, 4096 for JET4+)
- `IsWritable` - Whether the file is open for writing

#### Methods

- `ReadCatalog()` - Returns all catalog entries (tables, queries, etc.)
- `GetTableNames()` - Returns a list of user table names
- `ReadTable(string name)` - Reads table metadata by name
- `ReadRows(MdbTable table)` - Enumerates all rows in a table
- `UpdateRow(MdbTable table, int rowIndex, Dictionary<string, object?> values)` - Updates a row
- `InsertRow(MdbTable table, Dictionary<string, object?> values)` - Inserts a new row
- `DeleteRow(MdbTable table, int rowIndex)` - Deletes a row
- `GetQueryNames()` - Returns a list of stored query names
- `GetQuerySql(string queryName)` - Returns the SQL definition of a stored query
- `GetFormNames()` - Returns a list of form names
- `GetReportNames()` - Returns a list of report names
- `GetRelationships()` - Returns all table relationships (foreign keys)
- `GetRelationshipsForTable(string tableName)` - Returns relationships for a specific table

### MdbTable

Represents table metadata.

- `Name` - Table name
- `RowCount` - Number of rows
- `Columns` - List of column definitions

### IMdbColumn

Represents a column definition.

- `Name` - Column name
- `ColumnType` - Data type (MdbColumnType enum)
- `Size` - Column size in bytes
- `IsFixed` - Whether the column is fixed-length
- `IsNullable` - Whether the column allows nulls

### IMdbRow

Represents a row of data.

- `this[int index]` - Get value by column index
- `this[string name]` - Get value by column name
- `ColumnCount` - Number of columns
- `IsNull(int index)` / `IsNull(string name)` - Check if value is null
- `GetValue<T>(int index)` / `GetValue<T>(string name)` - Get typed value

## Building

```bash
# Build the solution
dotnet build

# Run tests
dotnet test
```

## Credits

This library is a C# port of [mdbtools](https://github.com/mdbtools/mdbtools), originally written by Brian Bruns and maintained by the mdbtools contributors. The file format knowledge and parsing logic are derived from the mdbtools codebase and its excellent [HACKING.md](https://github.com/mdbtools/mdbtools/blob/dev/HACKING.md) documentation.

## License

This project is licensed under the GNU General Public License v2.0 (GPL-2.0) - see the [LICENSE](LICENSE) file for details.

This is the same license as the original mdbtools project, as required for derivative works.

## Contributing

Contributions are welcome! Please feel free to submit issues and pull requests.

### Future Improvements

- [ ] Full JET4 write support
- [ ] Index support
- [ ] Query execution
- [ ] Schema modification
