using System;
using Acrux.Core;
using Acrux.Core.Input;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Controls.Primitives;
using Acrux.Interactivity;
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

    /// <summary>Which definitions, around its own, a <see cref="GridSplitter"/> resizes.</summary>
    public enum GridResizeBehavior
    {
        /// <summary>By the splitter's alignment: Left/Top the previous and its own, Right/Bottom its own and the next,
        /// otherwise the previous and the next.</summary>
        BasedOnAlignment,
        CurrentAndNext,
        PreviousAndCurrent,
        PreviousAndNext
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

        public new static readonly StyledProperty<BackgroundBrush> BackgroundProperty =


            TemplatedControl.BackgroundProperty.AddOwner<GridSplitter>(null, UiInvalidation.Render);
        public static readonly StyledProperty<GridResizeDirection> ResizeDirectionProperty =
            StyledProperty.Register<GridSplitter, GridResizeDirection>(
                nameof(ResizeDirection), GridResizeDirection.Auto, UiInvalidation.None);
        public static readonly StyledProperty<GridResizeBehavior> ResizeBehaviorProperty =
            StyledProperty.Register<GridSplitter, GridResizeBehavior>(
                nameof(ResizeBehavior), GridResizeBehavior.BasedOnAlignment, UiInvalidation.None);
        public static readonly StyledProperty<float> DragIncrementProperty =
            StyledProperty.Register<GridSplitter, float>(nameof(DragIncrement), 1f, UiInvalidation.None);
        public static readonly StyledProperty<float> KeyboardIncrementProperty =
            StyledProperty.Register<GridSplitter, float>(nameof(KeyboardIncrement), 10f, UiInvalidation.None);
        public static readonly StyledProperty<bool> ShowsPreviewProperty =
            StyledProperty.Register<GridSplitter, bool>(nameof(ShowsPreview), false, UiInvalidation.None);

        /// <summary>GridSplitter.PreviewContent: the control shown at the split while a ShowsPreview drag moves it, in
        /// place of the default gray bar.</summary>
        public static readonly StyledProperty<ITemplate<VisualElement>> PreviewContentProperty =
            StyledProperty.Register<GridSplitter, ITemplate<VisualElement>>(nameof(PreviewContent), null, UiInvalidation.None);

        public ITemplate<VisualElement> PreviewContent
        {
            get { return GetValue(PreviewContentProperty); }
            set { SetValue(PreviewContentProperty, value); }
        }

        VisualElement _previewContent;
        ITemplate<VisualElement> _previewBuiltFrom;

        // Shows or hides the preview content, built from PreviewContent the first time it is shown (again when the
        // template changes).
        void ShowPreviewContent(bool show)
        {
            ITemplate<VisualElement> template = PreviewContent;
            if (show && !ReferenceEquals(template, _previewBuiltFrom))
            {
                if (_previewContent != null)
                    RemoveChild(_previewContent);
                _previewBuiltFrom = template;
                _previewContent = template == null ? null : template.Build();
                if (_previewContent != null)
                {
                    _previewContent.IsHitTestVisible = false;
                    AddChild(_previewContent);
                }
            }
            if (_previewContent == null)
                return;
            _previewContent.IsVisible = show && template != null;
            Invalidate(UiInvalidation.Arrange | UiInvalidation.Render);
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            base.ArrangeChildren(bounds);
            if (_previewContent == null || !_previewContent.IsVisible)
                return;
            Vector2 offset = _columns ? new Vector2(_moved, 0f) : new Vector2(0f, _moved);
            _previewContent.Measure(bounds.Size);
            _previewContent.Arrange(new RectangleF(bounds.Position + offset, bounds.Size));
        }

        static readonly Color PreviewColor = new Color(128, 128, 128, 160);

        Grid _grid;
        bool _columns;
        int _before;
        int _after;
        float _startBefore;
        float _startAfter;
        Vector2 _pressedAt;
        GridLength[] _startDefinitions;
        float _moved;
        bool _previewing;


        public GridResizeDirection ResizeDirection
        {
            get { return GetValue(ResizeDirectionProperty); }
            set { SetValue(ResizeDirectionProperty, value); }
        }

        /// <summary>Which definitions are resized; BasedOnAlignment (the default) goes by the splitter's alignment.</summary>
        public GridResizeBehavior ResizeBehavior
        {
            get { return GetValue(ResizeBehaviorProperty); }
            set { SetValue(ResizeBehaviorProperty, value); }
        }

        /// <summary>A drag moves the split by multiples of this, in layout units (1 by default).</summary>
        public float DragIncrement
        {
            get { return GetValue(DragIncrementProperty); }
            set { SetValue(DragIncrementProperty, Math.Max(0f, value)); }
        }

        /// <summary>The arrow keys move the split by this while the splitter has focus (10 by default).</summary>
        public float KeyboardIncrement
        {
            get { return GetValue(KeyboardIncrementProperty); }
            set { SetValue(KeyboardIncrementProperty, Math.Max(0f, value)); }
        }

        /// <summary>When true, a drag moves a preview of the splitter and resizes only when released.</summary>
        public bool ShowsPreview
        {
            get { return GetValue(ShowsPreviewProperty); }
            set { SetValue(ShowsPreviewProperty, value); }
        }

        public override bool AcceptsKeyboardFocus => true;

        protected override bool HitTestSelf(Vector2 point)
        {
            return true;
        }

        protected override void DrawSelf(RenderContext context)
        {
            if (TemplateRoot != null)
            {
                DrawPreview(context);
                return;
            }
            // Styles set Background per state (:pointerover, :pressed), as Avalonia's.
            BackgroundBrush brush = Background;
            if (brush != null)
                context.Fill(Bounds, brush);
            DrawPreview(context);
        }

        void DrawPreview(RenderContext context)
        {
            if (!_previewing || _grid == null || (_previewContent != null && _previewContent.IsVisible))
                return;
            Vector2 offset = _columns ? new Vector2(_moved, 0f) : new Vector2(0f, _moved);
            context.Fill(new RectangleF(Bounds.Position + offset, Bounds.Size), PreviewColor);
        }

        protected override void UpdatePseudoClasses()
        {
            base.UpdatePseudoClasses();
            PseudoClasses.Set(PseudoClassNames.Pressed, IsPressed);
        }

        // Avalonia's GridSplitter is a Thumb: it raises Thumb's drag events.
        public static readonly RoutedEvent<VectorEventArgs> DragStartedEvent = Thumb.DragStartedEvent;
        public static readonly RoutedEvent<VectorEventArgs> DragDeltaEvent = Thumb.DragDeltaEvent;
        public static readonly RoutedEvent<VectorEventArgs> DragCompletedEvent = Thumb.DragCompletedEvent;

        /// <summary>A drag started; e.Vector is the pointer's position.</summary>
        public event Action<object, VectorEventArgs> DragStarted;
        /// <summary>The pointer moved while dragging; e.Vector is the movement since the last DragDelta.</summary>
        public event Action<object, VectorEventArgs> DragDelta;
        /// <summary>A drag ended; e.Vector is the whole movement since DragStarted.</summary>
        public event Action<object, VectorEventArgs> DragCompleted;

        Vector2 _dragStart, _dragLast;
        bool _dragging;

        void RaiseDrag(RoutedEvent<VectorEventArgs> routedEvent, Action<object, VectorEventArgs> handler, Vector2 vector)
        {
            var e = new VectorEventArgs(routedEvent, this, vector);
            if (handler != null)
                handler(this, e);
            routedEvent.RaiseClassHandlers(this, e);
        }

        void CompleteDrag()
        {
            if (!_dragging)
                return;
            _dragging = false;
            RaiseDrag(DragCompletedEvent, DragCompleted, _dragLast - _dragStart);
        }

        internal override void PointerPressedCore(Vector2 point)
        {
            if (BeginResize())
                _pressedAt = point;
            _dragStart = _dragLast = point;
            _dragging = true;
            RaiseDrag(DragStartedEvent, DragStarted, point);
        }

        // Finds the grid and the two definitions to resize, and records their sizes; false when the splitter is not
        // between two definitions of a grid's.
        bool BeginResize()
        {
            _grid = null;
            _previewing = false;
            _moved = 0f;
            var grid = Parent as Grid;
            if (grid == null)
                return false;
            _columns = ResizeDirection == GridResizeDirection.Columns ||
                       ResizeDirection == GridResizeDirection.Auto && Bounds.Height >= Bounds.Width;
            GridLength[] definitions = _columns ? grid.ColumnDefinitionsLayout : grid.RowDefinitionsLayout;
            float[] sizes = _columns ? grid.ArrangedColumns : grid.ArrangedRows;
            int index = _columns ? GridColumn : GridRow;
            int before, after;
            switch (EffectiveBehavior())
            {
                case GridResizeBehavior.CurrentAndNext:
                    before = index;
                    after = index + 1;
                    break;
                case GridResizeBehavior.PreviousAndCurrent:
                    before = index - 1;
                    after = index;
                    break;
                default:
                    before = index - 1;
                    after = index + 1;
                    break;
            }
            if (definitions == null || sizes == null || sizes.Length != definitions.Length || before < 0 ||
                after >= definitions.Length)
                return false;

            _grid = grid;
            _before = before;
            _after = after;
            _startBefore = sizes[_before];
            _startAfter = sizes[_after];
            _startDefinitions = (GridLength[])definitions.Clone();
            return true;
        }

        GridResizeBehavior EffectiveBehavior()
        {
            GridResizeBehavior behavior = ResizeBehavior;
            if (behavior != GridResizeBehavior.BasedOnAlignment)
                return behavior;
            if (_columns)
                return HorizontalAlignment == HorizontalAlignment.Left ? GridResizeBehavior.PreviousAndCurrent
                    : HorizontalAlignment == HorizontalAlignment.Right ? GridResizeBehavior.CurrentAndNext
                    : GridResizeBehavior.PreviousAndNext;
            return VerticalAlignment == VerticalAlignment.Top ? GridResizeBehavior.PreviousAndCurrent
                : VerticalAlignment == VerticalAlignment.Bottom ? GridResizeBehavior.CurrentAndNext
                : GridResizeBehavior.PreviousAndNext;
        }

        internal override void PointerMovedCore(Vector2 point, Vector2 delta)
        {
            if (_dragging && point != _dragLast)
            {
                Vector2 step = point - _dragLast;
                _dragLast = point;
                RaiseDrag(DragDeltaEvent, DragDelta, step);
            }
            if (_grid == null)
                return;
            float moved = _columns ? point.X - _pressedAt.X : point.Y - _pressedAt.Y;
            float increment = DragIncrement;
            if (increment > 0f)
                moved = (float)Math.Round(moved / increment) * increment;
            moved = Clamp(moved);
            _moved = moved;
            if (ShowsPreview)
            {
                _previewing = true;
                ShowPreviewContent(true);
                Invalidate(UiInvalidation.Render);
                return;
            }
            Resize(moved);
        }

        // A side already under its minimum may not shrink further, but need not grow at once.
        float Clamp(float moved)
        {
            float lowest = Math.Min(0f, Minimum(_before) - _startBefore);
            float highest = Math.Max(0f, _startAfter - Minimum(_after));
            return Math.Max(lowest, Math.Min(highest, moved));
        }

        void Resize(float moved)
        {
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

        internal override void PointerReleasedCore(Vector2 point, bool clicked)
        {
            if (_grid != null && _previewing)
                Resize(_moved);
            EndResize();
            CompleteDrag();
        }

        internal override void PointerCaptureLostCore()
        {
            // A preview dropped mid-drag resizes nothing, as Avalonia cancels it.
            EndResize();
            CompleteDrag();
        }

        void EndResize()
        {
            if (_previewing)
                Invalidate(UiInvalidation.Render);
            ShowPreviewContent(false);
            _grid = null;
            _startDefinitions = null;
            _previewing = false;
        }

        // The arrow keys along the splitter's direction move the split by KeyboardIncrement.
        internal override void KeyboardInput(IInputSource input)
        {
            if (input == null)
                return;
            bool columns = ResizeDirection == GridResizeDirection.Columns ||
                           ResizeDirection == GridResizeDirection.Auto && Bounds.Height >= Bounds.Width;
            float step = 0f;
            if (columns && input.IsNewKeyPressed(Key.Left) || !columns && input.IsNewKeyPressed(Key.Up))
                step = -KeyboardIncrement;
            else if (columns && input.IsNewKeyPressed(Key.Right) || !columns && input.IsNewKeyPressed(Key.Down))
                step = KeyboardIncrement;
            if (step == 0f || !BeginResize())
                return;
            Resize(Clamp(step));
            EndResize();
        }
    }
}
