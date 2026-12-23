using System;
using System.Collections.Generic;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Styling;
using Acrux.Interactivity;
using VRageMath;

namespace Acrux.Core
{
    /// <summary>
    /// A control whose visual children are supplied by a style ControlTemplate.
    /// Each instance owns an independent template tree and namescope.
    /// </summary>
    public abstract class TemplatedControl : VisualElement
    {
        static TemplatedControl() { }

        public static readonly StyledProperty<ControlTemplate> TemplateProperty =
            StyledProperty.Register<TemplatedControl, ControlTemplate>(
                nameof(Template), null, UiInvalidation.Measure);

        // The look properties every templated control has (Avalonia's TemplatedControl): its template binds to them.
        // A control that had its own before keeps its default and invalidation through AddOwner, and its XProperty field.
        public static readonly StyledProperty<BackgroundBrush> BackgroundProperty =
            StyledProperty.Register<TemplatedControl, BackgroundBrush>(nameof(Background), null, UiInvalidation.Render);
        public static readonly StyledProperty<Color> BorderBrushProperty =
            StyledProperty.Register<TemplatedControl, Color>(nameof(BorderBrush), Color.Transparent, UiInvalidation.Render);
        public static readonly StyledProperty<Vector4> BorderThicknessProperty =
            StyledProperty.Register<TemplatedControl, Vector4>(nameof(BorderThickness), Vector4.Zero, UiInvalidation.Measure);
        public static readonly StyledProperty<Vector4> CornerRadiusProperty =
            StyledProperty.Register<TemplatedControl, Vector4>(nameof(CornerRadius), Vector4.Zero, UiInvalidation.Render);
        public static readonly StyledProperty<Vector4> PaddingProperty =
            StyledProperty.Register<TemplatedControl, Vector4>(nameof(Padding), Vector4.Zero, UiInvalidation.Measure);
        public static readonly StyledProperty<Color> ForegroundProperty =
            StyledProperty.Register<TemplatedControl, Color>(nameof(Foreground), Color.White, UiInvalidation.Render);
        public static readonly StyledProperty<float> FontSizeProperty =
            StyledProperty.Register<TemplatedControl, float>(nameof(FontSize), float.NaN, UiInvalidation.Measure);
        public static readonly StyledProperty<string> FontFamilyProperty =
            StyledProperty.Register<TemplatedControl, string>(nameof(FontFamily), null, UiInvalidation.Measure);
        public static readonly StyledProperty<Acrux.Controls.Documents.FontWeight> FontWeightProperty =
            StyledProperty.Register<TemplatedControl, Acrux.Controls.Documents.FontWeight>(nameof(FontWeight),
                Acrux.Controls.Documents.FontWeight.Normal, UiInvalidation.Measure);
        public static readonly StyledProperty<Acrux.Controls.Documents.FontStyle> FontStyleProperty =
            StyledProperty.Register<TemplatedControl, Acrux.Controls.Documents.FontStyle>(nameof(FontStyle),
                Acrux.Controls.Documents.FontStyle.Normal, UiInvalidation.Measure);

        public BackgroundBrush Background
        {
            get { return GetValue(BackgroundProperty); }
            set { SetValue(BackgroundProperty, value); }
        }

        public Color BorderBrush
        {
            get { return GetValue(BorderBrushProperty); }
            set { SetValue(BorderBrushProperty, value); }
        }

        public Vector4 BorderThickness
        {
            get { return GetValue(BorderThicknessProperty); }
            set { SetValue(BorderThicknessProperty, Vector4.Max(value, Vector4.Zero)); }
        }

        public Vector4 CornerRadius
        {
            get { return GetValue(CornerRadiusProperty); }
            set
            {
                Vector4 next = Vector4.Max(value, Vector4.Zero);
                Vector4 current = CornerRadius;
                if (Math.Abs(current.X - next.X) < 0.001f && Math.Abs(current.Y - next.Y) < 0.001f &&
                    Math.Abs(current.Z - next.Z) < 0.001f && Math.Abs(current.W - next.W) < 0.001f)
                    return;
                SetValue(CornerRadiusProperty, next);
            }
        }

        public Vector4 Padding
        {
            get { return GetValue(PaddingProperty); }
            set { SetValue(PaddingProperty, value); }
        }

        public Color Foreground
        {
            get { return GetValue(ForegroundProperty); }
            set { SetValue(ForegroundProperty, value); }
        }

        /// <summary>The text scale (Acrux's, not Avalonia's pixel size: 0.72 is a usual body size); NaN where the control
        /// leaves it to its template or theme.</summary>
        public float FontSize
        {
            get { return GetValue(FontSizeProperty); }
            set { SetValue(FontSizeProperty, value); }
        }

        /// <summary>The game font name; null where the control leaves it to its template or theme.</summary>
        public string FontFamily
        {
            get { return GetValue(FontFamilyProperty); }
            set { SetValue(FontFamilyProperty, value); }
        }

        public Acrux.Controls.Documents.FontWeight FontWeight
        {
            get { return GetValue(FontWeightProperty); }
            set { SetValue(FontWeightProperty, value); }
        }

        public Acrux.Controls.Documents.FontStyle FontStyle
        {
            get { return GetValue(FontStyleProperty); }
            set { SetValue(FontStyleProperty, value); }
        }

        ControlTemplate _appliedTemplate;
        VisualElement _templateRoot;
        IDictionary<string, Control> _templateNames =
            new Dictionary<string, Control>(StringComparer.Ordinal);
        bool _applyingTemplate;

        public ControlTemplate Template
        {
            get { return GetValue(TemplateProperty); }
            set { SetValue(TemplateProperty, value); }
        }

        protected VisualElement TemplateRoot => _templateRoot;

        /// <summary>TemplatedControl.IsTemplateFocusTarget: marks the part of a control's template that the control's
        /// FocusAdorner surrounds (by default, the whole control).</summary>
        public static readonly StyledProperty<bool> IsTemplateFocusTargetProperty =
            StyledProperty.RegisterAttached<Control, bool>(typeof(TemplatedControl), "IsTemplateFocusTarget", false);
        public static bool GetIsTemplateFocusTarget(Control element) => element.GetValue(IsTemplateFocusTargetProperty);
        public static void SetIsTemplateFocusTarget(Control element, bool value) => element.SetValue(IsTemplateFocusTargetProperty, value);

        // The template part marked IsTemplateFocusTarget, or null.
        internal VisualElement FindTemplateFocusTarget()
        {
            return _templateRoot == null ? null : FindFocusTarget(_templateRoot);
        }

        static VisualElement FindFocusTarget(VisualElement element)
        {
            if (element.GetValue(IsTemplateFocusTargetProperty))
                return element;
            foreach (VisualElement child in element.VisualChildren)
            {
                VisualElement found = FindFocusTarget(child);
                if (found != null)
                    return found;
            }
            return null;
        }
        protected bool IsApplyingTemplate => _applyingTemplate;

        internal void EnsureTemplateApplied()
        {
            ControlTemplate template = Template;
            if (ReferenceEquals(template, _appliedTemplate))
                return;

            OnTemplateChanging();
            VisualElement previous = _templateRoot;
            _templateRoot = null;
            _templateNames = new Dictionary<string, Control>(StringComparer.Ordinal);
            if (previous != null)
            {
                base.RemoveChild(previous);
                previous.Dispose();
            }

            _appliedTemplate = template;
            if (template != null)
            {
                ControlTemplateInstance instance = template.BuildInstance(this);
                _templateRoot = instance.Root;
                _templateNames = instance.Names;
                if (_templateRoot != null)
                {
                    _applyingTemplate = true;
                    try
                    {
                        base.AddChild(_templateRoot);
                    }
                    finally
                    {
                        _applyingTemplate = false;
                    }
                }
            }

            OnApplyTemplate();
            var applied = new TemplateAppliedEventArgs(new TemplateNameScope(_templateNames), this);
            Action<object, TemplateAppliedEventArgs> handler = TemplateApplied;
            if (handler != null)
                handler(this, applied);
            TemplateAppliedEvent.RaiseClassHandlers(this, applied);
            Invalidate(UiInvalidation.Measure | UiInvalidation.Arrange | UiInvalidation.Render);
        }

        public static readonly RoutedEvent<TemplateAppliedEventArgs> TemplateAppliedEvent =
            RoutedEvent.Register<TemplatedControl, TemplateAppliedEventArgs>(nameof(TemplateApplied), RoutingStrategies.Direct);

        /// <summary>Raised after the template is built (OnApplyTemplate has run), with its named parts.</summary>
        public event Action<object, TemplateAppliedEventArgs> TemplateApplied;

        /// <summary>Builds the template now, if it is not built yet (Avalonia's ApplyTemplate).</summary>
        public void ApplyTemplate()
        {
            EnsureStyleApplied();
            EnsureTemplateApplied();
        }

        sealed class TemplateNameScope : INameScope
        {
            readonly IDictionary<string, Control> _names;
            public TemplateNameScope(IDictionary<string, Control> names) { _names = names; }
            public object Find(string name)
            {
                Control value;
                return name != null && _names.TryGetValue(name.Trim(), out value) ? value : null;
            }
        }

        public Control GetTemplateChild(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;
            EnsureStyleApplied();
            Control value;
            return _templateNames.TryGetValue(name.Trim(), out value) ? value : null;
        }

        protected T GetTemplateChild<T>(string name) where T : Control
        {
            return GetTemplateChild(name) as T;
        }

        protected virtual void OnApplyTemplate()
        {
        }

        /// <summary>
        /// Lets content controls detach user-owned content before the old template
        /// visual tree is disposed.
        /// </summary>
        protected virtual void OnTemplateChanging()
        {
        }

        protected void ArrangeTemplate(RectangleF bounds)
        {
            if (_templateRoot != null && _templateRoot.Visible)
                _templateRoot.ArrangeInSlot(bounds);
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            ArrangeTemplate(bounds);
        }

        protected override void ValidateChildForAdd(VisualElement child)
        {
            if (_applyingTemplate && ReferenceEquals(child, _templateRoot))
                return;
            base.ValidateChildForAdd(child);
        }

        public override bool RemoveChild(VisualElement child)
        {
            if (ReferenceEquals(child, _templateRoot) && !_applyingTemplate)
                return false;
            return base.RemoveChild(child);
        }

        public override void ClearChildren()
        {
            // Template visuals are owned by Template. Derived content controls clear
            // only their logical content through their own content property.
        }
    }

    /// <summary>INameScope (Avalonia): the named elements of a template.</summary>
    public interface INameScope
    {
        object Find(string name);
    }

    /// <summary>TemplateAppliedEventArgs (Avalonia): TemplatedControl.TemplateApplied's arguments.</summary>
    public sealed class TemplateAppliedEventArgs : RoutedEventArgs
    {
        public TemplateAppliedEventArgs(INameScope nameScope, object source)
            : base(TemplatedControl.TemplateAppliedEvent, source)
        {
            NameScope = nameScope;
        }

        /// <summary>The template's named parts: Find("PART_Name").</summary>
        public INameScope NameScope { get; }
    }
}
