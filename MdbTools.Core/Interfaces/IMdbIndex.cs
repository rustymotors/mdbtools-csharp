namespace MdbTools.Core.Interfaces;

/// <summary>
/// Represents an index definition in an MDB table.
/// </summary>
public interface IMdbIndex
{
    /// <summary>Gets the index name.</summary>
    string Name { get; }
    
    /// <summary>Gets the index number.</summary>
    int IndexNumber { get; }
    
    /// <summary>Gets the columns that make up this index.</summary>
    IReadOnlyList<IMdbColumn> Columns { get; }
    
    /// <summary>Gets whether this is the primary key index.</summary>
    bool IsPrimary { get; }
    
    /// <summary>Gets whether this index enforces uniqueness.</summary>
    bool IsUnique { get; }
    
    /// <summary>Gets whether null values are ignored in this index.</summary>
    bool IgnoreNulls { get; }
}
