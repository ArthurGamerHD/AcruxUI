using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using VRageMath;

namespace Acrux.Controls
{
    /// <summary>A text label; clicking it gives keyboard focus to its <see cref="Target"/>, as Avalonia's Label.</summary>
    public sealed class Label : TextBlock
    {
        static Label() { }

        public static readonly StyledProperty<VisualElement> TargetProperty =
            StyledProperty.Register<Label, VisualElement>(nameof(Target), null, UiInvalidation.None);

        /// <summary>The control a click on the label focuses (a TextBox it names, for instance).</summary>
        public VisualElement Target
        {
            get { return GetValue(TargetProperty); }
            set { SetValue(TargetProperty, value); }
        }

        protected override bool HitTestSelf(Vector2 point)
        {
            return Target != null || base.HitTestSelf(point);
        }

        internal override void PointerPressedCore(Vector2 point)
        {
            base.PointerPressedCore(point);
            VisualElement target = Target;
            if (target != null && target.IsEffectivelyEnabled)
                target.Focus();
        }
    }
}
