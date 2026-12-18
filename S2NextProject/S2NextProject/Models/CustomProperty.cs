namespace S2NextProject.Models;

/// <summary>
/// Definition of an extra property attached to a table.
/// Stored in dbo.CustomPropertyDefinition - the source table itself is never altered.
/// </summary>
public class CustomProperty
{
    public int Id { get; set; }
    public string TableName { get; set; } = "";
    public string ColumnName { get; set; } = "";
    public string DataType { get; set; } = "";
    public bool AllowNulls { get; set; } = true;
}
