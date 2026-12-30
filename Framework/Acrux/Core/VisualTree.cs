using System;
using System.Collections.Generic;
using System.Threading;
using Acrux.Animation;
using Acrux.Controls;
using Acrux.Core.Input;
using Acrux.Core.Invalidation;
using Acrux.Interactivity;
using Acrux.Rendering;
using VRageMath;

namespace Acrux.Core
{
    internal interface IOverlayProvider
    {
        bool IsOverlayOpen { get; }
        VisualElement OverlayElement { get; }
        void UpdateOverlayLayout();
        void CloseOverlay();
    }

    internal interface IModalOverlayProvider
    {
        void HandleOverlayInput(IInputSource input);
    }

    internal interface ILightDismissOverlayProvider
    {
        bool IsLightDismissEnabled { get; }
        bool OverlayDismissEventPassThrough { get; }
    }

    public sealed class VisualTree
    {
        readonly VisualElement _root;
        readonly IUiRenderer _renderer;
        readonly AnimationController _animations;
        VisualElement _hovered;
        bool _overlayOpen;
        readonly ToolTip _toolTip = new ToolTip();
        Control _toolTipTarget;
        long _toolTipSince;
        // The keys held at the last keyboard pass, for KeyDown/KeyUp.
        readonly HashSet<Key> _heldKeys = new HashSet<Key>();
        readonly List<Key> _pressedKeys = new List<Key>();
        // The last press, for DoubleTapped: a second press on the same element within DoubleTapTicks.
        VisualElement _lastTapTarget;
        long _lastTapTicks;
        bool _doubleTapped;
        static readonly long DoubleTapTicks = TimeSpan.FromMilliseconds(500).Ticks;
        // When the last tip closed because the pointer left its control, for ToolTip.BetweenShowDelay.
        long _toolTipClosedAt = long.MinValue;
        bool _toolTipOpen;
        bool _toolTipSuppressed;
        bool _toolTipChanged;
        bool _showAccessKeys;
        bool _accessKeysChanged;
        Vector2 _toolTipPointer;
        VisualElement _pressed;
        // The element the pointer is captured to (Avalonia's IPointer.Captured): pressed implicitly, or by Capture.
        VisualElement _captured;
        Pointer _pointerDevice;

        internal Pointer PointerDevice => _pointerDevice ?? (_pointerDevice = new Pointer(this));

        internal VisualElement CapturedElement => _captured;

        /// <summary>Captures the pointer to an element (null releases it); the element losing it gets
        /// PointerCaptureLost.</summary>
        internal void CapturePointer(VisualElement element)
        {
            if (ReferenceEquals(element, _captured))
                return;
            VisualElement previous = _captured;
            _captured = element;
            if (previous != null)
                previous.RaisePointerCaptureLost();
        }

        // An element taken out of this tree loses the capture and its presses (no more moves or releases go to it).
        void DropDetachedCapture(VisualElement inputRoot)
        {
            if (_pressed != null && Detached(_pressed, inputRoot))
            {
                VisualElement pressed = _pressed;
                _pressed = null;
                ClearPressedPath();
                DropPress(pressed);
            }
            if (_middlePressed != null && Detached(_middlePressed, inputRoot))
            {
                VisualElement pressed = _middlePressed;
                _middlePressed = null;
                DropPress(pressed);
            }
            if (_secondaryPressed != null && Detached(_secondaryPressed, inputRoot))
            {
                VisualElement pressed = _secondaryPressed;
                _secondaryPressed = null;
                DropPress(pressed);
            }
            if (_captured != null && Detached(_captured, inputRoot))
                CapturePointer(null);
        }

        void DropPress(VisualElement pressed)
        {
            pressed.PointerCaptureLostCore();
            // The captured element hears it once, when the capture goes.
            if (!ReferenceEquals(pressed, _captured))
                pressed.RaisePointerCaptureLost();
        }

        bool Detached(VisualElement element, VisualElement inputRoot)
        {
            VisualElement root = element;
            while (root.Parent != null || root.OverlayOwner != null)
                root = root.Parent ?? root.OverlayOwner;
            return !ReferenceEquals(root, inputRoot) && !ReferenceEquals(root, _root) && !(root is Window);
        }

        T WithPointer<T>(T e) where T : PointerEventArgs
        {
            e.Pointer = PointerDevice;
            return e;
        }
        VisualElement _middlePressed;
        VisualElement _secondaryPressed;
        VisualElement _focused;
        bool _changingFocus;
        readonly List<VisualElement> _pointerOverPath = new List<VisualElement>();
        readonly List<VisualElement> _nextPointerOverPath = new List<VisualElement>();
        readonly List<VisualElement> _pressedPath = new List<VisualElement>();
        readonly List<VisualElement> _focusWithinPath = new List<VisualElement>();
        Vector2 _lastPointer;
        bool _hasLastPointer;
        float _renderScaling = 1f;
        Vector2 _renderOrigin;
        readonly LogicalInputSource _logicalInput = new LogicalInputSource();
        VisualElement _inputRoot;
        PointerCursor _pointerCursor = PointerCursor.Arrow;
        readonly List<VisualElement> _drawnOverlays = new List<VisualElement>();
        readonly List<VisualElement> _transformPath = new List<VisualElement>();
        bool _lastFrameVolatile;
        string _lastVolatileSource;

        public VisualTree(VisualElement root, IUiRenderer renderer)
            : this(root, renderer, AnimationServices.DefaultController)
        {
        }

        public VisualTree(
            VisualElement root,
            IUiRenderer renderer,
            AnimationController animations)
        {
            if (root == null)
                throw new ArgumentNullException(nameof(root));
            if (renderer == null)
                throw new ArgumentNullException(nameof(renderer));
            _root = root;
            _inputRoot = root;
            _renderer = renderer;
            _animations = animations;
            _root.AttachTextMetrics(_renderer.TextMetrics);
            _root.AttachAnimationController(_animations);
            _root.RootTree = this;
        }

        public VisualElement Root => _root;
        public AnimationController Animations => _animations;
        public VisualElement FocusedElement => _focused;
        public bool HasKeyboardFocus => _focused != null && _focused.Visible && _focused.IsEffectivelyEnabled;
        public PointerCursor PointerCursor => _pointerCursor;

        /// <summary>True while the pointer is over a hit-testable element or a popup is open, i.e. the tree consumes it.</summary>
        public bool OwnsPointer => _hovered != null || _overlayOpen;

        /// <summary>
        /// Lays the tree out over <paramref name="bounds"/>, in physical pixels, at <paramref name="scaling"/> pixels per
        /// logical unit: the view is laid out in logical units, and drawing and input are scaled to the pixels. A host
        /// that draws the tree itself (a game screen) calls it when the viewport or the tree's layout changes.
        /// </summary>
        public void ArrangeViewport(RectangleF bounds, float scaling)
        {
            if (scaling <= 0f || float.IsNaN(scaling) || float.IsInfinity(scaling))
                throw new ArgumentException("Render scaling must be finite and positive.", nameof(scaling));
            if (_renderScaling != scaling || _renderOrigin != bounds.Position)
                _hasLastPointer = false;
            _renderScaling = scaling;
            _renderOrigin = bounds.Position;
            var window = _root as Acrux.Controls.Window;
            if (window != null)
                window.SetRenderScaling(scaling);
            Vector2 size = bounds.Size / scaling;
            _root.Measure(size);
            _root.Arrange(new RectangleF(bounds.Position, size));
        }

        public void Draw(float transitionAlpha)
        {
            var context = new RenderContext(_renderer, transitionAlpha, _renderScaling, _renderOrigin) { ShowAccessKeys = _showAccessKeys };
            ArrangeOwnedWindows(_root as Window);
            _drawnOverlays.Clear();
            DrawWindow(_root, context);
            DrawToolTip(context);
            _toolTipChanged = false;
            _accessKeysChanged = false;
            _lastFrameVolatile = context.IsVolatile;
            _lastVolatileSource = context.VolatileSource;
        }

        /// <summary>
        /// Why <see cref="NeedsRender"/> is true, naming the deepest invalidated element; null when the last frame can be
        /// reused. Meant for diagnosing screens that redraw every frame.
        /// </summary>
        public string DescribeRenderReason()
        {
            if (_lastFrameVolatile)
                return "volatile frame (" + (_lastVolatileSource ?? "unknown source") + ")";
            if (_toolTipChanged)
                return "tooltip changed";
            if (_accessKeysChanged)
                return "access keys shown or hidden";
            VisualElement invalidated = FindDeepestInvalidated(_root);
            if (invalidated != null)
                return DescribeElement(invalidated) + " " + invalidated.PendingInvalidation;
            for (int i = 0; i < _drawnOverlays.Count; i++)
            {
                invalidated = FindDeepestInvalidated(_drawnOverlays[i]);
                if (invalidated != null)
                    return "overlay " + DescribeElement(invalidated) + " " + invalidated.PendingInvalidation;
            }
            return NeedsRender ? "owned window invalidated" : null;
        }

        /// <summary>Describes the deepest visible invalidated element under <paramref name="root"/>, or null.</summary>
        public static string DescribeInvalidation(VisualElement root)
        {
            VisualElement invalidated = FindDeepestInvalidated(root);
            return invalidated == null ? null : DescribeElement(invalidated) + " " + invalidated.PendingInvalidation;
        }

        static VisualElement FindDeepestInvalidated(VisualElement element)
        {
            // Hidden elements are never drawn, so their flags are never cleared and say nothing about this frame.
            if (element == null || !element.Visible || element.PendingInvalidation == UiInvalidation.None)
                return null;
            IReadOnlyList<VisualElement> children = element.VisualChildren;
            for (int i = 0; i < children.Count; i++)
            {
                VisualElement found = FindDeepestInvalidated(children[i]);
                if (found != null)
                    return found;
            }
            return element;
        }

        static string DescribeElement(VisualElement element)
        {
            var text = new System.Text.StringBuilder();
            int depth = 0;
            for (VisualElement current = element; current != null && depth < 5; current = current.Parent, depth++)
            {
                if (depth > 0)
                    text.Append(" < ");
                text.Append(current.GetType().Name);
                if (!string.IsNullOrEmpty(current.StyleClass))
                    text.Append('.').Append(current.StyleClass);
            }
            return text.ToString();
        }

        /// <summary>The control whose tooltip is showing, if any.</summary>
        public Control OpenToolTipTarget => _toolTipOpen ? _toolTipTarget : null;

        void DrawToolTip(RenderContext context)
        {
            if (!_toolTipOpen || _toolTipTarget == null)
                return;
            VisualElement root = ResolveInputRoot();
            _toolTip.OverlayOwner = _toolTipTarget as VisualElement;
            if (!ReferenceEquals(_toolTip.AttachedTextMetrics, _renderer.TextMetrics))
                _toolTip.AttachTextMetrics(_renderer.TextMetrics);
            _toolTip.Place(_toolTipTarget, _toolTipPointer, root.Bounds);
            _toolTip.DrawTree(context);
            _drawnOverlays.Add(_toolTip);
        }

        void UpdateToolTip(VisualElement searchRoot, Vector2 pointer, bool buttonActivity)
        {
            Control target = FindToolTipTarget(searchRoot, pointer);
            long now = DateTime.UtcNow.Ticks;
            if (!ReferenceEquals(target, _toolTipTarget))
            {
                if (_toolTipOpen)
                    _toolTipClosedAt = now;
                CloseToolTip();
                _toolTipTarget = target;
                _toolTipSince = now;
                _toolTipSuppressed = false;
            }
            if (buttonActivity)
            {
                CloseToolTip();
                _toolTipSuppressed = true;
            }
            if (target == null || _toolTipSuppressed)
                return;
            object tip = ToolTip.GetTip(target);
            if (_toolTipOpen)
            {
                if (!ReferenceEquals(tip, _toolTip.Content))
                {
                    _toolTip.Content = tip;
                    _toolTipChanged = true;
                }
                return;
            }
            long delay = Math.Max(0, ToolTip.GetShowDelay(target)) * TimeSpan.TicksPerMillisecond;
            // Moving straight on from another tip shows this one at once.
            if (_toolTipClosedAt != long.MinValue &&
                _toolTipSince - _toolTipClosedAt < Math.Max(0, ToolTip.GetBetweenShowDelay(target)) * TimeSpan.TicksPerMillisecond)
                delay = 0;
            if (now - _toolTipSince < delay)
                return;
            _toolTip.Content = tip;
            _toolTipPointer = pointer;
            _toolTipOpen = true;
            _toolTipChanged = true;
            ToolTip.SetIsOpen(target, true);
        }

        void CloseToolTip()
        {
            if (!_toolTipOpen)
                return;
            _toolTipOpen = false;
            _toolTipChanged = true;
            if (_toolTipTarget != null)
                ToolTip.SetIsOpen(_toolTipTarget, false);
        }

        // Non-modal owned windows sit above their owner and take input only on their own frame.
        static VisualElement HitOwnedWindows(Window owner, Vector2 pointer)
        {
            if (owner == null)
                return null;
            IReadOnlyList<Window> windows = owner.OwnedWindows;
            for (int i = windows.Count - 1; i >= 0; i--)
            {
                Window window = windows[i];
                if (window.IsModal)
                    continue;
                VisualElement hit = HitWindowTree(window, pointer);
                if (hit != null)
                    return hit;
            }
            return null;
        }

        // A window and the windows it owns, which are drawn above it and may reach outside its frame. A window with a
        // modal dialog takes no input itself: the dialog (and what it owns) does, and the window's frame swallows the rest.
        static VisualElement HitWindowTree(Window window, Vector2 pointer)
        {
            if (!window.Visible || window.WindowState == WindowState.Minimized)
                return null;
            Window modal = window.ActiveModalWindow;
            if (modal != null)
            {
                VisualElement dialogHit = HitWindowTree(modal, pointer);
                if (dialogHit != null)
                    return dialogHit;
                return window.FrameBounds.Contains(pointer) ? window : null;
            }
            VisualElement ownedHit = HitOwnedWindows(window, pointer);
            if (ownedHit != null)
                return ownedHit;
            if (!window.FrameBounds.Contains(pointer))
                return null;
            return window.HitTest(pointer) ?? window;
        }

        // Non-modal windows an owner opened after the active modal chain are drawn above that modal (windows draw in
        // opening order), so they take the pointer first; e.g. a hint shown while a dialog is open stays clickable.
        static VisualElement HitWindowsAboveModal(Window modal, Vector2 pointer)
        {
            if (modal == null || modal.Owner == null)
                return null;
            var chain = new List<Window>();
            for (Window window = modal; window.Owner != null; window = window.Owner)
                chain.Add(window);
            for (int level = chain.Count - 1; level >= 0; level--)
            {
                Window child = chain[level];
                IReadOnlyList<Window> windows = child.Owner.OwnedWindows;
                for (int i = windows.Count - 1; i >= 0 && !ReferenceEquals(windows[i], child); i--)
                {
                    Window window = windows[i];
                    if (window.IsModal)
                        continue;
                    VisualElement hit = HitWindowTree(window, pointer);
                    if (hit != null)
                        return hit;
                }
            }
            return null;
        }

        static Control FindToolTipTarget(VisualElement element, Vector2 point)
        {
            if (element == null || !element.Visible || !element.IsHitTestVisible || !element.Bounds.Contains(point) ||
                !ToolTip.GetServiceEnabled(element))
                return null;
            IReadOnlyList<VisualElement> children = element.ChildrenInZOrder();
            Vector2 childPoint = element.MapPointToChildren(point);
            for (int i = children.Count - 1; i >= 0; i--)
            {
                Control found = FindToolTipTarget(children[i], childPoint);
                if (found != null)
                    return found;
            }
            return ToolTip.GetTip(element) != null && (element.IsEffectivelyEnabled || ToolTip.GetShowOnDisabled(element))
                ? element
                : null;
        }

        /// <summary>
        /// True when the last drawn frame is stale: an element, open overlay or owned window was
        /// invalidated since, or the frame contained content that changes without invalidation.
        /// </summary>
        public bool NeedsRender
        {
            get
            {
                if (_lastFrameVolatile || _toolTipChanged || _accessKeysChanged || _root.PendingInvalidation != UiInvalidation.None)
                    return true;
                for (int i = 0; i < _drawnOverlays.Count; i++)
                    if (_drawnOverlays[i].PendingInvalidation != UiInvalidation.None)
                        return true;
                return OwnedWindowsNeedRender(_root as Window);
            }
        }

        static bool OwnedWindowsNeedRender(Window owner)
        {
            if (owner == null)
                return false;
            IReadOnlyList<Window> dialogs = owner.OwnedWindows;
            for (int i = 0; i < dialogs.Count; i++)
            {
                if (dialogs[i].WindowState == WindowState.Minimized)
                    continue;
                if (dialogs[i].PendingInvalidation != UiInvalidation.None || OwnedWindowsNeedRender(dialogs[i]))
                    return true;
            }
            return false;
        }

        void ArrangeOwnedWindows(Window owner)
        {
            if (owner == null) return;
            // A copy: arranging raises Window events (PositionChanged) whose handlers may open or close windows.
            foreach (var dialog in new List<Window>(owner.OwnedWindows))
            {
                dialog.AttachTextMetrics(_renderer.TextMetrics);
                dialog.AttachAnimationController(_animations);
                dialog.SetRenderScaling(_renderScaling);
                dialog.Measure(owner.Bounds.Size);
                dialog.Arrange(owner.Bounds);
                ArrangeOwnedWindows(dialog);
            }
        }

        void DrawWindow(VisualElement root, RenderContext context)
        {
            root.DrawTree(context);

            // Parent flyouts must remain drawn underneath nested dropdowns.
            foreach (IOverlayProvider overlay in GetOpenOverlayStack(root))
            {
                VisualElement element = overlay.OverlayElement;
                if (element != null)
                {
                    DrawOverlay(element, context);
                    _drawnOverlays.Add(element);
                }
            }
            DrawFocusAdorner(root, context);
            var window = root as Window;
            if (window != null)
                foreach (var dialog in new List<Window>(window.OwnedWindows))
                    if (dialog.WindowState != WindowState.Minimized)
                        DrawWindow(dialog, context);
        }

        // Press and hold (Gestures.Holding): a primary press kept within HoldSlop of where it went down for HoldTicks
        // starts it on the pressed element (when holding with the mouse is enabled there); release completes it, moving
        // away cancels it.
        const long HoldTicks = 500 * TimeSpan.TicksPerMillisecond;
        const float HoldSlop = 4f;
        VisualElement _holdTarget;
        Vector2 _holdAt;
        long _holdSince;
        bool _holding;

        void UpdateHolding(IInputSource input, Vector2 pointer, VisualElement hit)
        {
            if (input.IsNewPrimaryButtonPressed())
            {
                _holding = false;
                _holdTarget = hit != null && hit.InheritedFlag(VisualElement.IsHoldingEnabledProperty) &&
                              hit.InheritedFlag(VisualElement.IsHoldWithMouseEnabledProperty) ? hit : null;
                _holdAt = pointer;
                _holdSince = DateTime.UtcNow.Ticks;
                return;
            }
            if (_holdTarget == null)
                return;
            if (!input.IsPrimaryButtonPressed())
            {
                if (_holding)
                    RaiseHolding(HoldingState.Completed);
                _holdTarget = null;
                _holding = false;
                return;
            }
            if (Vector2.Distance(pointer, _holdAt) > HoldSlop)
            {
                if (_holding)
                    RaiseHolding(HoldingState.Cancelled);
                _holdTarget = null;
                _holding = false;
                return;
            }
            if (!_holding && DateTime.UtcNow.Ticks - _holdSince >= HoldTicks)
            {
                _holding = true;
                RaiseHolding(HoldingState.Started);
            }
        }

        void RaiseHolding(HoldingState state)
        {
            VisualElement target = _holdTarget;
            VisualElement.Bubble(target, VisualElement.HoldingEvent,
                new HoldingRoutedEventArgs(state, _holdAt, PointerType.Mouse) { Source = target }, VisualElement.RaiseHoldingOn);
        }

        // The focused element's FocusAdorner, over the window holding it while its focus is visible: laid out at the
        // element's bounds and drawn through its ancestors' transforms.
        void DrawFocusAdorner(VisualElement root, RenderContext context)
        {
            VisualElement focused = _focused;
            if (focused == null || !focused.IsFocusVisible || !focused.Visible)
                return;
            VisualElement top = focused;
            while ((top.Parent ?? top.OverlayOwner) != null)
                top = top.Parent ?? top.OverlayOwner;
            if (!ReferenceEquals(top, root))
                return;
            VisualElement adorner = focused.GetFocusAdorner();
            if (adorner == null)
                return;
            // A template part marked IsTemplateFocusTarget is what the adorner surrounds.
            var templated = focused as TemplatedControl;
            VisualElement around = (templated == null ? null : templated.FindTemplateFocusTarget()) ?? focused;
            adorner.OverlayOwner = around.Parent ?? around.OverlayOwner;
            if (!ReferenceEquals(adorner.AttachedTextMetrics, _renderer.TextMetrics))
                adorner.AttachTextMetrics(_renderer.TextMetrics);
            adorner.Measure(around.Bounds.Size);
            adorner.Arrange(around.Bounds);
            DrawOverlay(adorner, context);
        }

        // An overlay is laid out in its owner's units, so it is drawn through the scales of the owner's ancestors (a
        // Viewbox, a LayoutTransformControl) but not their clips.
        void DrawOverlay(VisualElement element, RenderContext context)
        {
            List<VisualElement> path = TransformPath(element);
            if (path.Count == 0)
            {
                element.DrawTree(context);
                return;
            }
            var scopes = new IDisposable[path.Count];
            for (int i = 0; i < path.Count; i++)
                scopes[i] = path[i].PushChildTransform(context);
            try
            {
                element.DrawTree(context);
            }
            finally
            {
                for (int i = scopes.Length - 1; i >= 0; i--)
                    if (scopes[i] != null)
                        scopes[i].Dispose();
            }
        }

        // The ancestors of an element, following overlay owners, outermost first.
        List<VisualElement> TransformPath(VisualElement element)
        {
            _transformPath.Clear();
            if (element != null)
                for (VisualElement current = element.Parent ?? element.OverlayOwner; current != null;
                     current = current.Parent ?? current.OverlayOwner)
                    _transformPath.Add(current);
            _transformPath.Reverse();
            return _transformPath;
        }

        // Pointer positions are tracked in root units; an element receives them in the units it is laid out in.
        Func<VisualElement, Vector2, Vector2> _toElementPoint;

        /// <summary>Where the pointer was at the last input pass, in the tree's units.</summary>
        internal bool TryGetLastPointer(out Vector2 point)
        {
            point = _lastPointer;
            return _hasLastPointer;
        }

        Vector2 ToElementPoint(VisualElement element, Vector2 point)
        {
            List<VisualElement> path = TransformPath(element);
            for (int i = 0; i < path.Count; i++)
                point = path[i].MapPointToChildren(point);
            return point;
        }

        Vector2 ToElementDelta(VisualElement element, Vector2 point, Vector2 delta)
        {
            return ToElementPoint(element, point) - ToElementPoint(element, point - delta);
        }

        // Overlay content is not part of the tree, so it gets its owner and text metrics here, before it is laid out.
        void AdoptOverlay(IOverlayProvider overlay, VisualElement element)
        {
            if (element.Parent == null)
                element.OverlayOwner = overlay as VisualElement;
            if (!ReferenceEquals(element.AttachedTextMetrics, _renderer.TextMetrics))
                element.AttachTextMetrics(_renderer.TextMetrics);
        }

        List<IOverlayProvider> GetOpenOverlayStack(VisualElement root)
        {
            var stack = new List<IOverlayProvider>();
            IOverlayProvider overlay = FindOpenOverlay(root);
            while (overlay != null && !stack.Contains(overlay))
            {
                stack.Add(overlay);
                VisualElement element = overlay.OverlayElement;
                if (element == null) break;
                AdoptOverlay(overlay, element);
                overlay.UpdateOverlayLayout();
                // Popup content isn't necessarily a logical child of its owner.
                // Discover descendants inside the overlay as a separate layer.
                overlay = FindOpenOverlay(element);
            }
            return stack;
        }

        // Popups open in a non-modal owned window (a menu bar, a combo box in a tool window) take input before the
        // owner's own, top-most window first, as those windows are drawn above the owner.
        IOverlayProvider GetTopmostOpenOverlay(VisualElement root)
        {
            var window = root as Window;
            if (window != null)
            {
                IReadOnlyList<Window> owned = window.OwnedWindows;
                for (int i = owned.Count - 1; i >= 0; i--)
                {
                    Window candidate = owned[i];
                    // The input root has no modal dialog of its own; a modal here belongs to one of its owned windows.
                    if (!candidate.Visible || candidate.WindowState == WindowState.Minimized)
                        continue;
                    IOverlayProvider found = GetTopmostOpenOverlay(candidate);
                    if (found != null)
                        return found;
                }
            }
            List<IOverlayProvider> stack = GetOpenOverlayStack(root);
            return stack.Count == 0 ? null : stack[stack.Count - 1];
        }

        VisualElement ResolveInputRoot()
        {
            var window = _root as Window;
            while (window != null && window.ActiveModalWindow != null)
                window = window.ActiveModalWindow;
            return window ?? _root;
        }

        public bool HandleInput(IInputSource input)
        {
            return HandleInput(input, true);
        }

        /// <summary>
        /// A pass with <paramref name="keyboard"/> false delivers pointer input only, leaving focused controls'
        /// key state (held keys, repeat timing) untouched, for hosts whose keyboard arrives in a separate pass.
        /// </summary>
        public bool HandleInput(IInputSource input, bool keyboard)
        {
            var inputRoot = ResolveInputRoot();
            if (!ReferenceEquals(_inputRoot, inputRoot))
            {
                ResetInput();
                _inputRoot = inputRoot;
            }
            bool modal = !ReferenceEquals(inputRoot, _root);
            if (modal) ArrangeOwnedWindows(_root as Window);
            if (_focused != null && (!_focused.Visible || !_focused.IsEffectivelyEnabled))
                SetFocus(null, false);

            if (input == null)
                return false;

            _logicalInput.Source = input;
            _logicalInput.Origin = _renderOrigin;
            _logicalInput.Scaling = _renderScaling;
            input = _logicalInput;

            Vector2 pointer;
            if (!input.TryGetPointerPosition(out pointer))
            {
                if (keyboard)
                    HandleKeyboardInput(input, GetTopmostOpenOverlay(inputRoot));
                return modal;
            }

            Vector2 delta = _hasLastPointer ? pointer - _lastPointer : Vector2.Zero;
            _lastPointer = pointer;
            _hasLastPointer = true;

            IOverlayProvider overlay = GetTopmostOpenOverlay(inputRoot);
            _overlayOpen = overlay != null;
            VisualElement overlayElement = overlay == null ? null : overlay.OverlayElement;
            if (overlayElement != null)
                AdoptOverlay(overlay, overlayElement);
            if (overlay != null)
                overlay.UpdateOverlayLayout();
            VisualElement overlayHit = overlayElement == null ? null : overlayElement.HitTest(ToElementPoint(overlayElement, pointer));
            VisualElement hit = overlayHit ?? HitWindowsAboveModal(inputRoot as Window, pointer) ??
                                HitOwnedWindows(inputRoot as Window, pointer) ?? inputRoot.HitTest(pointer);
            if (!ReferenceEquals(hit, _hovered))
            {
                SetPointerOverPath(hit);
                _hovered = hit;
            }
            for (VisualElement current = hit; current != null; current = current.Parent)
                current.PointerHovered(ToElementPoint(current, pointer));
            var dismissable = overlay as ILightDismissOverlayProvider;
            bool passThrough = dismissable != null && dismissable.OverlayDismissEventPassThrough;
            UpdateToolTip(overlayHit == null && passThrough ? inputRoot : overlayElement ?? inputRoot, pointer,
                input.IsNewPrimaryButtonPressed() || input.IsNewSecondaryButtonPressed() || input.IsNewMiddleButtonPressed() ||
                input.DeltaMouseScrollWheelValue() != 0);

            if ((input.IsNewPrimaryButtonPressed() || input.IsNewSecondaryButtonPressed()) &&
                overlay != null && overlayHit == null &&
                (overlayElement == null || !overlayElement.OverlayContains(ToElementPoint(overlayElement, pointer))))
            {
                if (dismissable == null || dismissable.IsLightDismissEnabled)
                    overlay.CloseOverlay();
                if (!passThrough)
                {
                    ClearPointerState();
                    return true;
                }
            }

            if (input.IsNewPrimaryButtonPressed() || input.IsNewSecondaryButtonPressed())
                ActivateWindowAt(inputRoot as Window, hit);

            if (_toElementPoint == null)
                _toElementPoint = ToElementPoint;
            DropDetachedCapture(inputRoot);
            // Avalonia's PointerMoved: on the element holding the pointer, else the one under it.
            VisualElement moveTarget = _captured ?? _pressed ?? _secondaryPressed ?? _middlePressed ?? hit;
            if (delta != Vector2.Zero && moveTarget != null)
                VisualElement.Bubble(moveTarget, VisualElement.PointerMovedEvent,
                    WithPointer(new PointerEventArgs(VisualElement.PointerMovedEvent, moveTarget, pointer, PointerProperties(input, PointerUpdateKind.Other),
                        Modifiers(input), _toElementPoint)), VisualElement.RaisePointerMovedOn);

            if (input.IsNewPrimaryButtonPressed())
            {
                SetFocus(FindFocusable(hit), false, NavigationMethod.Pointer, input);
                _pressed = hit;
                SetPressedPath(_pressed);
                if (_pressed != null)
                    _pressed.PointerPressedCore(ToElementPoint(_pressed, pointer));
                long now = DateTime.UtcNow.Ticks;
                _doubleTapped = hit != null && ReferenceEquals(hit, _lastTapTarget) && now - _lastTapTicks <= DoubleTapTicks;
                RaisePointerPressed(hit, input, pointer, PointerUpdateKind.LeftButtonPressed, _doubleTapped ? 2 : 1);
                // Avalonia's implicit capture: the pressed element, unless a handler captured another.
                if (_captured == null && hit != null)
                    _captured = hit;
                if (_doubleTapped)
                {
                    _lastTapTarget = null;
                    VisualElement.Bubble(hit, VisualElement.DoubleTappedEvent,
                        new TappedEventArgs(VisualElement.DoubleTappedEvent, hit, pointer, Modifiers(input), _toElementPoint), VisualElement.RaiseDoubleTappedOn);
                }
                else
                {
                    _lastTapTarget = hit;
                    _lastTapTicks = now;
                }
            }

            if (_pressed != null && input.IsPrimaryButtonPressed())
                _pressed.PointerMovedCore(ToElementPoint(_pressed, pointer), ToElementDelta(_pressed, pointer, delta));
            UpdateHolding(input, pointer, hit);

            if (input.IsNewPrimaryButtonReleased())
            {
                VisualElement pressed = _pressed;
                _pressed = null;
                ClearPressedPath();
                if (pressed != null)
                    pressed.PointerReleasedCore(ToElementPoint(pressed, pointer), ReferenceEquals(pressed, hit));
                RaisePointerReleased(_captured ?? pressed, input, pointer, PointerUpdateKind.LeftButtonReleased, MouseButton.Left);
                // The release that ends a double click raises no Tapped, as in Avalonia.
                if (pressed != null && ReferenceEquals(pressed, hit) && !_doubleTapped)
                    VisualElement.Bubble(pressed, VisualElement.TappedEvent,
                        new TappedEventArgs(VisualElement.TappedEvent, pressed, pointer, Modifiers(input), _toElementPoint), VisualElement.RaiseTappedOn);
                _doubleTapped = false;
                // Releasing the button releases the capture (the pressed element's, or the one a handler took).
                VisualElement lost = _captured ?? pressed;
                _captured = null;
                if (lost != null)
                    lost.RaisePointerCaptureLost();
            }

            if (input.IsNewMiddleButtonPressed())
            {
                _middlePressed = hit;
                if (_middlePressed != null)
                    _middlePressed.MiddlePointerPressed(ToElementPoint(_middlePressed, pointer));
                RaisePointerPressed(hit, input, pointer, PointerUpdateKind.MiddleButtonPressed, 1);
            }

            if (_middlePressed != null && input.IsMiddleButtonPressed())
                _middlePressed.MiddlePointerMoved(ToElementPoint(_middlePressed, pointer), ToElementDelta(_middlePressed, pointer, delta));

            if (input.IsNewMiddleButtonReleased())
            {
                VisualElement middlePressed = _middlePressed;
                _middlePressed = null;
                if (middlePressed != null)
                    middlePressed.MiddlePointerReleased(ToElementPoint(middlePressed, pointer));
                RaisePointerReleased(middlePressed, input, pointer, PointerUpdateKind.MiddleButtonReleased, MouseButton.Middle);
                if (middlePressed != null)
                    middlePressed.RaisePointerCaptureLost();
            }

            if (input.IsNewSecondaryButtonPressed())
            {
                _secondaryPressed = hit;
                if (_secondaryPressed != null)
                    _secondaryPressed.SecondaryPointerPressed(ToElementPoint(_secondaryPressed, pointer));
                RaisePointerPressed(hit, input, pointer, PointerUpdateKind.RightButtonPressed, 1);
            }

            if (_secondaryPressed != null && input.IsSecondaryButtonPressed())
                _secondaryPressed.SecondaryPointerMoved(ToElementPoint(_secondaryPressed, pointer), ToElementDelta(_secondaryPressed, pointer, delta));

            if (input.IsNewSecondaryButtonReleased())
            {
                VisualElement secondaryPressed = _secondaryPressed;
                _secondaryPressed = null;
                bool clicked = ReferenceEquals(secondaryPressed, hit);
                if (secondaryPressed != null)
                    secondaryPressed.SecondaryPointerReleased(ToElementPoint(secondaryPressed, pointer), clicked);
                RaisePointerReleased(secondaryPressed, input, pointer, PointerUpdateKind.RightButtonReleased, MouseButton.Right);
                if (secondaryPressed != null)
                    secondaryPressed.RaisePointerCaptureLost();
                bool rightTapHandled = clicked && secondaryPressed != null && VisualElement.Bubble(secondaryPressed,
                    VisualElement.RightTappedEvent,
                    new TappedEventArgs(VisualElement.RightTappedEvent, secondaryPressed, pointer, Modifiers(input), _toElementPoint),
                    VisualElement.RaiseRightTappedOn);
                if (clicked && !rightTapHandled)
                    OpenContextMenu(secondaryPressed, pointer);
            }

            int wheel = input.DeltaMouseScrollWheelValue();
            bool wheelHandled = false;
            if (wheel != 0 && hit != null)
                wheelHandled = VisualElement.Bubble(hit, VisualElement.PointerWheelChangedEvent,
                    new PointerWheelEventArgs(VisualElement.PointerWheelChangedEvent, hit, new Vector2(0f, wheel / 120f)),
                    VisualElement.RaisePointerWheelChangedOn);
            if (wheel != 0 && hit != null && !wheelHandled)
            {
                for (VisualElement current = hit; current != null; current = current.Parent)
                {
                    if (current.PointerScrolled(ToElementPoint(current, pointer), wheel))
                    {
                        wheelHandled = true;
                        break;
                    }
                }
            }

            ResolvePointerCursor(_pressed ?? _middlePressed ?? hit, pointer);

            // Opening or closing a dialog during this pass must not deliver the
            // same keyboard event to the window that just became active.
            if (keyboard && ReferenceEquals(inputRoot, ResolveInputRoot()))
                HandleKeyboardInput(input, overlay);
            return wheelHandled || modal || !ReferenceEquals(inputRoot, ResolveInputRoot());
        }

        // A press inside a non-modal owned window activates it; a press on the owner itself leaves none active.
        static void ActivateWindowAt(Window owner, VisualElement hit)
        {
            if (owner == null || owner.OwnedWindows.Count == 0)
                return;
            for (VisualElement current = hit; current != null;
                 current = current.Parent ?? current.OverlayOwner ?? (current is Window ? ((Window)current).Owner : null))
            {
                var window = current as Window;
                if (window == null)
                    continue;
                if (ReferenceEquals(window, owner))
                    break;
                if (ReferenceEquals(window.Owner, owner) && !window.IsModal)
                {
                    if (!window.IsActive || !ReferenceEquals(owner.OwnedWindows[owner.OwnedWindows.Count - 1], window))
                        window.Activate();
                    return;
                }
            }
            owner.SetActiveWindow(null);
        }

        void ResolvePointerCursor(VisualElement element, Vector2 point)
        {
            for (VisualElement current = element; current != null; current = current.Parent)
            {
                PointerCursor cursor = current.GetPointerCursor(point);
                if (cursor == PointerCursor.Inherit)
                    continue;
                _pointerCursor = cursor;
                return;
            }
            _pointerCursor = PointerCursor.Arrow;
        }

        void HandleKeyboardInput(IInputSource input, IOverlayProvider overlay)
        {
            // As in Avalonia: shown while Alt is held, and kept in a menu it opened, where the letters work alone.
            ShowAccessKeys(Modifiers(input) == KeyModifiers.Alt ||
                           _showAccessKeys && (overlay is Menu || overlay is ContextMenu));
            if (HandleAccessKeys(input, overlay))
                return;
            bool keyHandled = RaiseKeyboardEvents(input);
            if (overlay != null && input.IsNewKeyPressed(Key.Escape))
            {
                overlay.CloseOverlay();
                return;
            }

            var dialog = _inputRoot as Window;
            if (dialog != null && dialog.Owner != null && dialog.CloseOnEscape && input.IsNewKeyPressed(Key.Escape))
            {
                dialog.Close();
                ResetInput();
                return;
            }

            IModalOverlayProvider modalOverlay = overlay as IModalOverlayProvider;
            if (modalOverlay != null)
            {
                modalOverlay.HandleOverlayInput(input);
                return;
            }

            if (keyHandled)
                return;
            if (_focused != null && _focused.Visible && _focused.IsEffectivelyEnabled)
            {
                // Tab and Shift+Tab move focus between tab stops, unless the focused control takes Tab itself. Only from
                // an element that has focus: a Tab meant for the game must not make the screen take the keyboard.
                if (!_focused.HandlesTabKey && input.IsNewKeyPressed(Key.Tab))
                {
                    MoveFocus(!input.IsKeyPressed(Key.Shift) && !input.IsKeyPressed(Key.LeftShift) &&
                              !input.IsKeyPressed(Key.RightShift));
                    return;
                }
                _focused.KeyboardInput(input);
            }
        }

        // Moves focus to the next (or previous) tab stop of the input root, by TabIndex and then tree order, wrapping.
        void MoveFocus(bool forward)
        {
            var stops = new List<VisualElement>();
            CollectTabStops(ResolveInputRoot(), stops);
            if (stops.Count == 0)
                return;
            var order = new List<KeyValuePair<int, VisualElement>>(stops.Count);
            for (int i = 0; i < stops.Count; i++)
                order.Add(new KeyValuePair<int, VisualElement>(i, stops[i]));
            order.Sort((a, b) =>
            {
                int index = a.Value.TabIndex.CompareTo(b.Value.TabIndex);
                return index != 0 ? index : a.Key.CompareTo(b.Key);
            });
            int current = -1;
            for (int i = 0; i < order.Count; i++)
                if (ReferenceEquals(order[i].Value, _focused))
                    current = i;
            int next = current < 0
                ? (forward ? 0 : order.Count - 1)
                : (current + (forward ? 1 : order.Count - 1)) % order.Count;
            SetFocus(order[next].Value, true, NavigationMethod.Tab, null);
        }

        static void CollectTabStops(VisualElement element, List<VisualElement> stops)
        {
            if (element == null || !element.Visible || !element.Enabled)
                return;
            if (element.Focusable && element.IsTabStop)
                stops.Add(element);
            IReadOnlyList<VisualElement> children = element.VisualChildren;
            for (int i = 0; i < children.Count; i++)
                CollectTabStops(children[i], stops);
        }

        static int _openOverlayFlags;

        // Counts open overlay states so frames with none open skip the tree walk.
        internal static void OverlayOpenChanged(bool open)
        {
            if (open)
                Interlocked.Increment(ref _openOverlayFlags);
            else
                Interlocked.Decrement(ref _openOverlayFlags);
        }

        static IOverlayProvider FindOpenOverlay(VisualElement root)
        {
            return _openOverlayFlags <= 0 ? null : FindOpenOverlayIn(root);
        }

        static IOverlayProvider FindOpenOverlayIn(VisualElement element)
        {
            if (element == null || !element.Visible || !element.Enabled)
                return null;

            IReadOnlyList<VisualElement> children = element.LogicalChildren;
            for (int i = children.Count - 1; i >= 0; i--)
            {
                IOverlayProvider nested = FindOpenOverlayIn(children[i]);
                if (nested != null)
                    return nested;
            }

            ContextMenu contextMenu = element.ContextMenu;
            if (contextMenu != null && contextMenu.IsOpen)
                return contextMenu;

            Acrux.Controls.Primitives.Popup flyout = element.AttachedFlyout;
            if (flyout != null && ((IOverlayProvider)flyout).IsOverlayOpen)
                return flyout;

            IOverlayProvider provider = element as IOverlayProvider;
            return provider != null && provider.IsOverlayOpen ? provider : null;
        }

        // Raises ContextRequested on, or opens the context menu of, the nearest element under a secondary click, unless
        // an element on the way handles the click itself.
        static void OpenContextMenu(VisualElement element, Vector2 pointer)
        {
            for (VisualElement current = element; current != null; current = current.Parent)
            {
                if (current.HandlesSecondaryClick)
                    return;
                if (current.ContextRequested != null && current.IsEffectivelyEnabled)
                {
                    current.ContextRequested();
                    return;
                }
                ContextMenu contextMenu = current.ContextMenu;
                if (contextMenu != null && current.IsEffectivelyEnabled)
                {
                    contextMenu.Open(current, pointer);
                    return;
                }
                Flyout contextFlyout = current.ContextFlyout;
                if (contextFlyout != null && current.IsEffectivelyEnabled)
                {
                    contextFlyout.ShowAt(current);
                    return;
                }
            }
        }

        void ClearPointerState()
        {
            NotifyPointerCaptureLost();
            ClearPointerOverPath();
            ClearPressedPath();
            _hovered = null;
            _pressed = null;
            _middlePressed = null;
            _secondaryPressed = null;
            _pointerCursor = PointerCursor.Arrow;
        }

        static VisualElement FindFocusable(VisualElement element)
        {
            for (VisualElement current = element; current != null; current = current.Parent)
            {
                if (current.Focusable)
                    return current;
            }
            return null;
        }

        public bool Focus(VisualElement element, bool focusVisible = true)
        {
            if (element != null)
            {
                var ancestor = element;
                while (ancestor.Parent != null) ancestor = ancestor.Parent;
                if (!ReferenceEquals(ancestor, ResolveInputRoot())) return false;
            }
            if (element != null && (!element.Visible || !element.IsEffectivelyEnabled ||
                                    !element.Focusable))
                return false;
            SetFocus(element, focusVisible, NavigationMethod.Unspecified, null);
            return true;
        }

        /// <summary>Focuses an element inside an open overlay (a flyout's content), which Focus refuses as it is outside the
        /// tree: its owner chain must still reach the input root.</summary>
        internal bool FocusOverlayContent(VisualElement element)
        {
            VisualElement root = element;
            while (root.Parent != null || root.OverlayOwner != null)
                root = root.Parent ?? root.OverlayOwner;
            if (!ReferenceEquals(root, ResolveInputRoot()) || !element.Visible || !element.IsEffectivelyEnabled || !element.Focusable)
                return false;
            SetFocus(element, false, NavigationMethod.Unspecified, null);
            return true;
        }

        void SetFocus(VisualElement element, bool focusVisible)
        {
            SetFocus(element, focusVisible, NavigationMethod.Unspecified, null);
        }

        // Moves focus, raising LostFocus on the element that had it and GotFocus on the one taking it (both bubbling).
        void SetFocus(VisualElement element, bool focusVisible, NavigationMethod method, IInputSource input)
        {
            if (ReferenceEquals(_focused, element))
            {
                if (_focused != null)
                    _focused.IsFocusVisible = focusVisible;
                return;
            }
            // LosingFocus on the element losing focus, then GettingFocus on the one taking it: either may cancel the
            // move or redirect it. A focus change made from inside those handlers raises them no further.
            if (!_changingFocus)
            {
                var changing = new FocusChangingEventArgs(VisualElement.LosingFocusEvent, _focused, element, method,
                    input == null ? KeyModifiers.None : Modifiers(input));
                _changingFocus = true;
                try
                {
                    if (_focused != null)
                    {
                        changing.Source = _focused;
                        VisualElement.Bubble(_focused, VisualElement.LosingFocusEvent, changing, VisualElement.RaiseLosingFocusOn);
                    }
                    if (!changing.Cancel && changing.NewFocusedElement != null)
                    {
                        changing.RoutedEvent = VisualElement.GettingFocusEvent;
                        changing.Handled = false;
                        changing.Source = changing.NewFocusedElement;
                        VisualElement.Bubble(changing.NewFocusedElement, VisualElement.GettingFocusEvent, changing,
                            VisualElement.RaiseGettingFocusOn);
                    }
                }
                finally
                {
                    _changingFocus = false;
                }
                if (changing.Cancel)
                    return;
                if (!ReferenceEquals(changing.NewFocusedElement, element))
                {
                    // Redirected: moved there without asking again.
                    _changingFocus = true;
                    try
                    {
                        SetFocus(changing.NewFocusedElement, focusVisible, method, input);
                    }
                    finally
                    {
                        _changingFocus = false;
                    }
                    return;
                }
            }
            if (_focused != null)
            {
                _focused.IsFocused = false;
                _focused.IsFocusVisible = false;
            }
            VisualElement lost = _focused;
            ClearFocusWithinPath();
            _focused = element;
            if (_focused != null)
            {
                _focused.IsFocused = true;
                _focused.IsFocusVisible = focusVisible;
                SetFocusWithinPath(_focused);
            }
            if (lost != null)
                VisualElement.Bubble(lost, VisualElement.LostFocusEvent, new RoutedEventArgs(VisualElement.LostFocusEvent, lost),
                    VisualElement.RaiseLostFocusOn);
            if (element != null && ReferenceEquals(_focused, element))
                VisualElement.Bubble(element, VisualElement.GotFocusEvent,
                    new GotFocusEventArgs(VisualElement.GotFocusEvent, element, method, input == null ? KeyModifiers.None : Modifiers(input)),
                    VisualElement.RaiseGotFocusOn);
        }

        static KeyModifiers Modifiers(IInputSource input)
        {
            KeyModifiers modifiers = KeyModifiers.None;
            if (input.IsKeyPressed(Key.Shift) || input.IsKeyPressed(Key.LeftShift) || input.IsKeyPressed(Key.RightShift))
                modifiers |= KeyModifiers.Shift;
            if (input.IsKeyPressed(Key.Control) || input.IsKeyPressed(Key.LeftControl) || input.IsKeyPressed(Key.RightControl))
                modifiers |= KeyModifiers.Control;
            if (input.IsKeyPressed(Key.Alt) || input.IsKeyPressed(Key.LeftAlt) || input.IsKeyPressed(Key.RightAlt))
                modifiers |= KeyModifiers.Alt;
            return modifiers;
        }

        void ShowAccessKeys(bool show)
        {
            if (_showAccessKeys == show)
                return;
            _showAccessKeys = show;
            _accessKeysChanged = true;
        }

        // Before the focused control, so that Alt+F opens a menu from a text box, and the letter is not typed too.
        bool HandleAccessKeys(IInputSource input, IOverlayProvider overlay)
        {
            _pressedKeys.Clear();
            input.GetPressedKeys(_pressedKeys);
            for (int i = 0; i < _pressedKeys.Count; i++)
            {
                if (_heldKeys.Contains(_pressedKeys[i]) || !input.IsNewKeyPressed(_pressedKeys[i]) ||
                    !AccessKey.Handle(_inputRoot, overlay, _pressedKeys[i], Modifiers(input)))
                    continue;
                _heldKeys.Clear();
                for (int j = 0; j < _pressedKeys.Count; j++)
                    _heldKeys.Add(_pressedKeys[j]);
                return true;
            }
            return false;
        }

        // Raises KeyUp for the keys released since the last pass and KeyDown for the ones newly pressed, then TextInput,
        // on the focused element; true when a handler handled one (the control then skips this pass's keys).
        bool RaiseKeyboardEvents(IInputSource input)
        {
            _pressedKeys.Clear();
            input.GetPressedKeys(_pressedKeys);
            VisualElement focused = _focused != null && _focused.Visible && _focused.IsEffectivelyEnabled ? _focused : null;
            bool handled = false;
            KeyModifiers modifiers = Modifiers(input);
            if (focused != null)
            {
                foreach (Key key in _heldKeys)
                    if (!_pressedKeys.Contains(key))
                        VisualElement.Bubble(focused, VisualElement.KeyUpEvent,
                            new KeyEventArgs(VisualElement.KeyUpEvent, focused, key, modifiers), VisualElement.RaiseKeyUpOn);
                for (int i = 0; i < _pressedKeys.Count; i++)
                    if (!_heldKeys.Contains(_pressedKeys[i]))
                        handled |= VisualElement.Bubble(focused, VisualElement.KeyDownEvent,
                            new KeyEventArgs(VisualElement.KeyDownEvent, focused, _pressedKeys[i], modifiers), VisualElement.RaiseKeyDownOn);
                var text = new System.Text.StringBuilder();
                foreach (char character in input.TextInput)
                    if (!char.IsControl(character))
                        text.Append(character);
                if (text.Length > 0)
                    handled |= VisualElement.Bubble(focused, VisualElement.TextInputEvent,
                        new TextInputEventArgs(VisualElement.TextInputEvent, focused, text.ToString()), VisualElement.RaiseTextInputOn);
            }
            _heldKeys.Clear();
            for (int i = 0; i < _pressedKeys.Count; i++)
                _heldKeys.Add(_pressedKeys[i]);
            return handled;
        }

        // Moves :pointerover to the path under element, touching only the elements the pointer left or entered, like
        // PointerExited/PointerEntered. Flipping the shared ancestors off and on would restyle the whole tree each time
        // the hovered leaf changes.
        void SetPointerOverPath(VisualElement element)
        {
            _nextPointerOverPath.Clear();
            for (VisualElement current = element; current != null; current = current.Parent)
                _nextPointerOverPath.Add(current);

            for (int i = 0; i < _pointerOverPath.Count; i++)
                if (!_nextPointerOverPath.Contains(_pointerOverPath[i]))
                    _pointerOverPath[i].IsPointerOver = false;
            for (int i = _nextPointerOverPath.Count - 1; i >= 0; i--)
                _nextPointerOverPath[i].IsPointerOver = true;

            _pointerOverPath.Clear();
            _pointerOverPath.AddRange(_nextPointerOverPath);
            _nextPointerOverPath.Clear();
        }

        void ClearPointerOverPath()
        {
            for (int i = 0; i < _pointerOverPath.Count; i++)
                _pointerOverPath[i].IsPointerOver = false;
            _pointerOverPath.Clear();
        }

        void SetPressedPath(VisualElement element)
        {
            ClearPressedPath();
            for (VisualElement current = element; current != null; current = current.Parent)
            {
                current.IsPressed = true;
                _pressedPath.Add(current);
            }
        }

        void ClearPressedPath()
        {
            for (int i = 0; i < _pressedPath.Count; i++)
                _pressedPath[i].IsPressed = false;
            _pressedPath.Clear();
        }

        void SetFocusWithinPath(VisualElement element)
        {
            for (VisualElement current = element; current != null; current = current.Parent)
            {
                current.IsFocusWithin = true;
                _focusWithinPath.Add(current);
            }
        }

        void ClearFocusWithinPath()
        {
            for (int i = 0; i < _focusWithinPath.Count; i++)
                _focusWithinPath[i].IsFocusWithin = false;
            _focusWithinPath.Clear();
        }

        public void ResetInput()
        {
            ReleasePointer();
            SetFocus(null, false);
        }

        /// <summary>
        /// The pointer left the surface: drops hover, presses, capture and tooltips, but keeps keyboard focus, as a
        /// text box keeps its focus when the mouse leaves it.
        /// </summary>
        public void ReleasePointer()
        {
            CloseToolTip();
            _toolTipTarget = null;
            // No more passes may come to see Alt released.
            ShowAccessKeys(false);
            NotifyPointerCaptureLost();
            ClearPointerOverPath();
            ClearPressedPath();
            _hovered = null;
            _pressed = null;
            _middlePressed = null;
            _secondaryPressed = null;
            _hasLastPointer = false;
            _pointerCursor = PointerCursor.Arrow;
        }

        void NotifyPointerCaptureLost()
        {
            VisualElement captured = _captured;
            _captured = null;
            if (captured != null && !ReferenceEquals(captured, _pressed) && !ReferenceEquals(captured, _middlePressed) &&
                !ReferenceEquals(captured, _secondaryPressed))
                captured.RaisePointerCaptureLost();
            if (_pressed != null)
                CaptureLost(_pressed);
            if (_middlePressed != null && !ReferenceEquals(_middlePressed, _pressed))
                CaptureLost(_middlePressed);
            if (_secondaryPressed != null && !ReferenceEquals(_secondaryPressed, _pressed) &&
                !ReferenceEquals(_secondaryPressed, _middlePressed))
                CaptureLost(_secondaryPressed);
        }

        static void CaptureLost(VisualElement element)
        {
            element.PointerCaptureLostCore();
            element.RaisePointerCaptureLost();
        }

        static PointerPointProperties PointerProperties(IInputSource input, PointerUpdateKind kind)
        {
            return new PointerPointProperties(input.IsPrimaryButtonPressed(), input.IsSecondaryButtonPressed(), input.IsMiddleButtonPressed(), kind);
        }

        // Avalonia's PointerPressed, bubbling from the element under the pointer after its own handling.
        void RaisePointerPressed(VisualElement hit, IInputSource input, Vector2 pointer, PointerUpdateKind kind, int clickCount)
        {
            if (hit == null)
                return;
            VisualElement.Bubble(hit, VisualElement.PointerPressedEvent,
                WithPointer(new PointerPressedEventArgs(VisualElement.PointerPressedEvent, hit, pointer, PointerProperties(input, kind), Modifiers(input), _toElementPoint, clickCount)),
                VisualElement.RaisePointerPressedOn);
        }

        // Avalonia's PointerReleased, bubbling from the element the button went down on.
        void RaisePointerReleased(VisualElement pressed, IInputSource input, Vector2 pointer, PointerUpdateKind kind, MouseButton button)
        {
            if (pressed == null)
                return;
            VisualElement.Bubble(pressed, VisualElement.PointerReleasedEvent,
                WithPointer(new PointerReleasedEventArgs(VisualElement.PointerReleasedEvent, pressed, pointer, PointerProperties(input, kind), Modifiers(input), _toElementPoint, button)),
                VisualElement.RaisePointerReleasedOn);
        }

        // Keyboard/modal handlers can also query the pointer; all consumers must
        // see the same logical coordinate space as hit testing and dragging.
        sealed class LogicalInputSource : IInputSource
        {
            internal IInputSource Source;
            internal Vector2 Origin;
            internal float Scaling;
            public IEnumerable<char> TextInput => Source.TextInput;
            public bool TryGetPointerPosition(out Vector2 position)
            {
                bool found = Source.TryGetPointerPosition(out position);
                if (found) position = Origin + (position - Origin) / Scaling;
                return found;
            }
            public int DeltaMouseScrollWheelValue() => Source.DeltaMouseScrollWheelValue();
            public bool IsPrimaryButtonPressed() => Source.IsPrimaryButtonPressed();
            public bool IsNewPrimaryButtonPressed() => Source.IsNewPrimaryButtonPressed();
            public bool IsNewPrimaryButtonReleased() => Source.IsNewPrimaryButtonReleased();
            public bool IsMiddleButtonPressed() => Source.IsMiddleButtonPressed();
            public bool IsNewMiddleButtonPressed() => Source.IsNewMiddleButtonPressed();
            public bool IsNewMiddleButtonReleased() => Source.IsNewMiddleButtonReleased();
            public bool IsSecondaryButtonPressed() => Source.IsSecondaryButtonPressed();
            public bool IsNewSecondaryButtonPressed() => Source.IsNewSecondaryButtonPressed();
            public bool IsNewSecondaryButtonReleased() => Source.IsNewSecondaryButtonReleased();
            public bool IsKeyPressed(Key key) => Source.IsKeyPressed(key);
            public bool IsNewKeyPressed(Key key) => Source.IsNewKeyPressed(key);
            public void GetPressedKeys(List<Key> keys) { Source.GetPressedKeys(keys); }
        }
    }
}
