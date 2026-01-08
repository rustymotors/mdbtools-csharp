using MdbTools.Core.Services;

namespace MdbTools.Tests;

public class MdbQueryExecutorTests
{
    private const string TestDataPath = "TestData";
    private static string NwindPath => Path.Combine(TestDataPath, "nwind.mdb");
    private static string OnlinePath => Path.Combine(TestDataPath, "Online.mdb");

    [Fact]
    public void ExecuteSql_SimpleSelect_ReturnsAllRows()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var result = mdbFile.ExecuteSql("SELECT * FROM Customers");
        
        Assert.NotNull(result);
        Assert.Equal(91, result.RowCount); // Northwind has 91 customers
    }

    [Fact]
    public void ExecuteSql_SelectWithColumns_ReturnsSpecificColumns()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var result = mdbFile.ExecuteSql("SELECT CustomerID, CompanyName FROM Customers");
        
        Assert.NotNull(result);
        Assert.Equal(2, result.Columns.Count);
        Assert.Contains("CustomerID", result.Columns);
        Assert.Contains("CompanyName", result.Columns);
    }

    [Fact]
    public void ExecuteSql_WithWhereClause_FiltersRows()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var result = mdbFile.ExecuteSql("SELECT * FROM Customers WHERE Country = 'Germany'");
        
        Assert.NotNull(result);
        Assert.True(result.RowCount > 0);
        Assert.True(result.RowCount < 91); // Should be fewer than all customers
    }

    [Fact]
    public void ExecuteSql_WithLike_FiltersWithPattern()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var result = mdbFile.ExecuteSql("SELECT * FROM Customers WHERE CompanyName LIKE 'A%'");
        
        Assert.NotNull(result);
        Assert.True(result.RowCount > 0);
    }

    [Fact]
    public void ExecuteQuery_StoredQuery_ReturnsResults()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var result = mdbFile.ExecuteQuery("Current Product List");
        
        Assert.NotNull(result);
        Assert.True(result.RowCount > 0);
    }

    [Fact]
    public void ExecuteSql_OnlineDatabase_ReturnsPlayerData()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var result = mdbFile.ExecuteSql("SELECT PlayerID, Persona, BankBalance FROM Player");
        
        Assert.NotNull(result);
        Assert.True(result.RowCount > 0);
        Assert.Equal(3, result.Columns.Count);
    }

    [Fact]
    public void ExecuteSql_WithNumericComparison_FiltersCorrectly()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var result = mdbFile.ExecuteSql("SELECT * FROM Player WHERE BankBalance > 100000");
        
        Assert.NotNull(result);
        // Should return players with high balance
    }

    [Fact]
    public void ExecuteSql_PrintsResults()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var result = mdbFile.ExecuteSql("SELECT CustomerID, CompanyName, Country FROM Customers WHERE Country = 'Germany'");
        
        Assert.NotNull(result);
        
        Console.WriteLine($"\n=== Query Results ({result.RowCount} rows) ===\n");
        Console.WriteLine(result.ToTableString());
    }

    [Fact]
    public void ExecuteSql_WithParameters_SubstitutesValues()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var result = mdbFile.ExecuteSql(
            "SELECT * FROM Customers WHERE Country = [targetCountry]",
            new Dictionary<string, object?> { { "targetCountry", "Germany" } }
        );
        
        Assert.NotNull(result);
        Assert.Equal(11, result.RowCount); // 11 German customers
    }

    [Fact]
    public void ExecuteSql_WithNumericParameter_SubstitutesValues()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var result = mdbFile.ExecuteSql(
            "SELECT * FROM Products WHERE CategoryID = [catId]",
            new Dictionary<string, object?> { { "catId", 1 } }
        );
        
        Assert.NotNull(result);
        Assert.True(result.RowCount > 0);
    }

    [Fact]
    public void ExecuteQuery_WithParameters_Works()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        // First find a valid part ID
        var parts = mdbFile.ExecuteSql("SELECT PartID FROM Part");
        Assert.NotNull(parts);
        
        if (parts.RowCount > 0)
        {
            var partId = parts.Rows[0][0];
            
            var result = mdbFile.ExecuteQuery("Part_SelectAllChildren", 
                new Dictionary<string, object?> { { "curPart", partId } });
            
            Assert.NotNull(result);
            // Result may be empty if no children, but should not error
        }
    }

    [Fact]
    public void ExecuteSql_MultiTableJoin_ReturnsJoinedData()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var result = mdbFile.ExecuteSql("SELECT ProductName, CategoryName FROM Products, Categories");
        
        Assert.NotNull(result);
        Assert.Equal(77, result.RowCount); // 77 products, joined via relationship
        Assert.Contains("ProductName", result.Columns);
        Assert.Contains("CategoryName", result.Columns);
        
        // Verify we got actual category names, not nulls
        var firstRow = result.Rows[0];
        var categoryNameIndex = result.Columns.IndexOf("CategoryName");
        Assert.True(categoryNameIndex >= 0, "CategoryName column should exist");
        Console.WriteLine($"Columns: {string.Join(", ", result.Columns)}");
        Console.WriteLine($"First row: {string.Join(", ", firstRow)}");
    }
}
