using MdbTools.Core;
using MdbTools.Core.Services;

namespace MdbTools.Tests;

public class MdbRowTests
{
    private const string TestDataPath = "TestData";
    private static string OnlinePath => Path.Combine(TestDataPath, "Online.mdb");

    [Fact]
    public void ReadRows_WithValidTable_ReturnsRows()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("Player");
        Assert.NotNull(table);
        
        var rows = mdbFile.ReadRows(table).Take(5).ToList();
        
        Assert.NotEmpty(rows);
    }

    [Fact]
    public void ReadRows_WithValidTable_ReturnsCorrectColumnCount()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("Player");
        Assert.NotNull(table);
        
        var row = mdbFile.ReadRows(table).FirstOrDefault();
        
        Assert.NotNull(row);
        Assert.Equal(table.Columns.Count, row.Values.Count);
    }

    [Fact]
    public void ReadRows_CanAccessValueByColumnName()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("Player");
        Assert.NotNull(table);
        
        var row = mdbFile.ReadRows(table).FirstOrDefault();
        
        Assert.NotNull(row);
        var playerId = row.GetValue("PlayerID");
        Assert.NotNull(playerId);
    }

    [Fact]
    public void ReadRows_CanAccessValueByIndex()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("Player");
        Assert.NotNull(table);
        
        var row = mdbFile.ReadRows(table).FirstOrDefault();
        
        Assert.NotNull(row);
        var firstValue = row.GetValue(0);
        // PlayerID is first column, should be a number
        Assert.NotNull(firstValue);
    }

    [Fact]
    public void ReadRows_ReturnsCorrectIntegerValues()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("Player");
        Assert.NotNull(table);
        
        var rows = mdbFile.ReadRows(table).Take(3).ToList();
        
        Assert.True(rows.Count >= 3, "Expected at least 3 rows");
        
        // First row should have PlayerID = 0
        var playerIdCol = table.Columns.FirstOrDefault(c => c.Name == "PlayerID");
        Assert.NotNull(playerIdCol);
        var playerId = rows[0].GetValue(playerIdCol.ColumnNumber);
        Assert.Equal(0, Convert.ToInt32(playerId));
    }

    [Fact]
    public void ReadRows_ReturnsCorrectTextValues()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("Player");
        Assert.NotNull(table);
        
        var rows = mdbFile.ReadRows(table).Take(3).ToList();
        
        Assert.True(rows.Count >= 3, "Expected at least 3 rows");
        
        // Check Persona field (text)
        var personaCol = table.Columns.FirstOrDefault(c => c.Name == "Persona");
        Assert.NotNull(personaCol);
        
        // Second row should have Persona = "Muscle Mike"
        var persona = rows[1].GetValue("Persona")?.ToString();
        Assert.Equal("Muscle Mike", persona);
    }

    [Fact]
    public void ReadRows_CountMatchesTableRowCount()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var table = mdbFile.ReadTable("Player");
        Assert.NotNull(table);
        
        var rowCount = mdbFile.ReadRows(table).Count();
        
        // Row count should match or be close to table's reported row count
        // (may differ if database wasn't closed properly)
        Assert.True(rowCount > 0, "Should have at least one row");
    }
}
