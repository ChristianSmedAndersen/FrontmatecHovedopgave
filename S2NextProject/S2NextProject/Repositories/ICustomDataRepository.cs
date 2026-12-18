using System.Data;
using S2NextProject.Models;

namespace S2NextProject.Repositories;

/// <summary>
/// Custom property values (dbo.CustomPropertyValue) and the generated views that show a table
/// with its custom properties as extra columns, e.g. dbo.pnt_ext.
/// </summary>
public interface ICustomDataRepository
{
    /// <summary>The key that identifies the table's rows, or null if it has no primary key or usable unique index.</summary>
    Task<TableKey?> GetKeyAsync(DbTable table);

    /// <summary>
    /// All rows of the table plus one column per custom property, and the row key in
    /// <see cref="Data.ExtendedTableSql.RowKeyColumn"/> when the table has a key.
    /// </summary>
    Task<DataTable> LoadAsync(DbTable table, IReadOnlyList<DbColumn> columns, TableKey? key,
        IReadOnlyList<CustomProperty> properties);

    /// <summary>
    /// Validates <paramref name="value"/> against the property's data type, then stores it in canonical
    /// form; null removes the value. Throws if the value does not fit the data type.
    /// </summary>
    Task SetValueAsync(CustomProperty property, string rowKey, string? value);

    /// <summary>
    /// Creates or alters the table's view so it matches its current columns and custom properties,
    /// or drops it when there are no properties or no key. Returns the view's name, or null if there is none.
    /// </summary>
    Task<string?> RebuildViewAsync(DbTable table);
}
