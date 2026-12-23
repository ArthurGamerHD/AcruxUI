using System;
using System.Collections.Generic;
using Acrux.Controls.Primitives;
using Acrux.Core;
using Acrux.Core.PropertySystem;
using Acrux.Interactivity;
using Acrux.Layout;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Controls
{
    /// <summary>
    /// ContextMenu: a list of menu items attached to a control through <see cref="Control.ContextMenu"/>,
    /// opened at the pointer by a secondary click on that control and closed by picking an item or clicking away.
    /// </summary>
    public class ContextMenu : VisualElement, IOverlayProvider, ILightDismissOverlayProvider
    {
        readonly Popup _popup;

        static ContextMenu()
        {
            StylePropertyRegistry.Global.RegisterType<ContextMenu>(nameof(ContextMenu));
        }

        public ContextMenu()
        {
            var items = new StackPanel();
            Items = new Menu.MenuItemCollection(items, null);
            _popup = new Popup
            {
                Child = new Border { Child = items, StyleClass = "menu-dropdown" },
                Placement = PlacementMode.Pointer,
                IsLightDismissEnabled = true
            };
            _popup.Closed = OnPopupClosed;
            AddChild(_popup);
        }

        public IList<MenuItem> Items { get; }

        public static readonly StyledProperty<System.Collections.IEnumerable> ItemsSourceProperty =
            StyledProperty.Register<ContextMenu, System.Collections.IEnumerable>(nameof(ItemsSource), null);
        public static readonly StyledProperty<IDataTemplate> ItemTemplateProperty =
            StyledProperty.Register<ContextMenu, IDataTemplate>(nameof(ItemTemplate), null);

        MenuItemsSource _itemsSource;

        /// <summary>ItemsControl.ItemsSource: each item becomes a MenuItem whose Header and DataContext are the item
        /// (a MenuItem item is used as is). It replaces Items while set.</summary>
        public System.Collections.IEnumerable ItemsSource
        {
            get { return GetValue(ItemsSourceProperty); }
            set { SetValue(ItemsSourceProperty, value); }
        }

        /// <summary>ItemsControl.ItemTemplate: the header template of the MenuItems made for ItemsSource.</summary>
        public IDataTemplate ItemTemplate
        {
            get { return GetValue(ItemTemplateProperty); }
            set { SetValue(ItemTemplateProperty, value); }
        }

        /// <summary>ItemsControl.ItemCount: the number of items.</summary>
        public int ItemCount => Items.Count;

        void ItemsSourcePropertyChanged(IStyledProperty property)
        {
            if (property != ItemsSourceProperty && property != ItemTemplateProperty)
                return;
            if (_itemsSource == null)
                _itemsSource = new MenuItemsSource(Items, () => ItemsSource, () => ItemTemplate);
            _itemsSource.Refresh();
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            ItemsSourcePropertyChanged(property);
        }

        public bool IsOpen => _popup.IsOpen;

        public Control PlacementTarget { get; private set; }

        public static readonly StyledProperty<PlacementMode> PlacementProperty =
            StyledProperty.Register<ContextMenu, PlacementMode>(nameof(Placement), PlacementMode.Pointer);
        public static readonly StyledProperty<PopupAnchor> PlacementAnchorProperty =
            StyledProperty.Register<ContextMenu, PopupAnchor>(nameof(PlacementAnchor), PopupAnchor.None);
        public static readonly StyledProperty<PopupGravity> PlacementGravityProperty =
            StyledProperty.Register<ContextMenu, PopupGravity>(nameof(PlacementGravity), PopupGravity.None);
        public static readonly StyledProperty<PopupPositionerConstraintAdjustment> PlacementConstraintAdjustmentProperty =
            StyledProperty.Register<ContextMenu, PopupPositionerConstraintAdjustment>(
                nameof(PlacementConstraintAdjustment), PopupPositionerConstraintAdjustment.All);
        public static readonly StyledProperty<RectangleF?> PlacementRectProperty =
            StyledProperty.Register<ContextMenu, RectangleF?>(nameof(PlacementRect), null);
        public static readonly StyledProperty<float> HorizontalOffsetProperty =
            StyledProperty.Register<ContextMenu, float>(nameof(HorizontalOffset), 0f);
        public static readonly StyledProperty<float> VerticalOffsetProperty =
            StyledProperty.Register<ContextMenu, float>(nameof(VerticalOffset), 0f);

        public static readonly RoutedEvent<RoutedEventArgs> OpenedEvent =
            RoutedEvent.Register<ContextMenu, RoutedEventArgs>(nameof(Opened), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<RoutedEventArgs> ClosedEvent =
            RoutedEvent.Register<ContextMenu, RoutedEventArgs>(nameof(Closed), RoutingStrategies.Bubble);

        /// <summary>Where the menu opens: at the pointer (the default) or beside its control, as a Popup places.</summary>
        public PlacementMode Placement
        {
            get { return GetValue(PlacementProperty); }
            set { SetValue(PlacementProperty, value); }
        }

        public PopupAnchor PlacementAnchor
        {
            get { return GetValue(PlacementAnchorProperty); }
            set { SetValue(PlacementAnchorProperty, value); }
        }

        public PopupGravity PlacementGravity
        {
            get { return GetValue(PlacementGravityProperty); }
            set { SetValue(PlacementGravityProperty, value); }
        }

        public PopupPositionerConstraintAdjustment PlacementConstraintAdjustment
        {
            get { return GetValue(PlacementConstraintAdjustmentProperty); }
            set { SetValue(PlacementConstraintAdjustmentProperty, value); }
        }

        /// <summary>The area to place the menu against, relative to its control (null: the whole control).</summary>
        public RectangleF? PlacementRect
        {
            get { return GetValue(PlacementRectProperty); }
            set { SetValue(PlacementRectProperty, value); }
        }

        public float HorizontalOffset
        {
            get { return GetValue(HorizontalOffsetProperty); }
            set { SetValue(HorizontalOffsetProperty, value); }
        }

        public float VerticalOffset
        {
            get { return GetValue(VerticalOffsetProperty); }
            set { SetValue(VerticalOffsetProperty, value); }
        }

        public event Action<object, RoutedEventArgs> Opened;

        public event Action<object, RoutedEventArgs> Closed;

        /// <summary>The callback released as Opened.</summary>
        [LegacyBridge("Opened")]
        internal Action OpenedCallback { get; set; }

        /// <summary>The callback released as Closed.</summary>
        [LegacyBridge("Closed")]
        internal Action ClosedCallback { get; set; }

        void RaiseOpenChanged(bool open)
        {
            RoutedEvent<RoutedEventArgs> routed = open ? OpenedEvent : ClosedEvent;
            var e = new RoutedEventArgs(routed, this);
            Action<object, RoutedEventArgs> handler = open ? Opened : Closed;
            if (handler != null)
                handler(this, e);
            routed.RaiseClassHandlers(this, e);
            Action callback = open ? OpenedCallback : ClosedCallback;
            if (callback != null)
                callback();
        }

        public void Open(Control control)
        {
            var element = control as VisualElement;
            Open(control, element == null ? Vector2.Zero : element.Bounds.Position);
        }

        internal void Open(Control control, Vector2 point)
        {
            if (IsOpen || Items.Count == 0)
                return;
            PlacementTarget = control;
            var element = control as VisualElement;
            if (element != null)
            {
                OverlayOwner = element;
                InheritDataContext(element.DataContext);
            }
            PlacementMode placement = Placement;
            _popup.Placement = placement;
            _popup.PlacementAnchor = PlacementAnchor;
            _popup.PlacementGravity = PlacementGravity;
            _popup.PlacementConstraintAdjustment = PlacementConstraintAdjustment;
            _popup.HorizontalOffset = HorizontalOffset;
            _popup.VerticalOffset = VerticalOffset;
            _popup.PlacementTarget = element;
            if (placement == PlacementMode.Pointer)
                _popup.PlacementRect = new RectangleF(point.X, point.Y, 0f, 0f);
            else if (PlacementRect.HasValue && element != null)
                _popup.PlacementRect = new RectangleF(element.Bounds.Position + PlacementRect.Value.Position, PlacementRect.Value.Size);
            else
                _popup.PlacementRect = null;
            _popup.Open();
            RaiseOpenChanged(true);
        }

        public void Close()
        {
            _popup.Close();
        }

        internal void Activate(MenuItem item)
        {
            item.Execute();
            if (!item.StaysOpenOnClick)
                Close();
        }

        void OnPopupClosed()
        {
            RaiseOpenChanged(false);
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            return Vector2.Zero;
        }

        bool IOverlayProvider.IsOverlayOpen => IsOpen;
        VisualElement IOverlayProvider.OverlayElement => _popup.Child;
        void IOverlayProvider.UpdateOverlayLayout() { ((IOverlayProvider)_popup).UpdateOverlayLayout(); }
        void IOverlayProvider.CloseOverlay() { Close(); }
        bool ILightDismissOverlayProvider.IsLightDismissEnabled => true;
        bool ILightDismissOverlayProvider.OverlayDismissEventPassThrough => false;
    }
}
