using System.Text.RegularExpressions;
using MdbTools.Core.Models;

namespace MdbTools.Core.Services;

/// <summary>
/// A simple query executor for basic SELECT queries.
/// Supports single-table queries with WHERE clauses.
/// </summary>
public class SimpleQueryExecutor
{
    private readonly MdbFile _mdbFile;

    public SimpleQueryExecutor(MdbFile mdbFile)
    {
        _mdbFile = mdbFile ?? throw new ArgumentNullException(nameof(mdbFile));
    }

    /// <summary>
    /// Executes a stored query by name and returns the results.
    /// </summary>
    /// <param name="queryName">The name of the stored query.</param>
    /// <returns>Query results, or null if query not found.</returns>
    public QueryResult? ExecuteStoredQuery(string queryName)
    {
        var sql = _mdbFile.GetQuerySql(queryName);
        if (sql == null)
            return null;

        return ExecuteSql(sql);
    }

    /// <summary>
    /// Executes a SQL query and returns the results.
    /// Supports: SELECT columns FROM table [WHERE conditions] [ORDER BY column]
    /// </summary>
    /// <param name="sql">The SQL query to execute.</param>
    /// <returns>Query results.</returns>
    public QueryResult ExecuteSql(string sql)
    {
        var parsed = ParseQuery(sql);
        
        if (parsed.Tables.Count == 0)
            throw new ArgumentException("No table specified in query.");

        if (parsed.Tables.Count > 1)
        {
            // For multi-table queries, try simple join
            return ExecuteJoinQuery(parsed);
        }

        return ExecuteSingleTableQuery(parsed);
    }

    private QueryResult ExecuteSingleTableQuery(ParsedQuery parsed)
    {
        var tableName = parsed.Tables[0];
        var table = _mdbFile.ReadTable(tableName);
        
        if (table == null)
            throw new ArgumentException($"Table not found: {tableName}");

        var rows = _mdbFile.ReadRows(table).ToList();

        // Apply WHERE clause
        if (parsed.WhereClause != null)
        {
            rows = rows.Where(r => EvaluateWhere(r, parsed.WhereClause, table)).ToList();
        }

        // Apply ORDER BY
        if (parsed.OrderByColumn != null)
        {
            rows = ApplyOrderBy(rows, parsed.OrderByColumn, parsed.OrderByDescending, table);
        }

        // Select columns
        var resultColumns = SelectColumns(parsed.Columns, table);
        var resultRows = ProjectRows(rows, parsed.Columns, table);

        return new QueryResult
        {
            Columns = resultColumns,
            Rows = resultRows,
            RowCount = resultRows.Count
        };
    }

    private QueryResult ExecuteJoinQuery(ParsedQuery parsed)
    {
        // Simple nested loop join for 2 tables
        if (parsed.Tables.Count != 2)
            throw new NotSupportedException("Only 2-table joins are currently supported.");

        var table1Name = parsed.Tables[0];
        var table2Name = parsed.Tables[1];

        var table1 = _mdbFile.ReadTable(table1Name) 
            ?? throw new ArgumentException($"Table not found: {table1Name}");
        var table2 = _mdbFile.ReadTable(table2Name) 
            ?? throw new ArgumentException($"Table not found: {table2Name}");

        var rows1 = _mdbFile.ReadRows(table1).ToList();
        var rows2 = _mdbFile.ReadRows(table2).ToList();

        // Try to find join condition in WHERE clause
        var joinCondition = FindJoinCondition(parsed.WhereClause, table1Name, table2Name, table1, table2);

        var resultRows = new List<Dictionary<string, object?>>();

        foreach (var r1 in rows1)
        {
            foreach (var r2 in rows2)
            {
                if (joinCondition == null || EvaluateJoinCondition(r1, r2, joinCondition.Value, table1, table2))
                {
                    // Combine rows
                    var combined = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    
                    foreach (var col in table1.Columns)
                        combined[$"{table1Name}.{col.Name}"] = r1[col.Name];
                    
                    foreach (var col in table2.Columns)
                        combined[$"{table2Name}.{col.Name}"] = r2[col.Name];

                    // Also add unqualified names for convenience
                    foreach (var col in table1.Columns)
                        if (!combined.ContainsKey(col.Name))
                            combined[col.Name] = r1[col.Name];
                    
                    foreach (var col in table2.Columns)
                        if (!combined.ContainsKey(col.Name))
                            combined[col.Name] = r2[col.Name];

                    resultRows.Add(combined);
                }
            }
        }

        // Build result columns
        var allColumns = new List<string>();
        if (parsed.Columns.Contains("*"))
        {
            allColumns.AddRange(table1.Columns.Select(c => c.Name));
            allColumns.AddRange(table2.Columns.Select(c => c.Name));
        }
        else
        {
            allColumns.AddRange(parsed.Columns);
        }

        return new QueryResult
        {
            Columns = allColumns,
            Rows = resultRows.Select(d => allColumns.Select(c => 
                d.TryGetValue(c, out var v) ? v : null).ToArray()).ToList(),
            RowCount = resultRows.Count
        };
    }

    private ParsedQuery ParseQuery(string sql)
    {
        var result = new ParsedQuery();

        // Normalize whitespace
        sql = Regex.Replace(sql, @"\s+", " ").Trim();

        // Extract SELECT columns
        var selectMatch = Regex.Match(sql, @"SELECT\s+(DISTINCT|DISTINCTROW)?\s*(.+?)\s+FROM\s+", 
            RegexOptions.IgnoreCase);
        if (selectMatch.Success)
        {
            result.IsDistinct = !string.IsNullOrEmpty(selectMatch.Groups[1].Value);
            var columnsStr = selectMatch.Groups[2].Value;
            result.Columns = ParseColumnList(columnsStr);
        }

        // Extract FROM tables
        var fromMatch = Regex.Match(sql, @"FROM\s+(.+?)(?:\s+WHERE|\s+ORDER\s+BY|\s*$)", 
            RegexOptions.IgnoreCase);
        if (fromMatch.Success)
        {
            var tablesStr = fromMatch.Groups[1].Value;
            result.Tables = ParseTableList(tablesStr);
        }

        // Extract WHERE clause
        var whereMatch = Regex.Match(sql, @"WHERE\s+(.+?)(?:\s+ORDER\s+BY|\s*$)", 
            RegexOptions.IgnoreCase);
        if (whereMatch.Success)
        {
            var whereClause = whereMatch.Groups[1].Value.Trim();
            // Remove Access-specific placeholders like "$ @"
            whereClause = Regex.Replace(whereClause, @"\$\s*@", "").Trim();
            if (!string.IsNullOrWhiteSpace(whereClause))
                result.WhereClause = whereClause;
        }

        // Extract ORDER BY
        var orderMatch = Regex.Match(sql, @"ORDER\s+BY\s+(.+?)(?:\s+ASC|\s+DESC)?\s*$", 
            RegexOptions.IgnoreCase);
        if (orderMatch.Success)
        {
            result.OrderByColumn = orderMatch.Groups[1].Value.Trim();
            result.OrderByDescending = sql.EndsWith("DESC", StringComparison.OrdinalIgnoreCase);
        }

        return result;
    }

    private List<string> ParseColumnList(string columnsStr)
    {
        if (columnsStr.Trim() == "*")
            return new List<string> { "*" };

        var columns = new List<string>();
        var parts = columnsStr.Split(',');
        
        foreach (var part in parts)
        {
            var col = part.Trim();
            // Remove table prefix and brackets
            col = Regex.Replace(col, @"^\[?[\w\s]+\]?\.", "");
            col = col.Trim('[', ']');
            if (!string.IsNullOrEmpty(col))
                columns.Add(col);
        }

        return columns;
    }

    private List<string> ParseTableList(string tablesStr)
    {
        var tables = new List<string>();
        var parts = tablesStr.Split(',');
        
        foreach (var part in parts)
        {
            var table = part.Trim().Trim('[', ']');
            if (!string.IsNullOrEmpty(table))
                tables.Add(table);
        }

        return tables;
    }

    private bool EvaluateWhere(MdbRow row, string whereClause, MdbTable table)
    {
        // Simple evaluation for common patterns
        // Supports: column = value, column <> value, column > value, etc.

        // Handle AND conditions
        if (whereClause.Contains(" AND ", StringComparison.OrdinalIgnoreCase))
        {
            var parts = Regex.Split(whereClause, @"\s+AND\s+", RegexOptions.IgnoreCase);
            return parts.All(p => EvaluateWhere(row, p.Trim(), table));
        }

        // Handle OR conditions
        if (whereClause.Contains(" OR ", StringComparison.OrdinalIgnoreCase))
        {
            var parts = Regex.Split(whereClause, @"\s+OR\s+", RegexOptions.IgnoreCase);
            return parts.Any(p => EvaluateWhere(row, p.Trim(), table));
        }

        // Parse simple condition: column operator value
        var match = Regex.Match(whereClause, 
            @"[\[\(]*(\w+)[\]\)]*\s*(=|<>|!=|>=|<=|>|<|LIKE)\s*['""]?([^'""]+)['""]?",
            RegexOptions.IgnoreCase);

        if (!match.Success)
            return true; // Can't parse, include row

        var columnName = match.Groups[1].Value;
        var op = match.Groups[2].Value.ToUpperInvariant();
        var value = match.Groups[3].Value.Trim();

        object? rowValue;
        try
        {
            rowValue = row[columnName];
        }
        catch
        {
            return true; // Column not found, include row
        }

        return CompareValues(rowValue, op, value);
    }

    private bool CompareValues(object? rowValue, string op, string compareValue)
    {
        if (rowValue == null)
            return false;

        var rowStr = rowValue.ToString() ?? "";

        return op switch
        {
            "=" => rowStr.Equals(compareValue, StringComparison.OrdinalIgnoreCase),
            "<>" or "!=" => !rowStr.Equals(compareValue, StringComparison.OrdinalIgnoreCase),
            "LIKE" => MatchLike(rowStr, compareValue),
            ">" => CompareNumeric(rowValue, compareValue) > 0,
            "<" => CompareNumeric(rowValue, compareValue) < 0,
            ">=" => CompareNumeric(rowValue, compareValue) >= 0,
            "<=" => CompareNumeric(rowValue, compareValue) <= 0,
            _ => true
        };
    }

    private bool MatchLike(string value, string pattern)
    {
        // Convert SQL LIKE pattern to regex
        var regex = "^" + Regex.Escape(pattern)
            .Replace("%", ".*")
            .Replace("_", ".") + "$";
        return Regex.IsMatch(value, regex, RegexOptions.IgnoreCase);
    }

    private int CompareNumeric(object? value, string compareValue)
    {
        if (value == null) return -1;

        if (double.TryParse(value.ToString(), out var numValue) &&
            double.TryParse(compareValue, out var numCompare))
        {
            return numValue.CompareTo(numCompare);
        }

        return string.Compare(value.ToString(), compareValue, StringComparison.OrdinalIgnoreCase);
    }

    private List<MdbRow> ApplyOrderBy(List<MdbRow> rows, string column, bool descending, MdbTable table)
    {
        // Clean up column name - remove table prefix and brackets
        column = column.Trim();
        column = Regex.Replace(column, @"^\[?[\w\s]+\]?\.", "");
        column = column.Trim('[', ']', ' ');
        
        // Try to find matching column
        var matchingCol = table.Columns.FirstOrDefault(c => 
            c.Name.Equals(column, StringComparison.OrdinalIgnoreCase));
        
        if (matchingCol == null)
        {
            // Can't sort by unknown column, return as-is
            return rows;
        }
        
        var ordered = descending
            ? rows.OrderByDescending(r => r[matchingCol.Name])
            : rows.OrderBy(r => r[matchingCol.Name]);

        return ordered.ToList();
    }

    private List<string> SelectColumns(List<string> requestedColumns, MdbTable table)
    {
        if (requestedColumns.Contains("*"))
            return table.Columns.Select(c => c.Name).ToList();

        // Clean up column names for display
        return requestedColumns.Select(c => ExtractColumnName(c)).ToList();
    }

    private List<object?[]> ProjectRows(List<MdbRow> rows, List<string> columns, MdbTable table)
    {
        var columnList = columns.Contains("*") 
            ? table.Columns.Select(c => c.Name).ToList() 
            : columns;

        return rows.Select(r => columnList.Select(c => 
        {
            try 
            { 
                // Try original name first
                return r[c]; 
            }
            catch 
            { 
                // Try to extract column name from qualified reference
                var cleanName = ExtractColumnName(c);
                try { return r[cleanName]; }
                catch { return null; }
            }
        }).ToArray()).ToList();
    }

    private string ExtractColumnName(string qualifiedName)
    {
        // Extract column name from patterns like "[Table].ColumnName" or "Table.ColumnName"
        qualifiedName = qualifiedName.Trim();
        var match = Regex.Match(qualifiedName, @"(?:\[[\w\s]+\]|\w+)\.(.+)$");
        if (match.Success)
        {
            return match.Groups[1].Value.Trim('[', ']', ' ');
        }
        return qualifiedName.Trim('[', ']', ' ');
    }

    private (string col1, string col2)? FindJoinCondition(string? whereClause, 
        string table1, string table2, MdbTable t1, MdbTable t2)
    {
        if (whereClause == null) return null;

        // Look for patterns like Table1.Column = Table2.Column
        var match = Regex.Match(whereClause, 
            @"\[?(\w+)\]?\.\[?(\w+)\]?\s*=\s*\[?(\w+)\]?\.\[?(\w+)\]?",
            RegexOptions.IgnoreCase);

        if (match.Success)
        {
            return (match.Groups[2].Value, match.Groups[4].Value);
        }

        // Try to find matching column names
        foreach (var c1 in t1.Columns)
        {
            foreach (var c2 in t2.Columns)
            {
                if (c1.Name.Equals(c2.Name, StringComparison.OrdinalIgnoreCase))
                {
                    return (c1.Name, c2.Name);
                }
            }
        }

        return null;
    }

    private bool EvaluateJoinCondition(MdbRow r1, MdbRow r2, 
        (string col1, string col2) condition, MdbTable t1, MdbTable t2)
    {
        try
        {
            var v1 = r1[condition.col1];
            var v2 = r2[condition.col2];

            if (v1 == null || v2 == null)
                return false;

            return v1.ToString()?.Equals(v2.ToString(), StringComparison.OrdinalIgnoreCase) ?? false;
        }
        catch
        {
            return false;
        }
    }

    private class ParsedQuery
    {
        public bool IsDistinct { get; set; }
        public List<string> Columns { get; set; } = new();
        public List<string> Tables { get; set; } = new();
        public string? WhereClause { get; set; }
        public string? OrderByColumn { get; set; }
        public bool OrderByDescending { get; set; }
    }
}

/// <summary>
/// Represents the result of a query execution.
/// </summary>
public class QueryResult
{
    /// <summary>Column names in the result.</summary>
    public List<string> Columns { get; set; } = new();

    /// <summary>Row data as arrays of values.</summary>
    public List<object?[]> Rows { get; set; } = new();

    /// <summary>Number of rows returned.</summary>
    public int RowCount { get; set; }

    /// <summary>
    /// Gets the result as a formatted table string.
    /// </summary>
    public string ToTableString()
    {
        if (Columns.Count == 0)
            return "(no columns)";

        var sb = new System.Text.StringBuilder();

        // Header
        sb.AppendLine(string.Join("\t", Columns));
        sb.AppendLine(new string('-', Columns.Count * 20));

        // Rows
        foreach (var row in Rows)
        {
            var values = row.Select(v => v?.ToString() ?? "NULL");
            sb.AppendLine(string.Join("\t", values));
        }

        return sb.ToString();
    }
}
