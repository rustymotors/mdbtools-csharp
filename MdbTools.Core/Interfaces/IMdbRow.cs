namespace MdbTools.Core.Interfaces;

/// <summary>
/// Represents a single row of data from an MDB table.
/// </summary>
public interface IMdbRow
{
    /// <summary>Gets the value at the specified column index.</summary>
    object? this[int columnIndex] { get; }
    
    /// <summary>Gets the value for the specified column name.</summary>
    object? this[string columnName] { get; }
    
    /// <summary>Gets the number of columns in this row.</summary>
    int ColumnCount { get; }
    
    /// <summary>Gets whether the value at the specified column index is null.</summary>
    bool IsNull(int columnIndex);
    
    /// <summary>Gets whether the value for the specified column name is null.</summary>
    bool IsNull(string columnName);
    
    /// <summary>Gets the value at the specified column index as the specified type.</summary>
    T? GetValue<T>(int columnIndex);
    
    /// <summary>Gets the value for the specified column name as the specified type.</summary>
    T? GetValue<T>(string columnName);
}
