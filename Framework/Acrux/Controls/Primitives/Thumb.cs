using System;
using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Interactivity;
using Acrux.Rendering;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Controls.Primitives
{
    /// <summary>The draggable visual used by range tracks.</summary>
    public sealed class Thumb : TemplatedControl
    {
        static Thumb() { }

        /// <summary>Raised when a drag starts; Vector is the pointer's position.</summary>
        public static readonly RoutedEvent<VectorEventArgs> DragStartedEvent =
            RoutedEvent.Register<Thumb, VectorEventArgs>(nameof(DragStarted), RoutingStrategies.Bubble);
        /// <summary>Raised as the pointer moves while dragging; Vector is the movement since the last one.</summary>
        public static readonly RoutedEvent<VectorEventArgs> DragDeltaEvent =
            RoutedEvent.Register<Thumb, VectorEventArgs>(nameof(DragDelta), RoutingStrategies.Bubble);
        /// <summary>Raised when a drag ends; Vector is the whole movement since it started.</summary>
        public static readonly RoutedEvent<VectorEventArgs> DragCompletedEvent =
            RoutedEvent.Register<Thumb, VectorEventArgs>(nameof(DragCompleted), RoutingStrategies.Bubble);

        public static readonly StyledProperty<BackgroundBrush> BackgroundProperty =
            StyledProperty.Register<Thumb, BackgroundBrush>(
                nameof(Background),
                new SolidColorBrush(new Color(56, 64, 70, 248)),
                UiInvalidation.Render);
        internal static readonly StyledProperty<BackgroundBrush> PointerOverBackgroundProperty =
            StyledProperty.RegisterInternal<Thumb, BackgroundBrush>(
                nameof(PointerOverBackground), null, UiInvalidation.Render);
        internal static readonly StyledProperty<BackgroundBrush> PressedBackgroundProperty =
            StyledProperty.RegisterInternal<Thumb, BackgroundBrush>(
                nameof(PressedBackground), null, UiInvalidation.Render);

        public BackgroundBrush Background
        {
            get { return GetValue(BackgroundProperty); }
            set { SetValue(BackgroundProperty, value); }
        }
        internal BackgroundBrush PointerOverBackground
        {
            get { return GetValue(PointerOverBackgroundProperty); }
            set { SetValue(PointerOverBackgroundProperty, value); }
        }
        internal BackgroundBrush PressedBackground
        {
            get { return GetValue(PressedBackgroundProperty); }
            set { SetValue(PressedBackgroundProperty, value); }
        }

        // The Track's own handling, before the public events.
        internal Action<Vector2> DragStartedCallback { get; set; }
        internal Action<Vector2, Vector2> DragDeltaCallback { get; set; }
        internal Action DragCompletedCallback { get; set; }

        Vector2 _dragStart;
        Vector2 _dragLast;
        bool _dragging;

        /// <summary>A drag started; e.Vector is the pointer's position.</summary>
        public event Action<object, VectorEventArgs> DragStarted;
        /// <summary>The pointer moved while dragging; e.Vector is the movement since the last DragDelta.</summary>
        public event Action<object, VectorEventArgs> DragDelta;
        /// <summary>A drag ended; e.Vector is the whole movement since DragStarted.</summary>
        public event Action<object, VectorEventArgs> DragCompleted;

        void Raise(RoutedEvent<VectorEventArgs> routedEvent, Action<object, VectorEventArgs> handler, Vector2 vector)
        {
            var e = new VectorEventArgs(routedEvent, this, vector);
            if (handler != null)
                handler(this, e);
            routedEvent.RaiseClassHandlers(this, e);
        }

        public override void Dispose()
        {
            DragStarted = null;
            DragDelta = null;
            DragCompleted = null;
            base.Dispose();
        }

        protected override bool HitTestSelf(Vector2 point)
        {
            return true;
        }

        protected override void DrawSelf(RenderContext context)
        {
            if (TemplateRoot != null)
                return;

            BackgroundBrush brush = IsPressed
                ? PressedBackground ?? PointerOverBackground ?? Background
                : IsPointerOver
                    ? PointerOverBackground ?? Background
                    : Background;
            context.Fill(Bounds, brush);
        }

        protected override void UpdatePseudoClasses()
        {
            base.UpdatePseudoClasses();
            PseudoClasses.Set(PseudoClassNames.Pressed, IsPressed);
        }

        internal override void PointerPressedCore(Vector2 point)
        {
            _dragStart = _dragLast = point;
            _dragging = true;
            Action<Vector2> handler = DragStartedCallback;
            if (handler != null)
                handler(point);
            Raise(DragStartedEvent, DragStarted, point);
        }

        internal override void PointerMovedCore(Vector2 point, Vector2 delta)
        {
            Action<Vector2, Vector2> handler = DragDeltaCallback;
            if (handler != null)
                handler(point, delta);
            if (!_dragging)
                return;
            Vector2 moved = point - _dragLast;
            if (moved == Vector2.Zero)
                return;
            _dragLast = point;
            Raise(DragDeltaEvent, DragDelta, moved);
        }

        internal override void PointerReleasedCore(Vector2 point, bool clicked)
        {
            Action handler = DragCompletedCallback;
            if (handler != null)
                handler();
            if (!_dragging)
                return;
            _dragging = false;
            Raise(DragCompletedEvent, DragCompleted, _dragLast - _dragStart);
        }

        // A drag that loses the pointer (the window closing, another capture) still completes.
        internal override void PointerCaptureLostCore()
        {
            base.PointerCaptureLostCore();
            if (!_dragging)
                return;
            _dragging = false;
            Raise(DragCompletedEvent, DragCompleted, _dragLast - _dragStart);
        }
    }
}
