namespace S2NextProject.Models;

/// <summary>An existing (physical) column of a table, read from INFORMATION_SCHEMA.</summary>
public class DbColumn
{
    public int OrdinalPosition { get; set; }
    public string ColumnName { get; set; } = "";
    public string DataType { get; set; } = "";
    public bool AllowNulls { get; set; }
}
