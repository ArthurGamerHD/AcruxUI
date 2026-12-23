using System;
using System.Collections.Generic;
using Acrux.Interactivity;

namespace Acrux.Controls
{
    /// <summary>Avalonia's SelectionMode: how many items can be selected, and how clicks change the selection.</summary>
    [Flags]
    public enum SelectionMode
    {
        /// <summary>One item at a time.</summary>
        Single = 0,
        /// <summary>Several: Ctrl+click toggles an item, Shift+click selects a range.</summary>
        Multiple = 1,
        /// <summary>A click toggles the item.</summary>
        Toggle = 2,
        /// <summary>The selection is never empty while there are items.</summary>
        AlwaysSelected = 4
    }

    /// <summary>Avalonia's SelectionChangedEventArgs: the items a selection change removed and added.</summary>
    public class SelectionChangedEventArgs : RoutedEventArgs
    {
        public SelectionChangedEventArgs(RoutedEvent routedEvent, IList<object> removedItems, IList<object> addedItems)
            : base(routedEvent, null)
        {
            RemovedItems = removedItems ?? new object[0];
            AddedItems = addedItems ?? new object[0];
        }

        public IList<object> AddedItems { get; }
        public IList<object> RemovedItems { get; }
    }
}
