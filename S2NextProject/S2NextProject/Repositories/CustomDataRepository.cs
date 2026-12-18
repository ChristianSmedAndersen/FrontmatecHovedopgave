using System.Data;
using Dapper;
using S2NextProject.Data;
using S2NextProject.Models;

namespace S2NextProject.Repositories;

public class CustomDataRepository(
    ISqlConnectionFactory connectionFactory,
    ITableRepository tableRepository,
    ICustomPropertyRepository propertyRepository) : ICustomDataRepository
{
    public async Task<TableKey?> GetKeyAsync(DbTable table)
    {
        // Primary key first; otherwise the unique index with the fewest columns (clustered first)
        // whose key columns are all NOT NULL. Filtered and disabled indexes are skipped.
        const string sql = """
            DECLARE @obj int = OBJECT_ID(QUOTENAME(@Schema) + N'.' + QUOTENAME(@Name));

            SELECT TOP (1) i.index_id AS IndexId, i.name AS IndexName, i.is_primary_key AS IsPrimaryKey
            INTO #idx
            FROM sys.indexes AS i
            WHERE i.object_id = @obj AND i.is_unique = 1 AND i.has_filter = 0
              AND i.is_disabled = 0 AND i.is_hypothetical = 0
              AND NOT EXISTS (SELECT 1
                              FROM sys.index_columns AS ic
                              JOIN sys.columns AS c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                              WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                                AND ic.key_ordinal > 0 AND c.is_nullable = 1)
            ORDER BY i.is_primary_key DESC,
                     (SELECT COUNT(*) FROM sys.index_columns AS ic
                      WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0),
                     i.type;

            SELECT IndexName, IsPrimaryKey FROM #idx;

            SELECT ic.key_ordinal AS OrdinalPosition, c.name AS ColumnName, TYPE_NAME(c.system_type_id) AS DataType
            FROM #idx
            JOIN sys.index_columns AS ic ON ic.object_id = @obj AND ic.index_id = #idx.IndexId
            JOIN sys.columns AS c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
            WHERE ic.key_ordinal > 0
            ORDER BY ic.key_ordinal;
            """;

        using var conn = connectionFactory.Create();
        using var multi = await conn.QueryMultipleAsync(sql, new { table.Schema, table.Name });
        var index = await multi.ReadSingleOrDefaultAsync<IndexRow>();
        var columns = (await multi.ReadAsync<DbColumn>()).ToList();
        if (index is null || columns.Count == 0) return null;

        return new TableKey { IndexName = index.IndexName, IsPrimaryKey = index.IsPrimaryKey, Columns = columns };
    }

    public async Task<DataTable> LoadAsync(DbTable table, IReadOnlyList<DbColumn> columns, TableKey? key,
        IReadOnlyList<CustomProperty> properties)
    {
        var sql = ExtendedTableSql.BuildSelect(table, columns, key, properties, includeRowKey: true);

        using var conn = connectionFactory.Create();
        using var reader = await conn.ExecuteReaderAsync(sql, commandTimeout: 120);
        var data = new DataTable(table.FullName);
        // DataTable.Load reads synchronously; keep it off the UI thread.
        await Task.Run(() => data.Load(reader));
        return data;
    }

    public async Task SetValueAsync(CustomProperty property, string rowKey, string? value)
    {
        using var conn = connectionFactory.Create();

        if (value is null)
        {
            await conn.ExecuteAsync(
                "DELETE FROM dbo.CustomPropertyValue WHERE PropertyId = @propertyId AND RowKey = @rowKey",
                new { propertyId = property.Id, rowKey });
            return;
        }

        var type = property.DataType;
        // Converting to the type and back gives the canonical text, and NULL if the value does not convert.
        var normalize = DataTypes.FormatSql(type, DataTypes.ParseSql(type, "@value"));
        // For text types the round trip silently cuts long values and replaces characters varchar cannot hold.
        var textCheck = DataTypes.IsText(type)
            ? $"""
               IF @norm <> @value COLLATE Latin1_General_BIN2
                   THROW 50000, N'The value does not fit {type}: it is too long or has characters {type} cannot store.', 1;
               """
            : "";

        var sql = $"""
            SET XACT_ABORT ON;
            DECLARE @norm nvarchar(max) = {normalize};
            IF @norm IS NULL
            BEGIN
                DECLARE @msg nvarchar(2048) = CONCAT(N'''', LEFT(@value, 100), N''' is not a valid {type}.');
                THROW 50000, @msg, 1;
            END;
            {textCheck}

            BEGIN TRANSACTION;
            UPDATE dbo.CustomPropertyValue WITH (UPDLOCK, SERIALIZABLE)
            SET Value = @norm
            WHERE PropertyId = @propertyId AND RowKey = @rowKey;

            IF @@ROWCOUNT = 0
                INSERT INTO dbo.CustomPropertyValue (PropertyId, RowKey, Value)
                VALUES (@propertyId, @rowKey, @norm);
            COMMIT TRANSACTION;
            """;

        await conn.ExecuteAsync(sql, new { propertyId = property.Id, rowKey, value });
    }

    public async Task<string?> RebuildViewAsync(DbTable table)
    {
        var properties = await propertyRepository.GetByTableAsync(table.FullName);
        var key = properties.Count > 0 ? await GetKeyAsync(table) : null;
        var viewName = ExtendedTableSql.ViewFullName(table);

        using var conn = connectionFactory.Create();

        // Never touch an object with the view's name that is not a view (e.g. a real table called pnt_ext).
        var existingType = await conn.ExecuteScalarAsync<string?>(
            "SELECT RTRIM(type) FROM sys.objects WHERE object_id = OBJECT_ID(@viewName)",
            new { viewName = ExtendedTableSql.QuoteView(table) });
        if (existingType is not null && existingType != "V")
            throw new InvalidOperationException(
                $"Cannot create view {viewName}: an object of type '{existingType}' already has that name.");

        if (properties.Count == 0 || key is null)
        {
            if (existingType == "V")
                await conn.ExecuteAsync($"DROP VIEW {ExtendedTableSql.QuoteView(table)}");
            return null;
        }

        var columns = await tableRepository.GetColumnsAsync(table);
        var select = ExtendedTableSql.BuildSelect(table, columns, key, properties, includeRowKey: false);
        await conn.ExecuteAsync(
            $"""
             CREATE OR ALTER VIEW {ExtendedTableSql.QuoteView(table)}
             -- Generated by S2NextProject: {table.FullName} plus its custom properties
             -- from dbo.CustomPropertyDefinition. Changes made here are overwritten.
             AS
             {select}
             """);
        return viewName;
    }

    private sealed class IndexRow
    {
        public string IndexName { get; set; } = "";
        public bool IsPrimaryKey { get; set; }
    }
}
