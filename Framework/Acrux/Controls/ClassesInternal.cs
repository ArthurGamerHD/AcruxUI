using System;
using System.Collections.Generic;
using Acrux.Core;

namespace Acrux.Controls
{
    /// <summary>
    /// A control's style classes (Avalonia's Classes): the names its styles select with ".name". As in Avalonia,
    /// Contains also answers for the pseudo-classes the control sets itself (":pointerover", ":pressed", ...), which
    /// code cannot add or remove.
    /// Named ClassesInternal in C# so that, in XAML, "Classes" names Avalonia's type for Rider's IntelliSense
    /// (Classes.name="{Binding Flag}"); on the bridge it is still Acrux.Controls.Classes, as released clients know it.
    /// </summary>
    [BridgeName("Acrux.Controls.Classes")]
    public sealed class ClassesInternal
    {
        readonly Control _owner;

        internal ClassesInternal(Control owner)
        {
            _owner = owner;
        }

        public int Count => Names().Count;

        public string this[int index] => Names()[index];

        public void Add(string name) => _owner.SetStyleClass(Check(name), true);

        public void AddRange(IEnumerable<string> names)
        {
            foreach (string name in names)
                Add(name);
        }

        public bool Remove(string name)
        {
            bool had = Contains(Check(name));
            _owner.SetStyleClass(name, false);
            return had;
        }

        /// <summary>Adds the class when value is true and removes it otherwise.</summary>
        public void Set(string name, bool value) => _owner.SetStyleClass(Check(name), value);

        public bool Contains(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return false;
            name = name.Trim();
            if (name.StartsWith(":", StringComparison.Ordinal))
                return _owner.HasPseudoClass(name);
            foreach (string part in Names())
                if (string.Equals(part, name, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public void Clear() => _owner.StyleClass = null;

        public override string ToString() => string.Join(" ", Names());

        List<string> Names()
        {
            var names = new List<string>();
            foreach (string part in (_owner.StyleClass ?? string.Empty).Split(' '))
                if (part.Length > 0 && part != "default")
                    names.Add(part);
            return names;
        }

        static string Check(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("A style class needs a name.", nameof(name));
            if (name.Trim().StartsWith(":", StringComparison.Ordinal))
                throw new ArgumentException("Pseudo-classes are set by the control itself: '" + name + "'.", nameof(name));
            return name.Trim();
        }
    }
}
