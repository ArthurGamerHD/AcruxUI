using System;
using System.Collections.Generic;
using Acrux.Core.Invalidation;

namespace Acrux.Core.PropertySystem
{
    // Per-owner metadata of a property shared by several controls (Avalonia's OverrideDefaultValue / AddOwner): what
    // a given control type's default and invalidation are.
    internal interface IStyledPropertyMetadata
    {
        UiInvalidation InvalidationFor(Control control);
        object DefaultValueFor(Control control);
        // The value without animations or transitions.
        object BaseValueFor(Control control);
    }

    internal static class StyledPropertyMetadata
    {
        public static UiInvalidation InvalidationOf(IStyledProperty property, Control control)
        {
            var metadata = property as IStyledPropertyMetadata;
            return metadata != null && control != null ? metadata.InvalidationFor(control) : property.Invalidation;
        }
    }

    public interface IStyledProperty
    {
        string Name { get; }
        Type OwnerType { get; }
        Type ValueType { get; }
        object DefaultValueObject { get; }
        UiInvalidation Invalidation { get; }
        bool Matches(Control control);
        object GetValueObject(Control control);
        void ApplyStyle(Control control, object value, IStyleValueSource source);
        void SetDynamicResource(Control control, string key);
        void AttachTwoWay(VisualElement target, Func<object, object> getter, Action<object, object> setter, string name);
        /// <summary>Untyped local-value assignment for bridges that only know the value at run time.</summary>
        void SetValueObject(Control control, object value);
        void ClearValueObject(Control control);
    }

    public interface IStyleValueSource
    {
        Func<T> ConvertProvider<T>(object value);
        bool TryGetDynamicResourceKey(object value, out string key);
    }

    public sealed class StyledProperty<T> : IStyledProperty, IStyledPropertyMetadata
    {
        internal StyledProperty(
            string name,
            Type ownerType,
            T defaultValue,
            UiInvalidation invalidation,
            Func<Control, bool> matches)
        {
            Name = name;
            OwnerType = ownerType;
            DefaultValue = defaultValue;
            Invalidation = invalidation;
            _matches = matches;
        }

        readonly Func<Control, bool> _matches;

        public string Name { get; }
        public Type OwnerType { get; }
        public Type ValueType => typeof(T);
        public T DefaultValue { get; }
        public object DefaultValueObject => DefaultValue;
        public UiInvalidation Invalidation { get; }

        public bool Matches(Control control)
        {
            return control != null && _matches(control);
        }

        // Owner types with their own default / invalidation, and what each control type resolved to. The last matching
        // owner wins: an owner deriving from another owner of the same property must register after it.
        List<KeyValuePair<Func<Control, bool>, T>> _defaultOverrides;
        List<KeyValuePair<Func<Control, bool>, UiInvalidation>> _invalidationOverrides;
        Dictionary<Type, T> _defaultCache;
        Dictionary<Type, UiInvalidation> _invalidationCache;

        /// <summary>The same property for <typeparamref name="TOwner"/>, with its own default and invalidation (as
        /// Avalonia's AddOwner with OverrideDefaultValue): what a control type kept when the property moved to a base.</summary>
        internal StyledProperty<T> AddOwner<TOwner>(T defaultValue, UiInvalidation invalidation) where TOwner : Control
        {
            if (_defaultOverrides == null)
            {
                _defaultOverrides = new List<KeyValuePair<Func<Control, bool>, T>>();
                _invalidationOverrides = new List<KeyValuePair<Func<Control, bool>, UiInvalidation>>();
            }
            Func<Control, bool> owns = control => control is TOwner;
            _defaultOverrides.Add(new KeyValuePair<Func<Control, bool>, T>(owns, defaultValue));
            _invalidationOverrides.Add(new KeyValuePair<Func<Control, bool>, UiInvalidation>(owns, invalidation));
            _defaultCache = null;
            _invalidationCache = null;
            return this;
        }

        /// <summary>The default for a control: its type's own (from AddOwner), or the property's.</summary>
        public T GetDefaultValue(Control control)
        {
            if (_defaultOverrides == null || control == null)
                return DefaultValue;
            if (_defaultCache == null)
                _defaultCache = new Dictionary<Type, T>();
            Type type = control.GetType();
            T value;
            if (_defaultCache.TryGetValue(type, out value))
                return value;
            value = DefaultValue;
            foreach (KeyValuePair<Func<Control, bool>, T> entry in _defaultOverrides)
                if (entry.Key(control))
                    value = entry.Value;
            _defaultCache[type] = value;
            return value;
        }

        UiInvalidation IStyledPropertyMetadata.InvalidationFor(Control control)
        {
            if (_invalidationOverrides == null || control == null)
                return Invalidation;
            if (_invalidationCache == null)
                _invalidationCache = new Dictionary<Type, UiInvalidation>();
            Type type = control.GetType();
            UiInvalidation value;
            if (_invalidationCache.TryGetValue(type, out value))
                return value;
            value = Invalidation;
            foreach (KeyValuePair<Func<Control, bool>, UiInvalidation> entry in _invalidationOverrides)
                if (entry.Key(control))
                    value = entry.Value;
            _invalidationCache[type] = value;
            return value;
        }

        object IStyledPropertyMetadata.DefaultValueFor(Control control)
        {
            return GetDefaultValue(control);
        }

        object IStyledPropertyMetadata.BaseValueFor(Control control)
        {
            return control.GetBaseValue(this);
        }

        public object GetValueObject(Control control)
        {
            if (!Matches(control))
                throw new InvalidOperationException(
                    control.GetType().Name + " cannot use " + OwnerType.Name + "." + Name + ".");
            return control.GetValue(this);
        }

        public void ApplyStyle(Control control, object value, IStyleValueSource source)
        {
            if (control == null)
                throw new ArgumentNullException(nameof(control));
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            if (!Matches(control))
                throw new InvalidOperationException(
                    control.GetType().Name + " cannot use " + OwnerType.Name + "." + Name + ".");
            var dependent = value as Acrux.Styling.IResourceDependentValue;
            if (dependent != null)
            {
                control.SetStyleValue(this, () => (T)dependent.Resolve(control));
                control.WatchDynamicResource(dependent.ResourceKey, StyledPropertyMetadata.InvalidationOf(this, control));
                return;
            }
            string resourceKey;
            if (source.TryGetDynamicResourceKey(value, out resourceKey))
            {
                T fallback = GetDefaultValue(control);
                control.SetStyleValue(this, () => control.ResolveDynamicResource(resourceKey, fallback));
                control.WatchDynamicResource(resourceKey, StyledPropertyMetadata.InvalidationOf(this, control));
            }
            else
                control.SetStyleValue(this, source.ConvertProvider<T>(value));
        }

        public void SetDynamicResource(Control control, string key)
        {
            control.SetDynamicResource(this, key);
        }

        public void SetValueObject(Control control, object value)
        {
            control.SetValue(this, value is T ? (T)value : value == null ? default(T) : Acrux.Markup.TypeRegistry.ConvertValue<T>(value));
        }

        public void ClearValueObject(Control control)
        {
            control.ClearValue(this);
        }

        public void AttachTwoWay(VisualElement target, Func<object, object> getter, Action<object, object> setter, string name)
        {
            Acrux.Core.Binding.CompiledTwoWayBinding.Attach<object, T>(
                target, this, source =>
                {
                    // BindingOperations.DoNothing leaves the target as it is.
                    object value = getter(source);
                    return ReferenceEquals(value, Acrux.Data.BindingOperations.DoNothing)
                        ? target.GetValue(this)
                        : Acrux.Markup.TypeRegistry.ConvertValue<T>(value);
                }, (source, value) => setter(source, value), name);
        }
    }

    public static class StyledProperty
    {
        static StyledProperty<T> Create<TOwner, T>(
            string name,
            T defaultValue,
            UiInvalidation invalidation)
            where TOwner : Control
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("A styled property requires a name.", nameof(name));
            return new StyledProperty<T>(
                name,
                typeof(TOwner),
                defaultValue,
                invalidation,
                control => control is TOwner);
        }

        public static StyledProperty<T> Register<TOwner, T>(
            string name,
            T defaultValue,
            UiInvalidation invalidation = UiInvalidation.Render)
            where TOwner : Control
        {
            StyledProperty<T> property = Create<TOwner, T>(name, defaultValue, invalidation);
            StyledPropertyCatalog.Register(property);
            return property;
        }

        /// <summary>The same property under a second name, for style setters.</summary>
        internal static StyledProperty<T> Alias<T>(StyledProperty<T> property, string alias)
        {
            StyledPropertyCatalog.RegisterAlias(property, alias);
            return property;
        }

        internal static StyledProperty<T> RegisterInternal<TOwner, T>(
            string name,
            T defaultValue,
            UiInvalidation invalidation = UiInvalidation.Render)
            where TOwner : Control
        {
            return Create<TOwner, T>(name, defaultValue, invalidation);
        }

        /// <summary>
        /// Registers an owner-qualified property that can be attached to any control
        /// assignable to TTarget.  The qualified style name mirrors XAML
        /// attached-property syntax, e.g. TextOptions.DropShadow.
        /// </summary>
        public static StyledProperty<T> RegisterAttached<TTarget, T>(
            Type attachedOwnerType,
            string name,
            T defaultValue,
            UiInvalidation invalidation = UiInvalidation.Render)
            where TTarget : Control
        {
            if (attachedOwnerType == null)
                throw new ArgumentNullException(nameof(attachedOwnerType));
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("An attached styled property requires a name.", nameof(name));

            string qualifiedName = attachedOwnerType.Name + "." + name;
            var property = new StyledProperty<T>(
                qualifiedName,
                typeof(TTarget),
                defaultValue,
                invalidation,
                control => control is TTarget);
            StyledPropertyCatalog.Register(property);
            return property;
        }

        internal static StyledProperty<T> RegisterAttachedInternal<TTarget, T>(
            Type attachedOwnerType,
            string name,
            T defaultValue,
            UiInvalidation invalidation = UiInvalidation.Render)
            where TTarget : Control
        {
            if (attachedOwnerType == null)
                throw new ArgumentNullException(nameof(attachedOwnerType));
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("An attached styled property requires a name.", nameof(name));

            return new StyledProperty<T>(
                attachedOwnerType.Name + "." + name,
                typeof(TTarget),
                defaultValue,
                invalidation,
                control => control is TTarget);
        }
    }
}
