using System;
using System.Collections;
using System.Collections.Generic;
using Acrux.Core;

namespace Acrux.Styling
{
    /// <summary>
    /// Avalonia's DataTemplates: the templates a control offers its descendants. A content or item without a template of
    /// its own takes the first that matches it, searching from itself up through its ancestors.
    /// </summary>
    public sealed class DataTemplates : IEnumerable<IDataTemplate>
    {
        readonly List<IDataTemplate> _items = new List<IDataTemplate>();

        public int Count => _items.Count;

        public IDataTemplate this[int index]
        {
            get { return _items[index]; }
            set
            {
                if (value == null)
                    throw new ArgumentNullException(nameof(value));
                _items[index] = value;
            }
        }

        public void Add(IDataTemplate template)
        {
            if (template == null)
                throw new ArgumentNullException(nameof(template));
            _items.Add(template);
        }

        public void Insert(int index, IDataTemplate template)
        {
            if (template == null)
                throw new ArgumentNullException(nameof(template));
            _items.Insert(index, template);
        }

        public bool Remove(IDataTemplate template) => _items.Remove(template);
        public void RemoveAt(int index) => _items.RemoveAt(index);
        public void Clear() => _items.Clear();
        public bool Contains(IDataTemplate template) => _items.Contains(template);
        public int IndexOf(IDataTemplate template) => _items.IndexOf(template);

        public IEnumerator<IDataTemplate> GetEnumerator() => _items.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();

        internal IDataTemplate FindMatch(object data)
        {
            for (int i = 0; i < _items.Count; i++)
                if (_items[i].Match(data))
                    return _items[i];
            return null;
        }
    }

    /// <summary>Avalonia's DataTemplateExtensions.</summary>
    public static class DataTemplateExtensions
    {
        /// <summary>
        /// The template for <paramref name="data"/>: <paramref name="primary"/> when it matches, else the first matching
        /// one in the <see cref="Control.DataTemplates"/> of the control and its ancestors (through popups to their
        /// owners), nearest first. Null when none matches.
        /// </summary>
        public static IDataTemplate FindDataTemplate(this Control control, object data, IDataTemplate primary = null)
        {
            if (primary != null && primary.Match(data))
                return primary;
            for (VisualElement element = control as VisualElement; element != null;
                 element = element.Parent ?? element.OverlayOwner ?? (element as Acrux.Controls.Window)?.Owner)
            {
                DataTemplates templates = element.DataTemplatesOrNull;
                IDataTemplate found = templates == null ? null : templates.FindMatch(data);
                if (found != null)
                    return found;
            }
            return null;
        }

        // The visual shown for a content value: the value itself when it is a visual, else the template's (explicit,
        // else found), else its text. Built visuals take the value as their DataContext.
        internal static VisualElement BuildContent(Control anchor, object content, IDataTemplate template, out IDataTemplate used)
        {
            used = null;
            if (content == null)
                return null;
            var visual = content as VisualElement;
            if (visual != null)
                return visual;
            used = template ?? anchor.FindDataTemplate(content);
            VisualElement built = used == null ? null : used.Build(content);
            if (built == null)
                return new Acrux.Controls.TextBlock { Text = content.ToString() };
            if (built.DataContext == null)
                built.DataContext = content;
            return built;
        }
    }
}
