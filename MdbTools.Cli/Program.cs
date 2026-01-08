using MdbTools.Core;
using MdbTools.Core.Services;

namespace MdbTools.Cli;

class Program
{
    static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            ShowUsage();
            return 1;
        }

        var command = args[0].ToLowerInvariant();

        try
        {
            return command switch
            {
                "info" => InfoCommand(args),
                "tables" => TablesCommand(args),
                "queries" or "views" => QueriesCommand(args),
                "forms" => FormsCommand(args),
                "reports" => ReportsCommand(args),
                "relationships" or "rels" => RelationshipsCommand(args),
                "schema" => SchemaCommand(args),
                "export" => ExportCommand(args),
                "query" or "view" => QueryCommand(args),
                "exec" => ExecCommand(args),
                "sql" => SqlCommand(args),
                "--help" or "-h" or "help" => ShowUsage(),
                _ => UnknownCommand(command)
            };
        }
        catch (FileNotFoundException ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
    }

    static int ShowUsage()
    {
        Console.WriteLine(@"MdbTools CLI - Read Microsoft Access database files

Usage: mdbtools <command> [options]

Commands:
  info <file>                    Show database info (version, page size)
  tables <file>                  List all tables
  queries|views <file>           List all stored queries/views
  forms <file>                   List all forms
  reports <file>                 List all reports
  relationships <file> [table]   Show table relationships (foreign keys)
  schema <file> <table>          Show table schema (columns)
  export <file> <table>          Export table data as CSV
  query|view <file> <name>       Show SQL for a stored query/view
  exec <file> <query> [params]    Execute a stored query (use param=value for parameters)
  sql <file> <sql>               Execute SQL query (SELECT only)

Options:
  -h, --help                     Show this help message

Examples:
  mdbtools info database.mdb
  mdbtools tables database.mdb
  mdbtools relationships database.mdb
  mdbtools relationships database.mdb Orders
  mdbtools schema database.mdb Customers
  mdbtools export database.mdb Orders
  mdbtools query database.mdb ""Current Product List""
");
        return 0;
    }

    static int UnknownCommand(string command)
    {
        Console.Error.WriteLine($"Unknown command: {command}");
        Console.Error.WriteLine("Use 'mdbtools --help' for usage information.");
        return 1;
    }

    static int InfoCommand(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: mdbtools info <file>");
            return 1;
        }

        var filePath = args[1];
        using var mdb = MdbFile.Open(filePath);

        Console.WriteLine($"File: {mdb.FilePath}");
        Console.WriteLine($"Version: {mdb.Version}");
        Console.WriteLine($"Page Size: {mdb.PageSize} bytes");
        
        var tables = mdb.GetTableNames();
        Console.WriteLine($"Tables: {tables.Count}");
        
        var queries = mdb.GetQueryNames();
        Console.WriteLine($"Queries: {queries.Count}");

        return 0;
    }

    static int TablesCommand(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: mdbtools tables <file>");
            return 1;
        }

        var filePath = args[1];
        using var mdb = MdbFile.Open(filePath);

        var tables = mdb.GetTableNames();
        foreach (var table in tables)
        {
            Console.WriteLine(table);
        }

        return 0;
    }

    static int QueriesCommand(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: mdbtools queries <file>");
            return 1;
        }

        var filePath = args[1];
        using var mdb = MdbFile.Open(filePath);

        var queries = mdb.GetQueryNames();
        foreach (var query in queries)
        {
            Console.WriteLine(query);
        }

        return 0;
    }

    static int FormsCommand(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: mdbtools forms <file>");
            return 1;
        }

        var filePath = args[1];
        using var mdb = MdbFile.Open(filePath);

        var forms = mdb.GetFormNames();
        foreach (var form in forms)
        {
            Console.WriteLine(form);
        }

        return 0;
    }

    static int ReportsCommand(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: mdbtools reports <file>");
            return 1;
        }

        var filePath = args[1];
        using var mdb = MdbFile.Open(filePath);

        var reports = mdb.GetReportNames();
        foreach (var report in reports)
        {
            Console.WriteLine(report);
        }

        return 0;
    }

    static int RelationshipsCommand(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: mdbtools relationships <file> [table]");
            return 1;
        }

        var filePath = args[1];
        var tableName = args.Length > 2 ? args[2] : null;
        
        using var mdb = MdbFile.Open(filePath);

        var relationships = tableName != null 
            ? mdb.GetRelationshipsForTable(tableName)
            : mdb.GetRelationships();

        if (relationships.Count == 0)
        {
            Console.WriteLine("No relationships found.");
            return 0;
        }

        Console.WriteLine($"{"Child Table",-30} {"Child Column",-25} {"Parent Table",-30} {"Parent Column",-25}");
        Console.WriteLine(new string('-', 115));

        foreach (var rel in relationships)
        {
            Console.WriteLine($"{rel.ChildTable,-30} {rel.ChildColumn,-25} {rel.ParentTable,-30} {rel.ParentColumn,-25}");
        }

        return 0;
    }

    static int SchemaCommand(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: mdbtools schema <file> <table>");
            return 1;
        }

        var filePath = args[1];
        var tableName = args[2];
        
        using var mdb = MdbFile.Open(filePath);
        var table = mdb.ReadTable(tableName);

        if (table == null)
        {
            Console.Error.WriteLine($"Table not found: {tableName}");
            return 1;
        }

        Console.WriteLine($"Table: {table.Name}");
        Console.WriteLine($"Rows: {table.RowCount}");
        Console.WriteLine($"Columns: {table.Columns.Count}");
        Console.WriteLine();
        Console.WriteLine($"{"Name",-30} {"Type",-15} {"Size",-8} {"Nullable",-10}");
        Console.WriteLine(new string('-', 65));

        foreach (var col in table.Columns)
        {
            Console.WriteLine($"{col.Name,-30} {col.ColumnType,-15} {col.Size,-8} {(col.IsNullable ? "Yes" : "No"),-10}");
        }

        return 0;
    }

    static int ExportCommand(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: mdbtools export <file> <table>");
            return 1;
        }

        var filePath = args[1];
        var tableName = args[2];
        
        using var mdb = MdbFile.Open(filePath);
        var table = mdb.ReadTable(tableName);

        if (table == null)
        {
            Console.Error.WriteLine($"Table not found: {tableName}");
            return 1;
        }

        // Print header
        var columnNames = table.Columns.Select(c => EscapeCsv(c.Name));
        Console.WriteLine(string.Join(",", columnNames));

        // Print rows
        foreach (var row in mdb.ReadRows(table))
        {
            var values = new List<string>();
            for (int i = 0; i < row.ColumnCount; i++)
            {
                var value = row[i];
                values.Add(FormatCsvValue(value));
            }
            Console.WriteLine(string.Join(",", values));
        }

        return 0;
    }

    static int QueryCommand(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: mdbtools query <file> <query-name>");
            return 1;
        }

        var filePath = args[1];
        var queryName = args[2];
        
        using var mdb = MdbFile.Open(filePath);
        var sql = mdb.GetQuerySql(queryName);

        if (sql == null)
        {
            Console.Error.WriteLine($"Query not found or could not be parsed: {queryName}");
            return 1;
        }

        Console.WriteLine(sql);
        return 0;
    }

    static int ExecCommand(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: mdbtools exec <file> <query-name> [param=value ...]");
            Console.Error.WriteLine("Example: mdbtools exec db.mdb Part_SelectAllChildren curPart=123");
            return 1;
        }

        var filePath = args[1];
        var queryName = args[2];
        
        // Parse parameters (param=value format)
        var parameters = new Dictionary<string, object?>();
        for (int i = 3; i < args.Length; i++)
        {
            var parts = args[i].Split('=', 2);
            if (parts.Length == 2)
            {
                var paramName = parts[0].Trim();
                var paramValue = parts[1].Trim();
                
                // Try to parse as number
                if (int.TryParse(paramValue, out var intVal))
                    parameters[paramName] = intVal;
                else if (double.TryParse(paramValue, out var doubleVal))
                    parameters[paramName] = doubleVal;
                else
                    parameters[paramName] = paramValue;
            }
        }
        
        using var mdb = MdbFile.Open(filePath);
        
        try
        {
            var result = mdb.ExecuteQuery(queryName, parameters.Count > 0 ? parameters : null);
            
            if (result == null)
            {
                Console.Error.WriteLine($"Query not found: {queryName}");
                return 1;
            }

            // Print as CSV
            Console.WriteLine(string.Join(",", result.Columns.Select(EscapeCsv)));
            
            foreach (var row in result.Rows)
            {
                var values = row.Select(v => FormatCsvValue(v));
                Console.WriteLine(string.Join(",", values));
            }

            Console.Error.WriteLine($"\n({result.RowCount} rows)");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error executing query: {ex.Message}");
            return 1;
        }
    }

    static int SqlCommand(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: mdbtools sql <file> <sql-query> [param=value ...]");
            Console.Error.WriteLine("Example: mdbtools sql db.mdb \"SELECT * FROM Customers WHERE Country = 'Germany'\"");
            return 1;
        }

        var filePath = args[1];
        var sqlQuery = args[2];
        
        // Parse parameters (param=value format)
        var parameters = new Dictionary<string, object?>();
        for (int i = 3; i < args.Length; i++)
        {
            var parts = args[i].Split('=', 2);
            if (parts.Length == 2)
            {
                var paramName = parts[0].Trim();
                var paramValue = parts[1].Trim();
                
                if (int.TryParse(paramValue, out var intVal))
                    parameters[paramName] = intVal;
                else if (double.TryParse(paramValue, out var doubleVal))
                    parameters[paramName] = doubleVal;
                else
                    parameters[paramName] = paramValue;
            }
        }

        using var mdb = MdbFile.Open(filePath);
        
        try
        {
            var result = mdb.ExecuteSql(sqlQuery, parameters.Count > 0 ? parameters : null);
            
            // Print as CSV
            Console.WriteLine(string.Join(",", result.Columns.Select(EscapeCsv)));
            
            foreach (var row in result.Rows)
            {
                var values = row.Select(v => FormatCsvValue(v));
                Console.WriteLine(string.Join(",", values));
            }

            Console.Error.WriteLine($"\n({result.RowCount} rows)");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error executing query: {ex.Message}");
            return 1;
        }
    }

    static string EscapeCsv(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return value;
    }

    static string FormatCsvValue(object? value)
    {
        if (value == null)
            return "";

        var str = value switch
        {
            DateTime dt => dt.ToString("yyyy-MM-dd HH:mm:ss"),
            bool b => b ? "1" : "0",
            byte[] bytes => $"<{bytes.Length} bytes>",
            _ => value.ToString() ?? ""
        };

        return EscapeCsv(str);
    }
}
