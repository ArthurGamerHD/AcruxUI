using System;
using System.Collections.Generic;

namespace Acrux.Controls
{
    // Avalonia's text search on a SelectingItemsControl: typed characters gather into a prefix (for a second after the
    // last one), and the first item whose text starts with it is selected.
    internal sealed class TextSearchState
    {
        static readonly TimeSpan Window = TimeSpan.FromSeconds(1);

        string _text = string.Empty;
        DateTime _last;

        // The index of the item the typed characters pick, or -1 (nothing typed, or no item matches).
        public int Find(IEnumerable<char> typed, int count, Func<int, string> textAt)
        {
            bool any = false;
            DateTime now = DateTime.UtcNow;
            foreach (char character in typed)
            {
                if (char.IsControl(character) || (_text.Length == 0 && char.IsWhiteSpace(character)))
                    continue;
                if (now - _last > Window)
                    _text = string.Empty;
                _text += character;
                _last = now;
                any = true;
            }
            if (!any)
                return -1;
            for (int i = 0; i < count; i++)
            {
                string text = textAt(i);
                if (text != null && text.StartsWith(_text, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }
    }
}
