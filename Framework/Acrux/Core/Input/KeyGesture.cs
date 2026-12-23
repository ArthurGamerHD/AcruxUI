using System;
using System.Text;

namespace Acrux.Core.Input
{
    /// <summary>Avalonia's KeyGesture: a key with modifiers, written "Ctrl+Shift+S".</summary>
    public sealed class KeyGesture : IEquatable<KeyGesture>
    {
        public KeyGesture(Key key, KeyModifiers modifiers = KeyModifiers.None)
        {
            Key = key;
            KeyModifiers = modifiers;
        }

        public Key Key { get; }
        public KeyModifiers KeyModifiers { get; }

        /// <summary>Parses "Ctrl+S", "Shift+Alt+F4" and the like (Control and Ctrl both name Control).</summary>
        public static KeyGesture Parse(string gesture)
        {
            if (string.IsNullOrWhiteSpace(gesture))
                throw new FormatException("A key gesture needs a key.");
            string[] parts = gesture.Split('+');
            KeyModifiers modifiers = KeyModifiers.None;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                string part = parts[i].Trim();
                if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || part.Equals("Control", StringComparison.OrdinalIgnoreCase))
                    modifiers |= KeyModifiers.Control;
                else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase))
                    modifiers |= KeyModifiers.Shift;
                else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase))
                    modifiers |= KeyModifiers.Alt;
                else
                    throw new FormatException("Unknown modifier '" + part + "' in key gesture '" + gesture + "'.");
            }
            string keyName = parts[parts.Length - 1].Trim();
            Key key;
            if (!Enum.TryParse(keyName, true, out key))
                throw new FormatException("Unknown key '" + keyName + "' in key gesture '" + gesture + "'.");
            return new KeyGesture(key, modifiers);
        }

        /// <summary>Whether the key with these modifiers is this gesture.</summary>
        public bool Matches(Key key, KeyModifiers modifiers)
        {
            return key == Key && modifiers == KeyModifiers;
        }

        public override string ToString()
        {
            var text = new StringBuilder();
            if ((KeyModifiers & KeyModifiers.Control) != 0) text.Append("Ctrl+");
            if ((KeyModifiers & KeyModifiers.Shift) != 0) text.Append("Shift+");
            if ((KeyModifiers & KeyModifiers.Alt) != 0) text.Append("Alt+");
            return text.Append(Key).ToString();
        }

        public bool Equals(KeyGesture other)
        {
            return other != null && other.Key == Key && other.KeyModifiers == KeyModifiers;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as KeyGesture);
        }

        public override int GetHashCode()
        {
            return ((int)Key * 397) ^ (int)KeyModifiers;
        }
    }
}
