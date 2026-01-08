using MdbTools.Core;
using MdbTools.Core.Services;

namespace MdbTools.Tests;

public class MdbCatalogFullTests
{
    private const string TestDataPath = "TestData";
    private static string OnlinePath => Path.Combine(TestDataPath, "Online.mdb");

    [Fact]
    public void ShowAllObjectTypes()
    {
        using var mdbFile = MdbFile.Open(OnlinePath);
        
        var catalog = mdbFile.ReadCatalog();
        
        var byType = catalog
            .GroupBy(e => e.ObjectType)
            .Select(g => new { Type = g.Key, Count = g.Count(), Names = g.Take(3).Select(e => e.Name).ToList() })
            .OrderBy(x => (int)x.Type);
        
        Console.WriteLine("\n=== Object Types in Online.mdb ===\n");
        foreach (var group in byType)
        {
            Console.WriteLine($"{group.Type} ({(int)group.Type}): {group.Count} items");
            foreach (var name in group.Names)
            {
                Console.WriteLine($"  - {name}");
            }
            if (group.Count > 3)
                Console.WriteLine($"  ... and {group.Count - 3} more");
            Console.WriteLine();
        }
        
        Assert.NotEmpty(catalog);
    }
}
