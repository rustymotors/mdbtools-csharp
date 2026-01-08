using MdbTools.Core.Services;

namespace MdbTools.Tests;

public class MdbRelationshipTests
{
    private const string TestDataPath = "TestData";
    private static string OnlinePath => Path.Combine(TestDataPath, "Online.mdb");
    private static string NwindPath => Path.Combine(TestDataPath, "nwind.mdb");

    [Fact]
    public void GetRelationships_ReturnsRelationships()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var relationships = mdbFile.GetRelationships();
        
        Assert.NotEmpty(relationships);
    }

    [Fact]
    public void GetRelationships_HasCorrectProperties()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var relationships = mdbFile.GetRelationships();
        var first = relationships.First();
        
        Assert.False(string.IsNullOrEmpty(first.Name));
        Assert.False(string.IsNullOrEmpty(first.ChildTable));
        Assert.False(string.IsNullOrEmpty(first.ChildColumn));
        Assert.False(string.IsNullOrEmpty(first.ParentTable));
        Assert.False(string.IsNullOrEmpty(first.ParentColumn));
    }

    [Fact]
    public void GetRelationshipsForTable_ReturnsMatchingRelationships()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var relationships = mdbFile.GetRelationshipsForTable("Player");
        
        Assert.NotEmpty(relationships);
        Assert.All(relationships, r => 
            Assert.True(
                r.ChildTable.Equals("Player", StringComparison.OrdinalIgnoreCase) ||
                r.ParentTable.Equals("Player", StringComparison.OrdinalIgnoreCase)
            ));
    }

    [Fact]
    public void GetFormNames_ReturnsFormNames()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var formNames = mdbFile.GetFormNames();
        
        Assert.NotEmpty(formNames);
        Assert.Contains("Customers", formNames);
    }

    [Fact]
    public void GetReportNames_ReturnsReportNames()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var reportNames = mdbFile.GetReportNames();
        
        // Online.mdb has 1 report called "Cars"
        Assert.Contains("Cars", reportNames);
    }

    [Fact]
    public void PrintRelationships()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var relationships = mdbFile.GetRelationships();
        
        Console.WriteLine($"\n=== Relationships in Online.mdb ({relationships.Count}) ===\n");
        foreach (var rel in relationships.Take(10))
        {
            Console.WriteLine($"{rel.Name}:");
            Console.WriteLine($"  {rel.ChildTable}.{rel.ChildColumn} -> {rel.ParentTable}.{rel.ParentColumn}");
        }
        if (relationships.Count > 10)
            Console.WriteLine($"... and {relationships.Count - 10} more");
        
        Assert.NotEmpty(relationships);
    }
}
