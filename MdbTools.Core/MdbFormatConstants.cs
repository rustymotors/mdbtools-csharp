namespace MdbTools.Core;

/// <summary>
/// Format-specific constants for different JET versions.
/// </summary>
public sealed class MdbFormatConstants
{
    /// <summary>Constants for JET3 (Access 97).</summary>
    public static readonly MdbFormatConstants Jet3 = new()
    {
        PageSize = 2048,
        RowCountOffset = 0x08,
        TableNumRowsOffset = 12,
        TableNumVarColsOffset = 23, // tab_num_cols_offset - 2
        TableNumColsOffset = 25,
        TableNumIdxsOffset = 27,
        TableNumRealIdxsOffset = 31,
        TableUsageMapOffset = 35,
        TableFirstDataPageOffset = 36,
        TableColsStartOffset = 43,
        RealIdxEntrySize = 8,
        ColumnScaleOffset = 9,
        ColumnPrecisionOffset = 10,
        ColumnFlagsOffset = 13,
        ColumnSizeOffset = 16,
        ColumnNumOffset = 1,
        TableColEntrySize = 18,
        TableFreeMapOffset = 39,
        TableColOffsetVar = 3,
        TableColOffsetFixed = 14,
        TableRowColNumOffset = 5,
        ColumnNameLengthSize = 1
    };

    /// <summary>Constants for JET4 and later (Access 2000+).</summary>
    public static readonly MdbFormatConstants Jet4 = new()
    {
        PageSize = 4096,
        RowCountOffset = 0x0C,
        TableNumRowsOffset = 16,
        TableNumVarColsOffset = 43, // tab_num_cols_offset - 2
        TableNumColsOffset = 45,
        TableNumIdxsOffset = 47,
        TableNumRealIdxsOffset = 51,
        TableUsageMapOffset = 55,
        TableFirstDataPageOffset = 56,
        TableColsStartOffset = 63,
        RealIdxEntrySize = 12,
        ColumnScaleOffset = 11,
        ColumnPrecisionOffset = 12,
        ColumnFlagsOffset = 15,
        ColumnSizeOffset = 23,
        ColumnNumOffset = 5,
        TableColEntrySize = 25,
        TableFreeMapOffset = 59,
        TableColOffsetVar = 7,
        TableColOffsetFixed = 21,
        TableRowColNumOffset = 9,
        ColumnNameLengthSize = 2
    };

    public int PageSize { get; private init; }
    public int RowCountOffset { get; private init; }
    public int TableNumRowsOffset { get; private init; }
    public int TableNumVarColsOffset { get; private init; }
    public int TableNumColsOffset { get; private init; }
    public int TableNumIdxsOffset { get; private init; }
    public int TableNumRealIdxsOffset { get; private init; }
    public int TableUsageMapOffset { get; private init; }
    public int TableFirstDataPageOffset { get; private init; }
    public int TableColsStartOffset { get; private init; }
    public int RealIdxEntrySize { get; private init; }
    public int ColumnScaleOffset { get; private init; }
    public int ColumnPrecisionOffset { get; private init; }
    public int ColumnFlagsOffset { get; private init; }
    public int ColumnSizeOffset { get; private init; }
    public int ColumnNumOffset { get; private init; }
    public int TableColEntrySize { get; private init; }
    public int TableFreeMapOffset { get; private init; }
    public int TableColOffsetVar { get; private init; }
    public int TableColOffsetFixed { get; private init; }
    public int TableRowColNumOffset { get; private init; }
    public int ColumnNameLengthSize { get; private init; }

    private MdbFormatConstants() { }

    /// <summary>
    /// Gets the format constants for the specified file version.
    /// </summary>
    public static MdbFormatConstants ForVersion(MdbFileVersion version)
    {
        return version == MdbFileVersion.Jet3 ? Jet3 : Jet4;
    }
}
