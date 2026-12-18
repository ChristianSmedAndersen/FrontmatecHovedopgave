namespace S2NextProject.Models;

/// <summary>Fixed list of SQL Server data types offered for new properties.</summary>
public static class DataTypes
{
    public static IReadOnlyList<string> All { get; } =
    [
        "nvarchar(50)",
        "nvarchar(255)",
        "nvarchar(max)",
        "varchar(50)",
        "varchar(255)",
        "int",
        "bigint",
        "smallint",
        "tinyint",
        "bit",
        "decimal(18,2)",
        "decimal(18,4)",
        "float",
        "money",
        "date",
        "datetime",
        "datetime2",
        "time",
        "uniqueidentifier",
        "varbinary(max)",
    ];

    // Values are stored as text in dbo.CustomPropertyValue.Value. The two methods below are the
    // only place that decides how a typed value becomes text and back, so the app and the
    // generated views always agree. Data types are inlined into SQL, so they must come from All.

    public static bool IsText(string dataType) =>
        dataType.StartsWith("nvarchar", StringComparison.OrdinalIgnoreCase) ||
        dataType.StartsWith("varchar", StringComparison.OrdinalIgnoreCase);

    /// <summary>SQL expression turning the text <paramref name="textExpr"/> into <paramref name="dataType"/> (NULL if it does not convert).</summary>
    public static string ParseSql(string dataType, string textExpr)
    {
        EnsureSupported(dataType);
        return dataType switch
        {
            // Parse via datetime2 with ISO 8601 (style 126) so the result never depends on the session language.
            "date" or "datetime" or "datetime2" or "time" =>
                $"TRY_CONVERT({dataType}, TRY_CONVERT(datetime2, {textExpr}, 126))",
            "varbinary(max)" => $"TRY_CONVERT({dataType}, {textExpr}, 1)",
            _ => $"TRY_CONVERT({dataType}, {textExpr})",
        };
    }

    /// <summary>SQL expression turning a typed value into its canonical stored text.</summary>
    public static string FormatSql(string dataType, string valueExpr)
    {
        EnsureSupported(dataType);
        return dataType switch
        {
            "date" or "datetime" or "datetime2" or "time" => $"CONVERT(nvarchar(max), {valueExpr}, 126)",
            "varbinary(max)" => $"CONVERT(nvarchar(max), {valueExpr}, 1)",
            "float" => $"CONVERT(nvarchar(max), {valueExpr}, 3)",   // 17 digits, round-trips exactly
            "money" => $"CONVERT(nvarchar(max), {valueExpr}, 2)",   // 4 decimals, no thousands separator
            _ => $"CONVERT(nvarchar(max), {valueExpr})",
        };
    }

    public static void EnsureSupported(string dataType)
    {
        if (!All.Contains(dataType))
            throw new InvalidOperationException($"Unsupported data type '{dataType}'.");
    }
}
