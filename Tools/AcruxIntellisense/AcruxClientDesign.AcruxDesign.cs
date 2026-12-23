// Design time only, client mods only (AcruxIntellisense.props): completes the generated ClientApi wrappers (partial
// classes) with what Rider's XAML engine needs to accept markup the view generator and the style parser handle
// themselves. Rider puts child elements only into a property marked [Content] or into a collection; the members below
// mirror where Acrux puts them. Rider design-time builds only (named DesignTime*): never part of a real build.
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using Avalonia.Metadata;

namespace Acrux.Core.PropertySystem
{
    // Rider takes a static "XProperty" field as the descriptor of property X when its type derives from AvaloniaProperty.
    public sealed partial class StyledProperty<T> : Avalonia.AvaloniaProperty
    {
    }
}

namespace Acrux.Core
{
    // Any visual element takes children (the generator emits AddChild; Menu/ContextMenu/MenuItem add to Items).
    public abstract partial class VisualElement
    {
        [Content, EditorBrowsable(EditorBrowsableState.Never)]
        public List<VisualElement> DesignTimeChildren { get { return null; } }
    }
}

namespace Acrux.Styling
{
    // <Control.Styles> takes StyleInclude and Style children.
    public sealed partial class StyleSheet : IEnumerable
    {
        public void Add(StyleInclude include) { }
        public void Add(Style style) { }
        IEnumerator IEnumerable.GetEnumerator() { return null; }
    }

    // <Control.DataTemplates> takes DataTemplate elements and IDataTemplate objects (a [GeneratedViewLocator], ...);
    // Add(IDataTemplate) is the wrapper's own.
    public sealed partial class DataTemplates : IEnumerable
    {
        IEnumerator IEnumerable.GetEnumerator() { return null; }
    }

    // A style holds setters and nested styles ("^:pointerover").
    public sealed partial class Style
    {
        // An element needs a parameterless constructor; the generator and the style parser build it themselves.
        public Style() : base(global::Acrux.Toolkit.Deferred.Value) { }

        [Content, EditorBrowsable(EditorBrowsableState.Never)]
        public List<object> DesignTimeChildren { get { return null; } }
    }

    // <Setter Property="Template"><ControlTemplate>...</ControlTemplate></Setter>: the child is the value.
    public sealed partial class Setter
    {
        // An element needs a parameterless constructor; the generator and the style parser build it themselves.
        public Setter() : base(global::Acrux.Toolkit.Deferred.Value) { }

        [Content, EditorBrowsable(EditorBrowsableState.Never)]
        public object DesignTimeValue { get { return null; } set { } }
    }

    // Templates: one root element.
    public sealed partial class ControlTemplate
    {
        // An element needs a parameterless constructor; the generator and the style parser build it themselves.
        public ControlTemplate() : base(global::Acrux.Toolkit.Deferred.Value) { }

        [Content, EditorBrowsable(EditorBrowsableState.Never)]
        public Acrux.Core.VisualElement DesignTimeContent { get { return null; } set { } }
    }

    public sealed partial class ControlTemplate<TControl>
    {
        // An element needs a parameterless constructor; the generator and the style parser build it themselves.
        public ControlTemplate() : base(global::Acrux.Toolkit.Deferred.Value) { }

        [Content, EditorBrowsable(EditorBrowsableState.Never)]
        public Acrux.Core.VisualElement DesignTimeContent { get { return null; } set { } }
    }

    public sealed partial class DataTemplate
    {
        // An element needs a parameterless constructor; the generator and the style parser build it themselves.
        public DataTemplate() : base(global::Acrux.Toolkit.Deferred.Value) { }

        [Content, EditorBrowsable(EditorBrowsableState.Never)]
        public Acrux.Core.VisualElement DesignTimeContent { get { return null; } set { } }
    }

    public sealed partial class DataTemplate<TData>
    {
        // An element needs a parameterless constructor; the generator and the style parser build it themselves.
        public DataTemplate() : base(global::Acrux.Toolkit.Deferred.Value) { }

        [Content, EditorBrowsable(EditorBrowsableState.Never)]
        public Acrux.Core.VisualElement DesignTimeContent { get { return null; } set { } }
    }

    // <ItemsPanelTemplate><StackPanel /></ItemsPanelTemplate>
    public sealed partial class ItemsPanelTemplate
    {
        // An element needs a parameterless constructor; the generator and the style parser build it themselves.
        public ItemsPanelTemplate() : base(global::Acrux.Toolkit.Deferred.Value) { }

        [Content, EditorBrowsable(EditorBrowsableState.Never)]
        public Acrux.Layout.Panel DesignTimeContent { get { return null; } set { } }
    }
}
