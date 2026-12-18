using S2NextProject.Models;

namespace S2NextProject.Repositories;

/// <summary>Reads the database schema (tables and their columns). Read-only.</summary>
public interface ITableRepository
{
    Task<IReadOnlyList<DbTable>> GetTablesAsync();
    Task<IReadOnlyList<DbColumn>> GetColumnsAsync(DbTable table);
}
