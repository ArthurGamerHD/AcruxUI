using System;
using Acrux.Controls.Primitives;
using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Controls
{
    /// <summary>Avalonia's FlyoutShowMode: whether an open flyout takes focus, and what closes it.</summary>
    public enum FlyoutShowMode
    {
        /// <summary>Takes focus (its first focusable element); a click outside closes it.</summary>
        Standard,
        /// <summary>Leaves focus where it is; a click outside closes it.</summary>
        Transient,
        /// <summary>Leaves focus where it is, and closes once the pointer moves well away from it and its target.</summary>
        TransientWithDismissOnPointerMoveAway
    }

    /// <summary>
    /// Avalonia's Flyout: content in a light-dismiss popup placed next to a target, a button's
    /// (<see cref="Button.Flyout"/>, opened by its click) or any element's (<see cref="ShowAt"/>). The popup takes the
    /// size its content measures: give the content its own size, not the flyout. The content sits in a presenter, a
    /// Border with the style class "flyout-presenter" (plus <see cref="FlyoutPresenterClasses"/>), which the themes
    /// style as the flyout's surface. It inherits the target's data context when it opens.
    /// </summary>
    public sealed class Flyout : Popup
    {
        internal const string PRESENTER_CLASS = "flyout-presenter";

        public static readonly StyledProperty<object> ContentProperty =
            StyledProperty.Register<Flyout, object>(nameof(Content), null, UiInvalidation.Measure);
        public static readonly StyledProperty<IDataTemplate> ContentTemplateProperty =
            StyledProperty.Register<Flyout, IDataTemplate>(nameof(ContentTemplate), null, UiInvalidation.Measure);
        public static readonly StyledProperty<FlyoutShowMode> ShowModeProperty =
            StyledProperty.Register<Flyout, FlyoutShowMode>(nameof(ShowMode), FlyoutShowMode.Standard);
        /// <summary>FlyoutBase.AttachedFlyout: a flyout kept on a control, for <see cref="ShowAttachedFlyout"/>.</summary>
        public static readonly StyledProperty<Flyout> AttachedFlyoutProperty =
            StyledProperty.RegisterAttached<Control, Flyout>(typeof(Flyout), "AttachedFlyout", null);

        // How far (layout units) the pointer may stray from the flyout and its target in the move-away mode.
        const float MOVE_AWAY_DISTANCE = 24f;
        internal static readonly StyledProperty<string> FlyoutPresenterClassesProperty =
            StyledProperty.Register<Flyout, string>(nameof(FlyoutPresenterClasses), null);

        readonly Border _presenter;
        // The element ShowAt attached the flyout to, so showing it elsewhere detaches it from there.
        VisualElement _shownAt;

        public Flyout()
        {
            _presenter = new Border { StyleClass = PRESENTER_CLASS };
            Child = _presenter;
            // Avalonia's flyout: above its target, flipped or slid to stay on screen, closed by a click outside.
            Placement = PlacementMode.Top;
            IsLightDismissEnabled = true;
        }

        /// <summary>What the flyout shows: a visual, or a value shown through <see cref="ContentTemplate"/> (as text without
        /// one). The flyout sizes itself to it.</summary>
        public object Content
        {
            get { return GetValue(ContentProperty); }
            set { SetValue(ContentProperty, value); }
        }

        public IDataTemplate ContentTemplate
        {
            get { return GetValue(ContentTemplateProperty); }
            set { SetValue(ContentTemplateProperty, value); }
        }

        public FlyoutShowMode ShowMode
        {
            get { return GetValue(ShowModeProperty); }
            set { SetValue(ShowModeProperty, value); }
        }

        public static Flyout GetAttachedFlyout(Control element) => element.GetValue(AttachedFlyoutProperty);
        public static void SetAttachedFlyout(Control element, Flyout value) => element.SetValue(AttachedFlyoutProperty, value);

        /// <summary>Shows the flyout attached to the control (<see cref="SetAttachedFlyout"/>) against it.</summary>
        public static void ShowAttachedFlyout(Control flyoutOwner)
        {
            if (flyoutOwner == null)
                throw new ArgumentNullException(nameof(flyoutOwner));
            Flyout flyout = GetAttachedFlyout(flyoutOwner);
            var element = flyoutOwner as VisualElement;
            if (flyout != null && element != null)
                flyout.ShowAt(element);
        }

        /// <summary>Style classes added to the presenter (space-separated), to style one flyout's surface.</summary>
        public string FlyoutPresenterClasses
        {
            get { return GetValue(FlyoutPresenterClassesProperty); }
            set { SetValue(FlyoutPresenterClassesProperty, value); }
        }

        /// <summary>The element the flyout is placed against while open (or was, last).</summary>
        public VisualElement Target
        {
            get { return PlacementTarget; }
        }

        /// <summary>Opens the flyout placed against <paramref name="placementTarget"/>, closing it elsewhere first.</summary>
        public void ShowAt(VisualElement placementTarget)
        {
            if (placementTarget == null)
                throw new ArgumentNullException(nameof(placementTarget));
            if (IsOpen && ReferenceEquals(PlacementTarget, placementTarget))
                return;
            if (IsOpen)
                Close();
            if (_shownAt != null && ReferenceEquals(_shownAt.AttachedFlyout, this))
                _shownAt.AttachedFlyout = null;
            _shownAt = placementTarget;
            placementTarget.AttachedFlyout = this;
            OverlayOwner = placementTarget;
            PlacementTarget = placementTarget;
            Open();
        }

        /// <summary>Closes the flyout.</summary>
        public void Hide()
        {
            Close();
        }

        protected override void OnOpening()
        {
            base.OnOpening();
            VisualElement target = PlacementTarget;
            if (target != null)
                InheritDataContext(target.DataContext);
            // A value's DataTemplates lookup goes through the target, now known.
            if (Content != null && !(Content is VisualElement) && ContentTemplate == null)
                UpdatePresenterContent();
            // Standard takes focus at the first pass once open, when the content is in the tree.
            _focusPending = ShowMode == FlyoutShowMode.Standard;
            VisualTree openTree = TreeOf(target);
            _hasOpenPointer = openTree != null && openTree.TryGetLastPointer(out _openPointer);
        }

        bool _focusPending;
        // Where the pointer was when the flyout opened: the move-away mode waits for it to move (the overlay pass also
        // runs while drawing, with that older position).
        Vector2 _openPointer;
        bool _hasOpenPointer;

        static VisualElement FirstFocusable(VisualElement element)
        {
            if (element == null || !element.IsVisible)
                return null;
            if (element.AcceptsKeyboardFocus && element.IsEffectivelyEnabled)
                return element;
            foreach (VisualElement child in element.VisualChildren)
            {
                VisualElement found = FirstFocusable(child);
                if (found != null)
                    return found;
            }
            return null;
        }

        internal override void OnOverlayPass()
        {
            if (_focusPending && IsOpen)
            {
                _focusPending = false;
                VisualElement focusable = FirstFocusable(_presenter);
                VisualTree focusTree = TreeOf(PlacementTarget);
                if (focusable != null && focusTree != null)
                    focusTree.FocusOverlayContent(focusable);
            }
            if (ShowMode != FlyoutShowMode.TransientWithDismissOnPointerMoveAway || !IsOpen)
                return;
            VisualElement target = PlacementTarget;
            VisualTree tree = TreeOf(target);
            Vector2 pointer;
            if (tree == null || !tree.TryGetLastPointer(out pointer))
                return;
            if (_hasOpenPointer && pointer == _openPointer)
                return;
            _hasOpenPointer = false;
            if (Near(_presenter.Bounds, pointer) || Near(target.Bounds, pointer))
                return;
            Close();
        }

        // The tree an element is in: its root's (through parents and overlay owners).
        static VisualTree TreeOf(VisualElement element)
        {
            if (element == null)
                return null;
            VisualElement root = element;
            while (root.Parent != null || root.OverlayOwner != null)
                root = root.Parent ?? root.OverlayOwner;
            return root.RootTree;
        }

        static bool Near(RectangleF bounds, Vector2 point)
        {
            float dx = Math.Max(0f, Math.Max(bounds.X - point.X, point.X - bounds.Right));
            float dy = Math.Max(0f, Math.Max(bounds.Y - point.Y, point.Y - bounds.Bottom));
            return dx <= MOVE_AWAY_DISTANCE && dy <= MOVE_AWAY_DISTANCE;
        }

        void UpdatePresenterContent()
        {
            object content = Content;
            IDataTemplate used;
            VisualElement previous = _presenter.Child;
            VisualElement visual = DataTemplateExtensions.BuildContent(this, content, ContentTemplate, out used);
            _presenter.Child = visual;
            if (previous != null && !ReferenceEquals(previous, visual) && !ReferenceEquals(previous, content) && _ownsPresented)
                previous.Dispose();
            _ownsPresented = visual != null && !ReferenceEquals(visual, content);
        }

        bool _ownsPresented;

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (property == ContentProperty || property == ContentTemplateProperty)
                UpdatePresenterContent();
            else if (property == FlyoutPresenterClassesProperty)
                _presenter.StyleClass = string.IsNullOrWhiteSpace(FlyoutPresenterClasses)
                    ? PRESENTER_CLASS
                    : PRESENTER_CLASS + " " + FlyoutPresenterClasses.Trim();
        }
    }
}
