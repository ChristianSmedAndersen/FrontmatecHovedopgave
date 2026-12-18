using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using System.Globalization;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using S2NextProject.Data;
using S2NextProject.Models;
using S2NextProject.Repositories;
using S2NextProject.Services;

namespace S2NextProject.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly ITableRepository _tableRepository;
    private readonly ICustomPropertyRepository _propertyRepository;
    private readonly ICustomDataRepository _dataRepository;
    private readonly IDialogService _dialogService;

    public MainViewModel(
        ITableRepository tableRepository,
        ICustomPropertyRepository propertyRepository,
        ICustomDataRepository dataRepository,
        IDialogService dialogService)
    {
        _tableRepository = tableRepository;
        _propertyRepository = propertyRepository;
        _dataRepository = dataRepository;
        _dialogService = dialogService;

        TablesView = CollectionViewSource.GetDefaultView(Tables);
        TablesView.Filter = FilterTable;
    }

    // ---------- Tables ----------

    public ObservableCollection<DbTable> Tables { get; } = [];

    /// <summary>Filtered view of <see cref="Tables"/> used by the table list.</summary>
    public ICollectionView TablesView { get; }

    [ObservableProperty]
    private string _tableFilter = "";

    partial void OnTableFilterChanged(string value) => TablesView.Refresh();

    private bool FilterTable(object item) =>
        string.IsNullOrWhiteSpace(TableFilter) ||
        ((DbTable)item).FullName.Contains(TableFilter, StringComparison.OrdinalIgnoreCase);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SavePropertyCommand))]
    [NotifyCanExecuteChangedFor(nameof(NewPropertyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReloadDataCommand))]
    private DbTable? _selectedTable;

    partial void OnSelectedTableChanged(DbTable? value) => _ = LoadSelectedTableAsync();

    /// <summary>Existing physical columns of the selected table (read-only).</summary>
    public ObservableCollection<DbColumn> Columns { get; } = [];

    // ---------- Custom properties ----------

    /// <summary>Custom property definitions for the selected table.</summary>
    public ObservableCollection<CustomProperty> CustomProperties { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeletePropertyCommand))]
    private CustomProperty? _selectedProperty;

    partial void OnSelectedPropertyChanged(CustomProperty? value)
    {
        if (value is null) return;
        EditingId = value.Id;
        EditColumnName = value.ColumnName;
        EditDataType = value.DataType;
        EditAllowNulls = value.AllowNulls;
    }

    public IReadOnlyList<string> AvailableDataTypes => DataTypes.All;

    // ---------- Editor ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditorTitle))]
    [NotifyPropertyChangedFor(nameof(SaveButtonText))]
    private int? _editingId;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SavePropertyCommand))]
    private string _editColumnName = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SavePropertyCommand))]
    private string? _editDataType = DataTypes.All[0];

    [ObservableProperty]
    private bool _editAllowNulls = true;

    public string EditorTitle => EditingId is null ? "New property" : $"Edit property #{EditingId}";
    public string SaveButtonText => EditingId is null ? "Add" : "Update";

    // ---------- Data (rows of the selected table with custom property values) ----------

    /// <summary>Key of the selected table, or null if values cannot be stored for it.</summary>
    private TableKey? _dataKey;

    /// <summary>The custom properties shown as columns in <see cref="TableData"/>.</summary>
    private IReadOnlyList<CustomProperty> _dataProperties = [];

    /// <summary>Set while the view model itself changes rows, so those changes are not saved back.</summary>
    private bool _suppressRowEvents;

    [ObservableProperty]
    private DataView? _tableData;

    /// <summary>Which key links values to rows, and the name of the generated view.</summary>
    [ObservableProperty]
    private string _dataInfo = "";

    [ObservableProperty]
    private string _dataFilter = "";

    partial void OnDataFilterChanged(string value) => ApplyDataFilter();

    // ---------- Status ----------

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private bool _isBusy;

    // ---------- Commands ----------

    [RelayCommand]
    private async Task InitializeAsync()
    {
        await RunAsync(async () =>
        {
            await _propertyRepository.EnsureStorageAsync();
            var tables = await _tableRepository.GetTablesAsync();
            Tables.Clear();
            foreach (var t in tables) Tables.Add(t);

            // Bring every generated view up to date, e.g. after a source table gained a column.
            var problems = new List<string>();
            foreach (var name in await _propertyRepository.GetTableNamesAsync())
            {
                var table = tables.FirstOrDefault(t => t.FullName.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (table is null) continue;
                try { await _dataRepository.RebuildViewAsync(table); }
                catch (Exception ex) { problems.Add($"{name}: {ex.Message}"); }
            }

            StatusMessage = $"Loaded {tables.Count} tables.";
            if (problems.Count > 0)
                _dialogService.ShowError("Some views could not be updated:\n\n" + string.Join("\n", problems));
        });
    }

    [RelayCommand(CanExecute = nameof(HasSelectedTable))]
    private void NewProperty() => ResetEditor();

    [RelayCommand(CanExecute = nameof(CanSaveProperty))]
    private async Task SavePropertyAsync()
    {
        if (SelectedTable is not { } table || EditDataType is null) return;

        var property = new CustomProperty
        {
            Id = EditingId ?? 0,
            TableName = table.FullName,
            ColumnName = EditColumnName.Trim(),
            DataType = EditDataType,
            AllowNulls = EditAllowNulls,
        };

        if (ValidateColumnName(property) is { } error)
        {
            _dialogService.ShowError(error, "Invalid column name");
            return;
        }

        await RunAsync(async () =>
        {
            string action;
            if (EditingId is null)
            {
                await _propertyRepository.AddAsync(property);
                action = $"Added '{property.ColumnName}' to {property.TableName}.";
            }
            else
            {
                await _propertyRepository.UpdateAsync(property);
                action = $"Updated '{property.ColumnName}' on {property.TableName}.";
            }

            await ReloadPropertiesAsync();
            ResetEditor();
            var view = await _dataRepository.RebuildViewAsync(table);
            await LoadDataAsync(table);
            StatusMessage = action + ViewStatus(view);
        });
    }

    [RelayCommand(CanExecute = nameof(HasSelectedProperty))]
    private async Task DeletePropertyAsync()
    {
        if (SelectedProperty is not { } property || SelectedTable is not { } table) return;

        if (!_dialogService.Confirm(
                $"Delete property '{property.ColumnName}' from {property.TableName}?\n\n" +
                "All values stored for it are deleted too.", "Delete property"))
            return;

        await RunAsync(async () =>
        {
            await _propertyRepository.DeleteAsync(property.Id);
            await ReloadPropertiesAsync();
            ResetEditor();
            var view = await _dataRepository.RebuildViewAsync(table);
            await LoadDataAsync(table);
            StatusMessage = $"Deleted '{property.ColumnName}'." + ViewStatus(view);
        });
    }

    [RelayCommand(CanExecute = nameof(HasSelectedTable))]
    private async Task ReloadDataAsync()
    {
        if (SelectedTable is not { } table) return;
        await RunAsync(async () =>
        {
            await LoadDataAsync(table);
            StatusMessage = $"Reloaded {TableData?.Count ?? 0} rows of {table.FullName}.";
        });
    }

    private bool HasSelectedTable() => SelectedTable is not null;
    private bool HasSelectedProperty() => SelectedProperty is not null;
    private bool CanSaveProperty() =>
        SelectedTable is not null && !string.IsNullOrWhiteSpace(EditColumnName) && EditDataType is not null;

    // ---------- Helpers ----------

    /// <summary>Custom columns share the view with the table's own columns, so names must be unique there.</summary>
    private string? ValidateColumnName(CustomProperty property)
    {
        var name = property.ColumnName;
        if (name.Length > 128)
            return "The column name can be at most 128 characters.";
        if (name.Equals(ExtendedTableSql.RowKeyColumn, StringComparison.OrdinalIgnoreCase))
            return $"'{name}' is reserved.";
        if (Columns.Any(c => c.ColumnName.Equals(name, StringComparison.OrdinalIgnoreCase)))
            return $"{property.TableName} already has a column named '{name}'.";
        if (CustomProperties.Any(p => p.Id != property.Id && p.ColumnName.Equals(name, StringComparison.OrdinalIgnoreCase)))
            return $"{property.TableName} already has a custom property named '{name}'.";
        return null;
    }

    private static string ViewStatus(string? view) => view is null ? "" : $" View {view} updated.";

    private async Task LoadSelectedTableAsync()
    {
        Columns.Clear();
        CustomProperties.Clear();
        ClearData();
        ResetEditor();
        if (SelectedTable is not { } table) return;

        await RunAsync(async () =>
        {
            var columns = await _tableRepository.GetColumnsAsync(table);
            // Guard against the user switching table while we were loading.
            if (SelectedTable != table) return;
            foreach (var c in columns) Columns.Add(c);
            await ReloadPropertiesAsync();
            await LoadDataAsync(table);
            if (SelectedTable != table) return;
            StatusMessage = $"{table.FullName}: {Columns.Count} columns, {CustomProperties.Count} custom properties, " +
                            $"{TableData?.Count ?? 0} rows.";
        });
    }

    private async Task ReloadPropertiesAsync()
    {
        if (SelectedTable is not { } table) return;
        var properties = await _propertyRepository.GetByTableAsync(table.FullName);
        if (SelectedTable != table) return;
        CustomProperties.Clear();
        foreach (var p in properties) CustomProperties.Add(p);
    }

    /// <summary>Loads all rows of <paramref name="table"/>; custom property columns are editable when the table has a key.</summary>
    private async Task LoadDataAsync(DbTable table)
    {
        var key = await _dataRepository.GetKeyAsync(table);
        var properties = CustomProperties.ToList();
        var data = await _dataRepository.LoadAsync(table, Columns.ToList(), key, properties);
        if (SelectedTable != table) return;

        var customNames = properties.Select(p => p.ColumnName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (DataColumn column in data.Columns)
        {
            var isCustom = key is not null && customNames.Contains(column.ColumnName);
            column.ReadOnly = !isCustom;
            if (isCustom)
            {
                column.AllowDBNull = true;  // rows without a stored value show as empty
                column.MaxLength = -1;      // length is checked by the database against the property's type
            }
        }
        data.AcceptChanges();

        ClearData();
        _dataKey = key;
        _dataProperties = key is null ? [] : properties;
        data.RowChanged += OnDataRowChanged;
        TableData = data.DefaultView;
        ApplyDataFilter();

        var view = ExtendedTableSql.ViewFullName(table);
        DataInfo = key is null
            ? $"{table.FullName} has no primary key or unique index on NOT NULL columns, so custom values cannot be stored for its rows."
            : properties.Count == 0
                ? $"Rows are identified by {key.Description}. Add a custom property to get an editable column and the view {view}."
                : $"Rows are identified by {key.Description}. Custom columns (italic) are editable. SQL view: {view}";
    }

    private void ClearData()
    {
        if (TableData?.Table is { } old) old.RowChanged -= OnDataRowChanged;
        TableData = null;
        _dataKey = null;
        _dataProperties = [];
        DataInfo = "";
    }

    private void ApplyDataFilter()
    {
        if (TableData is not { } view) return;
        var text = DataFilter.Trim();
        if (text.Length == 0)
        {
            view.RowFilter = "";
            return;
        }

        // DataView LIKE pattern: '*', '%', '[' and ']' must be bracketed, quotes doubled.
        var pattern = string.Concat(text.Select(ch => ch switch
        {
            '*' or '%' or '[' or ']' => $"[{ch}]",
            '\'' => "''",
            _ => ch.ToString(),
        }));
        view.RowFilter = string.Join(" OR ", view.Table!.Columns.Cast<DataColumn>()
            .Where(c => c.ColumnName != ExtendedTableSql.RowKeyColumn && c.DataType != typeof(byte[]))
            .Select(c => $"CONVERT([{c.ColumnName.Replace("]", "\\]")}], 'System.String') LIKE '%{pattern}%'"));
    }

    private void OnDataRowChanged(object sender, DataRowChangeEventArgs e)
    {
        if (_suppressRowEvents || e.Action != DataRowAction.Change) return;
        _ = SaveRowAsync(e.Row);
    }

    /// <summary>Saves the custom values the user changed in one row, then accepts or rolls back the row.</summary>
    private async Task SaveRowAsync(DataRow row)
    {
        // Let the grid finish its edit before the row's state is changed here.
        await Task.Yield();
        if (row.RowState != DataRowState.Modified) return;

        var properties = _dataProperties;
        if (_dataKey is null || row[ExtendedTableSql.RowKeyColumn] is not string rowKey)
        {
            SetRow(row, r => r.RejectChanges());
            return;
        }

        var changes = properties
            .Where(p => !Equals(row[p.ColumnName, DataRowVersion.Original], row[p.ColumnName, DataRowVersion.Current]))
            .Select(p => (Property: p, Value: row[p.ColumnName, DataRowVersion.Current]))
            .ToList();

        var saved = new List<(CustomProperty Property, object Value)>();
        try
        {
            IsBusy = true;
            foreach (var (property, value) in changes)
            {
                var text = ToSqlText(value);
                if (text is null && !property.AllowNulls)
                    throw new InvalidOperationException($"'{property.ColumnName}' does not allow empty values.");
                await _dataRepository.SetValueAsync(property, rowKey, text);
                saved.Add((property, value));
            }

            SetRow(row, r => r.AcceptChanges());
            StatusMessage = changes.Count == 1
                ? $"Saved '{changes[0].Property.ColumnName}' for row {rowKey}."
                : $"Saved {changes.Count} values for row {rowKey}.";
        }
        catch (Exception ex)
        {
            // Show what is really stored: keep the values that were saved, undo the rest.
            SetRow(row, r =>
            {
                r.RejectChanges();
                if (saved.Count == 0) return;
                foreach (var (property, value) in saved) r[property.ColumnName] = value;
                r.AcceptChanges();
            });
            StatusMessage = "Error: " + ex.Message;
            _dialogService.ShowError(ex.Message, "Value not saved");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void SetRow(DataRow row, Action<DataRow> change)
    {
        if (row.RowState == DataRowState.Detached) return;
        _suppressRowEvents = true;
        try { change(row); }
        finally { _suppressRowEvents = false; }
    }

    /// <summary>
    /// Culture-independent text for a value from the grid; the database converts it to the property's
    /// type (see <see cref="DataTypes.ParseSql"/>). Empty text means no value.
    /// </summary>
    private static string? ToSqlText(object? value) => value switch
    {
        null or DBNull => null,
        string s => string.IsNullOrWhiteSpace(s) ? null : s,
        bool b => b ? "1" : "0",
        DateTime d => d.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff", CultureInfo.InvariantCulture),
        TimeSpan t => t.ToString("c", CultureInfo.InvariantCulture),
        byte[] bytes => "0x" + Convert.ToHexString(bytes),
        double d => d.ToString("R", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString(),
    };

    private void ResetEditor()
    {
        SelectedProperty = null;
        EditingId = null;
        EditColumnName = "";
        EditDataType = DataTypes.All[0];
        EditAllowNulls = true;
    }

    private async Task RunAsync(Func<Task> action)
    {
        try
        {
            IsBusy = true;
            await action();
        }
        catch (Exception ex)
        {
            StatusMessage = "Error: " + ex.Message;
            _dialogService.ShowError(ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
