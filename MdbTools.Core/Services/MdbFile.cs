using MdbTools.Core.Models;

namespace MdbTools.Core.Services;

/// <summary>
/// Low-level MDB file reader providing access to raw pages and file metadata.
/// </summary>
public sealed class MdbFile : IDisposable
{
    /// <summary>Version signature offset in page 0.</summary>
    private const int VersionOffset = 0x14;
    
    /// <summary>Page size for JET3 (Access 97).</summary>
    private const int Jet3PageSize = 2048;
    
    /// <summary>Page size for JET4 and later (Access 2000+).</summary>
    private const int Jet4PageSize = 4096;
    
    /// <summary>MSysObjects table is always at page 2.</summary>
    private const int CatalogPage = 2;
    
    private readonly FileStream _stream;
    private readonly byte[] _pageBuffer;
    private readonly MdbFormatConstants _format;
    private List<MdbCatalogEntry>? _catalog;
    private bool _disposed;

    private MdbFile(string filePath, FileStream stream, MdbFileVersion version, int pageSize, bool writable)
    {
        FilePath = filePath;
        Version = version;
        PageSize = pageSize;
        IsWritable = writable;
        _stream = stream;
        _pageBuffer = new byte[pageSize];
        _format = MdbFormatConstants.ForVersion(version);
    }

    /// <summary>Gets the file path of the database.</summary>
    public string FilePath { get; }
    
    /// <summary>Gets the detected file version.</summary>
    public MdbFileVersion Version { get; }
    
    /// <summary>Gets the page size in bytes.</summary>
    public int PageSize { get; }
    
    /// <summary>Gets whether the file is open for writing.</summary>
    public bool IsWritable { get; }

    /// <summary>
    /// Opens an MDB/ACCDB file for reading.
    /// </summary>
    /// <param name="filePath">Path to the database file.</param>
    /// <returns>An open MdbFile instance.</returns>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file is not a valid MDB/ACCDB file.</exception>
    public static MdbFile Open(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Database file not found.", filePath);
        }

        var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        
        try
        {
            var version = DetectVersion(stream);
            var pageSize = GetPageSize(version);
            
            return new MdbFile(filePath, stream, version, pageSize, writable: false);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Opens an MDB file for reading and writing.
    /// </summary>
    /// <param name="filePath">Path to the database file.</param>
    /// <returns>An open MdbFile instance with write access.</returns>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file is not a valid MDB file.</exception>
    public static MdbFile OpenForWriting(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Database file not found.", filePath);
        }

        var stream = new FileStream(filePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        
        try
        {
            var version = DetectVersion(stream);
            var pageSize = GetPageSize(version);
            
            if (version != MdbFileVersion.Jet3)
            {
                stream.Dispose();
                throw new NotSupportedException("Write support is only available for JET3 (Access 97) databases.");
            }
            
            return new MdbFile(filePath, stream, version, pageSize, writable: true);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Reads a page from the database file.
    /// </summary>
    /// <param name="pageNumber">Zero-based page number.</param>
    /// <returns>Byte array containing the page data.</returns>
    public byte[] ReadPage(int pageNumber)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        
        var offset = (long)pageNumber * PageSize;
        _stream.Seek(offset, SeekOrigin.Begin);
        
        var bytesRead = _stream.Read(_pageBuffer, 0, PageSize);
        
        // Return a copy to prevent external modification
        var result = new byte[PageSize];
        Array.Copy(_pageBuffer, result, bytesRead);
        
        return result;
    }

    /// <summary>
    /// Detects the JET version from the file header.
    /// </summary>
    private static MdbFileVersion DetectVersion(FileStream stream)
    {
        // Read enough bytes to get the version signature
        // Version is a 32-bit value at offset 0x14
        Span<byte> header = stackalloc byte[0x20];
        stream.Seek(0, SeekOrigin.Begin);
        var bytesRead = stream.Read(header);
        
        if (bytesRead < VersionOffset + 4)
        {
            throw new InvalidDataException("File is too small to be a valid MDB file.");
        }

        // Read version as little-endian 32-bit integer
        var versionValue = BitConverter.ToInt32(header.Slice(VersionOffset, 4));
        
        return versionValue switch
        {
            0x00 => MdbFileVersion.Jet3,
            0x01 => MdbFileVersion.Jet4,
            0x02 => MdbFileVersion.Access2007,
            0x03 => MdbFileVersion.Access2010,
            0x0103 => MdbFileVersion.Access2013,
            0x0104 => MdbFileVersion.Access2016,
            0x0105 => MdbFileVersion.Access2019,
            _ => MdbFileVersion.Unknown
        };
    }

    /// <summary>
    /// Gets the page size for the given version.
    /// </summary>
    private static int GetPageSize(MdbFileVersion version)
    {
        return version == MdbFileVersion.Jet3 ? Jet3PageSize : Jet4PageSize;
    }

    /// <summary>
    /// Reads the database catalog (MSysObjects table).
    /// </summary>
    /// <param name="objectType">Optional filter by object type. Pass null for all objects.</param>
    /// <returns>List of catalog entries.</returns>
    public IReadOnlyList<MdbCatalogEntry> ReadCatalog(MdbObjectType? objectType = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        
        _catalog ??= ReadCatalogInternal();
        
        if (objectType == null)
            return _catalog;
        
        return _catalog.Where(e => e.ObjectType == objectType.Value).ToList();
    }

    /// <summary>
    /// Gets the names of all user tables in the database.
    /// </summary>
    public IReadOnlyList<string> GetTableNames()
    {
        return ReadCatalog(MdbObjectType.Table)
            .Where(e => !e.IsSystem)
            .Select(e => e.Name)
            .ToList();
    }

    /// <summary>
    /// Gets the names of all queries in the database.
    /// </summary>
    public IReadOnlyList<string> GetQueryNames()
    {
        return ReadCatalog(MdbObjectType.Query)
            .Select(e => e.Name)
            .ToList();
    }

    /// <summary>
    /// Gets the names of all forms in the database.
    /// </summary>
    public IReadOnlyList<string> GetFormNames()
    {
        return ReadCatalog(MdbObjectType.Form)
            .Select(e => e.Name)
            .ToList();
    }

    /// <summary>
    /// Gets the names of all reports in the database.
    /// </summary>
    public IReadOnlyList<string> GetReportNames()
    {
        return ReadCatalog(MdbObjectType.Report)
            .Select(e => e.Name)
            .ToList();
    }

    /// <summary>
    /// Gets all relationships (foreign keys) defined in the database.
    /// </summary>
    public IReadOnlyList<MdbRelationship> GetRelationships()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var relationships = new List<MdbRelationship>();

        // MSysRelationships contains relationship definitions
        var sysRelTable = ReadTable("MSysRelationships");
        if (sysRelTable == null)
            return relationships;

        foreach (var row in ReadRows(sysRelTable))
        {
            var relationship = new MdbRelationship
            {
                Name = row.GetValue<string>("szRelationship") ?? "",
                Flags = Convert.ToInt32(row["grbit"] ?? 0),
                ColumnCount = Convert.ToInt32(row["ccolumn"] ?? 0),
                ColumnIndex = Convert.ToInt32(row["icolumn"] ?? 0),
                ChildTable = row.GetValue<string>("szObject") ?? "",
                ChildColumn = row.GetValue<string>("szColumn") ?? "",
                ParentTable = row.GetValue<string>("szReferencedObject") ?? "",
                ParentColumn = row.GetValue<string>("szReferencedColumn") ?? ""
            };
            relationships.Add(relationship);
        }

        return relationships;
    }

    /// <summary>
    /// Gets relationships for a specific table.
    /// </summary>
    /// <param name="tableName">The table name to find relationships for.</param>
    /// <returns>Relationships where the table is either the child or parent.</returns>
    public IReadOnlyList<MdbRelationship> GetRelationshipsForTable(string tableName)
    {
        return GetRelationships()
            .Where(r => string.Equals(r.ChildTable, tableName, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(r.ParentTable, tableName, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>
    /// Executes a stored query/view by name and returns the results.
    /// </summary>
    /// <param name="queryName">The name of the stored query.</param>
    /// <param name="parameters">Optional parameters to substitute (e.g., { "curPart", 123 }).</param>
    /// <returns>Query results, or null if query not found.</returns>
    public QueryResult? ExecuteQuery(string queryName, IDictionary<string, object?>? parameters = null)
    {
        var executor = new SimpleQueryExecutor(this);
        return executor.ExecuteStoredQuery(queryName, parameters);
    }

    /// <summary>
    /// Executes a SQL query and returns the results.
    /// Supports: SELECT columns FROM table [WHERE conditions] [ORDER BY column]
    /// </summary>
    /// <param name="sql">The SQL query to execute.</param>
    /// <param name="parameters">Optional parameters to substitute.</param>
    /// <returns>Query results.</returns>
    public QueryResult ExecuteSql(string sql, IDictionary<string, object?>? parameters = null)
    {
        var executor = new SimpleQueryExecutor(this);
        return executor.ExecuteSql(sql, parameters);
    }

    /// <summary>
    /// Gets the SQL definition of a stored query.
    /// </summary>
    /// <param name="queryName">The name of the query.</param>
    /// <returns>The SQL string, or null if the query is not found.</returns>
    public string? GetQuerySql(string queryName)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        // Find the query in the catalog
        var catalog = ReadCatalog(MdbObjectType.Query);
        var queryEntry = catalog.FirstOrDefault(e => 
            string.Equals(e.Name, queryName, StringComparison.OrdinalIgnoreCase));
        
        if (queryEntry == null)
            return null;

        // Get the query's object ID from MSysObjects
        var queryId = GetQueryObjectId(queryName);
        if (queryId == null)
            return null;

        // Find MSysQueries table
        var sysQueriesEntry = ReadCatalog()
            .FirstOrDefault(e => e.Name == "MSysQueries");
        
        if (sysQueriesEntry == null)
            return null;

        // Read MSysQueries table
        var sysQueriesTable = ReadTable("MSysQueries");
        if (sysQueriesTable == null)
            return null;

        // Parse the query definition from MSysQueries
        return BuildQuerySql(sysQueriesTable, queryId);
    }

    /// <summary>
    /// Gets the object ID for a query from MSysObjects.
    /// </summary>
    private int? GetQueryObjectId(string queryName)
    {
        var sysObjectsTable = ReadTableFromPage(CatalogPage, "MSysObjects");
        if (sysObjectsTable == null)
            return null;

        foreach (var row in ReadRows(sysObjectsTable))
        {
            var name = row.GetValue<string>("Name");
            if (string.Equals(name, queryName, StringComparison.OrdinalIgnoreCase))
            {
                var id = row.GetValue("Id");
                if (id != null)
                    return Convert.ToInt32(id);
            }
        }
        
        return null;
    }

    /// <summary>
    /// Builds the SQL statement from MSysQueries rows.
    /// </summary>
    private string? BuildQuerySql(MdbTable sysQueriesTable, int? queryId)
    {
        var predicate = "";
        var columns = new List<string>();
        var tables = new List<string>();
        var whereClause = "";
        var orderBy = "";

        foreach (var row in ReadRows(sysQueriesTable))
        {
            var objectId = row.GetValue("ObjectId");
            if (objectId == null || Convert.ToInt32(objectId) != queryId)
                continue;

            var attribute = row.GetValue("Attribute");
            var expression = row.GetValue<string>("Expression") ?? "";
            var name1 = row.GetValue<string>("Name1") ?? "";
            var flag = row.GetValue("Flag");
            var flagInt = flag != null ? Convert.ToInt32(flag) : 0;

            if (attribute == null)
                continue;

            switch (Convert.ToInt32(attribute))
            {
                case 3: // predicate (DISTINCT, TOP, etc.)
                    if ((flagInt & 0x30) != 0)
                    {
                        predicate = $" TOP {name1}";
                        if ((flagInt & 0x20) != 0)
                            predicate += " PERCENT";
                    }
                    else if ((flagInt & 0x8) != 0)
                    {
                        predicate = " DISTINCTROW";
                    }
                    else if ((flagInt & 0x2) != 0)
                    {
                        predicate = " DISTINCT";
                    }
                    break;

                case 5: // table name
                    if (!string.IsNullOrEmpty(name1))
                        tables.Add($"[{name1}]");
                    break;

                case 6: // column name
                    if (!string.IsNullOrEmpty(expression))
                        columns.Add(expression);
                    break;

                case 8: // where clause
                    whereClause = expression;
                    break;

                case 11: // order by
                    if (!string.IsNullOrEmpty(expression))
                    {
                        orderBy = $"ORDER BY {expression}";
                        if (name1 == "D")
                            orderBy += " DESC";
                    }
                    break;
            }
        }

        if (tables.Count == 0)
            return null;

        var columnsStr = columns.Count > 0 ? string.Join(", ", columns) : "*";
        var tablesStr = string.Join(", ", tables);

        var sql = $"SELECT{predicate} {columnsStr} FROM {tablesStr}";
        
        if (!string.IsNullOrEmpty(whereClause))
            sql += $" WHERE {whereClause}";
        
        if (!string.IsNullOrEmpty(orderBy))
            sql += $" {orderBy}";

        return sql;
    }

    private List<MdbCatalogEntry> ReadCatalogInternal()
    {
        var entries = new List<MdbCatalogEntry>();
        
        // Read the table definition page for MSysObjects (page 2)
        var tdefPage = ReadPage(CatalogPage);
        
        // Verify this is a table definition page (type 0x02)
        if (tdefPage[0] != 0x02)
            throw new InvalidDataException($"Page {CatalogPage} is not a table definition page.");
        
        // Read table metadata from the TDEF page
        var numCols = ReadInt16(tdefPage, _format.TableNumColsOffset);
        
        // Find data pages that belong to MSysObjects by scanning
        var dataPages = FindDataPagesForTable(CatalogPage);
        
        // Read each data page and extract catalog entries
        foreach (var pageNum in dataPages)
        {
            var dataPage = ReadPage(pageNum);
            
            var rowCount = ReadInt16(dataPage, _format.RowCountOffset);
            
            for (int row = 0; row < rowCount; row++)
            {
                var entry = ReadCatalogEntryFromRow(dataPage, row, numCols);
                if (entry != null)
                    entries.Add(entry);
            }
        }
        
        return entries;
    }

    private List<int> FindDataPagesForTable(int tdefPageNum)
    {
        var pages = new List<int>();
        
        // Calculate max pages in file
        _stream.Seek(0, SeekOrigin.End);
        var fileSize = _stream.Length;
        var maxPages = (int)(fileSize / PageSize);
        
        // Scan all pages looking for data pages with matching tdef_pg
        for (int pageNum = 1; pageNum < maxPages; pageNum++)
        {
            var page = ReadPage(pageNum);
            
            // Check if this is a data page (type 0x01)
            if (page[0] != 0x01)
                continue;
            
            // Read tdef_pg pointer at offset 4
            var pageTdefPg = ReadInt32(page, 4);
            
            if (pageTdefPg == tdefPageNum)
                pages.Add(pageNum);
        }
        
        return pages;
    }

    private MdbCatalogEntry? ReadCatalogEntryFromRow(byte[] dataPage, int rowIndex, int numCols)
    {
        // Get the row offset from the row offset table at the end of the page header
        var rowOffsetTableStart = Version == MdbFileVersion.Jet3 ? 10 : 14;
        var rowOffset = ReadInt16(dataPage, rowOffsetTableStart + rowIndex * 2);
        
        // Handle deleted rows (0x4000 = delflag)
        if ((rowOffset & 0x4000) != 0)
            return null;
        
        // Handle lookup/overflow flag
        rowOffset &= 0x1FFF; // OFFSET_MASK from mdbtools
        
        if (rowOffset >= PageSize)
            return null;
        
        // Calculate row length - rows are stored from end of page towards the beginning
        int nextRowOffset;
        if (rowIndex == 0)
        {
            // First row runs to the end of the page
            nextRowOffset = PageSize;
        }
        else
        {
            nextRowOffset = ReadInt16(dataPage, rowOffsetTableStart + (rowIndex - 1) * 2) & 0x1FFF;
        }
        
        var rowLength = nextRowOffset - rowOffset;
        if (rowLength <= 0 || rowOffset + rowLength > PageSize)
            return null;
        
        try
        {
            var rowData = dataPage.AsSpan(rowOffset, rowLength);
            var rowEnd = rowLength - 1;
            
            // Number of columns in this row
            var colCountSize = Version == MdbFileVersion.Jet3 ? 1 : 2;
            var rowCols = Version == MdbFileVersion.Jet3 
                ? rowData[0] 
                : ReadInt16(rowData, 0);
            
            // Calculate null mask size and position
            var bitmaskSz = (rowCols + 7) / 8;
            
            // Read variable column count (at end - bitmask - 1 for Jet3, end - bitmask - 2 for Jet4)
            int rowVarCols;
            if (Version == MdbFileVersion.Jet3)
                rowVarCols = rowData[rowEnd - bitmaskSz];
            else
                rowVarCols = ReadInt16(rowData, rowEnd - bitmaskSz - 1);
            
            // For JET3, calculate jump table size
            var numJumps = Version == MdbFileVersion.Jet3 ? (rowLength - 1) / 256 : 0;
            
            // Variable column offset table pointer
            int colPtr;
            if (Version == MdbFileVersion.Jet3)
            {
                colPtr = rowEnd - bitmaskSz - numJumps - 1;
                // Adjust for dummy jump values
                if (rowVarCols > 0 && (colPtr - colCountSize - rowVarCols) / 256 < numJumps)
                    numJumps--;
                colPtr = rowEnd - bitmaskSz - numJumps - 1;
            }
            else
            {
                colPtr = rowEnd - bitmaskSz - 3;
            }
            
            // Read variable column offsets
            var varColOffsets = new int[rowVarCols + 1];
            var jumpsUsed = 0;
            
            for (int i = 0; i <= rowVarCols; i++)
            {
                if (Version == MdbFileVersion.Jet3)
                {
                    // Check jump table
                    while (jumpsUsed < numJumps && 
                           i == rowData[rowEnd - bitmaskSz - jumpsUsed - 1])
                    {
                        jumpsUsed++;
                    }
                    varColOffsets[i] = rowData[colPtr - i] + (jumpsUsed * 256);
                }
                else
                {
                    varColOffsets[i] = ReadInt16(rowData, rowEnd - bitmaskSz - 3 - (i * 2));
                }
            }
            
            // MSysObjects fixed columns layout (from mdbtools):
            // Id: 4 bytes at fixed_offset 0
            // ParentId: 4 bytes at fixed_offset 4
            // Type: 2 bytes at fixed_offset 8
            // DateCreate: 8 bytes at fixed_offset 10
            // DateUpdate: 8 bytes at fixed_offset 18
            // Flags: 4 bytes at fixed_offset 26
            
            // Read fixed-length fields
            var fixedStart = colCountSize;
            var id = ReadInt32(rowData.Slice(fixedStart, 4));
            var tablePageNum = id & 0x00FFFFFF; // Lower 24 bits is table page
            
            var objectType = ReadInt16(rowData.Slice(fixedStart + 8, 2));
            
            // Flags is at fixed_offset 26 (after Id:4, ParentId:4, Type:2, DateCreate:8, DateUpdate:8)
            var flags = rowLength > fixedStart + 30 
                ? ReadInt32(rowData.Slice(fixedStart + 26, 4)) 
                : 0;
            
            // Name is variable column 0
            // varColOffsets[0] = start of var col 0
            // varColOffsets[1] = end of var col 0 (or start of var col 1)
            var nameStart = varColOffsets[0];
            var nameEnd = rowVarCols > 0 ? varColOffsets[1] : varColOffsets[0];
            var nameLen = nameEnd - nameStart;
            
            if (nameLen <= 0 || nameStart < colCountSize || nameEnd > rowLength)
            {
                return null;
            }
            
            var nameBytes = rowData.Slice(nameStart, nameLen);
            var name = Version == MdbFileVersion.Jet3
                ? System.Text.Encoding.Latin1.GetString(nameBytes).TrimEnd('\0')
                : System.Text.Encoding.Unicode.GetString(nameBytes).TrimEnd('\0');
            
            if (string.IsNullOrEmpty(name))
                return null;
            
            return new MdbCatalogEntry
            {
                Name = name,
                ObjectType = (MdbObjectType)(objectType & 0x7F),
                TablePage = tablePageNum,
                Flags = flags
            };
        }
        catch
        {
            return null;
        }
    }

    private static short ReadInt16(ReadOnlySpan<byte> data, int offset)
    {
        return BitConverter.ToInt16(data.Slice(offset, 2));
    }

    private static short ReadInt16(ReadOnlySpan<byte> data)
    {
        return BitConverter.ToInt16(data);
    }

    private static int ReadInt32(ReadOnlySpan<byte> data, int offset)
    {
        return BitConverter.ToInt32(data.Slice(offset, 4));
    }

    private static int ReadInt32(ReadOnlySpan<byte> data)
    {
        return BitConverter.ToInt32(data);
    }

    private static short ReadInt16(byte[] data, int offset)
    {
        return BitConverter.ToInt16(data, offset);
    }

    private static int ReadInt32(byte[] data, int offset)
    {
        return BitConverter.ToInt32(data, offset);
    }

    #region Table Reading

    /// <summary>
    /// Reads a table definition by name.
    /// </summary>
    /// <param name="tableName">The name of the table to read.</param>
    /// <returns>The table definition, or null if not found.</returns>
    public MdbTable? ReadTable(string tableName)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        // Find the table in the catalog
        var catalog = ReadCatalog();
        var entry = catalog.FirstOrDefault(e => 
            string.Equals(e.Name, tableName, StringComparison.OrdinalIgnoreCase) &&
            e.ObjectType == MdbObjectType.Table);

        if (entry == null)
            return null;

        return ReadTableFromPage(entry.TablePage, entry.Name);
    }

    /// <summary>
    /// Reads a table definition from a specific page.
    /// </summary>
    private MdbTable? ReadTableFromPage(int pageNum, string tableName)
    {
        if (pageNum <= 0)
            return null;

        var page = ReadPage(pageNum);

        // Verify this is a table definition page (type 0x02)
        if (page[0] != 0x02)
            return null;

        var table = new MdbTable
        {
            Name = tableName,
            TableDefPage = pageNum
        };

        // Read table metadata
        table.RowCount = ReadInt32(page, _format.TableNumRowsOffset);
        table.NumVarCols = ReadInt16(page, _format.TableNumVarColsOffset);
        var numCols = ReadInt16(page, _format.TableNumColsOffset);
        var numRealIdxs = ReadInt32(page, _format.TableNumRealIdxsOffset);
        table.FirstDataPage = ReadInt16(page, _format.TableFirstDataPageOffset);

        // Calculate where column definitions start
        var colsStart = _format.TableColsStartOffset + (numRealIdxs * _format.RealIdxEntrySize);

        // Read column definitions
        ReadColumns(page, table, numCols, colsStart);

        return table;
    }

    /// <summary>
    /// Reads column definitions from a table definition page.
    /// </summary>
    private void ReadColumns(byte[] page, MdbTable table, int numCols, int startOffset)
    {
        var columns = new List<MdbColumn>();
        var curPos = startOffset;

        // First pass: read column attributes
        for (int i = 0; i < numCols; i++)
        {
            if (curPos + _format.TableColEntrySize > page.Length)
                break;

            var col = ReadColumnEntry(page, curPos);
            columns.Add(col);
            curPos += _format.TableColEntrySize;
        }

        // Second pass: read column names
        for (int i = 0; i < columns.Count; i++)
        {
            if (curPos >= page.Length)
                break;

            var nameLen = _format.ColumnNameLengthSize == 1 
                ? page[curPos] 
                : ReadInt16(page, curPos);
            curPos += _format.ColumnNameLengthSize;

            if (curPos + nameLen > page.Length)
                break;

            var nameBytes = page.AsSpan(curPos, nameLen);
            columns[i].Name = Version == MdbFileVersion.Jet3
                ? System.Text.Encoding.Latin1.GetString(nameBytes)
                : System.Text.Encoding.Unicode.GetString(nameBytes);
            
            curPos += nameLen;
        }

        // Sort columns by column number and add to table
        foreach (var col in columns.OrderBy(c => c.ColumnNumber))
        {
            table.AddColumn(col);
        }

        table.NumFixedCols = columns.Count(c => c.IsFixed);
    }

    /// <summary>
    /// Reads a single column entry from the page.
    /// </summary>
    private MdbColumn ReadColumnEntry(byte[] page, int offset)
    {
        var col = new MdbColumn
        {
            ColumnType = (MdbColumnType)page[offset],
            ColumnNumber = page[offset + _format.ColumnNumOffset],
            VarColNum = ReadInt16(page, offset + _format.TableColOffsetVar),
            FixedOffset = ReadInt16(page, offset + _format.TableColOffsetFixed),
            IsFixed = (page[offset + _format.ColumnFlagsOffset] & 0x01) != 0
        };

        // Read size for non-boolean columns
        if (col.ColumnType != MdbColumnType.Boolean)
        {
            col.Size = ReadInt16(page, offset + _format.ColumnSizeOffset);
        }

        // Read precision and scale for numeric types
        if (col.ColumnType == MdbColumnType.Numeric || 
            col.ColumnType == MdbColumnType.Money ||
            col.ColumnType == MdbColumnType.Float ||
            col.ColumnType == MdbColumnType.Double)
        {
            col.Scale = page[offset + _format.ColumnScaleOffset];
            col.Precision = page[offset + _format.ColumnPrecisionOffset];
        }

        return col;
    }

    #endregion

    #region Row Reading

    /// <summary>
    /// Reads all rows from a table.
    /// </summary>
    /// <param name="table">The table to read rows from.</param>
    /// <returns>An enumerable of rows.</returns>
    public IEnumerable<MdbRow> ReadRows(MdbTable table)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        // Find all data pages for this table
        var dataPages = FindDataPagesForTable(table.TableDefPage);

        foreach (var pageNum in dataPages)
        {
            var page = ReadPage(pageNum);

            // Verify this is a data page (type 0x01)
            if (page[0] != 0x01)
                continue;

            var rowCount = ReadInt16(page, _format.RowCountOffset);

            for (int rowIndex = 0; rowIndex < rowCount; rowIndex++)
            {
                var row = ReadRowFromPage(page, rowIndex, table);
                if (row != null)
                    yield return row;
            }
        }
    }

    /// <summary>
    /// Reads a single row from a data page.
    /// </summary>
    private MdbRow? ReadRowFromPage(byte[] page, int rowIndex, MdbTable table)
    {
        // Row offset table starts at the fixed position after the page header
        var rowOffsetTableStart = Version == MdbFileVersion.Jet3 ? 10 : 14;
        var rowOffset = ReadInt16(page, rowOffsetTableStart + rowIndex * 2);

        // Handle deleted rows (0x4000 = delflag)
        if ((rowOffset & 0x4000) != 0)
            return null;

        // Handle lookup/overflow flag
        rowOffset &= 0x1FFF;

        if (rowOffset >= PageSize || rowOffset <= 0)
            return null;

        // Calculate row length
        int nextRowOffset;
        if (rowIndex == 0)
        {
            nextRowOffset = PageSize;
        }
        else
        {
            nextRowOffset = ReadInt16(page, rowOffsetTableStart + (rowIndex - 1) * 2) & 0x1FFF;
        }

        var rowLength = nextRowOffset - rowOffset;
        if (rowLength <= 0 || rowOffset + rowLength > PageSize)
            return null;

        try
        {
            return ParseRow(page.AsSpan(rowOffset, rowLength), table);
        }
        catch
        {
            return null; // Skip malformed rows
        }
    }

    /// <summary>
    /// Parses a row's data into column values.
    /// </summary>
    private MdbRow ParseRow(ReadOnlySpan<byte> rowData, MdbTable table)
    {
        var values = new object?[table.Columns.Count];
        var rowEnd = rowData.Length - 1;

        // Number of columns in this row
        var colCountSize = Version == MdbFileVersion.Jet3 ? 1 : 2;
        var rowCols = Version == MdbFileVersion.Jet3
            ? rowData[0]
            : ReadInt16(rowData, 0);

        // Calculate null mask
        var bitmaskSz = (rowCols + 7) / 8;
        var nullMask = rowData.Slice(rowEnd - bitmaskSz + 1, bitmaskSz);

        // Read variable column count
        int rowVarCols;
        if (Version == MdbFileVersion.Jet3)
            rowVarCols = rowData[rowEnd - bitmaskSz];
        else
            rowVarCols = ReadInt16(rowData, rowEnd - bitmaskSz - 1);

        // For JET3, calculate jump table size
        var numJumps = Version == MdbFileVersion.Jet3 ? (rowData.Length - 1) / 256 : 0;

        // Variable column offset table pointer
        int colPtr;
        if (Version == MdbFileVersion.Jet3)
        {
            colPtr = rowEnd - bitmaskSz - numJumps - 1;
            if (rowVarCols > 0 && (colPtr - colCountSize - rowVarCols) / 256 < numJumps)
                numJumps--;
            colPtr = rowEnd - bitmaskSz - numJumps - 1;
        }
        else
        {
            colPtr = rowEnd - bitmaskSz - 3;
        }

        // Read variable column offsets
        var varColOffsets = new int[Math.Max(rowVarCols + 1, 1)];
        var jumpsUsed = 0;

        for (int i = 0; i <= rowVarCols && i < varColOffsets.Length; i++)
        {
            if (Version == MdbFileVersion.Jet3)
            {
                while (jumpsUsed < numJumps &&
                       i == rowData[rowEnd - bitmaskSz - jumpsUsed - 1])
                {
                    jumpsUsed++;
                }
                var idx = colPtr - i;
                if (idx >= 0 && idx < rowData.Length)
                    varColOffsets[i] = rowData[idx] + (jumpsUsed * 256);
            }
            else
            {
                var idx = rowEnd - bitmaskSz - 3 - (i * 2);
                if (idx >= 0 && idx + 1 < rowData.Length)
                    varColOffsets[i] = ReadInt16(rowData, idx);
            }
        }

        // Read each column value
        for (int i = 0; i < table.Columns.Count; i++)
        {
            var col = (MdbColumn)table.Columns[i];

            // Check if column is null
            var byteNum = col.ColumnNumber / 8;
            var bitNum = col.ColumnNumber % 8;
            var isNull = byteNum < nullMask.Length && (nullMask[byteNum] & (1 << bitNum)) == 0;

            if (isNull)
            {
                values[i] = null;
                continue;
            }

            try
            {
                if (col.IsFixed)
                {
                    var offset = colCountSize + col.FixedOffset;
                    if (offset >= 0 && offset < rowData.Length)
                    {
                        values[i] = ReadColumnValue(rowData, offset, col);
                    }
                }
                else if (col.VarColNum < rowVarCols && col.VarColNum + 1 < varColOffsets.Length)
                {
                    var start = varColOffsets[col.VarColNum];
                    var end = varColOffsets[col.VarColNum + 1];
                    var len = end - start;

                    if (start >= 0 && start < rowData.Length && len > 0 && start + len <= rowData.Length)
                    {
                        values[i] = ReadColumnValue(rowData, start, col, len);
                    }
                }
            }
            catch
            {
                // Column parsing error - leave as null
                values[i] = null;
            }
        }

        return new MdbRow(values, table.Columns);
    }

    /// <summary>
    /// Reads a column value from row data.
    /// </summary>
    private object? ReadColumnValue(ReadOnlySpan<byte> rowData, int offset, MdbColumn col, int? length = null)
    {
        if (offset < 0 || offset >= rowData.Length)
            return null;

        return col.ColumnType switch
        {
            MdbColumnType.Boolean => rowData[offset] != 0,
            MdbColumnType.Byte => rowData[offset],
            MdbColumnType.Int => ReadInt16(rowData, offset),
            MdbColumnType.LongInt => ReadInt32(rowData, offset),
            MdbColumnType.Float => offset + 4 <= rowData.Length 
                ? BitConverter.ToSingle(rowData.Slice(offset, 4)) 
                : null,
            MdbColumnType.Double => offset + 8 <= rowData.Length 
                ? BitConverter.ToDouble(rowData.Slice(offset, 8)) 
                : null,
            MdbColumnType.DateTime => ReadDateTime(rowData, offset),
            MdbColumnType.Text => ReadText(rowData, offset, length ?? col.Size),
            MdbColumnType.Memo => ReadText(rowData, offset, length ?? 0),
            MdbColumnType.Money => ReadMoney(rowData, offset),
            MdbColumnType.Guid => offset + 16 <= rowData.Length 
                ? new Guid(rowData.Slice(offset, 16)) 
                : null,
            _ => null
        };
    }

    /// <summary>
    /// Reads a DateTime value from row data.
    /// </summary>
    private DateTime? ReadDateTime(ReadOnlySpan<byte> data, int offset)
    {
        if (offset + 8 > data.Length)
            return null;

        var value = BitConverter.ToDouble(data.Slice(offset, 8));
        if (value == 0)
            return null;

        // MDB dates are OLE Automation dates (days since December 30, 1899)
        try
        {
            return DateTime.FromOADate(value);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Reads a text value from row data.
    /// </summary>
    private string? ReadText(ReadOnlySpan<byte> data, int offset, int length)
    {
        if (offset < 0 || length <= 0 || offset + length > data.Length)
            return null;

        var textData = data.Slice(offset, length);

        // JET3 uses single-byte encoding, JET4+ uses Unicode
        var text = Version == MdbFileVersion.Jet3
            ? System.Text.Encoding.Latin1.GetString(textData)
            : System.Text.Encoding.Unicode.GetString(textData);

        return text.TrimEnd('\0');
    }

    /// <summary>
    /// Reads a Money (currency) value from row data.
    /// </summary>
    private decimal? ReadMoney(ReadOnlySpan<byte> data, int offset)
    {
        if (offset + 8 > data.Length)
            return null;

        var value = BitConverter.ToInt64(data.Slice(offset, 8));
        return value / 10000m; // Money is stored as fixed-point with 4 decimal places
    }

    #endregion

    #region Row Writing (JET3 only)

    /// <summary>
    /// Updates a row in a table with new values.
    /// </summary>
    /// <param name="table">The table containing the row.</param>
    /// <param name="rowIndex">Zero-based index of the row on its data page.</param>
    /// <param name="updates">Dictionary of column names to new values.</param>
    public void UpdateRow(MdbTable table, int rowIndex, Dictionary<string, object?> updates)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        
        if (!IsWritable)
            throw new InvalidOperationException("File is not open for writing. Use OpenForWriting() instead of Open().");

        if (Version != MdbFileVersion.Jet3)
            throw new NotSupportedException("Write support is only available for JET3 databases.");

        // Find the data page containing this row
        var dataPages = FindDataPagesForTable(table.TableDefPage);
        if (dataPages.Count == 0)
            throw new InvalidOperationException("No data pages found for table.");

        // For simplicity, we'll work with the first data page
        // A full implementation would track which page contains which row
        var pageNum = dataPages[0];
        var page = ReadPage(pageNum);

        // Read existing row data
        var rowOffsetTableStart = 10; // JET3
        var rowOffset = ReadInt16(page, rowOffsetTableStart + rowIndex * 2) & 0x1FFF;
        
        int nextRowOffset = rowIndex == 0 
            ? PageSize 
            : ReadInt16(page, rowOffsetTableStart + (rowIndex - 1) * 2) & 0x1FFF;
        
        var oldRowSize = nextRowOffset - rowOffset;
        if (oldRowSize <= 0)
            throw new InvalidOperationException("Invalid row data.");

        var oldRowData = page.AsSpan(rowOffset, oldRowSize).ToArray();

        // Parse existing row values
        var existingRow = ParseRow(oldRowData, table);
        
        // Apply updates to create new values array
        var newValues = new object?[table.Columns.Count];
        for (int i = 0; i < table.Columns.Count; i++)
        {
            var col = table.Columns[i];
            if (updates.TryGetValue(col.Name, out var newValue))
            {
                newValues[i] = newValue;
            }
            else
            {
                newValues[i] = existingRow.GetValue(i);
            }
        }

        // Pack the new row
        var newRowBuffer = PackRowJet3(table, newValues);
        var newRowSize = newRowBuffer.Length;

        // Check if there's enough space
        var freeSpace = GetPageFreeSpace(page);
        if (newRowSize > oldRowSize + freeSpace)
            throw new InvalidOperationException("Not enough space on page for updated row.");

        // Replace the row on the page
        ReplaceRowOnPage(page, pageNum, rowIndex, newRowBuffer);
    }

    /// <summary>
    /// Inserts a new row into a table.
    /// </summary>
    /// <param name="table">The table to insert into.</param>
    /// <param name="values">Dictionary of column names to values.</param>
    public void InsertRow(MdbTable table, Dictionary<string, object?> values)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        
        if (!IsWritable)
            throw new InvalidOperationException("File is not open for writing. Use OpenForWriting() instead of Open().");

        if (Version != MdbFileVersion.Jet3)
            throw new NotSupportedException("Write support is only available for JET3 databases.");

        // Build values array from dictionary
        var rowValues = new object?[table.Columns.Count];
        for (int i = 0; i < table.Columns.Count; i++)
        {
            var col = table.Columns[i];
            if (values.TryGetValue(col.Name, out var value))
            {
                rowValues[i] = value;
            }
            else
            {
                rowValues[i] = null; // Default to null
            }
        }

        // Pack the new row
        var newRowBuffer = PackRowJet3(table, rowValues);
        var newRowSize = newRowBuffer.Length;

        // Find a data page with enough space, or use the first one
        var dataPages = FindDataPagesForTable(table.TableDefPage);
        
        int targetPageNum;
        byte[] targetPage;
        
        if (dataPages.Count == 0)
        {
            throw new InvalidOperationException("No data pages found for table.");
        }

        // Try to find a page with enough space
        targetPageNum = -1;
        targetPage = null!;
        
        foreach (var pageNum in dataPages)
        {
            var page = ReadPage(pageNum);
            var freeSpace = GetPageFreeSpace(page);
            
            // Need space for the row + 2 bytes for the row offset entry
            if (freeSpace >= newRowSize + 2)
            {
                targetPageNum = pageNum;
                targetPage = page;
                break;
            }
        }

        if (targetPageNum == -1)
        {
            // Use first data page even if tight on space
            // A full implementation would allocate a new page
            targetPageNum = dataPages[0];
            targetPage = ReadPage(targetPageNum);
        }

        // Add the row to the page
        AddRowToPage(targetPage, targetPageNum, newRowBuffer, table.TableDefPage);
        
        // Update the table row count in the TDEF page
        UpdateTableRowCount(table.TableDefPage, 1);
    }

    /// <summary>
    /// Deletes a row from a table by marking it as deleted.
    /// </summary>
    /// <param name="table">The table containing the row.</param>
    /// <param name="rowIndex">The zero-based index of the row to delete.</param>
    public void DeleteRow(MdbTable table, int rowIndex)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        
        if (!IsWritable)
            throw new InvalidOperationException("File is not open for writing. Use OpenForWriting() instead of Open().");

        if (Version != MdbFileVersion.Jet3)
            throw new NotSupportedException("Write support is only available for JET3 databases.");

        // Find the page containing the row
        var dataPages = FindDataPagesForTable(table.TableDefPage);
        
        int currentRowIndex = 0;
        foreach (var pageNum in dataPages)
        {
            var page = ReadPage(pageNum);
            var rowCount = ReadInt16(page, _format.RowCountOffset);
            
            for (int i = 0; i < rowCount; i++)
            {
                var rowOffset = ReadInt16(page, _format.RowCountOffset + 2 + i * 2);
                
                // Skip already deleted rows (0x4000 flag)
                if ((rowOffset & 0x4000) != 0)
                    continue;
                
                if (currentRowIndex == rowIndex)
                {
                    // Found the row - mark it as deleted by setting 0x4000 flag
                    var newOffset = (short)(rowOffset | 0x4000);
                    BitConverter.TryWriteBytes(page.AsSpan(_format.RowCountOffset + 2 + i * 2, 2), newOffset);
                    
                    // Write the modified page back
                    WritePage(pageNum, page);
                    
                    // Update the table row count in the TDEF page
                    UpdateTableRowCount(table.TableDefPage, -1);
                    
                    return;
                }
                
                currentRowIndex++;
            }
        }
        
        throw new ArgumentOutOfRangeException(nameof(rowIndex), $"Row index {rowIndex} not found in table.");
    }

    /// <summary>
    /// Adds a new row to a data page.
    /// </summary>
    private void AddRowToPage(byte[] page, int pageNum, byte[] newRow, int tdefPage)
    {
        var rowCount = ReadInt16(page, _format.RowCountOffset);
        var newPage = new byte[PageSize];

        // Copy page header (type, unknown, free space placeholder, tdef pointer)
        newPage[0] = 0x01; // Data page type
        newPage[1] = 0x01; // Unknown
        // Free space at bytes 2-3, will be updated later
        BitConverter.TryWriteBytes(newPage.AsSpan(4, 4), tdefPage); // tdef_pg pointer
        BitConverter.TryWriteBytes(newPage.AsSpan(_format.RowCountOffset, 2), (short)(rowCount + 1));

        var pos = PageSize;

        // Copy existing rows
        for (int i = 0; i < rowCount; i++)
        {
            var rowOff = ReadInt16(page, _format.RowCountOffset + 2 + i * 2) & 0x1FFF;
            int nextOff = i == 0 
                ? PageSize 
                : ReadInt16(page, _format.RowCountOffset + 2 + (i - 1) * 2) & 0x1FFF;
            var rowLen = nextOff - rowOff;
            
            if (rowLen > 0)
            {
                pos -= rowLen;
                Array.Copy(page, rowOff, newPage, pos, rowLen);
                BitConverter.TryWriteBytes(newPage.AsSpan(_format.RowCountOffset + 2 + i * 2, 2), (short)pos);
            }
        }

        // Add new row at the end
        pos -= newRow.Length;
        Array.Copy(newRow, 0, newPage, pos, newRow.Length);
        BitConverter.TryWriteBytes(newPage.AsSpan(_format.RowCountOffset + 2 + rowCount * 2, 2), (short)pos);

        // Update free space
        var freeStart = _format.RowCountOffset + 2 + (rowCount + 1) * 2;
        var freeSpace = pos - freeStart;
        BitConverter.TryWriteBytes(newPage.AsSpan(2, 2), (short)freeSpace);

        // Write the page
        WritePage(pageNum, newPage);
    }

    /// <summary>
    /// Updates the row count in the table definition page.
    /// </summary>
    private void UpdateTableRowCount(int tdefPageNum, int delta)
    {
        var tdefPage = ReadPage(tdefPageNum);
        
        // Read current row count
        var currentCount = ReadInt32(tdefPage, _format.TableNumRowsOffset);
        var newCount = currentCount + delta;
        
        // Update the count
        BitConverter.TryWriteBytes(tdefPage.AsSpan(_format.TableNumRowsOffset, 4), newCount);
        
        // Write the page back
        WritePage(tdefPageNum, tdefPage);
    }

    /// <summary>
    /// Gets the free space on a data page.
    /// </summary>
    private int GetPageFreeSpace(byte[] page)
    {
        var rowCount = ReadInt16(page, _format.RowCountOffset);
        var freeStart = _format.RowCountOffset + 2 + (rowCount * 2);
        var freeEnd = rowCount > 0 
            ? ReadInt16(page, _format.RowCountOffset + 2 + (rowCount - 1) * 2) & 0x1FFF
            : PageSize;
        return freeEnd - freeStart;
    }

    /// <summary>
    /// Packs values into a JET3 row buffer.
    /// </summary>
    private byte[] PackRowJet3(MdbTable table, object?[] values)
    {
        var buffer = new byte[PageSize]; // Max row size
        var pos = 0;

        var numCols = table.Columns.Count;
        buffer[pos++] = (byte)numCols;

        // Fixed length columns
        var fixedCols = table.Columns.Cast<MdbColumn>().Where(c => c.IsFixed).OrderBy(c => c.FixedOffset).ToList();
        var varCols = table.Columns.Cast<MdbColumn>().Where(c => !c.IsFixed).OrderBy(c => c.VarColNum).ToList();

        foreach (var col in fixedCols)
        {
            var colIndex = table.Columns.ToList().FindIndex(c => c.Name == col.Name);
            var value = values[colIndex];
            var size = WriteColumnValue(buffer, pos, col, value);
            pos += size;
        }

        // Variable length columns
        var varOffsets = new List<int>();
        foreach (var col in varCols)
        {
            varOffsets.Add(pos);
            var colIndex = table.Columns.ToList().FindIndex(c => c.Name == col.Name);
            var value = values[colIndex];
            var size = WriteColumnValue(buffer, pos, col, value);
            pos += size;
        }

        // EOD
        buffer[pos++] = (byte)(pos & 0xFF);

        // Variable column offsets (in reverse order)
        for (int i = varCols.Count - 1; i >= 0; i--)
        {
            buffer[pos++] = (byte)(varOffsets[i] & 0xFF);
        }

        // Number of variable columns
        buffer[pos++] = (byte)varCols.Count;

        // Null mask
        var nullMaskSize = (numCols + 7) / 8;
        for (int i = 0; i < nullMaskSize; i++)
        {
            byte mask = 0xFF; // All non-null by default
            for (int bit = 0; bit < 8; bit++)
            {
                var colNum = i * 8 + bit;
                if (colNum < numCols && values[colNum] == null)
                {
                    mask &= (byte)~(1 << bit);
                }
            }
            buffer[pos++] = mask;
        }

        // Return just the used portion
        var result = new byte[pos];
        Array.Copy(buffer, result, pos);
        return result;
    }

    /// <summary>
    /// Writes a column value to a buffer.
    /// </summary>
    private int WriteColumnValue(byte[] buffer, int offset, MdbColumn col, object? value)
    {
        if (value == null)
        {
            // For fixed columns, write zeros
            if (col.IsFixed)
            {
                Array.Clear(buffer, offset, col.Size);
                return col.Size;
            }
            return 0;
        }

        switch (col.ColumnType)
        {
            case MdbColumnType.Boolean:
                buffer[offset] = Convert.ToBoolean(value) ? (byte)1 : (byte)0;
                return 1;

            case MdbColumnType.Byte:
                buffer[offset] = Convert.ToByte(value);
                return 1;

            case MdbColumnType.Int:
                var shortVal = Convert.ToInt16(value);
                BitConverter.TryWriteBytes(buffer.AsSpan(offset, 2), shortVal);
                return 2;

            case MdbColumnType.LongInt:
                var intVal = Convert.ToInt32(value);
                BitConverter.TryWriteBytes(buffer.AsSpan(offset, 4), intVal);
                return 4;

            case MdbColumnType.Float:
                var floatVal = Convert.ToSingle(value);
                BitConverter.TryWriteBytes(buffer.AsSpan(offset, 4), floatVal);
                return 4;

            case MdbColumnType.Double:
                var doubleVal = Convert.ToDouble(value);
                BitConverter.TryWriteBytes(buffer.AsSpan(offset, 8), doubleVal);
                return 8;

            case MdbColumnType.DateTime:
                var dateVal = Convert.ToDateTime(value);
                var oaDate = dateVal.ToOADate();
                BitConverter.TryWriteBytes(buffer.AsSpan(offset, 8), oaDate);
                return 8;

            case MdbColumnType.Text:
                var textBytes = System.Text.Encoding.Latin1.GetBytes(value.ToString() ?? "");
                var textLen = Math.Min(textBytes.Length, col.Size);
                Array.Copy(textBytes, 0, buffer, offset, textLen);
                // Pad with spaces if needed for fixed columns
                if (col.IsFixed)
                {
                    for (int i = textLen; i < col.Size; i++)
                        buffer[offset + i] = 0x20; // Space padding
                    return col.Size;
                }
                return textLen;

            case MdbColumnType.Money:
                var moneyVal = Convert.ToDecimal(value);
                var moneyLong = (long)(moneyVal * 10000);
                BitConverter.TryWriteBytes(buffer.AsSpan(offset, 8), moneyLong);
                return 8;

            default:
                if (col.IsFixed)
                {
                    Array.Clear(buffer, offset, col.Size);
                    return col.Size;
                }
                return 0;
        }
    }

    /// <summary>
    /// Replaces a row on a data page and writes the page back.
    /// </summary>
    private void ReplaceRowOnPage(byte[] page, int pageNum, int rowIndex, byte[] newRow)
    {
        var rowCount = ReadInt16(page, _format.RowCountOffset);
        var newPage = new byte[PageSize];

        // Copy page header
        Array.Copy(page, 0, newPage, 0, _format.RowCountOffset + 2);
        
        // Set row count
        BitConverter.TryWriteBytes(newPage.AsSpan(_format.RowCountOffset, 2), (short)rowCount);

        var pos = PageSize;

        // Copy rows, replacing the target row
        for (int i = 0; i < rowCount; i++)
        {
            byte[] rowData;
            if (i == rowIndex)
            {
                rowData = newRow;
            }
            else
            {
                var rowOff = ReadInt16(page, _format.RowCountOffset + 2 + i * 2) & 0x1FFF;
                int nextOff = i == 0 
                    ? PageSize 
                    : ReadInt16(page, _format.RowCountOffset + 2 + (i - 1) * 2) & 0x1FFF;
                var rowLen = nextOff - rowOff;
                rowData = new byte[rowLen];
                Array.Copy(page, rowOff, rowData, 0, rowLen);
            }

            pos -= rowData.Length;
            Array.Copy(rowData, 0, newPage, pos, rowData.Length);
            
            // Update row offset
            BitConverter.TryWriteBytes(newPage.AsSpan(_format.RowCountOffset + 2 + i * 2, 2), (short)pos);
        }

        // Update free space
        var freeSpace = pos - (_format.RowCountOffset + 2 + rowCount * 2);
        BitConverter.TryWriteBytes(newPage.AsSpan(2, 2), (short)freeSpace);

        // Write the page back to the file
        WritePage(pageNum, newPage);
    }

    /// <summary>
    /// Writes a page to the database file.
    /// </summary>
    private void WritePage(int pageNumber, byte[] pageData)
    {
        if (!IsWritable)
            throw new InvalidOperationException("File is not open for writing.");

        var offset = (long)pageNumber * PageSize;
        _stream.Seek(offset, SeekOrigin.Begin);
        _stream.Write(pageData, 0, PageSize);
        _stream.Flush();
    }

    #endregion

    public void Dispose()
    {
        if (_disposed) return;
        
        _stream.Dispose();
        _disposed = true;
    }
}
