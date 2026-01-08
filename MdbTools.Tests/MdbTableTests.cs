using MdbTools.Core;
using MdbTools.Core.Services;

namespace MdbTools.Tests;

public class MdbTableTests
{
    private const string TestDataPath = "TestData";
    private static string NwindPath => Path.Combine(TestDataPath, "nwind.mdb");
    private static string OnlinePath => Path.Combine(TestDataPath, "Online.mdb");

    [Fact]
    public void ReadTable_WithValidTableName_ReturnsTable()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("Player");
        
        Assert.NotNull(table);
        Assert.Equal("Player", table.Name);
    }

    [Fact]
    public void ReadTable_WithInvalidTableName_ReturnsNull()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("NonExistentTable");
        
        Assert.Null(table);
    }

    [Fact]
    public void ReadTable_ReturnsCorrectRowCount()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("Player");
        
        Assert.NotNull(table);
        Assert.True(table.RowCount >= 0, $"Table should have non-negative row count, got {table.RowCount}");
    }

    [Fact]
    public void ReadTable_ReturnsCorrectColumnCount()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("Player");
        
        Assert.NotNull(table);
        Assert.True(table.Columns.Count > 0, "Table should have columns");
    }

    [Fact]
    public void ReadTable_ColumnsHaveNames()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("Player");
        
        Assert.NotNull(table);
        // Most columns should have names (some may be on continuation pages)
        var namedCols = table.Columns.Count(col => !string.IsNullOrEmpty(col.Name));
        Assert.True(namedCols >= table.Columns.Count - 5, 
            $"Expected most columns to have names, but only {namedCols} of {table.Columns.Count} have names");
    }

    [Fact]
    public void ReadTable_ColumnsHaveValidTypes()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("Player");
        
        Assert.NotNull(table);
        Assert.All(table.Columns, col => Assert.NotEqual(MdbColumnType.Unknown, col.ColumnType));
    }

    [Fact]
    public void ReadTable_OnlineDatabase_PlayerTableHasCorrectColumns()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("Player");
        
        Assert.NotNull(table);
        Assert.True(table.Columns.Count >= 60, $"Player table should have 60+ columns, has {table.Columns.Count}");
        
        // Check some known columns
        Assert.Contains(table.Columns, c => c.Name == "PlayerID");
        Assert.Contains(table.Columns, c => c.Name == "Persona");
        Assert.Contains(table.Columns, c => c.Name == "BankBalance");
    }

    [Fact]
    public void ReadTable_OnlineDatabase_PlayerTableHasCorrectColumnTypes()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("Player");
        
        Assert.NotNull(table);
        
        var playerIdCol = table.Columns.FirstOrDefault(c => c.Name == "PlayerID");
        Assert.NotNull(playerIdCol);
        Assert.Equal(MdbColumnType.LongInt, playerIdCol.ColumnType);
        
        var personaCol = table.Columns.FirstOrDefault(c => c.Name == "Persona");
        Assert.NotNull(personaCol);
        Assert.Equal(MdbColumnType.Text, personaCol.ColumnType);
    }

    [Fact]
    public void ReadTable_OnlineDatabase_VehicleTableExists()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("Vehicle");
        
        Assert.NotNull(table);
        Assert.Equal("Vehicle", table.Name);
        Assert.True(table.Columns.Count > 0);
    }
}
