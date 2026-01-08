namespace MdbTools.Core.Interfaces;

/// <summary>
/// Represents an open MDB/ACCDB database file.
/// </summary>
public interface IMdbDatabase : IDisposable
{
    /// <summary>Gets the file path of the database.</summary>
    string FilePath { get; }
    
    /// <summary>Gets the database file version.</summary>
    MdbFileVersion Version { get; }
    
    /// <summary>Gets the page size in bytes (2048 for JET3, 4096 for JET4+).</summary>
    int PageSize { get; }
    
    /// <summary>Gets all table names in the database.</summary>
    IReadOnlyList<string> TableNames { get; }
    
    /// <summary>Gets a table by name.</summary>
    IMdbTable GetTable(string tableName);
    
    /// <summary>Gets all tables in the database.</summary>
    IEnumerable<IMdbTable> GetTables();
}
