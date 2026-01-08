namespace MdbTools.Core.Interfaces;

/// <summary>
/// Represents a column definition in an MDB table.
/// </summary>
public interface IMdbColumn
{
    /// <summary>Gets the column name.</summary>
    string Name { get; }
    
    /// <summary>Gets the column data type.</summary>
    MdbColumnType ColumnType { get; }
    
    /// <summary>Gets the column number (0-based index).</summary>
    int ColumnNumber { get; }
    
    /// <summary>Gets the column size in bytes.</summary>
    int Size { get; }
    
    /// <summary>Gets whether the column is fixed-length.</summary>
    bool IsFixed { get; }
    
    /// <summary>Gets whether the column allows null values.</summary>
    bool IsNullable { get; }
    
    /// <summary>Gets the precision for numeric types.</summary>
    int Precision { get; }
    
    /// <summary>Gets the scale for numeric types.</summary>
    int Scale { get; }
}
