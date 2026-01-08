using MdbTools.Core.Services;

namespace MdbTools.Tests;

public class MdbQueryTests
{
    private const string TestDataPath = "TestData";
    private static string NwindPath => Path.Combine(TestDataPath, "nwind.mdb");

    [Fact]
    public void GetQueryNames_ReturnsQueries()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var queryNames = mdbFile.GetQueryNames();
        
        Assert.NotEmpty(queryNames);
    }

    [Fact]
    public void GetQueryNames_ContainsKnownQueries()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var queryNames = mdbFile.GetQueryNames();
        
        // Northwind has these queries
        Assert.Contains("Alphabetical List of Products", queryNames);
        Assert.Contains("Current Product List", queryNames);
    }

    [Fact]
    public void GetQuerySql_WithValidQuery_ReturnsSql()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var sql = mdbFile.GetQuerySql("Current Product List");
        
        Assert.NotNull(sql);
        Assert.Contains("SELECT", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GetQuerySql_WithInvalidQuery_ReturnsNull()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var sql = mdbFile.GetQuerySql("NonExistentQuery");
        
        Assert.Null(sql);
    }

    [Fact]
    public void GetQuerySql_ContainsTableReference()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var sql = mdbFile.GetQuerySql("Current Product List");
        
        Assert.NotNull(sql);
        // The query should reference the Products table
        Assert.Contains("Products", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GetQuerySql_PrintsActualSql()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var queryNames = mdbFile.GetQueryNames().Take(5).ToList();
        
        foreach (var queryName in queryNames)
        {
            var sql = mdbFile.GetQuerySql(queryName);
            Console.WriteLine($"Query: {queryName}");
            Console.WriteLine($"SQL: {sql ?? "(null)"}");
            Console.WriteLine();
        }
        
        Assert.NotEmpty(queryNames);
    }
}
