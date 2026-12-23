using System;
using Acrux.Controls.Primitives;
using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Layout;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Controls
{
    /// <summary>
    /// ToolTip: the popup shown for a control's <c>ToolTip.Tip</c> after the pointer rests on it for
    /// <c>ToolTip.ShowDelay</c> milliseconds. Text tips are wrapped in a TextBlock; a visual tip is shown as is. Tooltips
    /// do not take input.
    /// </summary>
    public class ToolTip : Decorator
    {
        public static readonly StyledProperty<object> TipProperty =
            StyledProperty.RegisterAttached<Control, object>(typeof(ToolTip), "Tip", null);
        public static readonly StyledProperty<PlacementMode> PlacementProperty =
            StyledProperty.RegisterAttached<Control, PlacementMode>(typeof(ToolTip), "Placement", PlacementMode.Pointer);
        public static readonly StyledProperty<int> ShowDelayProperty =
            StyledProperty.RegisterAttached<Control, int>(typeof(ToolTip), "ShowDelay", 400);
        public static readonly StyledProperty<float> HorizontalOffsetProperty =
            StyledProperty.RegisterAttached<Control, float>(typeof(ToolTip), "HorizontalOffset", 0f);
        public static readonly StyledProperty<float> VerticalOffsetProperty =
            StyledProperty.RegisterAttached<Control, float>(typeof(ToolTip), "VerticalOffset", 20f);
        public static readonly StyledProperty<bool> IsOpenProperty =
            StyledProperty.RegisterAttached<Control, bool>(typeof(ToolTip), "IsOpen", false);
        /// <summary>ToolTip.ShowOnDisabled: whether a disabled control still shows its tip (false, as Avalonia's).</summary>
        public static readonly StyledProperty<bool> ShowOnDisabledProperty =
            StyledProperty.RegisterAttached<Control, bool>(typeof(ToolTip), "ShowOnDisabled", false);
        /// <summary>ToolTip.BetweenShowDelay: moving from one tip to another within this many milliseconds shows the next at once.</summary>
        public static readonly StyledProperty<int> BetweenShowDelayProperty =
            StyledProperty.RegisterAttached<Control, int>(typeof(ToolTip), "BetweenShowDelay", 100);
        /// <summary>ToolTip.CustomPopupPlacementCallback: with Placement Custom, it decides where the tip goes (the
        /// parameters start at the control's bounds, below it, with the tip's offsets).</summary>
        public static readonly StyledProperty<CustomPopupPlacementCallback> CustomPopupPlacementCallbackProperty =
            StyledProperty.RegisterAttached<Control, CustomPopupPlacementCallback>(typeof(ToolTip), "CustomPopupPlacementCallback", null);
        public static CustomPopupPlacementCallback GetCustomPopupPlacementCallback(Control element) =>
            element.GetValue(CustomPopupPlacementCallbackProperty);
        public static void SetCustomPopupPlacementCallback(Control element, CustomPopupPlacementCallback value) =>
            element.SetValue(CustomPopupPlacementCallbackProperty, value);
        /// <summary>ToolTip.ServiceEnabled: false turns tooltips off for the control and everything in it.</summary>
        public static readonly StyledProperty<bool> ServiceEnabledProperty =
            StyledProperty.RegisterAttached<Control, bool>(typeof(ToolTip), "ServiceEnabled", true);

        public static readonly StyledProperty<IDataTemplate> ContentTemplateProperty =
            StyledProperty.Register<ToolTip, IDataTemplate>(nameof(ContentTemplate), null, UiInvalidation.Measure);
        public static readonly StyledProperty<HorizontalAlignment> HorizontalContentAlignmentProperty =
            StyledProperty.Register<ToolTip, HorizontalAlignment>(nameof(HorizontalContentAlignment), HorizontalAlignment.Stretch, UiInvalidation.Arrange);
        public static readonly StyledProperty<VerticalAlignment> VerticalContentAlignmentProperty =
            StyledProperty.Register<ToolTip, VerticalAlignment>(nameof(VerticalContentAlignment), VerticalAlignment.Stretch, UiInvalidation.Arrange);

        readonly Border _chrome;
        readonly ContentControl _presenter;
        readonly TextBlock _text;
        object _content;

        /// <summary>ContentControl.ContentTemplate: builds the view of a value Content (else a matching DataTemplate up
        /// the owner's tree; else the value is shown as wrapped text).</summary>
        public IDataTemplate ContentTemplate
        {
            get { return GetValue(ContentTemplateProperty); }
            set { SetValue(ContentTemplateProperty, value); }
        }

        public HorizontalAlignment HorizontalContentAlignment
        {
            get { return GetValue(HorizontalContentAlignmentProperty); }
            set { SetValue(HorizontalContentAlignmentProperty, value); }
        }

        public VerticalAlignment VerticalContentAlignment
        {
            get { return GetValue(VerticalContentAlignmentProperty); }
            set { SetValue(VerticalContentAlignmentProperty, value); }
        }

        // Puts the content in the presenter: a visual as is, a value through the template that applies, else as text.
        void Present()
        {
            object value = _content;
            var visual = value as VisualElement;
            IDataTemplate template = visual != null || value == null ? null
                : ContentTemplate ?? (value is string ? null : this.FindDataTemplate(value));
            if (visual == null && template == null)
            {
                _text.Text = value == null ? string.Empty : value.ToString();
                _presenter.ContentTemplate = null;
                _presenter.Content = _text;
                return;
            }
            _presenter.ContentTemplate = template;
            _presenter.Content = value;
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (property == ContentTemplateProperty)
                Present();
            else if (property == HorizontalContentAlignmentProperty)
                _presenter.HorizontalContentAlignment = HorizontalContentAlignment;
            else if (property == VerticalContentAlignmentProperty)
                _presenter.VerticalContentAlignment = VerticalContentAlignment;
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            Present();
            return base.MeasureOverride(availableSize);
        }

        static ToolTip()
        {
            StylePropertyRegistry.Global.RegisterType<ToolTip>(nameof(ToolTip));
        }

        public ToolTip()
        {
            _text = new TextBlock { StyleClass = "tooltip-text", TextWrapping = TextWrapping.Wrap };
            _presenter = new ContentControl { Content = _text };
            _chrome = new Border { StyleClass = "tooltip-chrome", Child = _presenter };
            Child = _chrome;
        }

        public object Content
        {
            get { return _content; }
            set
            {
                _content = value;
                Present();
                Invalidate(UiInvalidation.Measure);
            }
        }

        public static object GetTip(Control element) => element.GetValue(TipProperty);
        public static void SetTip(Control element, object value) => element.SetValue(TipProperty, value);
        public static PlacementMode GetPlacement(Control element) => element.GetValue(PlacementProperty);
        public static void SetPlacement(Control element, PlacementMode value) => element.SetValue(PlacementProperty, value);
        public static int GetShowDelay(Control element) => element.GetValue(ShowDelayProperty);
        public static void SetShowDelay(Control element, int value) => element.SetValue(ShowDelayProperty, value);
        public static float GetHorizontalOffset(Control element) => element.GetValue(HorizontalOffsetProperty);
        public static void SetHorizontalOffset(Control element, float value) => element.SetValue(HorizontalOffsetProperty, value);
        public static float GetVerticalOffset(Control element) => element.GetValue(VerticalOffsetProperty);
        public static void SetVerticalOffset(Control element, float value) => element.SetValue(VerticalOffsetProperty, value);
        public static bool GetIsOpen(Control element) => element.GetValue(IsOpenProperty);
        public static void SetIsOpen(Control element, bool value) => element.SetValue(IsOpenProperty, value);
        public static bool GetShowOnDisabled(Control element) => element.GetValue(ShowOnDisabledProperty);
        public static void SetShowOnDisabled(Control element, bool value) => element.SetValue(ShowOnDisabledProperty, value);
        public static int GetBetweenShowDelay(Control element) => element.GetValue(BetweenShowDelayProperty);
        public static void SetBetweenShowDelay(Control element, int value) => element.SetValue(BetweenShowDelayProperty, value);
        public static bool GetServiceEnabled(Control element) => element.GetValue(ServiceEnabledProperty);
        public static void SetServiceEnabled(Control element, bool value) => element.SetValue(ServiceEnabledProperty, value);

        protected override bool HitTestSelf(Vector2 point)
        {
            return false;
        }

        internal void Place(Control target, Vector2 pointer, RectangleF area)
        {
            Vector2 size = Measure(new Vector2(area.Width, area.Height));
            size = new Vector2(Math.Min(size.X, area.Width), Math.Min(size.Y, area.Height));
            var offset = new Vector2(GetHorizontalOffset(target), GetVerticalOffset(target));
            RectangleF anchor = target.Bounds;
            CustomPopupPlacementCallback custom = GetCustomPopupPlacementCallback(target);
            if (GetPlacement(target) == PlacementMode.Custom && custom != null)
            {
                var parameters = new CustomPopupPlacement(size, target as VisualElement)
                {
                    AnchorRectangle = anchor,
                    Anchor = PopupAnchor.Bottom,
                    Gravity = PopupGravity.Bottom,
                    ConstraintAdjustment = PopupPositionerConstraintAdjustment.All,
                    Offset = offset
                };
                custom(parameters);
                Arrange(Popup.Position(parameters.AnchorRectangle, size, parameters.Anchor, parameters.Gravity,
                    parameters.Offset, area, parameters.ConstraintAdjustment));
                return;
            }
            Vector2 position;
            switch (GetPlacement(target))
            {
                case PlacementMode.Top:
                    position = new Vector2(anchor.Center.X - size.X * .5f, anchor.Y - size.Y) - new Vector2(-offset.X, offset.Y);
                    break;
                case PlacementMode.Bottom:
                    position = new Vector2(anchor.Center.X - size.X * .5f, anchor.Bottom) + offset;
                    break;
                case PlacementMode.Left:
                    position = new Vector2(anchor.X - size.X - offset.X, anchor.Center.Y - size.Y * .5f + offset.Y);
                    break;
                case PlacementMode.Right:
                    position = new Vector2(anchor.Right + offset.X, anchor.Center.Y - size.Y * .5f + offset.Y);
                    break;
                default:
                    position = pointer + offset;
                    if (position.Y + size.Y > area.Bottom)
                        position.Y = pointer.Y - offset.Y - size.Y;
                    break;
            }
            position.X = MathHelper.Clamp(position.X, area.X, Math.Max(area.X, area.Right - size.X));
            position.Y = MathHelper.Clamp(position.Y, area.Y, Math.Max(area.Y, area.Bottom - size.Y));
            Arrange(new RectangleF(position, size));
        }
    }
}
