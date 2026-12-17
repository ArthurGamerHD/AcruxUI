using System;
using Acrux.Core;
using Acrux.Core.PropertySystem;
using Acrux.Interactivity;
using Acrux.Styling;

namespace Acrux.Controls.Primitives
{
    public class ToggleButton : Button
    {
        static ToggleButton()
        {
        }

        public static readonly StyledProperty<bool?> IsCheckedProperty =
            StyledProperty.Register<ToggleButton, bool?>(nameof(IsChecked), false);

        public static readonly StyledProperty<bool> IsThreeStateProperty =
            StyledProperty.Register<ToggleButton, bool>(nameof(IsThreeState), false);

        public static readonly RoutedEvent<RoutedEventArgs> IsCheckedChangedEvent =
            RoutedEvent.Register<ToggleButton, RoutedEventArgs>(nameof(IsCheckedChanged), RoutingStrategies.Bubble);

        /// <summary>IsChecked changed, by a click or by code. SE's script whitelist forbids EventHandler&lt;T&gt;, so
        /// handlers are (sender, e) actions.</summary>
        public event Action<object, RoutedEventArgs> IsCheckedChanged;

        public bool? IsChecked
        {
            get { return GetValue(IsCheckedProperty); }
            set { SetValue(IsCheckedProperty, value); }
        }

        public bool IsThreeState
        {
            get { return GetValue(IsThreeStateProperty); }
            set { SetValue(IsThreeStateProperty, value); }
        }

        internal Func<bool?> IsCheckedProvider { get; set; }

        internal Action<bool?> CheckedChanged { get; set; }

        protected virtual bool? CurrentCheckedValue
        {
            get { return IsCheckedProvider == null ? IsChecked : IsCheckedProvider(); }
        }

        protected override void UpdatePseudoClasses()
        {
            base.UpdatePseudoClasses();
            bool? value = CurrentCheckedValue;
            PseudoClasses.Set(PseudoClassNames.Checked, value == true);
            PseudoClasses.Set(PseudoClassNames.Unchecked, value == false);
            PseudoClasses.Set(PseudoClassNames.Indeterminate, !value.HasValue);
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (property == IsCheckedProperty)
                OnIsCheckedChanged(new RoutedEventArgs(IsCheckedChangedEvent, this));
        }

        /// <summary>Raises IsCheckedChanged (Avalonia's name).</summary>
        protected virtual void OnIsCheckedChanged(RoutedEventArgs e)
        {
            Action<object, RoutedEventArgs> changed = IsCheckedChanged;
            if (changed != null)
                changed(this, e);
            IsCheckedChangedEvent.RaiseClassHandlers(this, e);
        }

        protected override void OnClick()
        {
            if (!IsEffectivelyEnabled)
                return;
            Toggle();
            base.OnClick();
        }

        protected virtual void Toggle()
        {
            if (!IsEffectivelyEnabled)
                return;
            bool? current = CurrentCheckedValue;
            bool? next = current == false ? (bool?)true
                : current == true && IsThreeState ? (bool?)null
                : false;
            IsChecked = next;
            Action<bool?> changed = CheckedChanged;
            if (changed != null)
                changed(next);
        }
    }
}