namespace S2NextProject.Models;

/// <summary>A user table in the Sys2000 database.</summary>
public class DbTable
{
    public string Schema { get; set; } = "";
    public string Name { get; set; } = "";

    /// <summary>Schema-qualified name, e.g. "dbo.action". Used as the key in CustomProperty.TableName.</summary>
    public string FullName => $"{Schema}.{Name}";

    public override string ToString() => FullName;
}
