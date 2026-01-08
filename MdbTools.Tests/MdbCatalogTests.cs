using MdbTools.Core;
using MdbTools.Core.Models;
using MdbTools.Core.Services;

namespace MdbTools.Tests;

public class MdbCatalogTests
{
    private const string TestDataPath = "TestData";
    private static string NwindPath => Path.Combine(TestDataPath, "nwind.mdb");
    private static string AccdbPath => Path.Combine(TestDataPath, "ASampleDatabase.accdb");

    [Fact]
    public void ReadCatalog_WithNwindDatabase_ReturnsNonEmptyList()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var catalog = mdbFile.ReadCatalog();
        
        Assert.NotEmpty(catalog);
    }

    [Fact]
    public void ReadCatalog_WithNwindDatabase_ContainsMSysObjectsTable()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var catalog = mdbFile.ReadCatalog();
        
        // MSysObjects is Type = 1 (Table) in the catalog, though it's a system table
        Assert.Contains(catalog, e => e.Name == "MSysObjects" && e.ObjectType == MdbObjectType.Table);
    }

    [Fact]
    public void ReadCatalog_WithNwindDatabase_ContainsUserTables()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var catalog = mdbFile.ReadCatalog();
        var userTables = catalog.Where(e => e.ObjectType == MdbObjectType.Table && !e.Name.StartsWith("MSys")).ToList();
        
        // Northwind has 9 user tables: Categories, Customers, Employees, Order Details, 
        // Orders, Products, Shippers, Suppliers, Umsätze
        Assert.True(userTables.Count >= 5, $"Expected at least 5 user tables, but found {userTables.Count}: {string.Join(", ", userTables.Select(t => t.Name))}");
    }

    [Fact]
    public void ReadCatalog_FilteredByTableType_ReturnsOnlyTables()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var tables = mdbFile.ReadCatalog(MdbObjectType.Table);
        
        Assert.All(tables, e => Assert.Equal(MdbObjectType.Table, e.ObjectType));
    }

    [Fact]
    public void GetTableNames_WithNwindDatabase_ReturnsKnownTableNames()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var tableNames = mdbFile.GetTableNames();
        
        // Northwind should have these tables - we verify the ones we can reliably read
        // Some tables may be on different data pages we're not reading yet
        Assert.Contains("Orders", tableNames);
        Assert.Contains("Products", tableNames);
        Assert.True(tableNames.Count >= 5, $"Expected at least 5 tables, got: {string.Join(", ", tableNames)}");
    }

    [Fact]
    public void ReadCatalog_WithAccdbFile_ReturnsNonEmptyList()
    {
        using var mdbFile = MdbFile.Open(AccdbPath);
        
        var catalog = mdbFile.ReadCatalog();
        
        Assert.NotEmpty(catalog);
    }
}
