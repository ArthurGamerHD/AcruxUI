extern alias toolkit;
using System;
using System.Collections.Generic;
using System.Linq;
using VRage.Game.GUI.TextPanel;
using VRageMath;
using T = toolkit::Acrux;

/// <summary>Avalonia members added to existing controls, checked on the toolkit side, one method per element.</summary>
static partial class Program
{
    static void AvaloniaParityChecks()
    {
        ControlParityChecks();
        VisualParityChecks();
        InputElementParityChecks();
    }

    /// <summary>A scripted input source: a pointer position, held keys and the keys newly pressed this pass.</summary>
    sealed class ScriptedInput : T.Core.IInputSource
    {
        public Vector2? Pointer;
        public readonly HashSet<T.Core.Input.Key> Held = new HashSet<T.Core.Input.Key>();
        public readonly HashSet<T.Core.Input.Key> New = new HashSet<T.Core.Input.Key>();
        public string Text = "";
        public bool Primary, NewPrimary, NewPrimaryReleased, Secondary, NewSecondary, NewSecondaryReleased;
        public int Wheel;
        public IEnumerable<char> TextInput => Text;
        public bool TryGetPointerPosition(out Vector2 position) { position = Pointer ?? Vector2.Zero; return Pointer.HasValue; }
        public int DeltaMouseScrollWheelValue() => Wheel;
        public bool IsPrimaryButtonPressed() => Primary;
        public bool IsNewPrimaryButtonPressed() => NewPrimary;
        public bool IsNewPrimaryButtonReleased() => NewPrimaryReleased;
        public bool IsMiddleButtonPressed() => false;
        public bool IsNewMiddleButtonPressed() => false;
        public bool IsNewMiddleButtonReleased() => false;
        public bool IsSecondaryButtonPressed() => Secondary;
        public bool IsNewSecondaryButtonPressed() => NewSecondary;
        public bool IsNewSecondaryButtonReleased() => NewSecondaryReleased;
        public bool IsKeyPressed(T.Core.Input.Key key) => Held.Contains(key) || New.Contains(key);
        public bool IsNewKeyPressed(T.Core.Input.Key key) => New.Contains(key);
        public void GetPressedKeys(List<T.Core.Input.Key> keys) { keys.AddRange(Held); keys.AddRange(New.Where(k => !Held.Contains(k))); }

        // One pass with only these keys newly pressed (and held), then a pass with nothing new.
        public void Press(T.Lcd.LcdGuiHost host, params T.Core.Input.Key[] keys)
        {
            New.Clear();
            foreach (var key in keys) New.Add(key);
            host.VisualTree.HandleInput(this);
            New.Clear();
        }
    }

    static T.Lcd.LcdGuiHost Host(T.Core.VisualElement root, float width, float height)
    {
        var host = new T.Lcd.LcdGuiHost(SurfaceMock.Create(new Vector2(width, height)), root);
        host.Input.KeyboardEnabled = false;
        host.Arrange(new RectangleF(0, 0, width, height));
        host.Draw(new List<MySprite>());
        return host;
    }

    // Control: Tag, ContextFlyout, IsLoaded / Loaded / Unloaded.
    static void ControlParityChecks()
    {
        var tagged = new T.Controls.Border { Tag = "payload" };
        Check(Equals(tagged.Tag, "payload"), "Control.Tag keeps its value");

        var panel = new T.Layout.StackPanel();
        var child = new T.Controls.Border { Height = 10 };
        var events = new List<string>();
        child.Loaded += (s, e) => events.Add("loaded");
        child.Unloaded += (s, e) => events.Add("unloaded");
        panel.Add(child);
        Check(!child.IsLoaded && events.Count == 0, "a control in a tree no host draws is not loaded");
        var host = Host(panel, 100, 50);
        Check(child.IsLoaded && events.SequenceEqual(new[] { "loaded" }), "hosting the tree loads its controls (" + string.Join(",", events) + ")");
        panel.RemoveChild(child);
        Check(!child.IsLoaded && events.SequenceEqual(new[] { "loaded", "unloaded" }), "removing a control unloads it (" + string.Join(",", events) + ")");
        var late = new T.Controls.Border();
        panel.Add(late);
        Check(late.IsLoaded, "a control added to a hosted tree is loaded at once");

        var flyoutContent = new T.Controls.Border { Width = 20, Height = 10 };
        var flyout = new T.Controls.Flyout { Content = flyoutContent };
        var target = new T.Controls.Border { Height = 20, Background = new T.Styling.SolidColorBrush(Color.Gray) };
        target.ContextFlyout = flyout;
        var root = new T.Layout.StackPanel();
        root.Add(new T.Controls.Border { Height = 40 });
        root.Add(target);
        var flyoutHost = Host(root, 100, 100);
        flyoutHost.MovePointer(new Vector2(50, 50));
        flyoutHost.ClickSecondary();
        Check(flyout.IsOpen && ReferenceEquals(flyout.Target, target), "a secondary click opens the control's ContextFlyout at it");
        Check(flyoutContent.IsLoaded, "an open flyout's content is loaded");
    }

    // Visual: ZIndex (drawing and hit order), RenderTransformOrigin, VisualParent.
    static void VisualParityChecks()
    {
        var grid = new T.Layout.Grid();
        var low = new T.Controls.Border { Background = new T.Styling.SolidColorBrush(Color.Red), ContextFlyout = new T.Controls.Flyout(), ZIndex = 1 };
        var high = new T.Controls.Border { Background = new T.Styling.SolidColorBrush(Color.Blue), ContextFlyout = new T.Controls.Flyout() };
        grid.AddChild(low);
        grid.AddChild(high);
        Check(ReferenceEquals(low.VisualParent, grid), "Visual.VisualParent is the parent");
        var host = Host(grid, 40, 40);
        var sprites = new List<MySprite>();
        host.InvalidateFrame();
        host.Draw(sprites);
        int red = sprites.FindLastIndex(sp => sp.Color == Color.Red), blue = sprites.FindLastIndex(sp => sp.Color == Color.Blue);
        Check(red >= 0 && blue >= 0 && red > blue, "a sibling with a higher ZIndex is drawn above one added after it (red " + red + ", blue " + blue + ")");
        host.MovePointer(new Vector2(20, 20));
        Check(low.IsPointerOver && !high.IsPointerOver, "the sibling with the higher ZIndex takes the pointer");

        Func<string, Vector2?> scaledPosition = origin =>
        {
            var box = new T.Controls.Border
            {
                Width = 20, Height = 20, HorizontalAlignment = T.Core.HorizontalAlignment.Left, VerticalAlignment = T.Core.VerticalAlignment.Top,
                Background = new T.Styling.SolidColorBrush(Color.Green), RenderTransform = T.Styling.Transform.Parse("scale(0.5)"),
            };
            if (origin != null)
                box.RenderTransformOrigin = T.Styling.RelativePoint.Parse(origin);
            var frame = new List<MySprite>();
            var holder = new T.Layout.Grid();
            holder.AddChild(box);
            Host(holder, 40, 40).Draw(frame);
            var sprite = frame.LastOrDefault(sp => sp.Color == Color.Green);
            return sprite.Position;
        };
        Vector2? center = scaledPosition(null), corner = scaledPosition("0%,0%");
        Check(center.HasValue && corner.HasValue && corner.Value.X < center.Value.X - 2f && corner.Value.Y < center.Value.Y - 2f,
            "RenderTransformOrigin 0%,0% scales toward the top-left corner (" + corner + " vs centered " + center + ")");
    }

    // InputElement: Focusable, IsHitTestVisible, IsTabStop, TabIndex (Tab navigation), IsKeyboardFocusWithin.
    static void InputElementParityChecks()
    {
        var panel = new T.Layout.StackPanel();
        var first = new T.Controls.Button { Content = "1", Height = 10 };
        var second = new T.Controls.Button { Content = "2", Height = 10, TabIndex = 0 };
        var skipped = new T.Controls.Button { Content = "3", Height = 10, IsTabStop = false };
        var plain = new T.Controls.Border { Height = 10, Focusable = true };
        panel.Add(first);
        panel.Add(second);
        panel.Add(skipped);
        panel.Add(plain);
        Check(first.Focusable && !new T.Controls.Border().Focusable, "Focusable defaults to the control's own default (a button yes, a border no)");
        var host = Host(panel, 100, 60);
        var input = new ScriptedInput();
        Check(plain.Focus() && plain.IsFocused && panel.IsKeyboardFocusWithin, "a border made Focusable takes focus; its panel has IsKeyboardFocusWithin");
        input.Press(host, T.Core.Input.Key.Tab);
        Check(second.IsFocused, "Tab goes to the lowest TabIndex first (" + host.VisualTree.FocusedElement + ")");
        input.Press(host, T.Core.Input.Key.Tab);
        Check(first.IsFocused, "Tab then goes in tree order");
        input.Press(host, T.Core.Input.Key.Tab);
        Check(plain.IsFocused, "Tab skips a control with IsTabStop false");
        input.Held.Add(T.Core.Input.Key.Shift);
        input.Press(host, T.Core.Input.Key.Tab);
        input.Held.Clear();
        Check(first.IsFocused, "Shift+Tab goes back");
        first.Focusable = false;
        Check(!first.Focus(), "a button with Focusable false refuses focus");

        var grid = new T.Layout.Grid();
        var below = new T.Controls.Border { ContextFlyout = new T.Controls.Flyout() };
        var above = new T.Controls.Border { ContextFlyout = new T.Controls.Flyout(), IsHitTestVisible = false };
        grid.AddChild(below);
        grid.AddChild(above);
        var hitHost = Host(grid, 40, 40);
        hitHost.MovePointer(new Vector2(20, 20));
        Check(below.IsPointerOver && !above.IsPointerOver, "the pointer passes through an element with IsHitTestVisible false");
    }
}
