using System;
using System.Collections.Generic;
using Acrux.Animation;
using Acrux.Core.Binding;
using Acrux.Core.Input;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Interactivity;
using Acrux.Rendering;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Core
{
    /// <summary>
    /// Retained visual node shared by renderer hosts. It owns children, bindings,
    /// hit testing, and routed input while drawing through RenderContext.
    /// </summary>
    public abstract partial class VisualElement : Control, IControlContainer
    {
        readonly List<VisualElement> _logicalChildren = new List<VisualElement>();
        readonly List<IBind> _bindings = new List<IBind>();
        int _bindingAttachmentDepth;
        internal bool IsAttachingBindings => _bindingAttachmentDepth > 0;
        object _dataContext;
        bool _hasLocalDataContext;
        object _inheritedDataContext;
        IBind _dataContextBinding;
        bool _hasExplicitGridPlacement;
        int _gridColumn;
        int _gridRow;
        int _gridColumnSpan = 1;
        int _gridRowSpan = 1;
        ITextMetrics _textMetrics;
        AnimationController _animationController;
        IResourceProvider _resourceProvider;
        public VisualElement Parent { get; private set; }

        /// <summary>Visual.VisualParent: the element this one is drawn in; for Acrux elements, its <see cref="Parent"/>.</summary>
        public VisualElement VisualParent => Parent;

        // The visual children in drawing order: by ZIndex, then in their own order. The list itself while no child sets a
        // ZIndex, so the common case allocates nothing.
        internal IReadOnlyList<VisualElement> ChildrenInZOrder()
        {
            IReadOnlyList<VisualElement> children = VisualChildren;
            bool ordered = true;
            for (int i = 0; i < children.Count && ordered; i++)
                ordered = children[i].ZIndex == 0;
            if (ordered)
                return children;
            var sorted = new List<KeyValuePair<int, VisualElement>>(children.Count);
            for (int i = 0; i < children.Count; i++)
                sorted.Add(new KeyValuePair<int, VisualElement>(i, children[i]));
            sorted.Sort((a, b) =>
            {
                int z = a.Value.ZIndex.CompareTo(b.Value.ZIndex);
                return z != 0 ? z : a.Key.CompareTo(b.Key);
            });
            var result = new List<VisualElement>(sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
                result.Add(sorted[i].Value);
            return result;
        }

        // For overlay roots (popups, dropdowns, dialogs) that have no visual parent: the control that owns them, whose
        // styles and resources they inherit, like popup placement target.
        internal VisualElement OverlayOwner
        {
            get { return _overlayOwner; }
            set
            {
                if (ReferenceEquals(_overlayOwner, value))
                    return;
                _overlayOwner = value;
                // An overlay (a ComboBox's dropdown, a context menu) built before it had an owner: its bindings whose
                // converter resource was out of reach resolve now, as AddChild does for an attached child.
                if (value != null && Acrux.Extensions.ValueConverters.ContextualConversions != 0)
                    RefreshContextBindings();
                RefreshLoaded();
            }
        }
        VisualElement _overlayOwner;

        // The flyout last shown at this element (Flyout.ShowAt): the tree finds it here while it is open.
        internal Acrux.Controls.Primitives.Popup AttachedFlyout { get; set; }

        // The tree this element is the root of, set by VisualTree.
        internal VisualTree RootTree
        {
            get { return _rootTree; }
            set
            {
                if (ReferenceEquals(_rootTree, value))
                    return;
                _rootTree = value;
                RefreshLoaded();
            }
        }
        VisualTree _rootTree;

        // Whether a VisualTree hosts this element: through its parents, the owners of the overlays it sits in and the
        // owners of the windows it sits in.
        bool ComputeLoaded()
        {
            for (VisualElement current = this; current != null;
                 current = current.Parent ?? current._overlayOwner ?? (current as Acrux.Controls.Window)?.Owner)
                if (current._rootTree != null)
                    return true;
            return false;
        }

        // Updates IsLoaded here and below, raising Loaded and Unloaded where it changes.
        internal void RefreshLoaded()
        {
            SetLoadedTree(ComputeLoaded());
        }

        void SetLoadedTree(bool loaded)
        {
            if (IsLoaded == loaded && (_logicalChildren.Count == 0 || _logicalChildren[0].IsLoaded == loaded))
                return;
            SetLoaded(loaded);
            for (int i = 0; i < _logicalChildren.Count; i++)
                _logicalChildren[i].SetLoadedTree(loaded);
            OnLoadedTreeChanged(loaded);
        }

        // Elements this one hosts outside its logical children (a window's owned windows).
        internal virtual void OnLoadedTreeChanged(bool loaded)
        {
        }

        /// <summary>
        /// InputElement.Focus: gives this element keyboard focus in the tree that hosts it, through popups
        /// and owned windows. False when it is not in a tree or cannot take focus.
        /// </summary>
        public bool Focus()
        {
            VisualElement root = this;
            while (true)
            {
                VisualElement next = root.Parent ?? root.OverlayOwner ?? (root as Acrux.Controls.Window)?.Owner;
                if (next == null)
                    break;
                root = next;
            }
            return root.RootTree != null && root.RootTree.Focus(this, false);
        }
        protected override IUiInvalidatable InvalidationParent => (IUiInvalidatable)Parent ?? OverlayOwner;
        public IReadOnlyList<VisualElement> LogicalChildren => _logicalChildren;
        public virtual IReadOnlyList<VisualElement> VisualChildren => _logicalChildren;
        protected ITextMetrics TextMetrics => _textMetrics;
        internal ITextMetrics AttachedTextMetrics => _textMetrics;
        internal AnimationController AnimationController => _animationController;
        internal override AnimationController StyleAnimationClock => _animationController;
        protected override Control ResourceParent => Parent ?? OverlayOwner;

        protected override bool TryGetContextResource<T>(string key, out T value)
        {
            IResourceProvider provider = _resourceProvider;
            if (provider != null && provider.TryGetResource(key, out value))
                return true;
            value = default(T);
            return false;
        }

        protected override void OnResourceChanged(string key)
        {
            base.OnResourceChanged(key);
            for (int i = 0; i < _logicalChildren.Count; i++)
                _logicalChildren[i].OnResourceChanged(key);
        }

        public int GridColumn
        {
            get { return _gridColumn; }
            set { SetGridPlacement(value, _gridRow, _gridColumnSpan, _gridRowSpan); }
        }

        public int GridRow
        {
            get { return _gridRow; }
            set { SetGridPlacement(_gridColumn, value, _gridColumnSpan, _gridRowSpan); }
        }

        public int GridColumnSpan
        {
            get { return _gridColumnSpan; }
            set { SetGridPlacement(_gridColumn, _gridRow, value, _gridRowSpan); }
        }

        public int GridRowSpan
        {
            get { return _gridRowSpan; }
            set { SetGridPlacement(_gridColumn, _gridRow, _gridColumnSpan, value); }
        }

        internal bool HasExplicitGridPlacement => _hasExplicitGridPlacement;

        internal void SetGridPlacement(int column, int row, int columnSpan, int rowSpan)
        {
            if (column < 0)
                throw new ArgumentException("Grid column cannot be negative.", nameof(column));
            if (row < 0)
                throw new ArgumentException("Grid row cannot be negative.", nameof(row));
            if (columnSpan < 1)
                throw new ArgumentException("Grid column span must be positive.", nameof(columnSpan));
            if (rowSpan < 1)
                throw new ArgumentException("Grid row span must be positive.", nameof(rowSpan));

            bool changed = !_hasExplicitGridPlacement ||
                           _gridColumn != column || _gridRow != row ||
                           _gridColumnSpan != columnSpan || _gridRowSpan != rowSpan;
            _hasExplicitGridPlacement = true;
            _gridColumn = column;
            _gridRow = row;
            _gridColumnSpan = columnSpan;
            _gridRowSpan = rowSpan;
            if (changed)
                Invalidate(UiInvalidation.Measure);
        }

        internal void AttachTextMetrics(ITextMetrics textMetrics)
        {
            _textMetrics = textMetrics;
            for (int i = 0; i < _logicalChildren.Count; i++)
                _logicalChildren[i].AttachTextMetrics(textMetrics);
        }

        internal void AttachAnimationController(AnimationController controller)
        {
            if (ReferenceEquals(_animationController, controller))
                return;

            if (_animationController != null)
                _animationController.CancelOwner(this, false);

            _animationController = controller;
            RestartStyleAnimations();
            for (int i = 0; i < _logicalChildren.Count; i++)
                _logicalChildren[i].AttachAnimationController(controller);
        }

        public void SetVisible(bool visible)
        {
            Visible = visible;
        }

        public virtual VisualElement SetEnabled(bool enabled)
        {
            Enabled = enabled;
            return this;
        }

        public virtual void SetRect(RectangleF bounds)
        {
            Arrange(bounds);
        }
        bool _isPointerOver;
        bool _isPressed;
        bool _isFocused;
        bool _isFocusWithin;
        bool _isFocusVisible;

        public static readonly RoutedEvent<PointerEventArgs> PointerEnteredEvent =
            RoutedEvent.Register<VisualElement, PointerEventArgs>(nameof(PointerEntered), RoutingStrategies.Direct);
        public static readonly RoutedEvent<PointerEventArgs> PointerExitedEvent =
            RoutedEvent.Register<VisualElement, PointerEventArgs>(nameof(PointerExited), RoutingStrategies.Direct);

        /// <summary>Raised on each element the pointer enters, after IsPointerOver turns on (direct, not bubbled).</summary>
        public event Action<object, PointerEventArgs> PointerEntered;

        /// <summary>Raised on each element the pointer leaves, after IsPointerOver turns off (direct, not bubbled).</summary>
        public event Action<object, PointerEventArgs> PointerExited;

        public static readonly RoutedEvent<PointerPressedEventArgs> PointerPressedEvent =
            RoutedEvent.Register<VisualElement, PointerPressedEventArgs>(nameof(PointerPressed), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<PointerEventArgs> PointerMovedEvent =
            RoutedEvent.Register<VisualElement, PointerEventArgs>(nameof(PointerMoved), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<PointerReleasedEventArgs> PointerReleasedEvent =
            RoutedEvent.Register<VisualElement, PointerReleasedEventArgs>(nameof(PointerReleased), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<PointerCaptureLostEventArgs> PointerCaptureLostEvent =
            RoutedEvent.Register<VisualElement, PointerCaptureLostEventArgs>(nameof(PointerCaptureLost), RoutingStrategies.Direct);

        /// <summary>
        /// A mouse button went down over this element (or one inside it); bubbles up from the element under the pointer,
        /// after that element's own handling. The element pressed with the left button keeps the pointer until release.
        /// </summary>
        public event Action<object, PointerPressedEventArgs> PointerPressed;
        /// <summary>The pointer moved over this element, or while this element holds it; bubbles.</summary>
        public event Action<object, PointerEventArgs> PointerMoved;
        /// <summary>A mouse button came up; raised on the element it went down on (which held the pointer), and bubbles.</summary>
        public event Action<object, PointerReleasedEventArgs> PointerReleased;
        /// <summary>This element stopped holding the pointer: its button came up, or the pointer was taken away (direct).</summary>
        public event Action<object, PointerCaptureLostEventArgs> PointerCaptureLost;

        protected virtual void OnPointerPressed(PointerPressedEventArgs e) { }
        protected virtual void OnPointerMoved(PointerEventArgs e) { }
        protected virtual void OnPointerReleased(PointerReleasedEventArgs e) { }
        protected virtual void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { }

        internal static readonly Action<VisualElement, PointerPressedEventArgs> RaisePointerPressedOn =
            (el, e) => { el.OnPointerPressed(e); Invoke(el.PointerPressed, el, e); };
        internal static readonly Action<VisualElement, PointerEventArgs> RaisePointerMovedOn =
            (el, e) => { el.OnPointerMoved(e); Invoke(el.PointerMoved, el, e); };
        internal static readonly Action<VisualElement, PointerReleasedEventArgs> RaisePointerReleasedOn =
            (el, e) => { el.OnPointerReleased(e); Invoke(el.PointerReleased, el, e); };

        // Direct: only the element that held the pointer.
        internal void RaisePointerCaptureLost()
        {
            var e = new PointerCaptureLostEventArgs(PointerCaptureLostEvent, this);
            OnPointerCaptureLost(e);
            Invoke(PointerCaptureLost, this, e);
            PointerCaptureLostEvent.RaiseClassHandlers(this, e);
        }

        public static readonly RoutedEvent<KeyEventArgs> KeyDownEvent =
            RoutedEvent.Register<VisualElement, KeyEventArgs>(nameof(KeyDown), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<KeyEventArgs> KeyUpEvent =
            RoutedEvent.Register<VisualElement, KeyEventArgs>(nameof(KeyUp), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<TextInputEventArgs> TextInputEvent =
            RoutedEvent.Register<VisualElement, TextInputEventArgs>(nameof(TextInput), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<GotFocusEventArgs> GotFocusEvent =
            RoutedEvent.Register<VisualElement, GotFocusEventArgs>(nameof(GotFocus), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<RoutedEventArgs> LostFocusEvent =
            RoutedEvent.Register<VisualElement, RoutedEventArgs>(nameof(LostFocus), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<PointerWheelEventArgs> PointerWheelChangedEvent =
            RoutedEvent.Register<VisualElement, PointerWheelEventArgs>(nameof(PointerWheelChanged), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<TappedEventArgs> TappedEvent =
            RoutedEvent.Register<VisualElement, TappedEventArgs>(nameof(Tapped), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<TappedEventArgs> DoubleTappedEvent =
            RoutedEvent.Register<VisualElement, TappedEventArgs>(nameof(DoubleTapped), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<TappedEventArgs> RightTappedEvent =
            RoutedEvent.Register<VisualElement, TappedEventArgs>(nameof(RightTapped), RoutingStrategies.Bubble);
        /// <summary>InputElement.LosingFocusEvent: before the focused element (or one inside this) loses focus.</summary>
        public static readonly RoutedEvent<FocusChangingEventArgs> LosingFocusEvent =
            RoutedEvent.Register<VisualElement, FocusChangingEventArgs>(nameof(LosingFocus), RoutingStrategies.Bubble);
        /// <summary>InputElement.GettingFocusEvent: before this element (or one inside it) takes focus.</summary>
        public static readonly RoutedEvent<FocusChangingEventArgs> GettingFocusEvent =
            RoutedEvent.Register<VisualElement, FocusChangingEventArgs>(nameof(GettingFocus), RoutingStrategies.Bubble);
        /// <summary>Gestures.HoldingEvent: a press held without moving away (see IsHoldingEnabled, IsHoldWithMouseEnabled).</summary>
        public static readonly RoutedEvent<HoldingRoutedEventArgs> HoldingEvent =
            RoutedEvent.Register<VisualElement, HoldingRoutedEventArgs>(nameof(Holding), RoutingStrategies.Bubble);

        /// <summary>InputElement.IsHoldingEnabled: whether a held press raises Holding here (true by default). Taken by
        /// the elements inside unless they set their own.</summary>
        public static readonly StyledProperty<bool> IsHoldingEnabledProperty =
            StyledProperty.Register<VisualElement, bool>(nameof(IsHoldingEnabled), true, UiInvalidation.None);
        /// <summary>InputElement.IsHoldWithMouseEnabled: whether a held mouse button counts as holding (false by default,
        /// as Avalonia; the SE pointer is a mouse). Taken by the elements inside unless they set their own.</summary>
        public static readonly StyledProperty<bool> IsHoldWithMouseEnabledProperty =
            StyledProperty.Register<VisualElement, bool>(nameof(IsHoldWithMouseEnabled), false, UiInvalidation.None);

        public bool IsHoldingEnabled
        {
            get { return GetValue(IsHoldingEnabledProperty); }
            set { SetValue(IsHoldingEnabledProperty, value); }
        }

        public bool IsHoldWithMouseEnabled
        {
            get { return GetValue(IsHoldWithMouseEnabledProperty); }
            set { SetValue(IsHoldWithMouseEnabledProperty, value); }
        }

        // An inherited flag, as Avalonia's: the nearest element (this one or a container) with its own value decides.
        internal bool InheritedFlag(StyledProperty<bool> property)
        {
            for (VisualElement element = this; element != null; element = element.Parent ?? element.OverlayOwner)
                if (element.IsSet(property))
                    return element.GetValue(property);
            return GetValue(property);
        }

        /// <summary>
        /// A key went down while this element (or one inside it) has focus; bubbles up from the focused element. Marking
        /// it Handled keeps the key from the focused control's own handling (and Tab from moving focus).
        /// </summary>
        public event Action<object, KeyEventArgs> KeyDown;
        /// <summary>A key came up while this element (or one inside it) has focus; bubbles up from the focused element.</summary>
        public event Action<object, KeyEventArgs> KeyUp;
        /// <summary>Text was typed while this element (or one inside it) has focus; Handled keeps it from the control.</summary>
        public event Action<object, TextInputEventArgs> TextInput;
        /// <summary>This element, or one inside it, took keyboard focus.</summary>
        public event Action<object, GotFocusEventArgs> GotFocus;
        /// <summary>This element, or one inside it, lost keyboard focus.</summary>
        public event Action<object, RoutedEventArgs> LostFocus;
        /// <summary>The mouse wheel turned over this element; Handled keeps scroll viewers from scrolling.</summary>
        public event Action<object, PointerWheelEventArgs> PointerWheelChanged;
        /// <summary>A click: pressed and released on the same element (not the second click of a double click).</summary>
        public event Action<object, TappedEventArgs> Tapped;
        /// <summary>A second press on the same element within half a second of the first.</summary>
        public event Action<object, TappedEventArgs> DoubleTapped;
        /// <summary>A secondary (right) click: pressed and released on the same element.</summary>
        public event Action<object, TappedEventArgs> RightTapped;
        /// <summary>InputElement.LosingFocus: focus is about to leave this element (or one inside it); Cancel keeps it,
        /// NewFocusedElement redirects it.</summary>
        public event Action<object, FocusChangingEventArgs> LosingFocus;
        /// <summary>InputElement.GettingFocus: this element (or one inside it) is about to take focus; Cancel refuses it,
        /// NewFocusedElement redirects it.</summary>
        public event Action<object, FocusChangingEventArgs> GettingFocus;
        /// <summary>Gestures.Holding: a press held past the hold time (Started), then released (Completed) or moved
        /// away (Cancelled).</summary>
        public event Action<object, HoldingRoutedEventArgs> Holding;

        protected virtual void OnKeyDown(KeyEventArgs e) { }
        protected virtual void OnKeyUp(KeyEventArgs e) { }
        protected virtual void OnTextInput(TextInputEventArgs e) { }
        protected virtual void OnGotFocus(GotFocusEventArgs e) { }
        protected virtual void OnLostFocus(RoutedEventArgs e) { }
        protected virtual void OnPointerWheelChanged(PointerWheelEventArgs e) { }

        internal static readonly Action<VisualElement, KeyEventArgs> RaiseKeyDownOn = (el, e) => { el.OnKeyDown(e); Invoke(el.KeyDown, el, e); };
        internal static readonly Action<VisualElement, KeyEventArgs> RaiseKeyUpOn = (el, e) => { el.OnKeyUp(e); Invoke(el.KeyUp, el, e); };
        internal static readonly Action<VisualElement, TextInputEventArgs> RaiseTextInputOn = (el, e) => { el.OnTextInput(e); Invoke(el.TextInput, el, e); };
        internal static readonly Action<VisualElement, GotFocusEventArgs> RaiseGotFocusOn = (el, e) => { el.OnGotFocus(e); Invoke(el.GotFocus, el, e); };
        internal static readonly Action<VisualElement, RoutedEventArgs> RaiseLostFocusOn = (el, e) => { el.OnLostFocus(e); Invoke(el.LostFocus, el, e); };
        internal static readonly Action<VisualElement, PointerWheelEventArgs> RaisePointerWheelChangedOn =
            (el, e) => { el.OnPointerWheelChanged(e); Invoke(el.PointerWheelChanged, el, e); };
        internal static readonly Action<VisualElement, TappedEventArgs> RaiseTappedOn = (el, e) => Invoke(el.Tapped, el, e);
        internal static readonly Action<VisualElement, TappedEventArgs> RaiseDoubleTappedOn = (el, e) => Invoke(el.DoubleTapped, el, e);
        internal static readonly Action<VisualElement, TappedEventArgs> RaiseRightTappedOn = (el, e) => Invoke(el.RightTapped, el, e);
        internal static readonly Action<VisualElement, HoldingRoutedEventArgs> RaiseHoldingOn = (el, e) => Invoke(el.Holding, el, e);
        internal static readonly Action<VisualElement, FocusChangingEventArgs> RaiseLosingFocusOn = (el, e) => Invoke(el.LosingFocus, el, e);
        internal static readonly Action<VisualElement, FocusChangingEventArgs> RaiseGettingFocusOn = (el, e) => Invoke(el.GettingFocus, el, e);

        // Instance handlers skip an event already handled, as Avalonia's do by default.
        static void Invoke<TArgs>(Action<object, TArgs> handler, VisualElement sender, TArgs e) where TArgs : RoutedEventArgs
        {
            if (handler != null && !e.Handled)
                handler(sender, e);
        }

        /// <summary>
        /// Raises a bubbling input event from source up its parents (and through popups to their owners) until handled:
        /// on each, its On* method, its handlers and the event's class handlers. True when handled.
        /// </summary>
        internal static bool Bubble<TArgs>(VisualElement source, RoutedEvent<TArgs> routedEvent, TArgs e,
            Action<VisualElement, TArgs> raiseOn) where TArgs : RoutedEventArgs
        {
            for (VisualElement current = source; current != null && !e.Handled;
                 current = current.Parent ?? current.OverlayOwner)
            {
                raiseOn(current, e);
                routedEvent.RaiseClassHandlers(current, e);
            }
            return e.Handled;
        }

        public bool IsPointerOver
        {
            get { return _isPointerOver; }
            internal set
            {
                if (_isPointerOver == value) return;
                _isPointerOver = value;
                PseudoClasses.Set(PseudoClassNames.PointerOver, value);
                RoutedEvent<PointerEventArgs> routed = value ? PointerEnteredEvent : PointerExitedEvent;
                var e = new PointerEventArgs(routed, this);
                Action<object, PointerEventArgs> handler = value ? PointerEntered : PointerExited;
                if (handler != null)
                    handler(this, e);
                routed.RaiseClassHandlers(this, e);
            }
        }
        public bool IsPressed
        {
            get { return _isPressed; }
            internal set { _isPressed = value; }
        }
        public bool IsFocused
        {
            get { return _isFocused; }
            internal set
            {
                if (_isFocused == value) return;
                _isFocused = value;
                PseudoClasses.Set(PseudoClassNames.Focus, value);
            }
        }
        public bool IsFocusWithin
        {
            get { return _isFocusWithin; }
            internal set
            {
                if (_isFocusWithin == value) return;
                _isFocusWithin = value;
                PseudoClasses.Set(PseudoClassNames.FocusWithin, value);
            }
        }
        public bool IsFocusVisible
        {
            get { return _isFocusVisible; }
            internal set
            {
                if (_isFocusVisible == value) return;
                _isFocusVisible = value;
                PseudoClasses.Set(PseudoClassNames.FocusVisible, value);
            }
        }
        public virtual bool AcceptsKeyboardFocus => false;

        /// <summary>Control.FocusAdorner: the control drawn over the element (at its bounds, above its window's
        /// content and popups) while it has visible keyboard focus (:focus-visible). Null: none.</summary>
        public static readonly StyledProperty<ITemplate<VisualElement>> FocusAdornerProperty =
            StyledProperty.Register<VisualElement, ITemplate<VisualElement>>(nameof(FocusAdorner), null, UiInvalidation.Render);

        public ITemplate<VisualElement> FocusAdorner
        {
            get { return GetValue(FocusAdornerProperty); }
            set { SetValue(FocusAdornerProperty, value); }
        }

        VisualElement _focusAdorner;
        ITemplate<VisualElement> _focusAdornerFrom;

        // The adorner built from FocusAdorner, kept until the template changes.
        internal VisualElement GetFocusAdorner()
        {
            ITemplate<VisualElement> template = FocusAdorner;
            if (template == null)
                return null;
            if (!ReferenceEquals(template, _focusAdornerFrom))
            {
                _focusAdornerFrom = template;
                _focusAdorner = template.Build();
            }
            return _focusAdorner;
        }

        /// <summary>InputElement.Focusable: whether the element can take keyboard focus. While unset, the control's own default.</summary>
        public static readonly StyledProperty<bool> FocusableProperty =
            StyledProperty.Register<VisualElement, bool>(nameof(Focusable), false, UiInvalidation.None);
        /// <summary>InputElement.IsHitTestVisible: false lets the pointer pass through the element and its children.</summary>
        public static readonly StyledProperty<bool> IsHitTestVisibleProperty =
            StyledProperty.Register<VisualElement, bool>(nameof(IsHitTestVisible), true, UiInvalidation.None);
        /// <summary>InputElement.IsTabStop: whether Tab moves focus to the element.</summary>
        public static readonly StyledProperty<bool> IsTabStopProperty =
            StyledProperty.Register<VisualElement, bool>(nameof(IsTabStop), true, UiInvalidation.None);
        /// <summary>InputElement.TabIndex: the order Tab visits elements in; lower first, equal ones in tree order.</summary>
        public static readonly StyledProperty<int> TabIndexProperty =
            StyledProperty.Register<VisualElement, int>(nameof(TabIndex), int.MaxValue, UiInvalidation.None);

        /// <summary>
        /// Whether the element can take keyboard focus (a click or Tab gives it focus). Until set, the control's own
        /// default: true for controls that take keyboard input (buttons, text boxes, sliders, lists), false otherwise.
        /// </summary>
        public bool Focusable
        {
            get { return IsSet(FocusableProperty) ? GetValue(FocusableProperty) : AcceptsKeyboardFocus; }
            set { SetValue(FocusableProperty, value); }
        }

        /// <summary>Whether the element and its children take the pointer; false lets it through to what lies below.</summary>
        public bool IsHitTestVisible
        {
            get { return GetValue(IsHitTestVisibleProperty); }
            set { SetValue(IsHitTestVisibleProperty, value); }
        }

        /// <summary>Whether Tab and Shift+Tab move focus to this element (when it is <see cref="Focusable"/>).</summary>
        public bool IsTabStop
        {
            get { return GetValue(IsTabStopProperty); }
            set { SetValue(IsTabStopProperty, value); }
        }

        /// <summary>The order Tab visits focusable elements in: lower first; equal ones (the default) in tree order.</summary>
        public int TabIndex
        {
            get { return GetValue(TabIndexProperty); }
            set { SetValue(TabIndexProperty, value); }
        }

        /// <summary>InputElement.IsKeyboardFocusWithin: whether this element or one inside it has keyboard focus.</summary>
        public bool IsKeyboardFocusWithin => IsFocusWithin;

        // Whether the focused element takes Tab itself (a text box accepting tabs), so it does not move focus.
        internal virtual bool HandlesTabKey => false;
        public bool IsEffectivelyEnabled
        {
            get
            {
                for (VisualElement current = this; current != null; current = current.Parent)
                    if (!current.Enabled)
                        return false;
                return true;
            }
        }

        internal override bool IsDisabledState => !IsEffectivelyEnabled;

        public object DataContext
        {
            get { return _dataContext; }
            set
            {
                _hasLocalDataContext = true;
                SetEffectiveDataContext(value);
            }
        }

        public void ClearDataContext()
        {
            if (!_hasLocalDataContext)
                return;
            _hasLocalDataContext = false;
            SetEffectiveDataContext(Parent == null ? null : Parent.DataContext);
        }

        void RefreshContextBindings()
        {
            for (int i = 0; i < _bindings.Count; i++)
                if (_bindings[i].UsesContext)
                    _bindings[i].Refresh();
            for (int i = 0; i < _logicalChildren.Count; i++)
                _logicalChildren[i].RefreshContextBindings();
        }

        public CompiledBinding<TSource, TValue> Bind<TSource, TValue>(
            Func<TSource, TValue> getter,
            Action<TValue> setter,
            string propertyName)
            where TSource : class
        {
            var binding = new CompiledBinding<TSource, TValue>(
                getter, setter, propertyName);
            _bindings.Add(binding);
            ((IBind)binding).Attach(_dataContext);
            return binding;
        }

        public T Add<T>(T child) where T : VisualElement
        {
            return AddChild(child);
        }

        void IControlContainer.AddTemplateChild(Control child)
        {
            VisualElement element = child as VisualElement;
            if (element == null)
                throw new InvalidOperationException(
                    "The Minimap compatibility tree only accepts VisualElement children.");
            AddChild(element);
        }

        public T AddChild<T>(T child) where T : VisualElement
        {
            if (child == null)
                throw new ArgumentNullException(nameof(child));
            if (ReferenceEquals(child, this))
                throw new InvalidOperationException("A visual element cannot contain itself.");
            for (VisualElement parent = this; parent != null; parent = parent.Parent)
            {
                if (ReferenceEquals(parent, child))
                    throw new InvalidOperationException("Adding the child would create a cycle.");
            }

            ValidateChildForAdd(child);

            if (ReferenceEquals(child.Parent, this))
            {
                if (!_logicalChildren.Contains(child))
                {
                    _logicalChildren.Add(child);
                    Invalidate(UiInvalidation.Measure);
                }
                return child;
            }
            if (child.Parent != null)
                child.Parent.RemoveChild(child);

            child.Parent = this;
            child.SetInheritedDataContext(_dataContext);
            if (Acrux.Extensions.ValueConverters.ContextualConversions != 0)
                child.RefreshContextBindings();
            child.AttachTextMetrics(_textMetrics);
            child.AttachAnimationController(_animationController);
            _logicalChildren.Add(child);
            child.OnResourceChanged(null);
            if (child.IsLoaded != IsLoaded)
                child.RefreshLoaded();
            Invalidate(UiInvalidation.Measure);
            return child;
        }

        protected virtual void ValidateChildForAdd(VisualElement child)
        {
        }

        public void AddChildren(IEnumerable<VisualElement> children)
        {
            if (children == null)
                return;
            foreach (VisualElement child in children)
                AddChild(child);
        }

        public virtual bool RemoveChild(VisualElement child)
        {
            if (child == null || !_logicalChildren.Remove(child))
                return false;
            child.AttachAnimationController(null);
            if (ReferenceEquals(child.Parent, this))
            {
                child.Parent = null;
                child.SetInheritedDataContext(null);
                child.OnResourceChanged(null);
                if (child.IsLoaded)
                    child.RefreshLoaded();
            }
            Invalidate(UiInvalidation.Measure);
            return true;
        }

        public virtual void ClearChildren()
        {
            for (int i = 0; i < _logicalChildren.Count; i++)
            {
                VisualElement child = _logicalChildren[i];
                if (child != null)
                    child.AttachAnimationController(null);
                if (child != null && ReferenceEquals(child.Parent, this))
                {
                    child.Parent = null;
                    child.SetInheritedDataContext(null);
                    child.OnResourceChanged(null);
                    if (child.IsLoaded)
                        child.RefreshLoaded();
                }
            }
            if (_logicalChildren.Count == 0)
                return;
            _logicalChildren.Clear();
            Invalidate(UiInvalidation.Measure);
        }

        public bool MoveChild(VisualElement child, int index)
        {
            if (child == null || !ReferenceEquals(child.Parent, this))
                return false;
            int current = _logicalChildren.IndexOf(child);
            if (current < 0)
                return false;
            int target = Math.Max(0, Math.Min(index, _logicalChildren.Count - 1));
            if (current == target)
                return false;
            _logicalChildren.RemoveAt(current);
            _logicalChildren.Insert(target, child);
            Invalidate(UiInvalidation.Arrange);
            return true;
        }

        internal void InheritDataContext(object value)
        {
            SetInheritedDataContext(value);
        }

        void SetInheritedDataContext(object value)
        {
            _inheritedDataContext = value;
            if (_dataContextBinding != null)
                _dataContextBinding.Attach(value);
            if (!_hasLocalDataContext)
                SetEffectiveDataContext(value);
        }

        /// <summary>
        /// Binds this element's own DataContext. The binding reads the inherited data context (the
        /// parent's), since the element's own one is what it produces.
        /// </summary>
        public CompiledBinding<TSource, TValue> BindDataContext<TSource, TValue>(Func<TSource, TValue> getter, string propertyName)
            where TSource : class
        {
            // DoNothing (a source the getter does not know) leaves the data context as it is.
            var binding = new CompiledBinding<TSource, TValue>(getter, value =>
            {
                if (!ReferenceEquals(value, Acrux.Data.BindingOperations.DoNothing))
                    DataContext = value;
            }, propertyName);
            _dataContextBinding = binding;
            ((IBind)binding).Attach(_inheritedDataContext);
            return binding;
        }

        void SetEffectiveDataContext(object value)
        {
            if (ReferenceEquals(_dataContext, value))
                return;
            if (_resourceProvider != null)
                _resourceProvider.ResourceChanged -= OnContextResourceChanged;
            _dataContext = value;
            _resourceProvider = Acrux.Toolkit.Server.ExternalInterop.AsResourceProvider(value);
            if (_resourceProvider != null)
                _resourceProvider.ResourceChanged += OnContextResourceChanged;
            _bindingAttachmentDepth++;
            try
            {
                for (int i = 0; i < _bindings.Count; i++)
                    _bindings[i].Attach(value);
            }
            finally
            {
                _bindingAttachmentDepth--;
            }
            for (int i = 0; i < _logicalChildren.Count; i++)
                _logicalChildren[i].SetInheritedDataContext(value);
            OnResourceChanged(null);
        }

        void OnContextResourceChanged(string key)
        {
            // An ancestor with this same provider forwards the notification to
            // its whole subtree, including children with local data contexts.
            for (VisualElement ancestor = Parent; ancestor != null; ancestor = ancestor.Parent)
                if (ReferenceEquals(ancestor._resourceProvider, _resourceProvider))
                    return;
            OnResourceChanged(key);
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            float width = 0f;
            float height = 0f;
            IReadOnlyList<VisualElement> children = VisualChildren;
            for (int i = 0; i < children.Count; i++)
            {
                VisualElement child = children[i];
                Vector2 desired = child.Measure(availableSize);
                width = Math.Max(width, Math.Max(0f, desired.X));
                height = Math.Max(height, Math.Max(0f, desired.Y));
            }
            return new Vector2(width, height);
        }

        internal VisualElement HitTest(Vector2 point)
        {
            return HitTest(point, null);
        }

        // Skips an element the filter refuses, with its children.
        VisualElement HitTest(Vector2 point, Func<VisualElement, bool> filter)
        {
            EnsureStyleApplied();
            if (!Visible || !Enabled || !IsHitTestVisible || !Bounds.Contains(point))
                return null;
            if (filter != null && !filter(this))
                return null;

            IReadOnlyList<VisualElement> children = ChildrenInZOrder();
            Vector2 childPoint = MapPointToChildren(point);
            for (int i = children.Count - 1; i >= 0; i--)
            {
                VisualElement hit = children[i].HitTest(childPoint, filter);
                if (hit != null)
                    return hit;
            }

            return HitTestSelf(point) ? this : null;
        }

        /// <summary>
        /// Avalonia's InputHitTest: the topmost enabled, visible, hit-testable element at <paramref name="point"/>
        /// (relative to this element's top-left), this one or a descendant; null when none. Popups are not searched.
        /// </summary>
        public VisualElement InputHitTest(Vector2 point)
        {
            return HitTest(Bounds.Position + point, null);
        }

        /// <summary>As <see cref="InputHitTest(Vector2)"/>, skipping elements (and their children) the filter refuses,
        /// such as the element being dragged.</summary>
        public VisualElement InputHitTest(Vector2 point, Func<VisualElement, bool> filter)
        {
            return HitTest(Bounds.Position + point, filter);
        }

        /// <summary>
        /// Avalonia's TranslatePoint: <paramref name="point"/>, relative to this element's top-left, as a point relative
        /// to <paramref name="relativeTo"/>'s, through the scales between them. Null when the two are not in one tree.
        /// </summary>
        public Vector2? TranslatePoint(Vector2 point, VisualElement relativeTo)
        {
            if (relativeTo == null)
                throw new ArgumentNullException(nameof(relativeTo));
            if (!ReferenceEquals(LayoutRoot(this), LayoutRoot(relativeTo)))
                return null;
            Vector2 tree = LayoutToTree(Bounds.Position + point);
            return relativeTo.TreeToLayout(tree) - relativeTo.Bounds.Position;
        }

        static VisualElement LayoutRoot(VisualElement element)
        {
            VisualElement root = element;
            while (root.Parent != null || root.OverlayOwner != null)
                root = root.Parent ?? root.OverlayOwner;
            return root;
        }

        // A point in this element's layout space, in the tree's (through its ancestors' scales).
        internal Vector2 LayoutToTree(Vector2 point)
        {
            for (VisualElement current = Parent ?? OverlayOwner; current != null; current = current.Parent ?? current.OverlayOwner)
                point = current.MapPointFromChildren(point);
            return point;
        }

        // A tree point in this element's layout space.
        internal Vector2 TreeToLayout(Vector2 point)
        {
            var path = new List<VisualElement>();
            for (VisualElement current = Parent ?? OverlayOwner; current != null; current = current.Parent ?? current.OverlayOwner)
                path.Add(current);
            for (int i = path.Count - 1; i >= 0; i--)
                point = path[i].MapPointToChildren(point);
            return point;
        }

        protected virtual bool HitTestSelf(Vector2 point)
        {
            return false;
        }

        internal virtual Vector2 MapPointToChildren(Vector2 point)
        {
            return point;
        }

        // The inverse of MapPointToChildren: a point in the children's space, in this element's.
        internal virtual Vector2 MapPointFromChildren(Vector2 point)
        {
            return point;
        }

        internal void DrawTree(RenderContext context)
        {
            EnsureStyleApplied();
            if (!Visible)
                return;

            float opacity = Opacity;
            IDisposable fade = opacity < 1f ? context.PushOpacity(opacity) : null;
            IDisposable transform = PushRenderTransform(context);
            IDisposable clip = ClipToBounds ? context.PushClip(Bounds) : null;
            try
            {
                DrawSelfAndChildren(context);
            }
            finally
            {
                if (clip != null)
                    clip.Dispose();
                if (transform != null)
                    transform.Dispose();
                if (fade != null)
                    fade.Dispose();
            }
        }

        // Translates the element and its subtree, or scales them around RenderTransformOrigin. LCD sprites cannot be
        // stretched unevenly, so a non-uniform scale uses its smaller factor.
        IDisposable PushRenderTransform(RenderContext context)
        {
            Transform transform = RenderTransform;
            if (transform == null)
                return null;
            Vector2 offset = transform.Offset;
            if (offset != Vector2.Zero)
                return context.PushTranslate(offset);
            float radians = transform.RotationRadians;
            if (radians != 0f)
                return context.PushRotate(RenderTransformOrigin.ToPixels(Bounds) + transform.RotationCenter, radians);
            Vector2 factor = transform.ScaleFactor;
            float scale = Math.Min(factor.X, factor.Y);
            return Math.Abs(scale - 1f) < 0.0001f ? null : context.PushScale(RenderTransformOrigin.ToPixels(Bounds), Math.Max(0f, scale));
        }

        void DrawSelfAndChildren(RenderContext context)
        {
            DrawSelf(context);
            ClearInvalidation(UiInvalidation.Render | UiInvalidation.Style);
            IReadOnlyList<VisualElement> children = ChildrenInZOrder();
            for (int i = 0; i < children.Count; i++)
            {
                VisualElement child = children[i];
                IDisposable childDrawScope = BeginChildDraw(context, child);
                try
                {
                    // Like renderer, skip subtrees wholly outside the clip: a scrolled list would otherwise
                    // emit sprites for every off-screen row. Rotated or scaled children may draw beyond their bounds.
                    if (child.RenderTransform == null && !context.IsRotated && context.IsOutsideClip(child.Bounds))
                        child.ClearInvalidation(UiInvalidation.Render);
                    else
                        child.DrawTree(context);
                }
                finally
                {
                    if (childDrawScope != null)
                        childDrawScope.Dispose();
                }
            }
        }

        protected virtual IDisposable BeginChildDraw(
            RenderContext context,
            VisualElement child)
        {
            return null;
        }

        // The scale or offset this element applies to its children (see MapPointToChildren), without clipping: popups
        // owned by a descendant are drawn through it too.
        internal virtual IDisposable PushChildTransform(RenderContext context)
        {
            return null;
        }

        protected virtual void DrawSelf(RenderContext context)
        {
        }

        // Whether a point lies on this overlay's surface, so a click there must not light-dismiss it.
        internal virtual bool OverlayContains(Vector2 point)
        {
            return Visible && Bounds.Contains(point);
        }

        // The hook released as PointerPressed, renamed for Avalonia's event: served for mods built with older ClientApis.
        [LegacyBridge("PointerPressed")]
        internal virtual void PointerPressedCore(Vector2 point)
        {
        }

        // The hook released as PointerMoved, renamed for Avalonia's event: served for mods built with older ClientApis.
        [LegacyBridge("PointerMoved")]
        internal virtual void PointerMovedCore(Vector2 point, Vector2 delta)
        {
        }

        // The hook released as PointerReleased, renamed for Avalonia's event: served for mods built with older ClientApis.
        [LegacyBridge("PointerReleased")]
        internal virtual void PointerReleasedCore(Vector2 point, bool clicked)
        {
        }

        // The hook released as PointerCaptureLost, renamed for Avalonia's event: served for mods built with older ClientApis.
        [LegacyBridge("PointerCaptureLost")]
        internal virtual void PointerCaptureLostCore()
        {
        }

        internal virtual void PointerHovered(Vector2 point)
        {
        }

        internal virtual PointerCursor GetPointerCursor(Vector2 point)
        {
            return Cursor;
        }

        internal virtual bool PointerScrolled(Vector2 point, int delta)
        {
            return false;
        }

        internal virtual void KeyboardInput(IInputSource input)
        {
        }

        internal virtual void MiddlePointerPressed(Vector2 point)
        {
        }

        internal virtual void MiddlePointerMoved(Vector2 point, Vector2 delta)
        {
        }

        internal virtual void MiddlePointerReleased(Vector2 point)
        {
        }

        internal virtual void SecondaryPointerPressed(Vector2 point)
        {
        }

        internal virtual void SecondaryPointerMoved(Vector2 point, Vector2 delta)
        {
        }

        internal virtual void SecondaryPointerReleased(Vector2 point, bool clicked)
        {
        }

        // A secondary click on this element is its own action, so it does not open a context menu.
        internal virtual bool HandlesSecondaryClick => false;

        /// <summary>
        /// Raised on a secondary (right) click on this element or anything inside it,
        /// bubbling up. The nearest element with a handler
        /// takes the click, and no context menu opens.
        /// </summary>
        public Action ContextRequested { get; set; }

        public override void Dispose()
        {
            var reloadable = this as Acrux.Markup.IHotReloadableView;
            if (reloadable != null)
                Acrux.Markup.HotReload.Untrack(reloadable);
            PointerPressed = null;
            PointerMoved = null;
            PointerReleased = null;
            PointerCaptureLost = null;
            KeyDown = null;
            KeyUp = null;
            TextInput = null;
            GotFocus = null;
            LostFocus = null;
            PointerWheelChanged = null;
            Tapped = null;
            DoubleTapped = null;
            RightTapped = null;
            AttachAnimationController(null);
            if (_resourceProvider != null)
                _resourceProvider.ResourceChanged -= OnContextResourceChanged;
            _resourceProvider = null;
            for (int i = 0; i < _bindings.Count; i++)
                _bindings[i].Dispose();
            _bindings.Clear();
            _dataContext = null;
            for (int i = 0; i < _logicalChildren.Count; i++)
                _logicalChildren[i].Dispose();
            _logicalChildren.Clear();
            Parent = null;
            base.Dispose();
        }
    }
}
