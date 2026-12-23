using System;
using System.Collections.Generic;
using System.Globalization;
using Acrux.Core;
using Acrux.Core.PropertySystem;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Animation
{
    /// <summary>ITransition (Avalonia): animates one property of a control from its old value to its new one.</summary>
    public interface ITransition
    {
        IStyledProperty Property { get; }
    }

    /// <summary>
    /// TransitionBase (Avalonia): the property it animates, over Duration after Delay, with an Easing. In markup the
    /// property is named (<c>Property="Opacity"</c>) and found on each control the transition is applied to.
    /// </summary>
    public abstract class TransitionBase : ITransition
    {
        IStyledProperty _property;
        string _propertyName;

        public IStyledProperty Property
        {
            get { return _property; }
            set
            {
                _property = value;
                _propertyName = value == null ? null : value.Name;
            }
        }

        // The property's name: from Property, or from markup.
        internal string PropertyName
        {
            get { return _propertyName; }
            set
            {
                _propertyName = value;
                _property = null;
            }
        }

        public TimeSpan Duration { get; set; }
        public TimeSpan Delay { get; set; }

        /// <summary>The curve the value follows (Linear by default, as Avalonia's LinearEasing).</summary>
        public EasingMode Easing { get; set; }

        // Whether this transition animates values of the type.
        internal abstract bool Accepts(Type type);
    }

    /// <summary>DoubleTransition: animates a number (Opacity, Width, FontSize...).</summary>
    public sealed class DoubleTransition : TransitionBase
    {
        internal override bool Accepts(Type type) => type == typeof(float) || type == typeof(double);
    }

    /// <summary>FloatTransition: animates a number.</summary>
    public sealed class FloatTransition : TransitionBase
    {
        internal override bool Accepts(Type type) => type == typeof(float) || type == typeof(double);
    }

    /// <summary>IntegerTransition: animates a whole number.</summary>
    public sealed class IntegerTransition : TransitionBase
    {
        internal override bool Accepts(Type type) => type == typeof(int);
    }

    /// <summary>BrushTransition: animates a color or a solid brush (other brushes switch when it ends).</summary>
    public sealed class BrushTransition : TransitionBase
    {
        internal override bool Accepts(Type type) => type == typeof(Color) || type == typeof(BackgroundBrush);
    }

    /// <summary>ColorTransition: animates a color.</summary>
    public sealed class ColorTransition : TransitionBase
    {
        internal override bool Accepts(Type type) => type == typeof(Color);
    }

    /// <summary>ThicknessTransition: animates a thickness (Margin, Padding, BorderThickness).</summary>
    public sealed class ThicknessTransition : TransitionBase
    {
        internal override bool Accepts(Type type) => type == typeof(Vector4);
    }

    /// <summary>CornerRadiusTransition: animates a corner radius.</summary>
    public sealed class CornerRadiusTransition : TransitionBase
    {
        internal override bool Accepts(Type type) => type == typeof(Vector4);
    }

    /// <summary>VectorTransition: animates a vector.</summary>
    public sealed class VectorTransition : TransitionBase
    {
        internal override bool Accepts(Type type) => type == typeof(Vector2);
    }

    /// <summary>PointTransition: animates a point.</summary>
    public sealed class PointTransition : TransitionBase
    {
        internal override bool Accepts(Type type) => type == typeof(Vector2);
    }

    /// <summary>SizeTransition: animates a size.</summary>
    public sealed class SizeTransition : TransitionBase
    {
        internal override bool Accepts(Type type) => type == typeof(Vector2);
    }

    /// <summary>Transitions (Avalonia): a control's transitions, one per property.</summary>
    public sealed class Transitions : List<ITransition>
    {
        internal static readonly string[] ElementNames =
        {
            "DoubleTransition", "FloatTransition", "IntegerTransition", "BrushTransition", "ColorTransition",
            "ThicknessTransition", "CornerRadiusTransition", "VectorTransition", "PointTransition", "SizeTransition"
        };

        internal static TransitionBase Create(string elementName)
        {
            switch (elementName)
            {
                case "DoubleTransition": return new DoubleTransition();
                case "FloatTransition": return new FloatTransition();
                case "IntegerTransition": return new IntegerTransition();
                case "BrushTransition": return new BrushTransition();
                case "ColorTransition": return new ColorTransition();
                case "ThicknessTransition": return new ThicknessTransition();
                case "CornerRadiusTransition": return new CornerRadiusTransition();
                case "VectorTransition": return new VectorTransition();
                case "PointTransition": return new PointTransition();
                case "SizeTransition": return new SizeTransition();
                default: return null;
            }
        }

        // Sets one markup attribute of a transition; false for an unknown name.
        internal static bool TrySetMarkupProperty(TransitionBase transition, string name, string value)
        {
            switch (name)
            {
                case "Property":
                    string property = value.Trim();
                    int dot = property.LastIndexOf('.');
                    transition.PropertyName = dot >= 0 ? property.Substring(dot + 1) : property;
                    return true;
                case "Duration":
                    transition.Duration = TimeSpan.Parse(value.Trim(), CultureInfo.InvariantCulture);
                    return true;
                case "Delay":
                    transition.Delay = TimeSpan.Parse(value.Trim(), CultureInfo.InvariantCulture);
                    return true;
                case "Easing":
                    transition.Easing = ParseEasing(value);
                    return true;
                default:
                    return false;
            }
        }

        // Avalonia's easing class names for the curves Acrux has, or an EasingMode name.
        internal static EasingMode ParseEasing(string value)
        {
            string name = value.Trim();
            switch (name)
            {
                case "LinearEasing": return EasingMode.Linear;
                case "QuadraticEaseIn": return EasingMode.EaseInQuadratic;
                case "QuadraticEaseOut": return EasingMode.EaseOutQuadratic;
                case "QuadraticEaseInOut": return EasingMode.EaseInOutQuadratic;
                case "CubicEaseIn": return EasingMode.EaseInCubic;
                case "CubicEaseOut": return EasingMode.EaseOutCubic;
                case "CubicEaseInOut": return EasingMode.EaseInOutCubic;
            }
            EasingMode mode;
            if (Enum.TryParse(name, true, out mode))
                return mode;
            throw new FormatException("Unsupported transition Easing '" + value + "'.");
        }

        // A <Transitions> element (or a single transition element) from markup.
        internal static Transitions FromNode(Acrux.Markup.UiXmlLoader.Node node)
        {
            var transitions = new Transitions();
            if (node.Name == "Transitions")
            {
                foreach (Acrux.Markup.UiXmlLoader.Node child in node.Children)
                    transitions.Add(TransitionFromNode(child));
            }
            else
                transitions.Add(TransitionFromNode(node));
            return transitions;
        }

        static TransitionBase TransitionFromNode(Acrux.Markup.UiXmlLoader.Node node)
        {
            TransitionBase transition = Create(node.Name);
            if (transition == null)
                throw new FormatException("Unknown transition '" + node.Name + "'.");
            foreach (Acrux.Markup.UiXmlLoader.Attribute attribute in node.Attributes)
                if (!TrySetMarkupProperty(transition, attribute.Name, attribute.Value))
                    throw new FormatException("Unknown property '" + node.Name + "." + attribute.Name + "'.");
            if (string.IsNullOrEmpty(transition.PropertyName))
                throw new FormatException(node.Name + " needs a Property.");
            return transition;
        }
    }

    // One property's transitions on one control: its last value without animation, and the running transition.
    internal abstract class TransitionTrack
    {
        public static TransitionTrack Create(IStyledProperty property)
        {
            Type type = property.ValueType;
            if (type == typeof(float))
                return new TransitionTrack<float>((StyledProperty<float>)property, (a, b, t) => a + (b - a) * t);
            if (type == typeof(double))
                return new TransitionTrack<double>((StyledProperty<double>)property, (a, b, t) => a + (b - a) * t);
            if (type == typeof(int))
                return new TransitionTrack<int>((StyledProperty<int>)property, (a, b, t) => (int)Math.Round(a + (b - a) * t));
            if (type == typeof(Color))
                return new TransitionTrack<Color>((StyledProperty<Color>)property, AnimationInterpolators.Color.Invoke);
            if (type == typeof(Vector2))
                return new TransitionTrack<Vector2>((StyledProperty<Vector2>)property, Vector2.Lerp);
            if (type == typeof(Vector4))
                return new TransitionTrack<Vector4>((StyledProperty<Vector4>)property, Vector4.Lerp);
            if (type == typeof(BackgroundBrush))
                return new TransitionTrack<BackgroundBrush>((StyledProperty<BackgroundBrush>)property, LerpBrush);
            return null;
        }

        // Solid colors blend; any other brush switches when the transition ends.
        static BackgroundBrush LerpBrush(BackgroundBrush from, BackgroundBrush to, float t)
        {
            bool solidFrom = from == null || from is SolidColorBrush;
            bool solidTo = to == null || to is SolidColorBrush;
            if (!solidFrom || !solidTo)
                return t >= 1f ? to : from;
            Color a = from == null ? Clear(to.FallbackColor) : from.FallbackColor;
            Color b = to == null ? Clear(from.FallbackColor) : to.FallbackColor;
            return new SolidColorBrush(AnimationInterpolators.Color(a, b, t));
        }

        static Color Clear(Color color) => new Color(color.R, color.G, color.B, (byte)0);

        public abstract IStyledProperty Property { get; }

        // Records the value without animation as the starting point for the next change.
        public abstract void Snapshot(Control control);

        // The property changed: starts a transition from the shown value to the new value without animation.
        public abstract void Changed(Control control, TransitionBase transition, AnimationController clock);

        public abstract void Stop(Control control);
    }

    internal sealed class TransitionTrack<T> : TransitionTrack
    {
        readonly StyledProperty<T> _property;
        readonly Func<T, T, float, T> _lerp;
        T _base;
        bool _hasBase;
        Run _run;

        public TransitionTrack(StyledProperty<T> property, Func<T, T, float, T> lerp)
        {
            _property = property;
            _lerp = lerp;
        }

        public override IStyledProperty Property => _property;

        public override void Snapshot(Control control)
        {
            _base = control.GetBaseValue(_property);
            _hasBase = true;
        }

        public override void Changed(Control control, TransitionBase transition, AnimationController clock)
        {
            T target = control.GetBaseValue(_property);
            bool hadBase = _hasBase;
            T previous = _base;
            _base = target;
            _hasBase = true;
            if (_run != null && EqualityComparer<T>.Default.Equals(_run.To, target))
                return;
            T from = _run != null ? control.GetValue(_property) : previous;
            Stop(control);
            if (!hadBase || EqualityComparer<T>.Default.Equals(from, target))
                return;
            int frames = (int)Math.Round(transition.Duration.TotalSeconds * 60d);
            int delay = Math.Max(0, (int)Math.Round(transition.Delay.TotalSeconds * 60d));
            if (clock == null || clock.IsDisposed || frames <= 0)
                return;
            _run = new Run(this, control, from, target, frames, delay, transition.Easing);
            clock.Run(control, () => { }, "transition:" + _property.Name, AnimationConflict.Replace, _run);
        }

        public override void Stop(Control control)
        {
            Run run = _run;
            _run = null;
            if (run == null)
                return;
            run.Stopped = true;
            control.ApplyTransitionValue(() => control.ClearAnimatedValue(_property));
        }

        sealed class Run : IAnimationStep, IFrameClockedStep
        {
            readonly TransitionTrack<T> _track;
            readonly Control _control;
            readonly T _from;
            readonly int _frames, _delay;
            readonly EasingMode _easing;
            public readonly T To;
            public bool Stopped;

            public Run(TransitionTrack<T> track, Control control, T from, T to, int frames, int delay, EasingMode easing)
            {
                _track = track;
                _control = control;
                _from = from;
                To = to;
                _frames = frames;
                _delay = delay;
                _easing = easing;
            }

            public int DurationFrames => _delay + _frames;
            public bool RequiresRedraw => true;
            public void Begin() { }
            public void Apply(float progress) { }

            public bool Advance(long elapsedFrames, out bool changed)
            {
                changed = false;
                if (Stopped)
                    return true;
                long running = elapsedFrames - _delay;
                if (running >= _frames)
                {
                    _track._run = null;
                    bool cleared = false;
                    _control.ApplyTransitionValue(() => cleared = _control.ClearAnimatedValue(_track._property));
                    changed = cleared;
                    return true;
                }
                float progress = running <= 0 ? 0f : Easings.Apply(_easing, running / (float)_frames);
                T value = _lerp(progress);
                bool set = false;
                _control.ApplyTransitionValue(() => set = _control.SetAnimatedValue(_track._property, value));
                changed = set;
                return false;
            }

            T _lerp(float progress) => _track._lerp(_from, To, progress);
        }
    }
}
