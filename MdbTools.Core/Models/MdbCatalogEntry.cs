namespace MdbTools.Core.Models;

/// <summary>
/// Represents an entry from the MSysObjects system catalog.
/// </summary>
public sealed class MdbCatalogEntry
{
    /// <summary>Gets the object name.</summary>
    public required string Name { get; init; }
    
    /// <summary>Gets the object type.</summary>
    public required MdbObjectType ObjectType { get; init; }
    
    /// <summary>Gets the page number where the object definition starts.</summary>
    public required int TablePage { get; init; }
    
    /// <summary>Gets the object flags.</summary>
    public required int Flags { get; init; }
    
    /// <summary>Gets whether this is a system object.</summary>
    public bool IsSystem => (Flags & 0x80000002) != 0;
}
