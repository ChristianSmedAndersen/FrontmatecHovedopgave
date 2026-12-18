using S2NextProject.Models;

namespace S2NextProject.Data;

/// <summary>
/// Builds the SELECT that shows a table together with its custom properties. The same SELECT is
/// used for the generated view (e.g. dbo.pnt_ext) and for the app's data grid, so both show the
/// same values and compute the row key the same way.
/// </summary>
public static class ExtendedTableSql
{
    /// <summary>Extra column in the app's data grid holding each row's key. Not part of the view.</summary>
    public const string RowKeyColumn = "__RowKey";

    public const string ViewSuffix = "_ext";

    public static string Quote(string name) => "[" + name.Replace("]", "]]") + "]";

    public static string QuoteTable(DbTable table) => $"{Quote(table.Schema)}.{Quote(table.Name)}";

    public static string ViewFullName(DbTable table) => $"{table.Schema}.{table.Name}{ViewSuffix}";

    public static string QuoteView(DbTable table) => $"{Quote(table.Schema)}.{Quote(table.Name + ViewSuffix)}";

    /// <summary>
    /// Text form of a row's key, as stored in dbo.CustomPropertyValue.RowKey. A single column is
    /// its plain text; several columns are joined with '|', escaping '\' and '|' in each part.
    /// </summary>
    public static string RowKeySql(TableKey key, string alias)
    {
        if (key.Columns.Count == 1)
            return KeyPartSql(key.Columns[0], alias);

        return string.Join(" + N'|' + ", key.Columns.Select(c =>
            $"REPLACE(REPLACE({KeyPartSql(c, alias)}, N'\\', N'\\\\'), N'|', N'\\|')"));
    }

    private static string KeyPartSql(DbColumn column, string alias)
    {
        var col = $"{alias}.{Quote(column.ColumnName)}";
        var style = column.DataType switch
        {
            "date" or "datetime" or "datetime2" or "smalldatetime" or "time" or "datetimeoffset" => ", 126",
            "binary" or "varbinary" or "timestamp" => ", 1",
            "float" or "real" => ", 3",
            _ => "",
        };
        // nvarchar(4000), not a narrower type: a key too long for RowKey makes the insert fail
        // instead of being cut short and colliding with another row.
        return $"CONVERT(nvarchar(4000), {col}{style})";
    }

    /// <summary>
    /// SELECT of every column of <paramref name="table"/> plus one column per custom property.
    /// Without a key, custom values cannot be linked to rows and only the table's own columns are selected.
    /// </summary>
    public static string BuildSelect(
        DbTable table,
        IReadOnlyList<DbColumn> columns,
        TableKey? key,
        IReadOnlyList<CustomProperty> properties,
        bool includeRowKey)
    {
        var select = new List<string>();
        var joins = new List<string>();

        if (key is not null && includeRowKey)
            select.Add($"{RowKeySql(key, "t")} AS {Quote(RowKeyColumn)}");

        select.AddRange(columns.Select(c => $"t.{Quote(c.ColumnName)}"));

        if (key is not null)
        {
            var rowKey = RowKeySql(key, "t");
            for (var i = 0; i < properties.Count; i++)
            {
                var p = properties[i];
                var v = $"v{i}";
                select.Add($"{DataTypes.ParseSql(p.DataType, $"{v}.Value")} AS {Quote(p.ColumnName)}");
                joins.Add($"LEFT JOIN dbo.CustomPropertyValue AS {v} ON {v}.PropertyId = {p.Id} AND {v}.RowKey = {rowKey}");
            }
        }

        return $"SELECT\n    {string.Join(",\n    ", select)}\nFROM {QuoteTable(table)} AS t" +
               (joins.Count > 0 ? "\n" + string.Join("\n", joins) : "");
    }
}
