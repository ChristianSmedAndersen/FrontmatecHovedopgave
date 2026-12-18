using Dapper;
using S2NextProject.Data;
using S2NextProject.Models;

namespace S2NextProject.Repositories;

public class TableRepository(ISqlConnectionFactory connectionFactory) : ITableRepository
{
    public async Task<IReadOnlyList<DbTable>> GetTablesAsync()
    {
        const string sql = """
            SELECT TABLE_SCHEMA AS [Schema], TABLE_NAME AS [Name]
            FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_TYPE = 'BASE TABLE'
            ORDER BY TABLE_SCHEMA, TABLE_NAME
            """;

        using var conn = connectionFactory.Create();
        return (await conn.QueryAsync<DbTable>(sql)).ToList();
    }

    public async Task<IReadOnlyList<DbColumn>> GetColumnsAsync(DbTable table)
    {
        // Builds a readable type string such as nvarchar(50), decimal(18,2), varchar(max).
        const string sql = """
            SELECT
                ORDINAL_POSITION AS OrdinalPosition,
                COLUMN_NAME      AS ColumnName,
                DATA_TYPE +
                    CASE
                        WHEN CHARACTER_MAXIMUM_LENGTH = -1 THEN '(max)'
                        WHEN CHARACTER_MAXIMUM_LENGTH IS NOT NULL THEN '(' + CAST(CHARACTER_MAXIMUM_LENGTH AS varchar(10)) + ')'
                        WHEN DATA_TYPE IN ('decimal', 'numeric') THEN '(' + CAST(NUMERIC_PRECISION AS varchar(10)) + ',' + CAST(NUMERIC_SCALE AS varchar(10)) + ')'
                        ELSE ''
                    END          AS DataType,
                CAST(CASE WHEN IS_NULLABLE = 'YES' THEN 1 ELSE 0 END AS bit) AS AllowNulls
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = @Schema AND TABLE_NAME = @Name
            ORDER BY ORDINAL_POSITION
            """;

        using var conn = connectionFactory.Create();
        return (await conn.QueryAsync<DbColumn>(sql, new { table.Schema, table.Name })).ToList();
    }
}
