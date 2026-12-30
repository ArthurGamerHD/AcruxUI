using System.Collections.Generic;
using System.Text;
using Acrux.Controls.Documents;
using Acrux.Core;
using Acrux.Core.Input;

namespace Acrux.Controls
{
    // Avalonia's access keys: "_File" shows "File", with the F underlined while Alt is held, and Alt+F acts on it; "__" shows one '_'.
    // In an open menu the key alone picks an item.
    internal static class AccessKey
    {
        // The line under a key: text draws it only while RenderContext.ShowAccessKeys.
        internal static readonly TextDecoration Line = new TextDecoration { Location = TextDecorationLocation.Underline };

        // The text without its marker; key is '\0' (and inlines null) when it has none.
        internal static string Parse(string content, out char key, out InlineCollection inlines)
        {
            key = '\0';
            inlines = null;
            if (content == null || content.IndexOf('_') < 0)
                return content;
            var before = new StringBuilder();
            var after = new StringBuilder();
            for (int i = 0; i < content.Length; i++)
            {
                char c = content[i];
                StringBuilder into = key == '\0' ? before : after;
                if (c == '_' && i + 1 < content.Length)
                {
                    char next = content[++i];
                    if (next == '_' || key != '\0')
                        into.Append(next);
                    else
                        key = next;
                    continue;
                }
                into.Append(c);
            }
            if (key == '\0')
                return before.ToString();
            inlines = new InlineCollection();
            if (before.Length > 0)
                inlines.Add(new Run(before.ToString()));
            var underline = new Span { TextDecorations = new TextDecorationCollection { Line } };
            underline.Inlines.Add(new Run(key.ToString()));
            inlines.Add(underline);
            if (after.Length > 0)
                inlines.Add(new Run(after.ToString()));
            return before.ToString() + key + after;
        }

        // Acts on the key's owner; false leaves the key to the focused control.
        internal static bool Handle(VisualElement root, IOverlayProvider overlay, Key pressed, KeyModifiers modifiers)
        {
            // Key.A to Key.Z and Key.D0 to Key.D9 have their character's code.
            bool typed = pressed >= Key.A && pressed <= Key.Z || pressed >= Key.D0 && pressed <= Key.D9;
            if (!typed || modifiers != KeyModifiers.None && modifiers != KeyModifiers.Alt)
                return false;
            char key = (char)pressed;
            var menu = overlay as Menu;
            var contextMenu = overlay as ContextMenu;
            if (menu != null || contextMenu != null)
            {
                IList<MenuItem> open = contextMenu != null ? contextMenu.Items : menu.OpenPath[menu.OpenPath.Count - 1].Items;
                if (Pick(open, key))
                    return true;
                return menu != null && modifiers == KeyModifiers.Alt && Pick(menu.Items, key);
            }
            return overlay == null && modifiers == KeyModifiers.Alt && Search(root, key);
        }

        static bool Pick(IList<MenuItem> items, char key)
        {
            for (int i = 0; i < items.Count; i++)
            {
                MenuItem item = items[i];
                if (!item.Visible || !item.IsEffectivelyEnabled || !Matches(item.HeaderAccessKey, key))
                    continue;
                item.PressAccessKey();
                return true;
            }
            return false;
        }

        static bool Search(VisualElement element, char key)
        {
            if (!element.Visible || !element.IsEffectivelyEnabled)
                return false;
            var window = element as Window;
            if (window != null)
            {
                // The windows over this one first, as for overlays.
                IReadOnlyList<Window> owned = window.OwnedWindows;
                for (int i = owned.Count - 1; i >= 0; i--)
                    if (owned[i].WindowState != WindowState.Minimized && Search(owned[i], key))
                        return true;
            }
            var menu = element as Menu;
            if (menu != null)
                return Pick(menu.Items, key);
            var presenter = element as ContentPresenter;
            if (presenter != null && Matches(presenter.ContentAccessKey, key) && PressOwner(presenter))
                return true;
            IReadOnlyList<VisualElement> children = element.VisualChildren;
            for (int i = 0; i < children.Count; i++)
                if (Search(children[i], key))
                    return true;
            return false;
        }

        static bool PressOwner(VisualElement presenter)
        {
            for (VisualElement current = presenter.Parent; current != null; current = current.Parent)
            {
                var button = current as Button;
                if (button == null)
                    continue;
                button.PressAccessKey();
                return true;
            }
            return false;
        }

        static bool Matches(char accessKey, char key)
        {
            return accessKey != '\0' && char.ToUpperInvariant(accessKey) == key;
        }
    }
}
