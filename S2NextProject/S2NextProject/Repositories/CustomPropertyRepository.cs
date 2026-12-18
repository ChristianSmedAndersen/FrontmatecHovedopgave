using Dapper;
using S2NextProject.Data;
using S2NextProject.Models;

namespace S2NextProject.Repositories;

public class CustomPropertyRepository(ISqlConnectionFactory connectionFactory) : ICustomPropertyRepository
{
    public async Task EnsureStorageAsync()
    {
        const string sql = """
            IF OBJECT_ID(N'dbo.CustomPropertyDefinition', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.CustomPropertyDefinition
                (
                    Id          int IDENTITY(1,1) NOT NULL CONSTRAINT PK_CustomPropertyDefinition PRIMARY KEY,
                    TableName   nvarchar(256)     NOT NULL,
                    ColumnName  nvarchar(128)     NOT NULL,
                    DataType    nvarchar(50)      NOT NULL,
                    AllowNulls  bit               NOT NULL CONSTRAINT DF_CustomPropertyDefinition_AllowNulls DEFAULT (1)
                );
                CREATE INDEX IX_CustomPropertyDefinition_TableName ON dbo.CustomPropertyDefinition (TableName);
            END;

            -- One row per (property, source row). Value is the canonical text form of the value
            -- (see DataTypes.FormatSql); a missing row means NULL.
            IF OBJECT_ID(N'dbo.CustomPropertyValue', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.CustomPropertyValue
                (
                    Id          bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_CustomPropertyValue PRIMARY KEY,
                    PropertyId  int                  NOT NULL CONSTRAINT FK_CustomPropertyValue_Definition
                                                         REFERENCES dbo.CustomPropertyDefinition (Id) ON DELETE CASCADE,
                    RowKey      nvarchar(848)        NOT NULL,
                    Value       nvarchar(max)        NOT NULL,
                    CONSTRAINT UQ_CustomPropertyValue_PropertyRow UNIQUE (PropertyId, RowKey)
                );
            END
            """;

        using var conn = connectionFactory.Create();
        await conn.ExecuteAsync(sql);
    }

    public async Task<IReadOnlyList<CustomProperty>> GetByTableAsync(string tableName)
    {
        const string sql = """
            SELECT Id, TableName, ColumnName, DataType, AllowNulls
            FROM dbo.CustomPropertyDefinition
            WHERE TableName = @tableName
            ORDER BY Id
            """;

        using var conn = connectionFactory.Create();
        return (await conn.QueryAsync<CustomProperty>(sql, new { tableName })).ToList();
    }

    public async Task<IReadOnlyList<string>> GetTableNamesAsync()
    {
        const string sql = "SELECT DISTINCT TableName FROM dbo.CustomPropertyDefinition ORDER BY TableName";

        using var conn = connectionFactory.Create();
        return (await conn.QueryAsync<string>(sql)).ToList();
    }

    public async Task<CustomProperty?> GetByIdAsync(int id)
    {
        const string sql = """
            SELECT Id, TableName, ColumnName, DataType, AllowNulls
            FROM dbo.CustomPropertyDefinition
            WHERE Id = @id
            """;

        using var conn = connectionFactory.Create();
        return await conn.QuerySingleOrDefaultAsync<CustomProperty>(sql, new { id });
    }

    public async Task<int> AddAsync(CustomProperty property)
    {
        const string sql = """
            INSERT INTO dbo.CustomPropertyDefinition (TableName, ColumnName, DataType, AllowNulls)
            OUTPUT INSERTED.Id
            VALUES (@TableName, @ColumnName, @DataType, @AllowNulls)
            """;

        using var conn = connectionFactory.Create();
        property.Id = await conn.ExecuteScalarAsync<int>(sql, property);
        return property.Id;
    }

    public async Task UpdateAsync(CustomProperty property)
    {
        const string sql = """
            UPDATE dbo.CustomPropertyDefinition
            SET TableName = @TableName, ColumnName = @ColumnName, DataType = @DataType, AllowNulls = @AllowNulls
            WHERE Id = @Id
            """;

        using var conn = connectionFactory.Create();
        await conn.ExecuteAsync(sql, property);
    }

    public async Task DeleteAsync(int id)
    {
        const string sql = "DELETE FROM dbo.CustomPropertyDefinition WHERE Id = @id";

        using var conn = connectionFactory.Create();
        await conn.ExecuteAsync(sql, new { id });
    }
}
