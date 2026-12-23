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
}
