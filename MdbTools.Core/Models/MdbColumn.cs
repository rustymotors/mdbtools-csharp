using MdbTools.Core.Interfaces;

namespace MdbTools.Core.Models;

/// <summary>
/// Represents a column definition in an MDB table.
/// </summary>
public class MdbColumn : IMdbColumn
{
    /// <inheritdoc />
    public string Name { get; set; } = string.Empty;

    /// <inheritdoc />
    public MdbColumnType ColumnType { get; set; }

    /// <inheritdoc />
    public int ColumnNumber { get; set; }

    /// <inheritdoc />
    public int Size { get; set; }

    /// <inheritdoc />
    public bool IsFixed { get; set; }

    /// <inheritdoc />
    public bool IsNullable { get; set; }

    /// <inheritdoc />
    public int Precision { get; set; }

    /// <inheritdoc />
    public int Scale { get; set; }

    /// <summary>
    /// Gets or sets the fixed offset for fixed-length columns.
    /// </summary>
    public int FixedOffset { get; set; }

    /// <summary>
    /// Gets or sets the variable column number for variable-length columns.
    /// </summary>
    public int VarColNum { get; set; }

    public override string ToString() => $"{Name} ({ColumnType}, Size={Size})";
}
