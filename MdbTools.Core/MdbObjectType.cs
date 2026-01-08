namespace MdbTools.Core;

/// <summary>
/// Represents the types of objects that can exist in an MDB database.
/// </summary>
public enum MdbObjectType
{
    /// <summary>Form object</summary>
    Form = 0x00,
    
    /// <summary>Table object</summary>
    Table = 0x01,
    
    /// <summary>Macro object</summary>
    Macro = 0x02,
    
    /// <summary>System table</summary>
    SystemTable = 0x03,
    
    /// <summary>Report object</summary>
    Report = 0x04,
    
    /// <summary>Query object</summary>
    Query = 0x05,
    
    /// <summary>Linked table</summary>
    LinkedTable = 0x06,
    
    /// <summary>Module (VBA code)</summary>
    Module = 0x07,
    
    /// <summary>Relationship</summary>
    Relationship = 0x08,
    
    /// <summary>Database properties</summary>
    DatabaseProperty = 0x0B
}
