using S2NextProject.Models;

namespace S2NextProject.Repositories;

/// <summary>CRUD for custom property definitions stored in dbo.CustomPropertyDefinition.</summary>
public interface ICustomPropertyRepository
{
    /// <summary>Creates dbo.CustomPropertyDefinition and dbo.CustomPropertyValue if they do not exist.</summary>
    Task EnsureStorageAsync();

    Task<IReadOnlyList<CustomProperty>> GetByTableAsync(string tableName);

    /// <summary>Names (e.g. "dbo.pnt") of all tables that have at least one custom property.</summary>
    Task<IReadOnlyList<string>> GetTableNamesAsync();

    Task<CustomProperty?> GetByIdAsync(int id);
    Task<int> AddAsync(CustomProperty property);
    Task UpdateAsync(CustomProperty property);

    /// <summary>Deletes the definition and, through the foreign key, all of its values.</summary>
    Task DeleteAsync(int id);
}
