using System;
using Acrux.Core;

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
    }
}
