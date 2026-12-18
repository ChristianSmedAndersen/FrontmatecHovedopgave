using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using S2NextProject.Data;

namespace S2NextProject.Views;

public partial class MainView : UserControl
{
    public MainView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Columns of the data grid are generated from the loaded table. The view model marks the table's
    /// own columns read-only, so the editable ones are the custom properties.
    /// </summary>
    private void OnDataAutoGeneratingColumn(object? sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        if (e.PropertyName == ExtendedTableSql.RowKeyColumn)
        {
            e.Cancel = true;
            return;
        }

        // A plain string header would drop the first underscore (pnt_name shows as "pntname").
        var header = new TextBlock { Text = e.PropertyName };

        if (!e.Column.IsReadOnly)
        {
            header.FontStyle = FontStyles.Italic;
            header.ToolTip = "Custom property: editable, stored in dbo.CustomPropertyValue";
            // Clearing a cell stores "no value" instead of failing to convert an empty string.
            if (e.Column is DataGridBoundColumn { Binding: Binding binding })
                binding.TargetNullValue = string.Empty;
        }

        e.Column.Header = header;
    }
}
