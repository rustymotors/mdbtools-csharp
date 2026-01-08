using MdbTools.Core.Interfaces;

namespace MdbTools.Core.Models;

/// <summary>
/// Represents a single row of data from an MDB table.
/// </summary>
public class MdbRow : IMdbRow
{
    private readonly object?[] _values;
    private readonly Dictionary<string, int> _columnNameToIndex;

    /// <summary>
    /// Creates a new MdbRow with the specified values.
    /// </summary>
    public MdbRow(object?[] values, IReadOnlyList<IMdbColumn> columns)
    {
        _values = values;
        _columnNameToIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        
        for (int i = 0; i < columns.Count; i++)
        {
            if (!string.IsNullOrEmpty(columns[i].Name))
            {
                _columnNameToIndex[columns[i].Name] = i;
            }
        }
    }

    /// <summary>
    /// Gets the values for all columns.
    /// </summary>
    public IReadOnlyList<object?> Values => _values;

    /// <inheritdoc />
    public object? this[int columnIndex] => GetValue(columnIndex);

    /// <inheritdoc />
    public object? this[string columnName] => GetValue(columnName);

    /// <inheritdoc />
    public int ColumnCount => _values.Length;

    /// <inheritdoc />
    public bool IsNull(int columnIndex)
    {
        if (columnIndex < 0 || columnIndex >= _values.Length)
            throw new ArgumentOutOfRangeException(nameof(columnIndex));
        return _values[columnIndex] == null;
    }

    /// <inheritdoc />
    public bool IsNull(string columnName)
    {
        return GetValue(columnName) == null;
    }

    /// <inheritdoc />
    public T? GetValue<T>(int columnIndex)
    {
        var value = GetValue(columnIndex);
        if (value == null)
            return default;
        return (T)Convert.ChangeType(value, typeof(T));
    }

    /// <inheritdoc />
    public T? GetValue<T>(string columnName)
    {
        var value = GetValue(columnName);
        if (value == null)
            return default;
        return (T)Convert.ChangeType(value, typeof(T));
    }

    /// <summary>
    /// Gets the value for the specified column name.
    /// </summary>
    public object? GetValue(string columnName)
    {
        if (_columnNameToIndex.TryGetValue(columnName, out var index))
        {
            return _values[index];
        }
        throw new ArgumentException($"Column '{columnName}' not found", nameof(columnName));
    }

    /// <summary>
    /// Gets the value at the specified column index.
    /// </summary>
    public object? GetValue(int columnIndex)
    {
        if (columnIndex < 0 || columnIndex >= _values.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(columnIndex));
        }
        return _values[columnIndex];
    }
}
