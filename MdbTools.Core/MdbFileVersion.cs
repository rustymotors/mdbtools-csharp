namespace MdbTools.Core;

/// <summary>
/// Represents the different versions of Microsoft Access database files.
/// </summary>
public enum MdbFileVersion
{
    /// <summary>Unknown or unsupported version</summary>
    Unknown = -1,
    
    /// <summary>JET 3 (Access 97)</summary>
    Jet3 = 0x00,
    
    /// <summary>JET 4 (Access 2000, 2002, 2003)</summary>
    Jet4 = 0x01,
    
    /// <summary>Access 2007 (ACCDB format)</summary>
    Access2007 = 0x02,
    
    /// <summary>Access 2010 (ACCDB format)</summary>
    Access2010 = 0x03,
    
    /// <summary>Access 2013 (ACCDB format)</summary>
    Access2013 = 0x0103,
    
    /// <summary>Access 2016 (ACCDB format)</summary>
    Access2016 = 0x0104,
    
    /// <summary>Access 2019+ (ACCDB format)</summary>
    Access2019 = 0x0105
}
