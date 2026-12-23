using System;
using System.Collections.Generic;
using Acrux.Controls;
using Acrux.Controls.Primitives;
using Acrux.Interactivity;
using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Extensions;
using Acrux.Rendering;
using VRageMath;

namespace Acrux.Layout
{
    /// <summary>
    /// VirtualizingStackPanel as an ItemsControl items panel: stacks items along <see cref="Orientation"/> and only
    /// realizes the ones inside the enclosing ScrollViewer's viewport, plus <see cref="CacheLength"/> viewports on each
    /// side. Items share the size of the first one along the stacking direction.
    /// </summary>
    public sealed class VirtualizingStackPanel : Panel, IVirtualizingItemsPanel, IScrollSnapPointsInfo
    {
        const int Buffer = 2;

        public static readonly StyledProperty<bool> AreHorizontalSnapPointsRegularProperty =
            StyledProperty.Register<VirtualizingStackPanel, bool>(nameof(AreHorizontalSnapPointsRegular), false, UiInvalidation.None);
        public static readonly StyledProperty<bool> AreVerticalSnapPointsRegularProperty =
            StyledProperty.Register<VirtualizingStackPanel, bool>(nameof(AreVerticalSnapPointsRegular), false, UiInvalidation.None);

        /// <summary>Whether a scroll viewer snaps a horizontal panel at regular intervals (the items' shared width).</summary>
        public bool AreHorizontalSnapPointsRegular
        {
            get { return GetValue(AreHorizontalSnapPointsRegularProperty); }
            set { SetValue(AreHorizontalSnapPointsRegularProperty, value); }
        }

        /// <summary>The same for a vertical panel.</summary>
        public bool AreVerticalSnapPointsRegular
        {
            get { return GetValue(AreVerticalSnapPointsRegularProperty); }
            set { SetValue(AreVerticalSnapPointsRegularProperty, value); }
        }

        /// <summary>The items' size or number changed, in a horizontal panel.</summary>
        public event Action<object, RoutedEventArgs> HorizontalSnapPointsChanged;
        /// <summary>The items' size or number changed, in a vertical panel.</summary>
        public event Action<object, RoutedEventArgs> VerticalSnapPointsChanged;

        /// <summary>Each item's start, center or end along the stacking axis (every item, realized or not).</summary>
        public IReadOnlyList<double> GetIrregularSnapPoints(Orientation orientation, SnapPointsAlignment snapPointsAlignment)
        {
            var points = new List<double>();
            ItemsControl owner = Owner;
            if (orientation != Orientation || owner == null || _itemLength <= 0f)
                return points;
            double shift = snapPointsAlignment == SnapPointsAlignment.Near ? 0d
                : snapPointsAlignment == SnapPointsAlignment.Center ? _itemLength * .5d : _itemLength;
            for (int i = 0; i < owner.ItemCount; i++)
                points.Add(i * (double)_itemLength + shift);
            return points;
        }

        /// <summary>The items' shared size as the interval; offset is where the first snap point is.</summary>
        public double GetRegularSnapPoints(Orientation orientation, SnapPointsAlignment snapPointsAlignment, out double offset)
        {
            offset = 0d;
            if (orientation != Orientation || _itemLength <= 0f)
                return 0d;
            offset = snapPointsAlignment == SnapPointsAlignment.Near ? 0d
                : snapPointsAlignment == SnapPointsAlignment.Center ? _itemLength * .5d : _itemLength;
            return _itemLength;
        }

        float _snapLength = float.NaN;
        int _snapCount = -1;

        void CheckSnapPoints(int count)
        {
            if (_snapLength == _itemLength && _snapCount == count)
                return;
            bool first = _snapCount < 0;
            _snapLength = _itemLength;
            _snapCount = count;
            if (first)
                return;
            Action<object, RoutedEventArgs> handler = Horizontal ? HorizontalSnapPointsChanged : VerticalSnapPointsChanged;
            if (handler != null)
                handler(this, new RoutedEventArgs(null, this));
        }

        public static readonly StyledProperty<Orientation> OrientationProperty =
            StyledProperty.Register<VirtualizingStackPanel, Orientation>(nameof(Orientation), Orientation.Vertical, UiInvalidation.Measure);
        public static readonly StyledProperty<double> CacheLengthProperty =
            StyledProperty.Register<VirtualizingStackPanel, double>(nameof(CacheLength), 0d, UiInvalidation.Arrange);

        float _itemLength;

        /// <summary>The stacking direction (Vertical by default).</summary>
        public Orientation Orientation
        {
            get { return GetValue(OrientationProperty); }
            set { SetValue(OrientationProperty, value); }
        }

        /// <summary>How many viewport lengths of items are kept realized before and after the viewport (0 by default).</summary>
        public double CacheLength
        {
            get { return GetValue(CacheLengthProperty); }
            set { SetValue(CacheLengthProperty, value); }
        }

        ItemsControl Owner => Parent as ItemsControl;

        bool Horizontal => Orientation == Orientation.Horizontal;

        protected override void DrawSelf(RenderContext context)
        {
            DrawBackground(context);
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            ItemsControl owner = Owner;
            int count = owner == null ? 0 : owner.ItemCount;
            if (count == 0)
            {
                _itemLength = 0f;
                return Vector2.Zero;
            }

            VisualElement sample = owner.RealizeContainer(0);
            if (Horizontal)
            {
                Vector2 desired = sample.Measure(new Vector2(float.PositiveInfinity, availableSize.Y));
                _itemLength = Math.Max(1f, desired.X);
                return new Vector2(count * _itemLength, desired.Y);
            }
            Vector2 measured = sample.Measure(new Vector2(availableSize.X, float.PositiveInfinity));
            _itemLength = Math.Max(1f, measured.Y);
            return new Vector2(measured.X, count * _itemLength);
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            ItemsControl owner = Owner;
            int count = owner == null ? 0 : owner.ItemCount;
            CheckSnapPoints(count);
            if (count == 0 || _itemLength <= 0f)
            {
                if (owner != null)
                    owner.RecycleOutside(0, -1);
                return;
            }

            bool horizontal = Horizontal;
            RectangleF viewport = FindViewport(bounds);
            float origin = horizontal ? bounds.X : bounds.Y;
            float start = horizontal ? viewport.X : viewport.Y;
            float length = horizontal ? viewport.Width : viewport.Height;
            float cache = (float)Math.Max(0d, CacheLength) * length;
            int first = Math.Max(0, (int)Math.Floor((start - cache - origin) / _itemLength) - Buffer);
            int last = Math.Min(count - 1, (int)Math.Ceiling((start + length + cache - origin) / _itemLength) + Buffer);
            owner.RecycleOutside(first, last);
            for (int index = first; index <= last; index++)
            {
                VisualElement container = owner.RealizeContainer(index);
                if (horizontal)
                {
                    container.Measure(new Vector2(_itemLength, bounds.Height));
                    container.ArrangeInSlot(new RectangleF(bounds.X + index * _itemLength, bounds.Y, _itemLength, bounds.Height));
                }
                else
                {
                    container.Measure(new Vector2(bounds.Width, _itemLength));
                    container.ArrangeInSlot(new RectangleF(bounds.X, bounds.Y + index * _itemLength, bounds.Width, _itemLength));
                }
            }
        }

        RectangleF FindViewport(RectangleF bounds)
        {
            for (VisualElement ancestor = Parent; ancestor != null; ancestor = ancestor.Parent)
            {
                var scrollViewer = ancestor as ScrollViewer;
                if (scrollViewer != null)
                    return scrollViewer.ViewportBounds;
            }
            return bounds;
        }
    }
}
