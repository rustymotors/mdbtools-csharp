namespace MdbTools.Core.Models;

/// <summary>
/// Represents a relationship (foreign key) between two tables.
/// </summary>
public class MdbRelationship
{
    /// <summary>Gets or sets the name of the relationship.</summary>
    public string Name { get; set; } = string.Empty;
    
    /// <summary>Gets or sets the child (foreign key) table name.</summary>
    public string ChildTable { get; set; } = string.Empty;
    
    /// <summary>Gets or sets the child (foreign key) column name.</summary>
    public string ChildColumn { get; set; } = string.Empty;
    
    /// <summary>Gets or sets the parent (primary key) table name.</summary>
    public string ParentTable { get; set; } = string.Empty;
    
    /// <summary>Gets or sets the parent (primary key) column name.</summary>
    public string ParentColumn { get; set; } = string.Empty;
    
    /// <summary>Gets or sets the relationship flags.</summary>
    public int Flags { get; set; }
    
    /// <summary>Gets or sets the column count (for multi-column relationships).</summary>
    public int ColumnCount { get; set; }
    
    /// <summary>Gets or sets the column index within multi-column relationships.</summary>
    public int ColumnIndex { get; set; }

    public override string ToString() => 
        $"{ChildTable}.{ChildColumn} -> {ParentTable}.{ParentColumn}";
}
