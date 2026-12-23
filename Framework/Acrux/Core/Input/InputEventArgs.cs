using System;
using Acrux.Interactivity;
using VRageMath;

namespace Acrux.Core.Input
{
    /// <summary>Avalonia's KeyModifiers: the modifier keys held during an input event.</summary>
    [Flags]
    public enum KeyModifiers
    {
        None = 0,
        Alt = 1,
        Control = 2,
        Shift = 4,
        Meta = 8
    }

    /// <summary>Avalonia's NavigationMethod: how an element got keyboard focus.</summary>
    public enum NavigationMethod
    {
        Unspecified,
        Tab,
        Directional,
        Pointer
    }

    /// <summary>Avalonia's KeyEventArgs: a key pressed (KeyDown) or released (KeyUp) while an element has focus.</summary>
    public class KeyEventArgs : RoutedEventArgs
    {
        public KeyEventArgs()
        {
        }

        public KeyEventArgs(RoutedEvent routedEvent, object source, Key key, KeyModifiers modifiers)
            : base(routedEvent, source)
        {
            Key = key;
            KeyModifiers = modifiers;
        }

        public Key Key { get; set; }
        public KeyModifiers KeyModifiers { get; set; }
    }

    /// <summary>Avalonia's TextInputEventArgs: text typed while an element has focus.</summary>
    public class TextInputEventArgs : RoutedEventArgs
    {
        public TextInputEventArgs()
        {
        }

        public TextInputEventArgs(RoutedEvent routedEvent, object source, string text)
            : base(routedEvent, source)
        {
            Text = text;
        }

        public string Text { get; set; }
    }

    /// <summary>Avalonia's GotFocusEventArgs: how the element got focus.</summary>
    /// <summary>FocusChangingEventArgs: LosingFocus and GettingFocus, raised before focus moves. Cancel keeps focus
    /// where it is; setting NewFocusedElement sends it elsewhere.</summary>
    public class FocusChangingEventArgs : RoutedEventArgs
    {
        public FocusChangingEventArgs(RoutedEvent routedEvent, VisualElement oldFocusedElement, VisualElement newFocusedElement,
            NavigationMethod navigationMethod, KeyModifiers modifiers)
            : base(routedEvent)
        {
            OldFocusedElement = oldFocusedElement;
            NewFocusedElement = newFocusedElement;
            NavigationMethod = navigationMethod;
            KeyModifiers = modifiers;
        }

        public VisualElement OldFocusedElement { get; }
        public VisualElement NewFocusedElement { get; set; }
        public NavigationMethod NavigationMethod { get; }
        public KeyModifiers KeyModifiers { get; }
        public bool Cancel { get; set; }
    }

    public class GotFocusEventArgs : RoutedEventArgs
    {
        public GotFocusEventArgs()
        {
        }

        public GotFocusEventArgs(RoutedEvent routedEvent, object source, NavigationMethod navigationMethod, KeyModifiers modifiers)
            : base(routedEvent, source)
        {
            NavigationMethod = navigationMethod;
            KeyModifiers = modifiers;
        }

        public NavigationMethod NavigationMethod { get; set; }
        public KeyModifiers KeyModifiers { get; set; }
    }

    /// <summary>Avalonia's TappedEventArgs: a click (Tapped, DoubleTapped) or secondary click (RightTapped).</summary>
    /// <summary>HoldingState: where a press-and-hold gesture is.</summary>
    public enum HoldingState
    {
        /// <summary>The pointer stayed pressed, without moving away, past the hold time.</summary>
        Started,
        /// <summary>The held pointer was released.</summary>
        Completed,
        /// <summary>The held pointer moved away.</summary>
        Cancelled
    }

    /// <summary>HoldingRoutedEventArgs: the Holding event's (Gestures.HoldingEvent).</summary>
    public class HoldingRoutedEventArgs : RoutedEventArgs
    {
        public HoldingRoutedEventArgs(HoldingState holdingState, Vector2 position, PointerType pointerType)
            : base(VisualElement.HoldingEvent)
        {
            HoldingState = holdingState;
            Position = position;
            PointerType = pointerType;
        }

        public HoldingState HoldingState { get; }
        /// <summary>Where the pointer was pressed, in the tree's units.</summary>
        public Vector2 Position { get; }
        public PointerType PointerType { get; }
    }

    public class TappedEventArgs : RoutedEventArgs
    {
        readonly Vector2 _position;
        // Maps a tree point into an element's layout space (through scroll offsets and transforms).
        readonly System.Func<VisualElement, Vector2, Vector2> _toElement;

        public TappedEventArgs(RoutedEvent routedEvent, object source, Vector2 position, KeyModifiers modifiers)
            : this(routedEvent, source, position, modifiers, null)
        {
        }

        internal TappedEventArgs(RoutedEvent routedEvent, object source, Vector2 position, KeyModifiers modifiers,
            System.Func<VisualElement, Vector2, Vector2> toElement)
            : base(routedEvent, source)
        {
            _position = position;
            _toElement = toElement;
            KeyModifiers = modifiers;
        }

        public KeyModifiers KeyModifiers { get; }

        /// <summary>Where the pointer was, relative to relativeTo's top-left (in the tree's units when null).</summary>
        public Vector2 GetPosition(VisualElement relativeTo)
        {
            if (relativeTo == null)
                return _position;
            Vector2 point = _toElement == null ? _position : _toElement(relativeTo, _position);
            return point - relativeTo.Bounds.Position;
        }
    }

    /// <summary>Avalonia's PointerWheelEventArgs: the mouse wheel turned over an element; Delta.Y is in notches, up positive.</summary>
    public class PointerWheelEventArgs : PointerEventArgs
    {
        public PointerWheelEventArgs(RoutedEvent routedEvent, object source, Vector2 delta)
            : base(routedEvent, source)
        {
            Delta = delta;
        }

        public Vector2 Delta { get; }
    }
}
