using System;
using System.Collections;
using System.Collections.Generic;
using Acrux.Styling;

namespace Acrux.Controls
{
    // ItemsSource for Menu, ContextMenu and MenuItem (Avalonia's ItemsControl members): each item becomes a MenuItem
    // (an item that is one already is used as is) whose Header and DataContext are the item, shown through
    // ItemTemplate. The items follow a collection that reports its changes.
    internal sealed class MenuItemsSource
    {
        readonly IList<MenuItem> _items;
        readonly Func<IEnumerable> _source;
        readonly Func<IDataTemplate> _template;
        Adk.Mvvm.INotifyCollectionChanged _observed;
        bool _generated;

        public MenuItemsSource(IList<MenuItem> items, Func<IEnumerable> source, Func<IDataTemplate> template)
        {
            _items = items;
            _source = source;
            _template = template;
        }

        public void Refresh()
        {
            IEnumerable source = _source();
            var observable = source as Adk.Mvvm.INotifyCollectionChanged;
            if (!ReferenceEquals(observable, _observed))
            {
                if (_observed != null)
                    _observed.CollectionChanged -= OnCollectionChanged;
                _observed = observable;
                if (_observed != null)
                    _observed.CollectionChanged += OnCollectionChanged;
            }
            // Without a source the items are the ones added directly: left alone unless generated.
            if (source == null && !_generated)
                return;
            _items.Clear();
            _generated = source != null;
            if (source == null)
                return;
            IDataTemplate template = _template();
            foreach (object item in source)
            {
                var menuItem = item as MenuItem;
                if (menuItem == null)
                {
                    menuItem = new MenuItem { DataContext = item, Header = item };
                    if (template != null)
                        menuItem.HeaderTemplate = template;
                }
                _items.Add(menuItem);
            }
        }

        void OnCollectionChanged(object sender, Adk.Mvvm.NotifyCollectionChangedEventArgs args)
        {
            Refresh();
        }
    }
}
