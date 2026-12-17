using Acrux.Core;
using Acrux.Layout;

namespace Acrux.Extensions
{
    /// <summary>Grid members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class GridExtensions
    {
        [ClientObsolete("Set ColumnDefinitions.")]
        public static void SetColumnDefinitions(this Grid grid, params GridLength[] columns) => grid.SetColumnDefinitions(columns);

        [ClientObsolete("Set RowDefinitions.")]
        public static void SetRowDefinitions(this Grid grid, params GridLength[] rows) => grid.SetRowDefinitions(rows);

        [ClientObsolete("Set RowDefinitions.")]
        public static void SetRowLayout(this Grid grid, params GridLength[] rows) => grid.SetRowLayout(rows);

        [ClientObsolete("Set ColumnDefinitions (pixel GridLengths).")]
        public static void SetColumns(this Grid grid, params float[] columns) => grid.SetColumns(columns);

        [ClientObsolete("Set RowDefinitions (pixel GridLengths).")]
        public static void SetRows(this Grid grid, params float[] rows) => grid.SetRows(rows);

        [ClientObsolete("Use ColumnDefinitions.")]
        public static float[] GetColumns(Grid grid) => grid.Columns;

        [ClientObsolete("Use RowDefinitions.")]
        public static float[] GetRows(Grid grid) => grid.Rows;

        [ClientObsolete("Call Grid.SetColumn and Grid.SetRow (and the span setters) on the child, then AddChild.")]
        public static T Set<T>(this Grid grid, T child, int column, int row, int columnSpan = 1, int rowSpan = 1)
            where T : VisualElement => grid.Set(child, column, row, columnSpan, rowSpan);
    }
}
