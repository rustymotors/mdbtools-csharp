namespace MdbTools.Core.Interfaces;

/// <summary>
/// Represents a table in an MDB database.
/// </summary>
public interface IMdbTable
{
    /// <summary>Gets the table name.</summary>
    string Name { get; }
    
    /// <summary>Gets the number of rows in the table.</summary>
    int RowCount { get; }
    
    /// <summary>Gets the columns defined in this table.</summary>
    IReadOnlyList<IMdbColumn> Columns { get; }
    
    /// <summary>Gets the indices defined on this table.</summary>
    IReadOnlyList<IMdbIndex> Indices { get; }
    
    /// <summary>Gets the first data page number.</summary>
    int FirstDataPage { get; }
    
    /// <summary>Reads all rows from the table.</summary>
    IEnumerable<IMdbRow> ReadRows();
}
