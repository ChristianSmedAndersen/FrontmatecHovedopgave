namespace S2NextProject.Models;

/// <summary>
/// The columns that identify a row of a table: its primary key, or else its smallest unique
/// index on NOT NULL columns. Custom values are linked to rows through this key.
/// </summary>
public class TableKey
{
    public required string IndexName { get; init; }
    public required bool IsPrimaryKey { get; init; }

    /// <summary>Key columns in key order. DataType is the base SQL type name, e.g. "int".</summary>
    public required IReadOnlyList<DbColumn> Columns { get; init; }

    public string Description =>
        $"{(IsPrimaryKey ? "primary key" : "unique index")} {IndexName} ({string.Join(", ", Columns.Select(c => c.ColumnName))})";
}
