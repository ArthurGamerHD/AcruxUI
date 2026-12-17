using System;
using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Layout;
using Acrux.Rendering;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Controls
{
    /// <summary>Which definitions a <see cref="GridSplitter"/> resizes.</summary>
    public enum GridResizeDirection
    {
        /// <summary>Columns when the splitter is at least as tall as it is wide, rows otherwise.</summary>
        Auto,
        Columns,
        Rows
    }

    /// <summary>
    /// GridSplitter: placed in its own column (or row) of a <see cref="Grid"/>, dragging it resizes the definitions
    /// on either side. A fixed or Auto neighbour becomes a pixel size; a star neighbour takes up the difference, and two
    /// star neighbours share their total by the new sizes. Neither side goes below the MinWidth (MinHeight for rows)
    /// of the controls in it.
    /// </summary>
    public sealed class GridSplitter : TemplatedControl
    {
        static GridSplitter() { }

        public static readonly StyledProperty<BackgroundBrush> BackgroundProperty =
            StyledProperty.Register<GridSplitter, BackgroundBrush>(
                nameof(Background), null, UiInvalidation.Render);
        public static readonly StyledProperty<GridResizeDirection> ResizeDirectionProperty =
            StyledProperty.Register<GridSplitter, GridResizeDirection>(
                nameof(ResizeDirection), GridResizeDirection.Auto, UiInvalidation.None);

        Grid _grid;
        bool _columns;
        int _before;
        int _after;
        float _startBefore;
        float _startAfter;
        Vector2 _pressedAt;
        GridLength[] _startDefinitions;

        public BackgroundBrush Background
        {
            get { return GetValue(BackgroundProperty); }
            set { SetValue(BackgroundProperty, value); }
        }

        public GridResizeDirection ResizeDirection
        {
            get { return GetValue(ResizeDirectionProperty); }
            set { SetValue(ResizeDirectionProperty, value); }
        }

        protected override bool HitTestSelf(Vector2 point)
        {
            return true;
        }

        protected override void DrawSelf(RenderContext context)
        {
            if (TemplateRoot != null)
                return;
            // Styles set Background per state (:pointerover, :pressed), as Avalonia's.
            BackgroundBrush brush = Background;
            if (brush != null)
                context.Fill(Bounds, brush);
        }

        protected override void UpdatePseudoClasses()
        {
            base.UpdatePseudoClasses();
            PseudoClasses.Set(PseudoClassNames.Pressed, IsPressed);
        }

        internal override void PointerPressed(Vector2 point)
        {
            _grid = null;
            var grid = Parent as Grid;
            if (grid == null)
                return;
            _columns = ResizeDirection == GridResizeDirection.Columns ||
                       ResizeDirection == GridResizeDirection.Auto && Bounds.Height >= Bounds.Width;
            GridLength[] definitions = _columns ? grid.ColumnDefinitionsLayout : grid.RowDefinitionsLayout;
            float[] sizes = _columns ? grid.ArrangedColumns : grid.ArrangedRows;
            int index = _columns ? GridColumn : GridRow;
            if (definitions == null || sizes == null || sizes.Length != definitions.Length || index < 1 ||
                index + 1 >= definitions.Length)
                return;

            _grid = grid;
            _before = index - 1;
            _after = index + 1;
            _startBefore = sizes[_before];
            _startAfter = sizes[_after];
            _startDefinitions = (GridLength[])definitions.Clone();
            _pressedAt = point;
        }

        internal override void PointerMoved(Vector2 point, Vector2 delta)
        {
            if (_grid == null)
                return;
            float moved = _columns ? point.X - _pressedAt.X : point.Y - _pressedAt.Y;
            // A side already under its minimum may not shrink further, but need not grow at once.
            float lowest = Math.Min(0f, Minimum(_before) - _startBefore);
            float highest = Math.Max(0f, _startAfter - Minimum(_after));
            moved = Math.Max(lowest, Math.Min(highest, moved));
            float before = _startBefore + moved;
            float after = _startAfter - moved;

            var definitions = (GridLength[])_startDefinitions.Clone();
            GridLength oldBefore = definitions[_before];
            GridLength oldAfter = definitions[_after];
            if (oldBefore.IsStar && oldAfter.IsStar)
            {
                float weight = oldBefore.Value + oldAfter.Value;
                float total = before + after;
                definitions[_before] = new GridLength(total > 0f ? weight * before / total : 0f, GridUnitType.Star);
                definitions[_after] = new GridLength(total > 0f ? weight * after / total : 0f, GridUnitType.Star);
            }
            else
            {
                if (!oldBefore.IsStar)
                    definitions[_before] = new GridLength(before);
                if (!oldAfter.IsStar)
                    definitions[_after] = new GridLength(after);
            }

            if (_columns)
                _grid.SetColumnDefinitions(definitions);
            else
                _grid.SetRowDefinitions(definitions);
        }

        // Acrux's definitions have no MinWidth or MinHeight of their own: a definition is as small as the largest
        // minimum, margins included, of the controls placed in it alone.
        float Minimum(int index)
        {
            float minimum = 0f;
            foreach (VisualElement control in _grid.VisualChildren)
            {
                if (!control.Visible)
                    continue;
                int at = _columns ? control.GridColumn : control.GridRow;
                int span = _columns ? control.GridColumnSpan : control.GridRowSpan;
                if (at != index || span != 1)
                    continue;
                Vector4 margin = control.Margin;
                minimum = Math.Max(minimum, _columns
                    ? control.MinWidth + margin.X + margin.Z
                    : control.MinHeight + margin.Y + margin.W);
            }
            return minimum;
        }

        internal override void PointerReleased(Vector2 point, bool clicked)
        {
            _grid = null;
            _startDefinitions = null;
        }

        internal override void PointerCaptureLost()
        {
            _grid = null;
            _startDefinitions = null;
        }
    }
}
