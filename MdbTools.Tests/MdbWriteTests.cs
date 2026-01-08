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
}
