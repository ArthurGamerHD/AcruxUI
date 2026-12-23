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
    public class TappedEventArgs : RoutedEventArgs
    {
        readonly Vector2 _position;

        public TappedEventArgs(RoutedEvent routedEvent, object source, Vector2 position, KeyModifiers modifiers)
            : base(routedEvent, source)
        {
            _position = position;
            KeyModifiers = modifiers;
        }

        public KeyModifiers KeyModifiers { get; }

        /// <summary>Where the pointer was, relative to relativeTo's top-left (in the tree's units when null).</summary>
        public Vector2 GetPosition(VisualElement relativeTo)
        {
            return relativeTo == null ? _position : _position - relativeTo.Bounds.Position;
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
