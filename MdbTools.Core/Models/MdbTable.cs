using MdbTools.Core.Interfaces;

namespace MdbTools.Core.Models;

/// <summary>
/// Represents a table definition in an MDB database.
/// </summary>
public class MdbTable : IMdbTable
{
    /// <inheritdoc />
    public string Name { get; set; } = string.Empty;

    /// <inheritdoc />
    public int RowCount { get; set; }

    /// <inheritdoc />
    public IReadOnlyList<IMdbColumn> Columns => _columns;
    private readonly List<MdbColumn> _columns = new();

    /// <inheritdoc />
    public IReadOnlyList<IMdbIndex> Indices => _indices;
    private readonly List<IMdbIndex> _indices = new();

    /// <inheritdoc />
    public int FirstDataPage { get; set; }

    /// <summary>
    /// Gets or sets the table definition page number.
    /// </summary>
    public int TableDefPage { get; set; }

    /// <summary>
    /// Gets or sets the number of variable-length columns.
    /// </summary>
    public int NumVarCols { get; set; }

    /// <summary>
    /// Gets or sets the number of fixed-length columns.
    /// </summary>
    public int NumFixedCols { get; set; }

    /// <summary>
    /// Gets or sets the total fixed column size.
    /// </summary>
    public int FixedColsSize { get; set; }

    /// <summary>
    /// Adds a column to this table.
    /// </summary>
    public void AddColumn(MdbColumn column) => _columns.Add(column);

    /// <inheritdoc />
    public IEnumerable<IMdbRow> ReadRows()
    {
        // To be implemented when we add row reading support
        throw new NotImplementedException("Row reading not yet implemented");
    }

    public override string ToString() => $"{Name} ({Columns.Count} columns, {RowCount} rows)";
}
