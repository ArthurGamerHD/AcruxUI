using System.Collections.Generic;
using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using VRageMath;

namespace Acrux.Layout
{
    /// <summary>
    /// Avalonia's Canvas: places each child at the absolute position its attached Canvas.Left/Top (or Right/Bottom,
    /// from the canvas's far edges) give, at the size it measures with unlimited room. The canvas itself measures
    /// nothing: give it a size, or let its parent stretch it.
    /// </summary>
    public sealed class Canvas : Panel
    {
        public static readonly StyledProperty<float> LeftProperty =
            StyledProperty.RegisterAttached<Control, float>(typeof(Canvas), "Left", float.NaN, UiInvalidation.Arrange);
        public static readonly StyledProperty<float> TopProperty =
            StyledProperty.RegisterAttached<Control, float>(typeof(Canvas), "Top", float.NaN, UiInvalidation.Arrange);
        public static readonly StyledProperty<float> RightProperty =
            StyledProperty.RegisterAttached<Control, float>(typeof(Canvas), "Right", float.NaN, UiInvalidation.Arrange);
        public static readonly StyledProperty<float> BottomProperty =
            StyledProperty.RegisterAttached<Control, float>(typeof(Canvas), "Bottom", float.NaN, UiInvalidation.Arrange);

        public static float GetLeft(Control element) => element.GetValue(LeftProperty);
        public static void SetLeft(Control element, float value) => element.SetValue(LeftProperty, value);
        public static float GetTop(Control element) => element.GetValue(TopProperty);
        public static void SetTop(Control element, float value) => element.SetValue(TopProperty, value);
        public static float GetRight(Control element) => element.GetValue(RightProperty);
        public static void SetRight(Control element, float value) => element.SetValue(RightProperty, value);
        public static float GetBottom(Control element) => element.GetValue(BottomProperty);
        public static void SetBottom(Control element, float value) => element.SetValue(BottomProperty, value);

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            var unlimited = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            IReadOnlyList<VisualElement> children = VisualChildren;
            for (int i = 0; i < children.Count; i++)
                children[i].Measure(unlimited);
            return Vector2.Zero;
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            IReadOnlyList<VisualElement> children = VisualChildren;
            for (int i = 0; i < children.Count; i++)
            {
                VisualElement child = children[i];
                if (!child.Visible)
                    continue;
                Vector2 size = child.DesiredSize;
                float x = 0f, y = 0f;
                float left = GetLeft(child), top = GetTop(child);
                if (!float.IsNaN(left))
                    x = left;
                else
                {
                    float right = GetRight(child);
                    if (!float.IsNaN(right))
                        x = bounds.Width - size.X - right;
                }
                if (!float.IsNaN(top))
                    y = top;
                else
                {
                    float bottom = GetBottom(child);
                    if (!float.IsNaN(bottom))
                        y = bounds.Height - size.Y - bottom;
                }
                child.ArrangeInSlot(new RectangleF(bounds.X + x, bounds.Y + y, size.X, size.Y), size);
            }
        }
    }
}
