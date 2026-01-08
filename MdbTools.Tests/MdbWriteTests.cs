using MdbTools.Core;
using MdbTools.Core.Services;

namespace MdbTools.Tests;

public class MdbWriteTests
{
    private const string TestDataPath = "TestData";
    private static string OnlinePath => Path.Combine(TestDataPath, "Online.mdb");
    
    private string GetTempCopyPath()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid()}.mdb");
        File.Copy(OnlinePath, tempPath);
        return tempPath;
    }

    [Fact]
    public void OpenForWriting_WithValidFile_Succeeds()
    {
        var tempPath = GetTempCopyPath();
        try
        {
            using var mdbFile = MdbFile.OpenForWriting(tempPath);
            
            Assert.NotNull(mdbFile);
            Assert.True(mdbFile.IsWritable);
        }
        finally
        {
            File.Delete(tempPath);
        }
    }

    [Fact]
    public void UpdateRow_WithValidData_UpdatesValue()
    {
        var tempPath = GetTempCopyPath();
        try
        {
            // Read original value
            int originalBankBalance;
            using (var mdbFile = MdbFile.Open(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                var row = mdbFile.ReadRows(table).First();
                originalBankBalance = Convert.ToInt32(row.GetValue("BankBalance"));
            }

            // Update the value
            var newBankBalance = originalBankBalance + 1000;
            using (var mdbFile = MdbFile.OpenForWriting(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                
                mdbFile.UpdateRow(table, 0, new Dictionary<string, object?>
                {
                    { "BankBalance", newBankBalance }
                });
            }

            // Verify the update
            using (var mdbFile = MdbFile.Open(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                var row = mdbFile.ReadRows(table).First();
                var updatedBankBalance = Convert.ToInt32(row.GetValue("BankBalance"));
                
                Assert.Equal(newBankBalance, updatedBankBalance);
            }
        }
        finally
        {
            File.Delete(tempPath);
        }
    }

    [Fact]
    public void UpdateRow_WithTextValue_UpdatesValue()
    {
        var tempPath = GetTempCopyPath();
        try
        {
            var newPersona = "TestPerson";
            
            using (var mdbFile = MdbFile.OpenForWriting(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                
                // Update row 1 (index 1, second row)
                mdbFile.UpdateRow(table, 1, new Dictionary<string, object?>
                {
                    { "Persona", newPersona }
                });
            }

            // Verify the update
            using (var mdbFile = MdbFile.Open(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                var rows = mdbFile.ReadRows(table).Take(2).ToList();
                var persona = rows[1].GetValue("Persona")?.ToString();
                
                Assert.Equal(newPersona, persona);
            }
        }
        finally
        {
            File.Delete(tempPath);
        }
    }

    [Fact]
    public void InsertRow_AddsNewRow()
    {
        var tempPath = GetTempCopyPath();
        try
        {
            int originalRowCount;
            
            // Get original row count
            using (var mdbFile = MdbFile.Open(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                originalRowCount = mdbFile.ReadRows(table).Count();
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
                    { "BankBalance", 500000 },
                    { "NumCarsOwned", 0 },
                    { "DriverStyle", (byte)0 },
                    { "LPCode", 0 },
                    { "CarNum1", "0 " },
                    { "CarNum2", "0 " },
                    { "CarNum3", "0 " },
                    { "CarNum4", "0 " },
                    { "CarNum5", "0 " },
                    { "CarNum6", "0 " },
                    { "Persona", "NewPlayer" }
                });
            }

            // Verify the insert
            using (var mdbFile = MdbFile.Open(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                var rows = mdbFile.ReadRows(table).ToList();
                
                Assert.Equal(originalRowCount + 1, rows.Count);
                
                // Find the new row
                var newRow = rows.FirstOrDefault(r => 
                    Convert.ToInt32(r.GetValue("PlayerID")) == 9999);
                Assert.NotNull(newRow);
                Assert.Equal("NewPlayer", newRow.GetValue("Persona")?.ToString());
                Assert.Equal(500000, Convert.ToInt32(newRow.GetValue("BankBalance")));
            }
        }
        finally
        {
            File.Delete(tempPath);
        }
    }

    [Fact]
    public void DeleteRow_RemovesRow()
    {
        var tempPath = GetTempCopyPath();
        try
        {
            int originalRowCount;
            int playerIdToDelete;
            
            // Get original row count and the ID of the row we'll delete
            using (var mdbFile = MdbFile.Open(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                var rows = mdbFile.ReadRows(table).ToList();
                originalRowCount = rows.Count;
                
                // Get the PlayerID of the second row (index 1)
                playerIdToDelete = Convert.ToInt32(rows[1].GetValue("PlayerID"));
            }

            // Delete the second row
            using (var mdbFile = MdbFile.OpenForWriting(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                
                mdbFile.DeleteRow(table, 1);
            }

            // Verify the delete
            using (var mdbFile = MdbFile.Open(tempPath))
            {
                var table = mdbFile.ReadTable("Player");
                Assert.NotNull(table);
                var rows = mdbFile.ReadRows(table).ToList();
                
                // Row count should be one less
                Assert.Equal(originalRowCount - 1, rows.Count);
                
                // The deleted row should no longer exist
                var deletedRow = rows.FirstOrDefault(r => 
                    Convert.ToInt32(r.GetValue("PlayerID")) == playerIdToDelete);
                Assert.Null(deletedRow);
            }
        }
        finally
        {
            File.Delete(tempPath);
        }
    }
}
