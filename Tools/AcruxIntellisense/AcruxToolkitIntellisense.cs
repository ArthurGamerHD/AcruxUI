// Design time only, the toolkit itself only (AcruxIntellisense.props): the counterpart of AcruxClientDesign.AcruxDesign.cs
// for the toolkit's own views (Dialogs/*.xaml), whose Acrux types are the Framework's own classes rather than ClientApi
// wrappers. It completes them (partial there for this file alone) with what Rider's XAML engine needs to accept markup
// the view generator and the style parser handle themselves. Rider puts child elements only into a property marked
// [Content] or into a collection; the members below mirror where Acrux puts them. Rider design-time builds only (named
// DesignTime*): never part of a real build, and the mirror generator drops this file, so the client API never sees it.
// Not named *.AcruxDesign.cs: that would make these Framework types design types to ADK's design rule (ADKDES002); the
// copy lives under obj/, which MDK never packs.
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using Avalonia.Metadata;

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
        [EditorBrowsable(EditorBrowsableState.Never)]
        public void Add(StyleInclude include) { }

        [EditorBrowsable(EditorBrowsableState.Never)]
        public void Add(Style style) { }

        IEnumerator IEnumerable.GetEnumerator() { return null; }
    }

    // A style holds setters and nested styles ("^:pointerover").
    public sealed partial class Style
    {
        // An element needs a parameterless constructor; the generator and the style parser build it themselves.
        [EditorBrowsable(EditorBrowsableState.Never)]
        public Style() : this("*") { }

        [Content, EditorBrowsable(EditorBrowsableState.Never)]
        public List<object> DesignTimeChildren { get { return null; } }
    }

    // <Setter Property="Template"><ControlTemplate>...</ControlTemplate></Setter>: the child is the value.
    public sealed partial class Setter
    {
        [EditorBrowsable(EditorBrowsableState.Never)]
        public Setter() : this("DesignTime", string.Empty) { }

        [Content, EditorBrowsable(EditorBrowsableState.Never)]
        public object DesignTimeValue { get { return null; } set { } }
    }

    // Templates: one root element.
    public sealed partial class ControlTemplate
    {
        [EditorBrowsable(EditorBrowsableState.Never)]
        public ControlTemplate() : this(_ => null) { }

        [Content, EditorBrowsable(EditorBrowsableState.Never)]
        public Acrux.Core.VisualElement DesignTimeContent { get { return null; } set { } }
    }

    public sealed partial class ControlTemplate<TControl>
    {
        [EditorBrowsable(EditorBrowsableState.Never)]
        public ControlTemplate() : this(_ => null) { }

        [Content, EditorBrowsable(EditorBrowsableState.Never)]
        public Acrux.Core.VisualElement DesignTimeContent { get { return null; } set { } }
    }

    public sealed partial class DataTemplate
    {
        [EditorBrowsable(EditorBrowsableState.Never)]
        public DataTemplate() : this(_ => null) { }

        [Content, EditorBrowsable(EditorBrowsableState.Never)]
        public Acrux.Core.VisualElement DesignTimeContent { get { return null; } set { } }
    }

    public sealed partial class DataTemplate<TData>
    {
        [EditorBrowsable(EditorBrowsableState.Never)]
        public DataTemplate() : this(_ => null) { }

        [Content, EditorBrowsable(EditorBrowsableState.Never)]
        public Acrux.Core.VisualElement DesignTimeContent { get { return null; } set { } }
    }

    // <ItemsPanelTemplate><StackPanel /></ItemsPanelTemplate>
    public sealed partial class ItemsPanelTemplate
    {
        [EditorBrowsable(EditorBrowsableState.Never)]
        public ItemsPanelTemplate() : this(() => null) { }

        [Content, EditorBrowsable(EditorBrowsableState.Never)]
        public Acrux.Layout.Panel DesignTimeContent { get { return null; } set { } }
    }
}
