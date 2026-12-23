using System;
using System.Collections.Generic;
using Acrux.Core;
using Acrux.Interactivity;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Layout;
using Acrux.Rendering;
using Acrux.Styling;
using Acrux.Core.Input;
using VRageMath;

namespace Acrux.Controls
{
    /// <summary>An items control with a selection (one item, or several per <see cref="SelectionMode"/>).</summary>
    public sealed class ListBox : ItemsControl
    {
        static ListBox() { }

        // The selected items in selection order; the first is SelectedItem.
        readonly List<object> _selected = new List<object>();
        SelectedItemsList _selectedItems;
        // Shift+click selects from here; set by the last click.
        object _anchor;

        public static readonly StyledProperty<SelectionMode> SelectionModeProperty =
            StyledProperty.Register<ListBox, SelectionMode>(nameof(SelectionMode), SelectionMode.Single);
        public static readonly StyledProperty<bool> WrapSelectionProperty =
            StyledProperty.Register<ListBox, bool>(nameof(WrapSelection), false);
        public static readonly StyledProperty<bool> AutoScrollToSelectedItemProperty =
            StyledProperty.Register<ListBox, bool>(nameof(AutoScrollToSelectedItem), true);
        public static readonly RoutedEvent<SelectionChangedEventArgs> SelectionChangedEvent =
            RoutedEvent.Register<ListBox, SelectionChangedEventArgs>(nameof(SelectionChanged), RoutingStrategies.Bubble);

        public new static readonly StyledProperty<BackgroundBrush> BackgroundProperty =


            TemplatedControl.BackgroundProperty.AddOwner<ListBox>(new SolidColorBrush(Color.Transparent), UiInvalidation.Render);
        public new static readonly StyledProperty<Color> BorderBrushProperty =
            StyledProperty.Alias(TemplatedControl.BorderBrushProperty.AddOwner<ListBox>(Color.Transparent, UiInvalidation.Render), "Border");
        internal static readonly StyledProperty<Color> BorderProperty = BorderBrushProperty;
        public new static readonly StyledProperty<Vector4> BorderThicknessProperty =

            TemplatedControl.BorderThicknessProperty.AddOwner<ListBox>(new Vector4(0f), UiInvalidation.Measure);
        internal static readonly StyledProperty<BackgroundBrush> ItemBackgroundProperty =
            StyledProperty.Register<ListBox, BackgroundBrush>(
                nameof(ItemBackground), new SolidColorBrush(Color.Transparent));
        internal static readonly StyledProperty<BackgroundBrush> SelectedItemBackgroundProperty =
            StyledProperty.Register<ListBox, BackgroundBrush>(
                nameof(SelectedItemBackground), new SolidColorBrush(new Color(80, 160, 255, 180)));
        internal static readonly StyledProperty<Color> ItemBorderProperty =
            StyledProperty.Register<ListBox, Color>(
                nameof(ItemBorder), Color.Transparent);
        internal static readonly StyledProperty<Vector4> ItemBorderThicknessProperty =
            StyledProperty.Register<ListBox, Vector4>(nameof(ItemBorderThickness), new Vector4(0f), UiInvalidation.Measure);
        internal static readonly StyledProperty<Vector4> ItemPaddingProperty =
            StyledProperty.Register<ListBox, Vector4>(
                nameof(ItemPadding), new Vector4(8f, 4f, 8f, 4f), UiInvalidation.Measure);



        internal Color BorderColor
        {
            get { return BorderBrush; }
            set { BorderBrush = value; }
        }


        internal BackgroundBrush ItemBackground
        {
            get { return GetValue(ItemBackgroundProperty); }
            set { SetValue(ItemBackgroundProperty, value); }
        }

        internal BackgroundBrush SelectedItemBackground
        {
            get { return GetValue(SelectedItemBackgroundProperty); }
            set { SetValue(SelectedItemBackgroundProperty, value); }
        }

        internal Color ItemBorder
        {
            get { return GetValue(ItemBorderProperty); }
            set { SetValue(ItemBorderProperty, value); }
        }

        internal Vector4 ItemBorderThickness
        {
            get { return GetValue(ItemBorderThicknessProperty); }
            set { SetValue(ItemBorderThicknessProperty, Vector4.Max(value, Vector4.Zero)); }
        }

        internal Vector4 ItemPadding
        {
            get { return GetValue(ItemPaddingProperty); }
            set { SetValue(ItemPaddingProperty, value); }
        }

        public static readonly StyledProperty<object> SelectedValueProperty =
            StyledProperty.Register<ListBox, object>(nameof(SelectedValue), null);
        public static readonly StyledProperty<bool> IsTextSearchEnabledProperty =
            StyledProperty.Register<ListBox, bool>(nameof(IsTextSearchEnabled), false);
        bool _syncingValue;
        readonly TextSearchState _textSearch = new TextSearchState();

        /// <summary>Typing selects the first item whose text starts with what was typed (false by default, as Avalonia).</summary>
        public bool IsTextSearchEnabled
        {
            get { return GetValue(IsTextSearchEnabledProperty); }
            set { SetValue(IsTextSearchEnabledProperty, value); }
        }

        // From a focused item: the typed characters, for text search. True when they selected an item.
        internal bool SearchText(IEnumerable<char> typed)
        {
            if (!IsTextSearchEnabled || ItemCount == 0)
                return false;
            int found = _textSearch.Find(typed, ItemCount, i =>
            {
                object item = GetItemAt(i);
                return item == null ? null : item.ToString();
            });
            if (found < 0)
                return false;
            SelectIndex(found, true);
            VisualElement container = GetContainerAt(found);
            if (container != null)
                container.Focus();
            return true;
        }

        /// <summary>SelectingItemsControl.SelectedValue: the selected item (Acrux has no SelectedValueBinding yet);
        /// setting it selects the item equal to it.</summary>
        public object SelectedValue
        {
            get { return GetValue(SelectedValueProperty); }
            set { SetValue(SelectedValueProperty, value); }
        }

        void SyncSelectedValue()
        {
            _syncingValue = true;
            try { SetValue(SelectedValueProperty, SelectedItem); }
            finally { _syncingValue = false; }
        }

        /// <summary>The selected item (the first selected, when several are).</summary>
        public object SelectedItem
        {
            get { return _selected.Count > 0 ? _selected[0] : null; }
            set { Select(value, false); }
        }

        public int SelectedIndex
        {
            get { return IndexOfItem(SelectedItem); }
            set { SelectIndex(value, false); }
        }

        /// <summary>Every selected item; adding or removing items here selects or deselects them.</summary>
        public IList<object> SelectedItems
        {
            get { return _selectedItems ?? (_selectedItems = new SelectedItemsList(this)); }
        }

        public SelectionMode SelectionMode
        {
            get { return GetValue(SelectionModeProperty); }
            set { SetValue(SelectionModeProperty, value); }
        }

        /// <summary>Whether the arrow keys go round from the last item to the first, and back.</summary>
        public bool WrapSelection
        {
            get { return GetValue(WrapSelectionProperty); }
            set { SetValue(WrapSelectionProperty, value); }
        }

        /// <summary>Whether a scroll viewer around the list scrolls a newly selected item into view.</summary>
        public bool AutoScrollToSelectedItem
        {
            get { return GetValue(AutoScrollToSelectedItemProperty); }
            set { SetValue(AutoScrollToSelectedItemProperty, value); }
        }

        /// <summary>The selection changed (by the user or by code): which items left it and which joined.</summary>
        public event Action<object, SelectionChangedEventArgs> SelectionChanged;

        /// <summary>The callback released as SelectionChanged: the user picked another item (not raised for code).</summary>
        [LegacyBridge("SelectionChanged")]
        internal Action<object> SelectionChangedCallback { get; set; }

        internal void SelectIndex(int index, bool notify = false)
        {
            Select(index >= 0 && index < ItemCount ? GetItemAt(index) : null, notify);
        }

        internal void Select(object item, bool notify = false)
        {
            if (item != null && IndexOfItem(item) < 0)
                return;
            ChangeSelection(item == null ? new List<object>() : new List<object> { item }, notify);
        }

        bool Has(SelectionMode flag)
        {
            return (SelectionMode & flag) == flag;
        }

        // Every selection change ends here: AlwaysSelected keeps one item, Single keeps the first; then the containers,
        // SelectedItems, the event (and the old callback, for the user's picks) and the scroll follow.
        void ChangeSelection(List<object> next, bool byUser)
        {
            var distinct = new List<object>();
            foreach (object item in next)
            {
                if (item != null && IndexOfItem(item) >= 0 && !distinct.Exists(d => Same(d, item)))
                    distinct.Add(item);
            }
            if (!Has(SelectionMode.Multiple) && distinct.Count > 1)
                distinct.RemoveRange(1, distinct.Count - 1);
            if (distinct.Count == 0 && Has(SelectionMode.AlwaysSelected) && ItemCount > 0)
                distinct.Add(_selected.Count > 0 && IndexOfItem(_selected[0]) >= 0 ? _selected[0] : GetItemAt(0));

            var removed = _selected.FindAll(old => !distinct.Exists(d => Same(d, old)));
            var added = distinct.FindAll(item => !_selected.Exists(old => Same(old, item)));
            object previous = SelectedItem;
            bool reordered = removed.Count == 0 && added.Count == 0 && distinct.Count > 0 && !Same(previous, distinct[0]);
            if (removed.Count == 0 && added.Count == 0 && !reordered)
                return;
            _selected.Clear();
            _selected.AddRange(distinct);
            SynchronizeSelection();
            SyncSelectedItems();
            SyncSelectedValue();
            if (removed.Count > 0 || added.Count > 0)
            {
                var e = new SelectionChangedEventArgs(SelectionChangedEvent, removed, added) { Source = this };
                Action<object, SelectionChangedEventArgs> handler = SelectionChanged;
                if (handler != null)
                    handler(this, e);
                SelectionChangedEvent.RaiseClassHandlers(this, e);
            }
            if (byUser && SelectionChangedCallback != null && !Same(previous, SelectedItem))
                SelectionChangedCallback(SelectedItem);
            if (added.Count > 0 && AutoScrollToSelectedItem)
                ScrollIntoView(added[added.Count - 1]);
        }

        static bool Same(object a, object b)
        {
            return ReferenceEquals(a, b) || Equals(a, b);
        }

        void SyncSelectedItems()
        {
            if (_selectedItems == null)
                return;
            _selectedItems.Reset(_selected);
        }

        void OnSelectedItemsEdited()
        {
            ChangeSelection(_selectedItems.Snapshot(), false);
            // The list may hold items the selection refused (not in the list, or past Single): show what is selected.
            SyncSelectedItems();
        }

        /// <summary>ListBox.Scroll: the scroll viewer the list scrolls in (the nearest one around it), or null.</summary>
        public ScrollViewer Scroll
        {
            get
            {
                for (VisualElement current = Parent; current != null; current = current.Parent)
                {
                    var scroller = current as ScrollViewer;
                    if (scroller != null)
                        return scroller;
                }
                return null;
            }
        }

        // Brings the item's container into view in the nearest scroll viewer around the list.
        void ScrollIntoView(object item)
        {
            int index = IndexOfItem(item);
            VisualElement container = index < 0 ? null : GetContainerAt(index);
            if (container == null)
                return;
            for (VisualElement current = Parent; current != null; current = current.Parent)
            {
                var scroller = current as ScrollViewer;
                if (scroller == null || scroller.Child == null)
                    continue;
                Vector2 origin = scroller.Child.Bounds.Position;
                scroller.BringIntoView(new RectangleF(container.Bounds.Position - origin, container.Bounds.Size));
                return;
            }
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (ReferenceEquals(property, SelectionModeProperty))
                ChangeSelection(new List<object>(_selected), false);
            else if (ReferenceEquals(property, SelectedValueProperty) && !_syncingValue)
            {
                int index = IndexOfItem(SelectedValue);
                Select(index >= 0 ? GetItemAt(index) : null, false);
                SyncSelectedValue();
            }
        }

        // A click on an item, with the modifiers held when it was pressed.
        void OnItemClicked(ListBoxItem item, KeyModifiers modifiers)
        {
            if (item == null)
                return;
            object clicked = item.Item;
            bool multiple = Has(SelectionMode.Multiple);
            bool toggle = Has(SelectionMode.Toggle) || multiple && (modifiers & KeyModifiers.Control) != 0;
            if (multiple && (modifiers & KeyModifiers.Shift) != 0 && _anchor != null && IndexOfItem(_anchor) >= 0)
            {
                int from = IndexOfItem(_anchor), to = IndexOfItem(clicked);
                var range = new List<object>();
                for (int i = Math.Min(from, to); i <= Math.Max(from, to); i++)
                    range.Add(GetItemAt(i));
                ChangeSelection(range, true);
                return;
            }
            _anchor = clicked;
            if (toggle)
            {
                var next = new List<object>(_selected);
                int at = next.FindIndex(s => Same(s, clicked));
                if (at >= 0)
                    next.RemoveAt(at);
                else if (multiple)
                    next.Add(clicked);
                else
                    next = new List<object> { clicked };
                ChangeSelection(next, true);
            }
            else
                ChangeSelection(new List<object> { clicked }, true);
        }

        /// <summary>SelectedItems: a list whose edits change the selection.</summary>
        sealed class SelectedItemsList : IList<object>
        {
            readonly ListBox _owner;
            readonly List<object> _items = new List<object>();

            public SelectedItemsList(ListBox owner)
            {
                _owner = owner;
                _items.AddRange(owner._selected);
            }

            // The selection writes here without feedback.
            internal void Reset(List<object> items)
            {
                _items.Clear();
                _items.AddRange(items);
            }

            public object this[int index]
            {
                get { return _items[index]; }
                set { _items[index] = value; _owner.OnSelectedItemsEdited(); }
            }

            public int Count => _items.Count;
            public bool IsReadOnly => false;
            public void Add(object item) { _items.Add(item); _owner.OnSelectedItemsEdited(); }
            public void Insert(int index, object item) { _items.Insert(index, item); _owner.OnSelectedItemsEdited(); }
            public void RemoveAt(int index) { _items.RemoveAt(index); _owner.OnSelectedItemsEdited(); }
            public void Clear() { _items.Clear(); _owner.OnSelectedItemsEdited(); }

            public bool Remove(object item)
            {
                bool removed = _items.Remove(item);
                if (removed)
                    _owner.OnSelectedItemsEdited();
                return removed;
            }

            public bool Contains(object item) => _items.Contains(item);
            public int IndexOf(object item) => _items.IndexOf(item);
            public void CopyTo(object[] array, int arrayIndex) => _items.CopyTo(array, arrayIndex);
            public IEnumerator<object> GetEnumerator() => _items.GetEnumerator();
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => _items.GetEnumerator();

            internal List<object> Snapshot() => new List<object>(_items);
        }

        protected override VisualElement CreateContainer(object item, VisualElement content)
        {
            return new ListBoxItem { Child = content };
        }

        protected override void PrepareContainer(
            VisualElement container,
            VisualElement content,
            object item)
        {
            ListBoxItem listBoxItem = container as ListBoxItem;
            if (listBoxItem == null)
                return;
            listBoxItem.Item = item;
            listBoxItem.Background = ItemBackground;
            listBoxItem.SelectedBackground = SelectedItemBackground;
            listBoxItem.BorderColor = ItemBorder;
            listBoxItem.BorderThickness = ItemBorderThickness;
            listBoxItem.Padding = ItemPadding;
            listBoxItem.IsSelected = IsSelected(item);
            listBoxItem.ClickedWithModifiers = OnItemClicked;
            listBoxItem.MoveSelection = MoveSelection;
        }

        protected override void OnItemsRefreshed()
        {
            // Items gone from the list leave the selection (AlwaysSelected then picks the first).
            var kept = new List<object>();
            foreach (object item in _selected)
            {
                int index = IndexOfItem(item);
                if (index >= 0)
                    kept.Add(GetItemAt(index));
            }
            ChangeSelection(kept, false);
            SynchronizeSelection();
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            SynchronizeContainers();
            return base.MeasureOverride(availableSize);
        }

        protected override void DrawSelf(RenderContext context)
        {
            SynchronizeContainers();
            context.Fill(Bounds, Background);
            context.Border(Bounds, BorderColor, BorderThickness);
        }

        void MoveSelection(ListBoxItem item, int direction)
        {
            if (ItemCount == 0)
                return;
            int current = item == null ? SelectedIndex : IndexOfItem(item.Item);
            int next = current + direction;
            if (WrapSelection)
                next = (next % ItemCount + ItemCount) % ItemCount;
            else
                next = Math.Max(0, Math.Min(ItemCount - 1, next));
            _anchor = GetItemAt(next);
            SelectIndex(next, true);
            VisualElement container = GetContainerAt(next);
            if (container != null)
                container.Focus();
        }

        void SynchronizeSelection()
        {
            for (int i = 0; i < ItemCount; i++)
            {
                ListBoxItem item = GetContainerAt(i) as ListBoxItem;
                if (item != null)
                    item.IsSelected = IsSelected(GetItemAt(i));
            }
            Invalidate(UiInvalidation.Render);
        }

        void SynchronizeContainers()
        {
            for (int i = 0; i < ItemCount; i++)
            {
                ListBoxItem item = GetContainerAt(i) as ListBoxItem;
                if (item == null)
                    continue;
                item.Background = ItemBackground;
                item.SelectedBackground = SelectedItemBackground;
                item.BorderColor = ItemBorder;
                item.BorderThickness = ItemBorderThickness;
                item.Padding = ItemPadding;
                item.IsSelected = IsSelected(GetItemAt(i));
            }
        }

        bool IsSelected(object item)
        {
            return _selected.Exists(s => Same(s, item));
        }
    }

    public sealed class ListBoxItem : Decorator
    {
        static ListBoxItem() { }

        bool _isSelected;

        public static readonly StyledProperty<object> ContentProperty =
            StyledProperty.Register<ListBoxItem, object>(nameof(Content), null, UiInvalidation.Measure);
        public static readonly StyledProperty<IDataTemplate> ContentTemplateProperty =
            StyledProperty.Register<ListBoxItem, IDataTemplate>(nameof(ContentTemplate), null, UiInvalidation.Measure);
        public static readonly StyledProperty<HorizontalAlignment> HorizontalContentAlignmentProperty =
            StyledProperty.Register<ListBoxItem, HorizontalAlignment>(nameof(HorizontalContentAlignment), HorizontalAlignment.Stretch, UiInvalidation.Arrange);
        public static readonly StyledProperty<VerticalAlignment> VerticalContentAlignmentProperty =
            StyledProperty.Register<ListBoxItem, VerticalAlignment>(nameof(VerticalContentAlignment), VerticalAlignment.Stretch, UiInvalidation.Arrange);

        Acrux.Controls.ContentSlot _slot;

        Acrux.Controls.ContentSlot Slot
        {
            get { return _slot ?? (_slot = new Acrux.Controls.ContentSlot(this, visual => Child = visual, () => Child)); }
        }

        /// <summary>ContentControl.Content: a visual, or a value built through ContentTemplate or a DataTemplate up the
        /// tree. A Child set directly is returned while no Content is set.</summary>
        public object Content
        {
            get { return GetValue(ContentProperty) ?? Child; }
            set { SetValue(ContentProperty, value); }
        }

        public IDataTemplate ContentTemplate
        {
            get { return GetValue(ContentTemplateProperty); }
            set { SetValue(ContentTemplateProperty, value); }
        }

        public HorizontalAlignment HorizontalContentAlignment
        {
            get { return GetValue(HorizontalContentAlignmentProperty); }
            set { SetValue(HorizontalContentAlignmentProperty, value); }
        }

        public VerticalAlignment VerticalContentAlignment
        {
            get { return GetValue(VerticalContentAlignmentProperty); }
            set { SetValue(VerticalContentAlignmentProperty, value); }
        }

        void ContentPropertyChanged(IStyledProperty property)
        {
            if (property == ContentProperty || property == ContentTemplateProperty)
                Slot.Changed(GetValue(ContentProperty));
        }

        void EnsureContent()
        {
            object content = GetValue(ContentProperty);
            if (content != null)
                Slot.Ensure(content, ContentTemplate);
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            ContentPropertyChanged(property);
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            EnsureContent();
            return base.MeasureOverride(availableSize);
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            if (HorizontalContentAlignment == HorizontalAlignment.Stretch && VerticalContentAlignment == VerticalAlignment.Stretch)
            {
                base.ArrangeChildren(bounds);
                return;
            }
            ContentSlot.ArrangeAligned(Child, bounds, GetLayoutPadding(), HorizontalContentAlignment, VerticalContentAlignment);
            ArrangeTemplate(bounds);
        }

        public new static readonly StyledProperty<BackgroundBrush> BackgroundProperty =


            TemplatedControl.BackgroundProperty.AddOwner<ListBoxItem>(new SolidColorBrush(Color.Transparent), UiInvalidation.Render);
        internal static readonly StyledProperty<BackgroundBrush> SelectedBackgroundProperty =
            StyledProperty.Register<ListBoxItem, BackgroundBrush>(
                nameof(SelectedBackground), new SolidColorBrush(new Color(80, 160, 255, 180)));
        public new static readonly StyledProperty<Color> BorderBrushProperty =
            StyledProperty.Alias(TemplatedControl.BorderBrushProperty.AddOwner<ListBoxItem>(Color.Transparent, UiInvalidation.Render), "Border");
        internal static readonly StyledProperty<Color> BorderProperty = BorderBrushProperty;
        public new static readonly StyledProperty<Vector4> BorderThicknessProperty =

            TemplatedControl.BorderThicknessProperty.AddOwner<ListBoxItem>(new Vector4(0f), UiInvalidation.Measure);

        public object Item { get; internal set; }
        public Action<ListBoxItem> Clicked { get; set; }
        // The owner's click handling, with the modifiers held at the press.
        internal Action<ListBoxItem, KeyModifiers> ClickedWithModifiers { get; set; }
        KeyModifiers _pressModifiers;
        public Action<ListBoxItem, int> MoveSelection { get; set; }
        public override bool AcceptsKeyboardFocus
        {
            get { return true; }
        }


        internal BackgroundBrush SelectedBackground
        {
            get { return GetValue(SelectedBackgroundProperty); }
            set { SetValue(SelectedBackgroundProperty, value); }
        }


        internal Color BorderColor
        {
            get { return BorderBrush; }
            set { BorderBrush = value; }
        }


        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (_isSelected == value)
                    return;
                _isSelected = value;
                PseudoClasses.Set(PseudoClassNames.Selected, value);
                Invalidate(UiInvalidation.Render);
            }
        }

        protected override Vector4 GetLayoutPadding()
        {
            return Padding + BorderThickness;
        }

        protected override bool HitTestSelf(Vector2 point)
        {
            return true;
        }

        protected override void UpdatePseudoClasses()
        {
            base.UpdatePseudoClasses();
            PseudoClasses.Set(PseudoClassNames.Selected, IsSelected);
            PseudoClasses.Set(PseudoClassNames.Pressed, IsPressed);
        }

        protected override void DrawSelf(RenderContext context)
        {
            context.Fill(Bounds, IsSelected ? SelectedBackground : Background);
            context.Border(Bounds, BorderColor, BorderThickness);
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            _pressModifiers = e.KeyModifiers;
        }

        internal override void PointerReleasedCore(Vector2 point, bool clicked)
        {
            if (clicked)
                RaiseClicked(_pressModifiers);
        }

        void RaiseClicked(KeyModifiers modifiers)
        {
            if (ClickedWithModifiers != null)
                ClickedWithModifiers(this, modifiers);
            if (Clicked != null)
                Clicked(this);
        }

        internal override void KeyboardInput(IInputSource input)
        {
            if (input == null)
                return;
            for (VisualElement owner = Parent; owner != null; owner = owner.Parent)
            {
                var list = owner as ListBox;
                if (list == null)
                    continue;
                if (list.SearchText(input.TextInput))
                    return;
                break;
            }
            if (input.IsNewKeyPressed(Key.Enter) || input.IsNewKeyPressed(Key.Space))
                RaiseClicked(KeyModifiers.None);
            else if (input.IsNewKeyPressed(Key.Up) && MoveSelection != null)
                MoveSelection(this, -1);
            else if (input.IsNewKeyPressed(Key.Down) && MoveSelection != null)
                MoveSelection(this, 1);
        }
    }
}
