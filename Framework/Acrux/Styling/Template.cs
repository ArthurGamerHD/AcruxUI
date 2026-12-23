using System;
using Acrux.Core;
using Acrux.Markup;

namespace Acrux.Styling
{
    /// <summary>Template: markup's &lt;Template&gt; (Avalonia's), a fresh control built each time it is asked for
    /// (GridSplitter.PreviewContent).</summary>
    public sealed class Template : ITemplate<VisualElement>
    {
        readonly Func<VisualElement> _factory;

        public Template(Func<VisualElement> factory)
        {
            if (factory == null)
                throw new ArgumentNullException(nameof(factory));
            _factory = factory;
        }

        public VisualElement Build()
        {
            return _factory();
        }

        // A style setter's <Template>: its one root, built afresh each time.
        internal static Template Parse(string xml, XamlNamespaceScope namespaces)
        {
            UiXmlLoader.Node wrapper = UiXmlLoader.ParseNode(xml, namespaces);
            if (wrapper.Name != "Template" || wrapper.Attributes.Count != 0 || wrapper.Children.Count != 1)
                throw new FormatException("Template requires exactly one control root.");
            UiXmlLoader.Node root = wrapper.Children[0];
            return new Template(() =>
            {
                var built = new UiXmlLoader(ControlTemplate.TemplateTypes).Build(root, null, null) as VisualElement;
                if (built == null)
                    throw new InvalidOperationException("Template must build a control.");
                return built;
            });
        }
    }
}
