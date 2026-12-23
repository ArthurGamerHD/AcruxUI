using System;
using Acrux.Interactivity;
using VRageMath;

namespace Acrux.Core.Input
{
    /// <summary>Avalonia's MouseButton.</summary>
    public enum MouseButton
    {
        None,
        Left,
        Right,
        Middle,
        XButton1,
        XButton2
    }

    /// <summary>Avalonia's PointerUpdateKind: which button change a pointer event reports.</summary>
    public enum PointerUpdateKind
    {
        LeftButtonPressed,
        MiddleButtonPressed,
        RightButtonPressed,
        XButton1Pressed,
        XButton2Pressed,
        LeftButtonReleased,
        MiddleButtonReleased,
        RightButtonReleased,
        XButton1Released,
        XButton2Released,
        Other
    }

    /// <summary>Avalonia's PointerPointProperties: the buttons held, and the change, at a pointer event.</summary>
    public sealed class PointerPointProperties
    {
        public static readonly PointerPointProperties None = new PointerPointProperties(false, false, false, PointerUpdateKind.Other);

        public PointerPointProperties(bool isLeftButtonPressed, bool isRightButtonPressed, bool isMiddleButtonPressed,
            PointerUpdateKind pointerUpdateKind)
        {
            IsLeftButtonPressed = isLeftButtonPressed;
            IsRightButtonPressed = isRightButtonPressed;
            IsMiddleButtonPressed = isMiddleButtonPressed;
            PointerUpdateKind = pointerUpdateKind;
        }

        public bool IsLeftButtonPressed { get; }
        public bool IsRightButtonPressed { get; }
        public bool IsMiddleButtonPressed { get; }
        public PointerUpdateKind PointerUpdateKind { get; }
    }

    /// <summary>Avalonia's PointerPoint: a pointer position with its properties.</summary>
    public sealed class PointerPoint
    {
        public PointerPoint(Vector2 position, PointerPointProperties properties)
        {
            Position = position;
            Properties = properties;
        }

        public Vector2 Position { get; }
        public PointerPointProperties Properties { get; }
    }

    /// <summary>
    /// Avalonia's PointerEventArgs: VisualElement's PointerEntered, PointerExited and PointerMoved, and the base of the
    /// press and release events. Positions are in layout units.
    /// </summary>
    /// <summary>Avalonia's PointerType.</summary>
    public enum PointerType
    {
        Mouse,
        Touch,
        Pen
    }

    /// <summary>
    /// Avalonia's IPointer: the pointer an event came from. <see cref="Capture"/> sends its moves and releases to one
    /// element (even once it leaves it, or is moved in the tree) until released, as a drag needs. A press captures the
    /// pressed element implicitly; releasing the last button releases the capture.
    /// </summary>
    public interface IPointer
    {
        int Id { get; }
        PointerType Type { get; }
        bool IsPrimary { get; }

        /// <summary>The element holding the pointer, or null.</summary>
        VisualElement Captured { get; }

        /// <summary>Captures the pointer to <paramref name="control"/> (null releases it). The element losing it
        /// gets PointerCaptureLost.</summary>
        void Capture(VisualElement control);
    }

    internal sealed class Pointer : IPointer
    {
        readonly VisualTree _tree;

        internal Pointer(VisualTree tree)
        {
            _tree = tree;
        }

        public int Id => 0;
        public PointerType Type => PointerType.Mouse;
        public bool IsPrimary => true;
        public VisualElement Captured => _tree.CapturedElement;

        public void Capture(VisualElement control)
        {
            _tree.CapturePointer(control);
        }
    }

    public class PointerEventArgs : RoutedEventArgs
    {
        Vector2 _position;
        // Maps a tree point into an element's layout space (through scroll offsets and transforms).
        Func<VisualElement, Vector2, Vector2> _toElement;

        public PointerEventArgs(RoutedEvent routedEvent, object source)
            : base(routedEvent, source)
        {
            Properties = PointerPointProperties.None;
        }

        internal PointerEventArgs(RoutedEvent routedEvent, object source, Vector2 position, PointerPointProperties properties,
            KeyModifiers modifiers, Func<VisualElement, Vector2, Vector2> toElement)
            : base(routedEvent, source)
        {
            _position = position;
            _toElement = toElement;
            Properties = properties ?? PointerPointProperties.None;
            KeyModifiers = modifiers;
        }

        /// <summary>The modifier keys held.</summary>
        public KeyModifiers KeyModifiers { get; }

        /// <summary>The pointer the event came from (capture it to keep its moves during a drag).</summary>
        public IPointer Pointer { get; internal set; }

        /// <summary>The buttons held, and the change this event reports.</summary>
        public PointerPointProperties Properties { get; }

        /// <summary>Where the pointer is, relative to relativeTo's top-left (in the tree's units when null).</summary>
        public Vector2 GetPosition(VisualElement relativeTo)
        {
            if (relativeTo == null)
                return _position;
            Vector2 point = _toElement == null ? _position : _toElement(relativeTo, _position);
            return point - relativeTo.Bounds.Position;
        }

        /// <summary>The position relative to relativeTo, with the buttons' state.</summary>
        public PointerPoint GetCurrentPoint(VisualElement relativeTo)
        {
            return new PointerPoint(GetPosition(relativeTo), Properties);
        }
    }

    /// <summary>Avalonia's PointerPressedEventArgs: a button went down; ClickCount is 2 for a double click.</summary>
    public class PointerPressedEventArgs : PointerEventArgs
    {
        internal PointerPressedEventArgs(RoutedEvent routedEvent, object source, Vector2 position, PointerPointProperties properties,
            KeyModifiers modifiers, Func<VisualElement, Vector2, Vector2> toElement, int clickCount)
            : base(routedEvent, source, position, properties, modifiers, toElement)
        {
            ClickCount = clickCount;
        }

        public int ClickCount { get; }
    }

    /// <summary>Avalonia's PointerReleasedEventArgs: a button came up.</summary>
    public class PointerReleasedEventArgs : PointerEventArgs
    {
        internal PointerReleasedEventArgs(RoutedEvent routedEvent, object source, Vector2 position, PointerPointProperties properties,
            KeyModifiers modifiers, Func<VisualElement, Vector2, Vector2> toElement, MouseButton initialPressMouseButton)
            : base(routedEvent, source, position, properties, modifiers, toElement)
        {
            InitialPressMouseButton = initialPressMouseButton;
        }

        /// <summary>The button released.</summary>
        public MouseButton InitialPressMouseButton { get; }
    }

    /// <summary>Avalonia's PointerCaptureLostEventArgs: the element stopped receiving the pointer (released or lost).</summary>
    public class PointerCaptureLostEventArgs : RoutedEventArgs
    {
        public PointerCaptureLostEventArgs(RoutedEvent routedEvent, object source)
            : base(routedEvent, source)
        {
        }
    }
}
