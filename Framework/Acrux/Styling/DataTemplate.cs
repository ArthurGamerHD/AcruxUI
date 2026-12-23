using System;
using Acrux.Core;

namespace Acrux.Styling
{
    /// <summary>Avalonia's IDataTemplate: builds the visual for a data value.</summary>
    public interface IDataTemplate
    {
        VisualElement Build(object value);

        /// <summary>Whether the template is for <paramref name="data"/>: a <see cref="Control.DataTemplates"/> lookup
        /// takes the first template that matches. A template set directly (ContentTemplate, ItemTemplate) is used without
        /// asking.</summary>
        bool Match(object data);
    }

    public sealed partial class DataTemplate : IDataTemplate
    {
        readonly Func<object, VisualElement> _factory;
        readonly Func<object, bool> _match;

        /// <summary>A template for any value (it matches everything, as Avalonia's without a DataType).</summary>
        public DataTemplate(Func<object, VisualElement> factory)
        {
            if (factory == null)
                throw new ArgumentNullException(nameof(factory));
            _factory = factory;
        }

        /// <summary>A template for the values <paramref name="match"/> accepts (the generated views pass the x:DataType
        /// test).</summary>
        public DataTemplate(Func<object, VisualElement> factory, Func<object, bool> match)
            : this(factory)
        {
            _match = match;
        }

        public VisualElement Build(object value)
        {
            return _factory(value);
        }

        public bool Match(object data)
        {
            return _match == null || _match(data);
        }
    }

    public sealed partial class DataTemplate<TData> : IDataTemplate
    {
        readonly Func<TData, VisualElement> _factory;
        readonly Func<object, bool> _match;

        /// <summary>A template for values of TData. (From a client mod TData does not cross to the toolkit: such a
        /// template matches every value; pass <c>match</c> to test the type.)</summary>
        public DataTemplate(Func<TData, VisualElement> factory)
        {
            if (factory == null)
                throw new ArgumentNullException(nameof(factory));
            _factory = factory;
        }

        public DataTemplate(Func<TData, VisualElement> factory, Func<object, bool> match)
            : this(factory)
        {
            _match = match;
        }

        public bool Match(object data)
        {
            return _match != null ? _match(data) : data is TData;
        }

        public VisualElement Build(TData value)
        {
            return _factory(value);
        }

        VisualElement IDataTemplate.Build(object value)
        {
            return Build((TData)value);
        }
    }
}
