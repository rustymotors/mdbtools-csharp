using MdbTools.Core;
using MdbTools.Core.Services;

namespace MdbTools.Tests;

public class MdbFileTests
{
    private const string TestDataPath = "TestData";
    private static string NwindPath => Path.Combine(TestDataPath, "nwind.mdb");
    private static string AccdbPath => Path.Combine(TestDataPath, "ASampleDatabase.accdb");
    
    [Fact]
    public void Open_WithJet3File_ReturnsJet3Version()
    {
        // nwind.mdb is a JET3 (Access 97) file
        using var mdbFile = MdbFile.Open(NwindPath);
        
        Assert.Equal(MdbFileVersion.Jet3, mdbFile.Version);
    }
    
    [Fact]
    public void Open_WithJet3File_ReturnsCorrectPageSize()
    {
        // JET3 uses 2048-byte pages
        using var mdbFile = MdbFile.Open(NwindPath);
        
        Assert.Equal(2048, mdbFile.PageSize);
    }
    
    [Fact]
    public void Open_WithAccdbFile_ReturnsAccess2007OrLaterVersion()
    {
        using var mdbFile = MdbFile.Open(AccdbPath);
        
        Assert.True(mdbFile.Version >= MdbFileVersion.Access2007);
    }
    
    [Fact]
    public void Open_WithAccdbFile_ReturnsCorrectPageSize()
    {
        // ACCDB uses 4096-byte pages
        using var mdbFile = MdbFile.Open(AccdbPath);
        
        Assert.Equal(4096, mdbFile.PageSize);
    }
    
    [Fact]
    public void Open_WithNonExistentFile_ThrowsFileNotFoundException()
    {
        Assert.Throws<FileNotFoundException>(() => MdbFile.Open("nonexistent.mdb"));
    }
    
    [Fact]
    public void ReadPage_WithPageZero_ReturnsPageSizeBytes()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var page = mdbFile.ReadPage(0);
        
        Assert.Equal(mdbFile.PageSize, page.Length);
    }
    
    [Fact]
    public void ReadPage_WithPageZero_ContainsJetMagicString()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        var page = mdbFile.ReadPage(0);
        
        // "Standard Jet DB" starts at offset 0x04
        var magicString = System.Text.Encoding.ASCII.GetString(page, 4, 15);
        Assert.Equal("Standard Jet DB", magicString);
    }
    
    [Fact]
    public void ReadPage_WithAccdbFile_ContainsAceMagicString()
    {
        using var mdbFile = MdbFile.Open(AccdbPath);
        
        var page = mdbFile.ReadPage(0);
        
        // "Standard ACE DB" starts at offset 0x04
        var magicString = System.Text.Encoding.ASCII.GetString(page, 4, 15);
        Assert.Equal("Standard ACE DB", magicString);
    }
    
    [Fact]
    public void FilePath_ReturnsOriginalPath()
    {
        using var mdbFile = MdbFile.Open(NwindPath);
        
        Assert.Equal(NwindPath, mdbFile.FilePath);
    }
}
