using MdbTools.Core.Services;

namespace MdbTools.Tests;

/// <summary>
/// Tests that verify our output is compatible with the original mdbtools.
/// These tests write to a temp file, then the user can verify with mdbtools CLI.
/// </summary>
public class MdbToolsVerificationTests
{
    private const string TestDataPath = "TestData";
    private static string OnlinePath => Path.Combine(TestDataPath, "Online.mdb");

    [Fact]
    public void VerifyUpdate_CreatesFileReadableByMdbtools()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"mdbtools_verify_{Guid.NewGuid()}.mdb");
        File.Copy(OnlinePath, tempPath, overwrite: true);
        
        try
        {
            // Update row 0 with known values
            using (var mdbFile = MdbFile.OpenForWriting(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                
                mdbFile.UpdateRow(table, 0, new Dictionary<string, object?>
                {
                    { "Persona", "VERIFIED" },
                    { "BankBalance", 123456 }
                });
            }

            // Verify we can read it back with our library
            using (var mdbFile = MdbFile.Open(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                var row = mdbFile.ReadRows(table).First();
                
                Assert.Equal("VERIFIED", row.GetValue<string>("Persona"));
                Assert.Equal(123456, row.GetValue<int>("BankBalance"));
            }

            // Output the temp path for manual mdbtools verification
            Console.WriteLine($"\n=== VERIFY WITH MDBTOOLS ===");
            Console.WriteLine($"Run: mdb-export '{tempPath}' Player | head -3");
            Console.WriteLine($"Expected: Persona should be 'VERIFIED', BankBalance should be 123456");
        }
        finally
        {
            // Don't delete - leave for manual verification
            Console.WriteLine($"\nTemp file left at: {tempPath}");
        }
    }

    [Fact]
    public void VerifyInsert_CreatesFileReadableByMdbtools()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"mdbtools_verify_insert_{Guid.NewGuid()}.mdb");
        File.Copy(OnlinePath, tempPath, overwrite: true);
        
        try
        {
            int originalCount;
            
            // Get original count
            using (var mdbFile = MdbFile.Open(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                originalCount = mdbFile.ReadRows(table).Count();
            }

            // Insert a new row
            using (var mdbFile = MdbFile.OpenForWriting(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                
                mdbFile.InsertRow(table, new Dictionary<string, object?>
                {
                    { "PlayerID", 9999 },
                    { "CustomerID", 0 },
                    { "PlayerTypeID", 1 },
                    { "BankBalance", 777777 },
                    { "NumCarsOwned", 0 },
                    { "DriverStyle", (byte)0 },
                    { "LPCode", 0 },
                    { "CarNum1", "0 " },
                    { "CarNum2", "0 " },
                    { "CarNum3", "0 " },
                    { "CarNum4", "0 " },
                    { "CarNum5", "0 " },
                    { "CarNum6", "0 " },
                    { "Persona", "INSERTED_ROW" }
                });
            }

            // Verify we can read it back
            using (var mdbFile = MdbFile.Open(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                var rows = mdbFile.ReadRows(table).ToList();
                
                Assert.Equal(originalCount + 1, rows.Count);
                
                var newRow = rows.FirstOrDefault(r => 
                    Convert.ToInt32(r.GetValue("PlayerID")) == 9999);
                Assert.NotNull(newRow);
                Assert.Equal("INSERTED_ROW", newRow.GetValue<string>("Persona"));
            }

            Console.WriteLine($"\n=== VERIFY INSERT WITH MDBTOOLS ===");
            Console.WriteLine($"Run: mdb-export '{tempPath}' Player | grep INSERTED_ROW");
            Console.WriteLine($"Expected: Should show row with Persona='INSERTED_ROW', BankBalance=777777");
        }
        finally
        {
            Console.WriteLine($"\nTemp file left at: {tempPath}");
        }
    }

    [Fact]
    public void VerifyDelete_CreatesFileReadableByMdbtools()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"mdbtools_verify_delete_{Guid.NewGuid()}.mdb");
        File.Copy(OnlinePath, tempPath, overwrite: true);
        
        try
        {
            int originalCount;
            string deletedPersona;
            
            // Get original count and the persona of the row we'll delete
            using (var mdbFile = MdbFile.Open(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                var rows = mdbFile.ReadRows(table).ToList();
                originalCount = rows.Count;
                deletedPersona = rows[1].GetValue<string>("Persona") ?? "Unknown";
            }

            // Delete row 1
            using (var mdbFile = MdbFile.OpenForWriting(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                
                mdbFile.DeleteRow(table, 1);
            }

            // Verify we can read it back
            using (var mdbFile = MdbFile.Open(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                var rows = mdbFile.ReadRows(table).ToList();
                
                Assert.Equal(originalCount - 1, rows.Count);
            }

            Console.WriteLine($"\n=== VERIFY DELETE WITH MDBTOOLS ===");
            Console.WriteLine($"Run: mdb-export '{tempPath}' Player | wc -l");
            Console.WriteLine($"Expected: Should have {originalCount} lines (header + {originalCount - 1} data rows, previously {originalCount + 1})");
            Console.WriteLine($"Deleted persona was: {deletedPersona}");
        }
        finally
        {
            Console.WriteLine($"\nTemp file left at: {tempPath}");
        }
    }
}
