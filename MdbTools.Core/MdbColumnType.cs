namespace MdbTools.Core;

/// <summary>
/// Represents the data types supported by Microsoft Access MDB/ACCDB files.
/// </summary>
public enum MdbColumnType
{
    /// <summary>Boolean/Yes-No type</summary>
    Boolean = 0x01,
    
    /// <summary>8-bit signed integer</summary>
    Byte = 0x02,
    
    /// <summary>16-bit signed integer</summary>
    Int = 0x03,
    
    /// <summary>32-bit signed integer</summary>
    LongInt = 0x04,
    
    /// <summary>Currency type (fixed-point decimal)</summary>
    Money = 0x05,
    
    /// <summary>32-bit floating point</summary>
    Float = 0x06,
    
    /// <summary>64-bit floating point</summary>
    Double = 0x07,
    
    /// <summary>Date/Time type</summary>
    DateTime = 0x08,
    
    /// <summary>Binary data (variable length)</summary>
    Binary = 0x09,
    
    /// <summary>Text (variable length)</summary>
    Text = 0x0A,
    
    /// <summary>OLE Object (variable length)</summary>
    Ole = 0x0B,
    
    /// <summary>Memo (long text, variable length)</summary>
    Memo = 0x0C,
    
    /// <summary>Unknown type</summary>
    Unknown = 0x0D,
    
    /// <summary>GUID/Replication ID</summary>
    Guid = 0x0F,
    
    /// <summary>Numeric (BCD encoded)</summary>
    Numeric = 0x10,
    
    /// <summary>Complex type (multi-valued fields in Access 2007+)</summary>
    Complex = 0x12
}
