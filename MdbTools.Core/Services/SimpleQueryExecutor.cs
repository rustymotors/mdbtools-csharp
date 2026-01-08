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
    /// <param name="parameters">Optional parameters to substitute in the query.</param>
    /// <returns>Query results, or null if query not found.</returns>
    public QueryResult? ExecuteStoredQuery(string queryName, IDictionary<string, object?>? parameters = null)
    {
        var sql = _mdbFile.GetQuerySql(queryName);
        if (sql == null)
            return null;

        return ExecuteSql(sql, parameters);
    }

    /// <summary>
    /// Executes a SQL query and returns the results.
    /// Supports: SELECT columns FROM table [WHERE conditions] [ORDER BY column]
    /// </summary>
    /// <param name="sql">The SQL query to execute.</param>
    /// <param name="parameters">Optional parameters to substitute in the query (e.g., [paramName] placeholders).</param>
    /// <returns>Query results.</returns>
    public QueryResult ExecuteSql(string sql, IDictionary<string, object?>? parameters = null)
    {
        // Substitute parameters
        if (parameters != null)
        {
            sql = SubstituteParameters(sql, parameters);
        }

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

    private const int MaxJoinRows = 100000; // Safety limit

    private QueryResult ExecuteJoinQuery(ParsedQuery parsed)
    {
        // Load all tables
        var tables = new List<(string Name, MdbTable Table, List<MdbRow> Rows)>();
        foreach (var tableName in parsed.Tables)
        {
            var table = _mdbFile.ReadTable(tableName)
                ?? throw new ArgumentException($"Table not found: {tableName}");
            var rows = _mdbFile.ReadRows(table).ToList();
            tables.Add((tableName, table, rows));
        }

        // Get relationships to use as implicit join conditions (like Access does)
        var relationships = _mdbFile.GetRelationships();
        var joinConditions = FindJoinConditionsFromRelationships(parsed.Tables, relationships);

        // Start with first table
        var resultRows = new List<Dictionary<string, object?>>();
        foreach (var row in tables[0].Rows)
        {
            var combined = CreateRowDict(tables[0].Name, tables[0].Table, row);
            resultRows.Add(combined);
        }

        // Join with each subsequent table using relationship-based conditions
        for (int t = 1; t < tables.Count; t++)
        {
            var newResults = new List<Dictionary<string, object?>>();
            var (tableName, table, rows) = tables[t];

            // Find join conditions that connect this table to already-joined tables
            var relevantConditions = joinConditions
                .Where(jc => IsConditionRelevant(jc, tableName, tables.Take(t).Select(x => x.Name)))
                .ToList();

            // Build index on the new table's join columns for faster lookup
            var rowIndex = BuildJoinIndex(tableName, table, rows, relevantConditions);

            foreach (var existingRow in resultRows)
            {
                IEnumerable<MdbRow> matchingRows;
                
                if (relevantConditions.Count > 0 && rowIndex != null)
                {
                    // Use indexed lookup based on relationship
                    matchingRows = FindMatchingRows(existingRow, rowIndex, relevantConditions, tableName);
                }
                else
                {
                    // No relationship found - fall back to cross join (with safety limit)
                    if (resultRows.Count * rows.Count > MaxJoinRows)
                    {
                        throw new InvalidOperationException(
                            $"No relationship found between {tableName} and other tables. " +
                            $"Cross join would exceed {MaxJoinRows:N0} rows.");
                    }
                    matchingRows = rows;
                }

                foreach (var newRow in matchingRows)
                {
                    // Create combined row
                    var combined = new Dictionary<string, object?>(existingRow, StringComparer.OrdinalIgnoreCase);
                    
                    foreach (var col in table.Columns)
                    {
                        combined[$"{tableName}.{col.Name}"] = newRow[col.Name];
                        if (!combined.ContainsKey(col.Name))
                            combined[col.Name] = newRow[col.Name];
                    }
                    
                    // Apply WHERE clause early to reduce intermediate results
                    if (parsed.WhereClause == null || EvaluateWhereOnDict(combined, parsed.WhereClause))
                    {
                        newResults.Add(combined);
                    }
                    
                    // Safety check
                    if (newResults.Count > MaxJoinRows)
                        throw new InvalidOperationException($"Result exceeded {MaxJoinRows:N0} rows.");
                }
            }
            resultRows = newResults;
        }

        // Build result columns
        var allColumns = new List<string>();
        if (parsed.Columns.Contains("*"))
        {
            foreach (var (name, table, _) in tables)
                allColumns.AddRange(table.Columns.Select(c => c.Name));
            // Remove duplicates while preserving order
            allColumns = allColumns.Distinct().ToList();
        }
        else
        {
            allColumns.AddRange(parsed.Columns.Select(c => ExtractColumnName(c)));
        }

        return new QueryResult
        {
            Columns = allColumns,
            Rows = resultRows.Select(d => allColumns.Select(c => 
            {
                if (d.TryGetValue(c, out var v)) return v;
                // Try with table prefix
                foreach (var (name, _, _) in tables)
                    if (d.TryGetValue($"{name}.{c}", out var v2)) return v2;
                return null;
            }).ToArray()).ToList(),
            RowCount = resultRows.Count
        };
    }

    private record JoinCondition(string Table1, string Column1, string Table2, string Column2);

    private List<JoinCondition> FindJoinConditionsFromRelationships(
        List<string> tableNames, 
        IReadOnlyList<MdbRelationship> relationships)
    {
        var conditions = new List<JoinCondition>();
        var tableSet = new HashSet<string>(tableNames, StringComparer.OrdinalIgnoreCase);

        foreach (var rel in relationships)
        {
            // Check if both tables in the relationship are in our query
            if (tableSet.Contains(rel.ChildTable) && tableSet.Contains(rel.ParentTable))
            {
                conditions.Add(new JoinCondition(
                    rel.ChildTable, rel.ChildColumn,
                    rel.ParentTable, rel.ParentColumn));
            }
        }

        return conditions;
    }

    private bool IsConditionRelevant(JoinCondition condition, string newTable, IEnumerable<string> existingTables)
    {
        var existing = existingTables.ToHashSet(StringComparer.OrdinalIgnoreCase);
        
        // Condition is relevant if it connects the new table to an existing table
        if (string.Equals(condition.Table1, newTable, StringComparison.OrdinalIgnoreCase))
            return existing.Contains(condition.Table2);
        if (string.Equals(condition.Table2, newTable, StringComparison.OrdinalIgnoreCase))
            return existing.Contains(condition.Table1);
        
        return false;
    }

    private Dictionary<string, List<MdbRow>>? BuildJoinIndex(
        string tableName, 
        MdbTable table, 
        List<MdbRow> rows,
        List<JoinCondition> conditions)
    {
        if (conditions.Count == 0)
            return null;

        // Find the column in this table that's part of a join condition
        string? indexColumn = null;
        foreach (var cond in conditions)
        {
            if (string.Equals(cond.Table1, tableName, StringComparison.OrdinalIgnoreCase))
                indexColumn = cond.Column1;
            else if (string.Equals(cond.Table2, tableName, StringComparison.OrdinalIgnoreCase))
                indexColumn = cond.Column2;
            
            if (indexColumn != null) break;
        }

        if (indexColumn == null)
            return null;

        // Build index: column value -> list of rows
        var index = new Dictionary<string, List<MdbRow>>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            var key = row[indexColumn]?.ToString() ?? "";
            if (!index.TryGetValue(key, out var list))
            {
                list = new List<MdbRow>();
                index[key] = list;
            }
            list.Add(row);
        }

        return index;
    }

    private IEnumerable<MdbRow> FindMatchingRows(
        Dictionary<string, object?> existingRow,
        Dictionary<string, List<MdbRow>> rowIndex,
        List<JoinCondition> conditions,
        string newTableName)
    {
        // Find the matching column value from the existing row
        foreach (var cond in conditions)
        {
            string lookupColumn;
            if (string.Equals(cond.Table1, newTableName, StringComparison.OrdinalIgnoreCase))
            {
                // New table is Table1, look up value from Table2
                lookupColumn = cond.Column2;
            }
            else if (string.Equals(cond.Table2, newTableName, StringComparison.OrdinalIgnoreCase))
            {
                // New table is Table2, look up value from Table1
                lookupColumn = cond.Column1;
            }
            else
            {
                continue;
            }

            // Get the value from the existing row
            object? lookupValue = null;
            if (existingRow.TryGetValue(lookupColumn, out lookupValue) ||
                existingRow.TryGetValue($"{cond.Table1}.{lookupColumn}", out lookupValue) ||
                existingRow.TryGetValue($"{cond.Table2}.{lookupColumn}", out lookupValue))
            {
                var key = lookupValue?.ToString() ?? "";
                if (rowIndex.TryGetValue(key, out var matchingRows))
                {
                    return matchingRows;
                }
                return Enumerable.Empty<MdbRow>(); // No matches
            }
        }

        return Enumerable.Empty<MdbRow>();
    }

    private Dictionary<string, object?> CreateRowDict(string tableName, MdbTable table, MdbRow row)
    {
        var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var col in table.Columns)
        {
            dict[$"{tableName}.{col.Name}"] = row[col.Name];
            dict[col.Name] = row[col.Name];
        }
        return dict;
    }

    private bool EvaluateWhereOnDict(Dictionary<string, object?> row, string whereClause)
    {
        // Handle AND conditions
        if (whereClause.Contains(" AND ", StringComparison.OrdinalIgnoreCase))
        {
            var parts = Regex.Split(whereClause, @"\s+AND\s+", RegexOptions.IgnoreCase);
            return parts.All(p => EvaluateWhereOnDict(row, p.Trim()));
        }

        // Handle OR conditions
        if (whereClause.Contains(" OR ", StringComparison.OrdinalIgnoreCase))
        {
            var parts = Regex.Split(whereClause, @"\s+OR\s+", RegexOptions.IgnoreCase);
            return parts.Any(p => EvaluateWhereOnDict(row, p.Trim()));
        }

        // Parse condition: [Table.]Column operator value
        var match = Regex.Match(whereClause,
            @"\(?[\[\s]*(?:(\w+)\.)?(\w+)[\]\s]*\)?\s*(=|<>|!=|>=|<=|>|<|LIKE)\s*['""]?([^'""]+)['""]?",
            RegexOptions.IgnoreCase);

        if (!match.Success)
            return true;

        var tablePrefix = match.Groups[1].Value;
        var columnName = match.Groups[2].Value;
        var op = match.Groups[3].Value.ToUpperInvariant();
        var value = match.Groups[4].Value.Trim();

        // Look up the value
        object? rowValue = null;
        
        if (!string.IsNullOrEmpty(tablePrefix) && row.TryGetValue($"{tablePrefix}.{columnName}", out rowValue))
        { }
        else if (row.TryGetValue(columnName, out rowValue))
        { }
        else
            return true; // Column not found, include row

        return CompareValues(rowValue, op, value);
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

    private string SubstituteParameters(string sql, IDictionary<string, object?> parameters)
    {
        foreach (var param in parameters)
        {
            // Replace [paramName] with the value
            var placeholder = $"[{param.Key}]";
            var value = FormatParameterValue(param.Value);
            sql = sql.Replace(placeholder, value, StringComparison.OrdinalIgnoreCase);
            
            // Also try without brackets for some Access queries
            sql = Regex.Replace(sql, $@"=\s*{Regex.Escape(param.Key)}\b", $"= {value}", RegexOptions.IgnoreCase);
        }
        return sql;
    }

    private string FormatParameterValue(object? value)
    {
        if (value == null)
            return "NULL";
        
        if (value is string s)
            return $"'{s.Replace("'", "''")}'";
        
        if (value is DateTime dt)
            return $"#{dt:MM/dd/yyyy HH:mm:ss}#";
        
        if (value is bool b)
            return b ? "True" : "False";
        
        return value.ToString() ?? "NULL";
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
