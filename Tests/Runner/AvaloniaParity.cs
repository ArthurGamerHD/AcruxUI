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
        TextBlockParityChecks();
        TextBoxParityChecks();
        GridParityChecks();
        BorderParityChecks();
        ImageParityChecks();
        ThumbParityChecks();
        GridSplitterParityChecks();
        ExpanderChecks();
        LabelParityChecks();
        LayoutTransformParityChecks();
        ToolTipParityChecks();
        InputEventChecks();
        PointerEventChecks();
        ShapeParityChecks();
        ListBoxParityChecks();
        MenuParityChecks();
        NumericUpDownParityChecks();
        FlyoutParityChecks();
        DataTemplatesParityChecks();
        PointerCaptureChecks();
        TranslateAndHitTestChecks();
        TabControlParityChecks();
        CarouselSwipeChecks();
        RotateCenterChecks();
        SolidBrushOpacityChecks();
        ImageBrushMarkupChecks();
        TemplatePartStyleChecks();
        MultilineTextBoxChecks();
        TextBoxClipboardChecks();
        TextBoxCaretAndAlignmentChecks();
        AlignmentAndTemplateAppliedChecks();
        ButtonContentTemplateChecks();
        UserControlContentChecks();
        ToolTipContentChecks();
        ItemAndScrollContentChecks();
        TabItemContentChecks();
        LabelContentChecks();
        SelectedValueChecks();
        TextSearchChecks();
        ContentPresenterTextChecks();
        VirtualizingStackPanelChecks();
        TransitionsChecks();
        KnobTransitionsChecks();
        MenuItemsSourceChecks();
        FloatingPlaceholderChecks();
        TextDecorationStrokeChecks();
        MenuChromeChecks();
        InlineElementChecks();
        TextPresenterChecks();
        FocusAdornerChecks();
        CustomPlacementChecks();
        AccessKeyChecks();
        ComboBoxItemsPanelChecks();
        MenuItemsPanelChecks();
        HoldingChecks();
        FocusChangingChecks();
        SnapPointsChecks();
        WindowSizeChecks();
        LabelBorderChecks();
        ListBoxScrollChecks();
    }

    // Lays out one element alone (top-left, its own size) and returns the frame's sprites.
    static List<MySprite> Frame(T.Core.VisualElement element, float width = 200, float height = 100)
    {
        var holder = new T.Layout.Grid();
        element.HorizontalAlignment = T.Core.HorizontalAlignment.Left;
        element.VerticalAlignment = T.Core.VerticalAlignment.Top;
        holder.AddChild(element);
        var frame = new List<MySprite>();
        var host = Host(holder, width, height);
        host.InvalidateFrame();
        host.Draw(frame);
        return frame;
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

        // One pass typing the text.
        public void Type(T.Lcd.LcdGuiHost host, string text)
        {
            Text = text;
            host.VisualTree.HandleInput(this);
            Text = "";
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

    // TextBlock: FontWeight, FontStyle, Padding, MaxLines, LineHeight, LineSpacing, TextDecorations, Background.
    static void TextBlockParityChecks()
    {
        var bold = new T.Controls.TextBlock { Text = "bold", FontWeight = T.Controls.Documents.FontWeight.Bold, FontStyle = T.Controls.Documents.FontStyle.Italic };
        var boldSprite = Frame(bold).FirstOrDefault(sp => sp.Data == "bold");
        Check(boldSprite.FontId == "White-Bold-Italic", "FontWeight Bold with FontStyle Italic draws the family's -Bold-Italic variant (" + boldSprite.FontId + ")");

        var plain = new T.Controls.TextBlock { Text = "pad" };
        Frame(plain);
        var padded = new T.Controls.TextBlock { Text = "pad", Padding = new Vector4(5, 3, 7, 2) };
        var paddedSprite = Frame(padded).FirstOrDefault(sp => sp.Data == "pad");
        Check(Math.Abs(padded.DesiredSize.X - plain.DesiredSize.X - 12f) < .01f && Math.Abs(padded.DesiredSize.Y - plain.DesiredSize.Y - 5f) < .01f,
            "Padding adds to the desired size (" + plain.DesiredSize + " -> " + padded.DesiredSize + ")");
        Check(paddedSprite.Position.HasValue && paddedSprite.Position.Value.X >= 5f, "Padding moves the text in (" + paddedSprite.Position + ")");

        var limited = new T.Controls.TextBlock { Text = "one\ntwo\nthree", MaxLines = 2 };
        var limitedSprites = Frame(limited);
        Check(limitedSprites.Any(sp => sp.Data == "one\ntwo") && !limitedSprites.Any(sp => sp.Data != null && sp.Data.Contains("three")),
            "MaxLines keeps only the first lines (" + string.Join("|", limitedSprites.Select(sp => sp.Data)) + ")");

        var spaced = new T.Controls.TextBlock { Text = "a\nb", LineHeight = 20 };
        var spacedSprites = Frame(spaced).Where(sp => sp.Data == "a" || sp.Data == "b").ToList();
        Check(spacedSprites.Count == 2 && Math.Abs(spacedSprites[1].Position.Value.Y - spacedSprites[0].Position.Value.Y - 20f) < .01f &&
              Math.Abs(spaced.DesiredSize.Y - 40f) < .01f,
            "LineHeight places each line its height apart (" + string.Join(", ", spacedSprites.Select(sp => sp.Position)) + ", height " + spaced.DesiredSize.Y + ")");
        var gapped = new T.Controls.TextBlock { Text = "a\nb", LineSpacing = 4 };
        Frame(gapped);
        var single = new T.Controls.TextBlock { Text = "a" };
        Frame(single);
        Check(Math.Abs(gapped.DesiredSize.Y - (2f * single.DesiredSize.Y + 4f)) < .05f,
            "LineSpacing adds space between lines (line " + single.DesiredSize.Y + ", two lines " + gapped.DesiredSize.Y + ")");

        var underlined = new T.Controls.TextBlock { Text = "under", Foreground = Color.Yellow, TextDecorations = T.Controls.Documents.TextDecorations.Underline };
        var underSprites = Frame(underlined);
        Check(underSprites.Any(sp => sp.Data == "under") && underSprites.Any(sp => sp.Type == SpriteType.TEXTURE && sp.Color == Color.Yellow),
            "TextDecorations Underline draws a line in the text's color");

        var backed = new T.Controls.TextBlock { Text = "bg", Background = new T.Styling.SolidColorBrush(Color.Purple) };
        Check(Frame(backed).Any(sp => sp.Type == SpriteType.TEXTURE && sp.Color == Color.Purple), "Background fills behind the text");
    }

    // TextBox: selection, IsReadOnly, undo and redo, AcceptsTab, CaretIndex, Watermark.
    static void TextBoxParityChecks()
    {
        var K = new { Left = T.Core.Input.Key.Left, Shift = T.Core.Input.Key.Shift, Control = T.Core.Input.Key.Control };
        var box = new T.Controls.TextBox { Width = 150 };
        var panel = new T.Layout.StackPanel();
        panel.Add(box);
        panel.Add(new T.Controls.Button { Content = "next" });
        var host = Host(panel, 200, 80);
        var input = new ScriptedInput();
        box.Focus();
        input.Type(host, "abc");
        Check(box.Text == "abc" && box.CaretIndex == 3, "typing fills the box (" + box.Text + ")");
        input.Held.Add(K.Shift);
        input.Press(host, K.Left);
        input.Press(host, K.Left);
        input.Held.Clear();
        Check(box.SelectedText == "bc" && box.SelectionStart == 3 && box.SelectionEnd == 1, "Shift+Left selects back from the caret (" + box.SelectedText + ")");
        input.Type(host, "X");
        Check(box.Text == "aX", "typing replaces the selection (" + box.Text + ")");
        input.Held.Add(K.Control);
        input.Press(host, T.Core.Input.Key.Z);
        Check(box.Text == "abc" && box.CanRedo, "Ctrl+Z takes the edit back (" + box.Text + ")");
        input.Press(host, T.Core.Input.Key.Y);
        Check(box.Text == "aX", "Ctrl+Y does it again (" + box.Text + ")");
        input.Press(host, T.Core.Input.Key.A);
        input.Held.Clear();
        Check(box.SelectedText == "aX", "Ctrl+A selects everything");
        input.Press(host, T.Core.Input.Key.Back);
        Check(box.Text == "", "Backspace deletes the selection");
        box.IsReadOnly = true;
        input.Type(host, "no");
        Check(box.Text == "", "a read-only box refuses typing");
        box.IsReadOnly = false;
        box.Text = "hello";
        box.CaretIndex = 2;
        input.Type(host, "-");
        Check(box.Text == "he-llo", "CaretIndex places typing (" + box.Text + ")");
        input.Press(host, T.Core.Input.Key.Tab);
        Check(!box.IsFocused, "Tab leaves a box that does not accept tabs");
        box.Focus();
        box.AcceptsTab = true;
        box.CaretIndex = 0;
        input.Press(host, T.Core.Input.Key.Tab);
        Check(box.IsFocused && box.Text == "\the-llo", "a box with AcceptsTab types a tab and keeps focus");
        box.Watermark = "hint";
        Check(box.PlaceholderText == "hint", "Watermark is PlaceholderText");
        box.SelectAll();
        var frame = new List<MySprite>();
        host.InvalidateFrame();
        host.Draw(frame);
        Check(frame.Any(sp => sp.Color == box.SelectionBrush), "the selection is highlighted with SelectionBrush");
    }

    // TextBox multi-line: AcceptsReturn, Up/Down, line Home/End, \r\n as one break, TextWrapping, MinLines/MaxLines.
    static void MultilineTextBoxChecks()
    {
        var Key = new { Enter = T.Core.Input.Key.Enter, Up = T.Core.Input.Key.Up, Down = T.Core.Input.Key.Down,
            Home = T.Core.Input.Key.Home, End = T.Core.Input.Key.End, Back = T.Core.Input.Key.Back, Control = T.Core.Input.Key.Control };
        var single = new T.Controls.TextBox { Width = 150 };
        var box = new T.Controls.TextBox { Width = 150, AcceptsReturn = true, LineHeight = 20 };
        var panel = new T.Layout.StackPanel();
        panel.Add(single);
        panel.Add(box);
        var host = Host(panel, 200, 400);
        var input = new ScriptedInput();
        single.Focus();
        input.Type(host, "ab");
        input.Press(host, Key.Enter);
        Check(single.Text == "ab", "Enter types nothing without AcceptsReturn (" + single.Text + ")");
        box.Focus();
        input.Type(host, "abc");
        input.Press(host, Key.Enter);
        input.Type(host, "de");
        host.Draw(new List<MySprite>());
        Check(box.Text == "abc\nde" && box.CaretIndex == 6, "AcceptsReturn: Enter types a line break (" + box.Text.Replace("\n", "\\n") + ")");
        Check(box.Bounds.Height > single.Bounds.Height + 5f, "a multi-line box grows with its lines (" + box.Bounds.Height + " vs " + single.Bounds.Height + ")");
        input.Press(host, Key.Up);
        Check(box.CaretIndex == 2, "Up moves to the same place on the line above (" + box.CaretIndex + ")");
        input.Press(host, Key.End);
        Check(box.CaretIndex == 3, "End goes to the end of the caret's line (" + box.CaretIndex + ")");
        input.Press(host, Key.Down);
        input.Press(host, Key.Home);
        Check(box.CaretIndex == 4, "Down then Home goes to the start of the next line (" + box.CaretIndex + ")");
        input.Held.Add(Key.Control);
        input.Press(host, Key.End);
        input.Held.Clear();
        Check(box.CaretIndex == 6, "Ctrl+End goes to the end of the text (" + box.CaretIndex + ")");
        var sprites = new List<MySprite>();
        host.Draw(sprites);
        var lineA = sprites.FirstOrDefault(sp => sp.Data == "abc");
        var lineB = sprites.FirstOrDefault(sp => sp.Data == "de");
        Check(lineA.Data != null && lineB.Data != null && lineB.Position.Value.Y > lineA.Position.Value.Y + 5f,
            "each line is drawn below the one before");
        box.Text = "a\r\nb";
        box.CaretIndex = 3;
        input.Press(host, Key.Back);
        Check(box.Text == "ab", "Backspace takes a \\r\\n line break as one (" + box.Text.Replace("\r", "\\r").Replace("\n", "\\n") + ")");

        float oneLine = single.Bounds.Height;
        box.Text = "1\n2";
        host.Draw(new List<MySprite>());
        float twoLines = box.Bounds.Height;
        box.MaxLines = 2;
        box.Text = "1\n2\n3\n4";
        host.Draw(new List<MySprite>());
        Check(Math.Abs(box.Bounds.Height - twoLines) < 0.5f && twoLines > oneLine, "MaxLines caps the height; more lines scroll (" + box.Bounds.Height + " vs " + twoLines + ")");
        box.MaxLines = 0;
        box.MinLines = 3;
        box.Text = "";
        host.Draw(new List<MySprite>());
        Check(box.Bounds.Height > twoLines + 5f, "MinLines keeps an empty box tall (" + box.Bounds.Height + ")");

        // The test surface measures 0.6 units a character at FontSize 0.72 (about 0.43): a 40-wide box fits about 40.
        var wrapped = new T.Controls.TextBox { Width = 40, MinWidth = 0, TextWrapping = T.Controls.TextWrapping.Wrap, LineHeight = 20,
            Text = "one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen" };
        var wrapPanel = new T.Layout.StackPanel();
        wrapPanel.Add(wrapped);
        var wrapHost = Host(wrapPanel, 200, 300);
        var wrapSprites = new List<MySprite>();
        wrapHost.Draw(wrapSprites);
        var textLines = wrapSprites.Where(sp => sp.Type == SpriteType.TEXT && sp.Data != null && sp.Data.Contains("o")).ToList();
        Check(textLines.Count >= 2 && wrapped.Bounds.Height > oneLine + 5f,
            "TextWrapping wraps long text at words and the box grows (" + wrapped.Bounds + " " + string.Join(" | ", textLines.Select(sp => sp.Data)) + ")");
    }

    // TextBox clipboard: Acrux's own (shared between mods, not the system's): Copy, Cut, Paste, their keys and events.
    static void TextBoxClipboardChecks()
    {
        var K = T.Core.Input.Key.Control;
        var from = new T.Controls.TextBox { Width = 150, Text = "hello world" };
        var to = new T.Controls.TextBox { Width = 150 };
        var panel = new T.Layout.StackPanel();
        panel.Add(from);
        panel.Add(to);
        var host = Host(panel, 200, 120);
        var input = new ScriptedInput();
        from.Focus();
        from.SelectionStart = 0;
        from.SelectionEnd = 5;
        Check(from.CanCopy && from.CanCut, "a selection can be copied and cut");
        input.Held.Add(K);
        input.Press(host, T.Core.Input.Key.C);
        input.Held.Clear();
        to.Focus();
        Check(to.CanPaste, "the copied text can be pasted into another box");
        input.Held.Add(K);
        input.Press(host, T.Core.Input.Key.V);
        input.Held.Clear();
        Check(to.Text == "hello" && to.CaretIndex == 5, "Ctrl+C then Ctrl+V copies between boxes (" + to.Text + ")");
        from.Focus();
        from.SelectionStart = 5;
        from.SelectionEnd = 11;
        input.Held.Add(K);
        input.Press(host, T.Core.Input.Key.X);
        input.Held.Clear();
        Check(from.Text == "hello" && from.CanUndo, "Ctrl+X cuts the selection, undoably (" + from.Text + ")");
        to.Focus();
        to.CaretIndex = 0;
        to.Paste();
        Check(to.Text == " worldhello", "Paste types the cut text at the caret (" + to.Text + ")");

        from.Text = "one\ntwo";
        from.SelectAll();
        from.Copy();
        to.Text = "";
        to.Paste();
        Check(to.Text == "one", "a single-line box pastes the first line only (" + to.Text + ")");
        to.AcceptsReturn = true;
        to.Text = "";
        to.Paste();
        Check(to.Text == "one\ntwo", "a multi-line box pastes every line");
        to.AcceptsReturn = false;
        to.Text = "";
        to.MaxLength = 2;
        to.Paste();
        Check(to.Text == "on", "Paste keeps to MaxLength (" + to.Text + ")");
        to.MaxLength = 0;
        to.IsReadOnly = true;
        Check(!to.CanPaste, "a read-only box cannot paste");
        to.IsReadOnly = false;
        to.Text = "";
        to.PastingFromClipboard += (sender, e) => e.Handled = true;
        to.Paste();
        Check(to.Text == "", "handling PastingFromClipboard cancels the paste");
    }

    // TextBox: CaretBlinkInterval, TextChanging, Horizontal/VerticalContentAlignment.
    static void TextBoxCaretAndAlignmentChecks()
    {
        long frame = 0;
        var queued = new List<Action>();
        var clock = new T.Animation.AnimationController(() => frame, queued.Add, () => { });
        Action<long> runTo = target =>
        {
            for (; frame <= target; frame++)
            {
                Action[] callbacks = queued.ToArray();
                queued.Clear();
                foreach (Action callback in callbacks)
                    callback();
            }
        };
        var box = new T.Controls.TextBox { Width = 150 };
        var panel = new T.Layout.StackPanel { Width = 200 };
        panel.AddChild(box);
        var host = new T.Lcd.LcdGuiHost(SurfaceMock.Create(new Vector2(200, 200)), panel, clock);
        host.Input.KeyboardEnabled = false;
        host.Arrange(new RectangleF(0, 0, 200, 200));
        var shown = typeof(T.Controls.TextBox).GetField("_caretShown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        box.Focus();
        host.Draw(new List<MySprite>());
        runTo(20);
        bool early = (bool)shown.GetValue(box);
        runTo(40);
        bool late = (bool)shown.GetValue(box);
        runTo(70);
        Check(early && !late && (bool)shown.GetValue(box), "the caret blinks every CaretBlinkInterval (500 ms: 30 frames)");
        runTo(40 + 40);
        var input = new ScriptedInput();
        input.Type(host, "a");
        Check((bool)shown.GetValue(box), "typing shows the caret solid again");
        box.CaretBlinkInterval = TimeSpan.Zero;
        runTo(200);
        Check((bool)shown.GetValue(box), "a zero CaretBlinkInterval keeps the caret shown");

        var order = new List<string>();
        box.TextChanging += (sender, e) => order.Add("changing:" + box.Text);
        box.TextChanged = text => order.Add("changed:" + text);
        input.Type(host, "b");
        Check(string.Join(",", order) == "changing:ab,changed:ab", "TextChanging comes before TextChanged (" + string.Join(",", order) + ")");
        box.Text = "set";
        Check(order.Last() == "changing:set", "TextChanging also follows a Text set from code");

        var right = new T.Controls.TextBox { Width = 150, Text = "hi", HorizontalContentAlignment = T.Core.HorizontalAlignment.Right };
        var left = new T.Controls.TextBox { Width = 150, Text = "hi" };
        var bottom = new T.Controls.TextBox { Width = 150, Text = "low", AcceptsReturn = true, MinLines = 3, LineHeight = 20,
            VerticalContentAlignment = T.Core.VerticalAlignment.Bottom };
        var top = new T.Controls.TextBox { Width = 150, Text = "high", AcceptsReturn = true, MinLines = 3, LineHeight = 20 };
        var aligned = new T.Layout.StackPanel();
        aligned.Add(right);
        aligned.Add(left);
        aligned.Add(bottom);
        aligned.Add(top);
        var alignedHost = Host(aligned, 200, 400);
        var sprites = new List<MySprite>();
        alignedHost.Draw(sprites);
        var hiSprites = sprites.Where(sp => sp.Data == "hi").ToList();
        MySprite low = sprites.FirstOrDefault(sp => sp.Data == "low"), high = sprites.FirstOrDefault(sp => sp.Data == "high");
        Check(hiSprites.Count == 2 && hiSprites[0].Position.Value.X > hiSprites[1].Position.Value.X + 50f,
            "HorizontalContentAlignment=Right puts the text at the right");
        Check(low.Data != null && high.Data != null &&
              low.Position.Value.Y - bottom.Bounds.Y > high.Position.Value.Y - top.Bounds.Y + 20f,
            "VerticalContentAlignment=Bottom puts the lines at the bottom of a tall box");
    }

    // TileBrush.AlignmentX/Y and TemplatedControl.TemplateApplied / ApplyTemplate.
    static void AlignmentAndTemplateAppliedChecks()
    {
        var previousSize = T.Lcd.LcdTextureResolver.TextureSize;
        T.Lcd.LcdTextureResolver.TextureSize = name => new Vector2(20, 20);
        List<MySprite> sprites;
        try
        {
            var brush = new T.Styling.ImageBrush("SquareSimple") { Stretch = T.Styling.Stretch.None,
                AlignmentX = T.Styling.AlignmentX.Right, AlignmentY = T.Styling.AlignmentY.Top };
            sprites = Frame(new T.Controls.Border { Width = 100, Height = 60, Background = brush });
        }
        finally
        {
            T.Lcd.LcdTextureResolver.TextureSize = previousSize;
        }
        MySprite image = sprites.LastOrDefault(sp => sp.Type == SpriteType.TEXTURE);
        Check(image.Position.HasValue && Math.Abs(image.Position.Value.X - 90f) < 1f && Math.Abs(image.Position.Value.Y - 10f) < 1f,
            "ImageBrush AlignmentX=Right, AlignmentY=Top place an unstretched image at the top right (" + image.Position + ")");

        var button = new T.Controls.Button { Content = "x" };
        object found = null;
        button.TemplateApplied += (sender, e) => found = e.NameScope.Find("PART_Chrome");
        button.ApplyTemplate();
        Check(found != null && ReferenceEquals(found, button.GetTemplateChild("PART_Chrome")),
            "ApplyTemplate builds the template and TemplateApplied finds its named parts");
    }

    // ContentTemplate on the Button family; value content and DataTemplates up the tree.
    static void ButtonContentTemplateChecks()
    {
        var templated = new T.Controls.Button { Content = 5,
            ContentTemplate = new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "item " + value }) };
        var plain = new T.Controls.Button { Content = "plain" };
        var matched = new T.Controls.CheckBox { Content = 2.5 };
        var panel = new T.Layout.StackPanel();
        panel.DataTemplates.Add(new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "double " + value }, value => value is double));
        panel.Add(templated);
        panel.Add(plain);
        panel.Add(matched);
        var host = Host(panel, 200, 200);
        var sprites = new List<MySprite>();
        host.Draw(sprites);
        Check(sprites.Any(sp => sp.Data == "item 5") && Equals(templated.Content, 5),
            "Button.ContentTemplate builds the view of a value Content, which Content still returns");
        Check(sprites.Any(sp => sp.Data == "plain"), "a string Content without a template is still drawn as text");
        Check(sprites.Any(sp => sp.Data == "double 2.5"), "a value Content is built through a matching DataTemplate up the tree");
        templated.ContentTemplate = null;
        sprites.Clear();
        host.Draw(sprites);
        Check(sprites.Any(sp => sp.Data == "5") && !sprites.Any(sp => sp.Data == "item 5"),
            "clearing ContentTemplate shows the value as text again");
    }

    // UserControl and Window: a value Content, ContentTemplate, Horizontal/VerticalContentAlignment.
    static void UserControlContentChecks()
    {
        var view = new T.Controls.UserControl { Content = "vm",
            ContentTemplate = new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "view of " + value }) };
        var sprites = Frame(view);
        Check(sprites.Any(sp => sp.Data == "view of vm") && Equals(view.Content, "vm"), "UserControl builds a value Content through ContentTemplate");

        var child = new T.Controls.Border { Width = 20, Height = 10 };
        var aligned = new T.Controls.UserControl { Content = child, HorizontalContentAlignment = T.Core.HorizontalAlignment.Right,
            VerticalContentAlignment = T.Core.VerticalAlignment.Bottom };
        Host(aligned, 100, 50);
        Check(Math.Abs(child.Bounds.Right - 100f) < .5f && Math.Abs(child.Bounds.Bottom - 50f) < .5f && Math.Abs(child.Bounds.Width - 20f) < .5f,
            "UserControl content alignment puts its content at the bottom right (" + child.Bounds + ")");

        var legacy = new T.Controls.UserControl();
        var direct = new T.Controls.Border();
        legacy.Child = direct;
        Check(ReferenceEquals(legacy.Content, direct), "a Child set directly is still the UserControl's Content");
    }

    // ToolTip: ContentTemplate, Horizontal/VerticalContentAlignment.
    static void ToolTipContentChecks()
    {
        var tip = new T.Controls.ToolTip { Content = 42,
            ContentTemplate = new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "tip " + value }) };
        var sprites = Frame(tip);
        Check(sprites.Any(sp => sp.Data == "tip 42"), "ToolTip.ContentTemplate builds the view of a value Content");
        tip.ContentTemplate = null;
        sprites = Frame(tip);
        Check(sprites.Any(sp => sp.Data == "42"), "without a template the value is shown as text");
        var box = new T.Controls.Border { Width = 10, Height = 10 };
        var aligned = new T.Controls.ToolTip { Content = box, HorizontalContentAlignment = T.Core.HorizontalAlignment.Right, Width = 80 };
        Host(aligned, 100, 100);
        Check(box.Bounds.Width < 11f && box.Bounds.Right > 60f, "ToolTip.HorizontalContentAlignment=Right puts the content at the right (" + box.Bounds + ")");
    }

    // ListBoxItem and ScrollViewer: Content, ContentTemplate, Horizontal/VerticalContentAlignment.
    static void ItemAndScrollContentChecks()
    {
        var item = new T.Controls.ListBoxItem { Content = 3,
            ContentTemplate = new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "row " + value }) };
        Check(Frame(item).Any(sp => sp.Data == "row 3") && Equals(item.Content, 3), "ListBoxItem builds a value Content through ContentTemplate");

        var inner = new T.Controls.Border { Width = 20, Height = 10 };
        var scroll = new T.Layout.ScrollViewer { Content = inner, HorizontalContentAlignment = T.Core.HorizontalAlignment.Center,
            VerticalContentAlignment = T.Core.VerticalAlignment.Center };
        Host(scroll, 100, 50);
        Check(ReferenceEquals(scroll.Child, inner) && Math.Abs(inner.Bounds.Center.X - 50f) < 1f && Math.Abs(inner.Bounds.Center.Y - 25f) < 1f,
            "ScrollViewer.Content is its child, centered by the content alignments (" + inner.Bounds + ")");
        var text = new T.Layout.ScrollViewer { Content = "words" };
        Check(Frame(text).Any(sp => sp.Data == "words"), "a ScrollViewer shows a text Content");
    }

    // TabItem: ContentTemplate (before the TabControl's), Content, header alignment.
    static void TabItemContentChecks()
    {
        var tabs = new T.Controls.TabControl { ItemsSource = new List<object> { "a", "b" },
            ContentTemplate = new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "page " + value }) };
        var host = Host(tabs, 200, 100);
        var first = (T.Controls.TabItem)tabs.GetContainerAt(0);
        first.ContentTemplate = new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "own " + value });
        var sprites = new List<MySprite>();
        host.Draw(sprites);
        Check(sprites.Any(sp => sp.Data == "own a") && !sprites.Any(sp => sp.Data == "page a"),
            "a TabItem's ContentTemplate builds its page before the TabControl's");
        first.Content = "changed";
        sprites.Clear();
        host.Draw(sprites);
        Check(sprites.Any(sp => sp.Data == "own changed"), "setting the selected TabItem's Content shows it");

        var tab = new T.Controls.TabItem { Header = "hd", Width = 100, Height = 30, HorizontalContentAlignment = T.Core.HorizontalAlignment.Right };
        sprites = Frame(tab);
        MySprite header = sprites.FirstOrDefault(sp => sp.Data == "hd");
        Check(header.Data != null && header.Position.Value.X > 60f, "TabItem.HorizontalContentAlignment=Right puts the header at the right (" + header.Position + ")");
    }

    // Label: Content, ContentTemplate, Horizontal/VerticalContentAlignment.
    static void LabelContentChecks()
    {
        var label = new T.Controls.Label { Content = "Name:", Width = 100, Height = 20 };
        Check(label.Text == "Name:" && Equals(label.Content, "Name:"), "Label.Content text is the label's text");
        var templated = new T.Controls.Label { Content = 9, Width = 100, Height = 20,
            ContentTemplate = new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "nine " + value }) };
        Check(Frame(templated).Any(sp => sp.Data == "nine 9"), "Label.ContentTemplate builds the view of a value Content");
        var right = new T.Controls.Label { Content = "r", Width = 100, Height = 20, HorizontalContentAlignment = T.Core.HorizontalAlignment.Right };
        MySprite drawn = Frame(right).FirstOrDefault(sp => sp.Data == "r");
        Check(drawn.Data != null && drawn.Position.Value.X > 80f, "Label.HorizontalContentAlignment=Right puts the text at the right (" + drawn.Position + ")");
        var legacy = new T.Controls.Label { Text = "old" };
        Check(Equals(legacy.Content, "old"), "a Label's Text set on its own is its Content");
    }

    // SelectedValue on ListBox, ComboBox, TabControl, Carousel; SelectionChanged and SelectedItem on Carousel/TabControl;
    // TabControl.WrapSelection.
    static void SelectedValueChecks()
    {
        var items = new List<object> { "a", "b", "c" };
        var list = new T.Controls.ListBox { ItemsSource = items };
        Host(list, 100, 100);
        list.SelectedValue = "b";
        Check(Equals(list.SelectedItem, "b"), "ListBox.SelectedValue selects the item equal to it");
        list.SelectedIndex = 2;
        Check(Equals(list.SelectedValue, "c"), "ListBox.SelectedValue follows the selection");

        var combo = new T.Controls.ComboBox { ItemsSource = items };
        Host(combo, 100, 100);
        combo.SelectedValue = "c";
        Check(combo.SelectedIndex == 2, "ComboBox.SelectedValue selects the item equal to it");
        combo.SelectedIndex = 0;
        Check(Equals(combo.SelectedValue, "a"), "ComboBox.SelectedValue follows the selection");

        var tabs = new T.Controls.TabControl { ItemsSource = items };
        var changes = new List<string>();
        tabs.SelectionChanged += (o, e) => changes.Add(string.Join("", e.RemovedItems) + ">" + string.Join("", e.AddedItems));
        var tabsHost = Host(tabs, 200, 100);
        tabs.SelectedValue = "c";
        Check(tabs.SelectedIndex == 2 && changes.Last() == "a>c", "TabControl.SelectedValue selects, and SelectionChanged reports it (" + string.Join(",", changes) + ")");
        tabs.WrapSelection = true;
        tabs.GetContainerAt(2).Focus();
        new ScriptedInput().Press(tabsHost, T.Core.Input.Key.Right);
        Check(tabs.SelectedIndex == 0 && Equals(tabs.SelectedValue, "a"), "TabControl.WrapSelection goes from the last tab to the first");

        var carousel = new T.Controls.Carousel { ItemsSource = items };
        int carouselChanges = 0;
        carousel.SelectionChanged += (o, e) => carouselChanges++;
        Host(carousel, 100, 100);
        carousel.SelectedItem = "b";
        Check(carousel.SelectedIndex == 1 && Equals(carousel.SelectedValue, "b") && carouselChanges >= 1,
            "Carousel.SelectedItem shows that item's page, with SelectedValue and SelectionChanged");
    }

    // IsTextSearchEnabled on ComboBox and ListBox; ComboBox.WrapSelection.
    static void TextSearchChecks()
    {
        var items = new List<object> { "Apple", "Banana", "Blueberry", "Cherry" };
        var combo = new T.Controls.ComboBox { ItemsSource = items };
        var comboHost = Host(combo, 100, 100);
        combo.Focus();
        var input = new ScriptedInput();
        input.Type(comboHost, "bl");
        Check(Equals(combo.SelectedItem, "Blueberry"), "typing in a ComboBox selects the first option starting with the typed text (" + combo.SelectedItem + ")");
        combo.IsTextSearchEnabled = false;
        input.Type(comboHost, "c");
        Check(Equals(combo.SelectedItem, "Blueberry"), "IsTextSearchEnabled=false turns the search off");

        combo.SelectedIndex = 3;
        combo.WrapSelection = true;
        combo.IsDropDownOpen = true;
        combo.Focus();
        input.Press(comboHost, T.Core.Input.Key.Down);
        Check(combo.SelectedIndex == 0, "ComboBox.WrapSelection: Down on the last option selects the first (" + combo.SelectedIndex + ")");

        var list = new T.Controls.ListBox { ItemsSource = items, IsTextSearchEnabled = true };
        var listHost = Host(list, 100, 200);
        list.SelectedIndex = 0;
        list.GetContainerAt(0).Focus();
        input.Type(listHost, "ch");
        Check(Equals(list.SelectedItem, "Cherry"), "typing in a ListBox with IsTextSearchEnabled selects the matching item (" + list.SelectedItem + ")");

        var tabs = new T.Controls.TabControl { ItemsSource = new List<object> { "General", "Display", "Sound" }, IsTextSearchEnabled = true };
        var tabsHost = Host(tabs, 300, 100);
        tabs.GetContainerAt(0).Focus();
        input.Type(tabsHost, "so");
        Check(tabs.SelectedIndex == 2, "typing on a tab with IsTextSearchEnabled selects the tab whose header matches (" + tabs.SelectedIndex + ")");

        var many = new List<object>();
        for (int i = 0; i < 40; i++)
            many.Add("option " + i);
        var noScroll = new T.Controls.ComboBox { ItemsSource = many, AutoScrollToSelectedItem = false };
        var scroll = new T.Controls.ComboBox { ItemsSource = many };
        var pair = new T.Layout.StackPanel();
        pair.Add(noScroll);
        pair.Add(scroll);
        Host(pair, 200, 300);
        noScroll.SelectedIndex = scroll.SelectedIndex = 35;
        noScroll.IsDropDownOpen = true;
        scroll.IsDropDownOpen = true;
        var scrollerField = typeof(T.Controls.ComboBox).GetField("_popupScroller", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        float noScrollOffset = ((T.Layout.ScrollViewer)scrollerField.GetValue(noScroll)).Offset.Y;
        float scrollOffset = ((T.Layout.ScrollViewer)scrollerField.GetValue(scroll)).Offset.Y;
        Check(noScrollOffset == 0f && scrollOffset > 0f,
            "ComboBox.AutoScrollToSelectedItem false keeps the opening dropdown at the top (" + noScrollOffset + " vs " + scrollOffset + ")");
    }

    // ContentPresenter: TextAlignment, TextWrapping, TextTrimming, LineHeight, MaxLines for text content.
    static void ContentPresenterTextChecks()
    {
        var presenter = new T.Controls.ContentPresenter { Content = "one two three four five six", Width = 8,
            TextWrapping = T.Controls.TextWrapping.Wrap, MaxLines = 2, TextAlignment = T.Core.HorizontalAlignment.Right, LineHeight = 12 };
        Frame(presenter);
        var text = presenter.Child as T.Controls.TextBlock;
        Check(text != null && text.TextWrapping == T.Controls.TextWrapping.Wrap && text.MaxLines == 2 &&
              text.TextAlignment == T.Core.HorizontalAlignment.Right && text.LineHeight == 12f,
            "ContentPresenter's text settings reach the TextBlock shown for text content");
        Check(Math.Abs(presenter.DesiredSize.Y - 24f) < 1f, "MaxLines=2 with LineHeight=12 keeps text content two lines tall (" + presenter.DesiredSize + ")");
    }

    // VirtualizingStackPanel: Orientation, CacheLength.
    static void VirtualizingStackPanelChecks()
    {
        var items = Enumerable.Range(0, 200).Select(i => (object)("i" + i)).ToList();
        Func<double, T.Controls.ItemsControl> make = cache => new T.Controls.ItemsControl
        {
            ItemsSource = items,
            ItemTemplate = new T.Styling.DataTemplate(value => new T.Controls.Border { Width = 20, Height = 20 }),
            ItemsPanel = new T.Styling.ItemsPanelTemplate(() => new T.Layout.VirtualizingStackPanel
                { Orientation = T.Core.Orientation.Horizontal, CacheLength = cache })
        };
        Func<T.Controls.ItemsControl, int> realized = control => control.ItemsPanelRoot.VisualChildren.Count(c => !(c is T.Core.Control) || ((T.Core.Control)c).IsVisible);
        var plain = make(0);
        var scroll = new T.Layout.ScrollViewer { Content = plain, HorizontalScrollBarVisibility = T.Controls.Primitives.ScrollBarVisibility.Auto };
        Host(scroll, 100, 40);
        var panel = (T.Layout.VirtualizingStackPanel)plain.ItemsPanelRoot;
        Check(panel.DesiredSize.X >= 200 * 20 - 1 && realized(plain) < 20,
            "a horizontal VirtualizingStackPanel stacks items across and realizes only those near the viewport (" + panel.DesiredSize + ", " + realized(plain) + ")");
        var cached = make(2);
        Host(new T.Layout.ScrollViewer { Content = cached, HorizontalScrollBarVisibility = T.Controls.Primitives.ScrollBarVisibility.Auto }, 100, 40);
        Check(realized(cached) > realized(plain) + 8, "CacheLength keeps more items realized past the viewport (" + realized(cached) + " vs " + realized(plain) + ")");
    }

    // Animatable.Transitions: from code, from a style setter, retargeted mid-run.
    static void TransitionsChecks()
    {
        long frame = 0;
        var queued = new List<Action>();
        var clock = new T.Animation.AnimationController(() => frame, queued.Add, () => { });
        Action<long> runTo = target =>
        {
            for (; frame <= target; frame++)
            {
                Action[] callbacks = queued.ToArray();
                queued.Clear();
                foreach (Action callback in callbacks)
                    callback();
            }
        };
        var sheet = T.Styling.StyleSheet.Load(
            "<Styles xmlns=\"https://github.com/ArthurGamerHD/AcruxUI\">" +
            "<Style Selector=\"Border.fade\"><Setter Property=\"Transitions\"><Transitions>" +
            "<BrushTransition Property=\"Background\" Duration=\"0:0:1\" />" +
            "</Transitions></Setter><Setter Property=\"Background\" Value=\"#000000\" /></Style>" +
            "<Style Selector=\"Border.fade.lit\"><Setter Property=\"Background\" Value=\"#FF0000\" /></Style></Styles>");
        var faded = new T.Controls.Border { Width = 10, Height = 10 };
        faded.Classes.Add("fade");
        var opaque = new T.Controls.Border { Width = 10, Height = 10, Opacity = 1f,
            Transitions = new T.Animation.Transitions { new T.Animation.DoubleTransition { Property = T.Core.Control.OpacityProperty,
                Duration = TimeSpan.FromSeconds(1), Easing = T.Animation.EasingMode.Linear } } };
        var panel = new T.Layout.StackPanel { Styles = sheet };
        panel.AddChild(faded);
        panel.AddChild(opaque);
        var host = new T.Lcd.LcdGuiHost(SurfaceMock.Create(new Vector2(100, 100)), panel, clock);
        host.Input.KeyboardEnabled = false;
        host.Arrange(new RectangleF(0, 0, 100, 100));
        host.Draw(new List<MySprite>());

        opaque.Opacity = 0f;
        runTo(30);
        float half = opaque.Opacity;
        runTo(70);
        Check(half > 0.4f && half < 0.6f && opaque.Opacity == 0f,
            "a DoubleTransition on Opacity runs from 1 to 0 over its Duration (" + half + " midway, " + opaque.Opacity + " after)");

        faded.Classes.Add("lit");
        host.Draw(new List<MySprite>());
        long start = frame;
        runTo(start + 30);
        Color mid = faded.Background.FallbackColor;
        Check(mid.R > 90 && mid.R < 165, "a BrushTransition from a style setter blends the Background when a class changes (" + mid + ")");
        faded.Classes.Remove("lit");
        host.Draw(new List<MySprite>());
        runTo(frame + 5);
        Color back = faded.Background.FallbackColor;
        Check(back.R < mid.R + 1, "changing back mid-run turns the transition around from the shown value (" + back + ")");
        runTo(frame + 70);
        Check(faded.Background.FallbackColor.R == 0, "the transition ends on the new value");
    }

    // ToggleSwitch.KnobTransitions times the knob.
    static void KnobTransitionsChecks()
    {
        var position = typeof(T.Controls.ToggleSwitch).GetMethod("GetAnimatedPosition", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Func<T.Controls.ToggleSwitch, int, float> at = (sw, frame) => (float)position.Invoke(sw, new object[] { frame });
        var timed = new T.Controls.ToggleSwitch { KnobTransitions = new T.Animation.Transitions {
            new T.Animation.DoubleTransition { Duration = TimeSpan.FromSeconds(1), Easing = T.Animation.EasingMode.Linear } } };
        at(timed, 0);
        timed.IsChecked = true;
        at(timed, 0);
        float half = at(timed, 30);
        Check(half > 0.45f && half < 0.55f && at(timed, 60) == 1f, "KnobTransitions' Duration and Easing time the knob (" + half + " at half time)");
        var instant = new T.Controls.ToggleSwitch { KnobTransitions = new T.Animation.Transitions() };
        at(instant, 0);
        instant.IsChecked = true;
        at(instant, 0);
        Check(at(instant, 1) == 1f, "empty KnobTransitions move the knob at once");
    }

    // Menu, ContextMenu, MenuItem: ItemsSource, ItemTemplate, ItemCount; ComboBox.ItemCount.
    static void MenuItemsSourceChecks()
    {
        var source = new toolkit::Adk.Mvvm.ObservableList<object> { "Open", "Save" };
        var menu = new T.Controls.Menu { ItemsSource = source };
        Check(menu.ItemCount == 2 && Equals(menu.Items[0].Header, "Open") && Equals(menu.Items[1].DataContext, "Save"),
            "Menu.ItemsSource makes a MenuItem per item, with the item as Header and DataContext");
        source.Add("Quit");
        Check(menu.ItemCount == 3, "the menu follows a collection that reports its changes");
        var context = new T.Controls.ContextMenu { ItemTemplate = new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "> " + value }),
            ItemsSource = new List<object> { "Cut" } };
        Check(context.ItemCount == 1 && context.Items[0].HeaderTemplate != null, "ContextMenu.ItemTemplate becomes the header template of its MenuItems");
        var parent = new T.Controls.MenuItem { ItemsSource = new List<object> { "a", "b" } };
        Check(parent.ItemCount == 2 && parent.HasSubMenu, "MenuItem.ItemsSource fills its submenu");
        var combo = new T.Controls.ComboBox { ItemsSource = new List<object> { 1, 2, 3 } };
        Check(combo.ItemCount == 3, "ComboBox.ItemCount counts its options");
    }

    // TextBox.UseFloatingPlaceholder (and UseFloatingWatermark, its former name).
    static void FloatingPlaceholderChecks()
    {
        var plain = new T.Controls.TextBox { Width = 150, PlaceholderText = "Name", Text = "Bob" };
        var floating = new T.Controls.TextBox { Width = 150, PlaceholderText = "Name", Text = "Bob", UseFloatingWatermark = true };
        var panel = new T.Layout.StackPanel();
        panel.Add(plain);
        panel.Add(floating);
        var host = Host(panel, 200, 200);
        var sprites = new List<MySprite>();
        host.Draw(sprites);
        Check(floating.UseFloatingPlaceholder && floating.Bounds.Height > plain.Bounds.Height,
            "UseFloatingWatermark is UseFloatingPlaceholder, and it takes a strip above the box (" + floating.Bounds.Height + " vs " + plain.Bounds.Height + ")");
        Check(sprites.Count(sp => sp.Data == "Name") == 1 && sprites.Any(sp => sp.Data == "Name" && sp.Position.Value.Y < floating.Bounds.Y + 12f),
            "with text, the floating placeholder shows above it (and the plain one not at all)");
    }

    // TextDecoration: Stroke, StrokeThickness(+Unit), StrokeOffset, StrokeDashArray; Overline.
    static void TextDecorationStrokeChecks()
    {
        var red = new Color(255, 0, 0);
        var text = new T.Controls.TextBlock { Text = "decorated", TextDecorations = new T.Controls.Documents.TextDecorationCollection {
            new T.Controls.Documents.TextDecoration { Location = T.Controls.Documents.TextDecorationLocation.Underline, Stroke = red,
                StrokeThickness = 3, StrokeThicknessUnit = T.Controls.Documents.TextDecorationUnit.Pixel, StrokeOffset = 2,
                StrokeOffsetUnit = T.Controls.Documents.TextDecorationUnit.Pixel } } };
        var sprites = Frame(text);
        var line = sprites.Where(sp => sp.Type == SpriteType.TEXTURE && sp.Color == red).ToList();
        Check(line.Count == 1 && Math.Abs(line[0].Size.Value.Y - 3f) < .01f, "a decoration's Stroke and pixel StrokeThickness draw the line (" + line.Count + ")");

        var dashed = new T.Controls.TextBlock { Text = "dashed text here", FontSize = 4f, TextDecorations = new T.Controls.Documents.TextDecorationCollection {
            new T.Controls.Documents.TextDecoration { Location = T.Controls.Documents.TextDecorationLocation.Overline, Stroke = red,
                StrokeThickness = 1, StrokeThicknessUnit = T.Controls.Documents.TextDecorationUnit.Pixel,
                StrokeDashArray = new List<double> { 2, 2 } } } };
        var dashes = Frame(dashed).Where(sp => sp.Type == SpriteType.TEXTURE && sp.Color == red).ToList();
        Check(dashes.Count > 3, "StrokeDashArray draws the line as dashes (" + dashes.Count + ")");
    }

    // Menu: BorderBrush, BorderThickness, Padding; ContextMenu: Background, BorderBrush, BorderThickness, CornerRadius, Padding.
    static void MenuChromeChecks()
    {
        var plain = new T.Controls.Menu();
        plain.Items.Add(new T.Controls.MenuItem { Header = "File" });
        var padded = new T.Controls.Menu { Padding = new Vector4(5, 3, 5, 3), BorderThickness = new Vector4(1), BorderBrush = new Color(0, 255, 0) };
        padded.Items.Add(new T.Controls.MenuItem { Header = "File" });
        var panel = new T.Layout.StackPanel();
        panel.Add(plain);
        panel.Add(padded);
        var host = Host(panel, 300, 200);
        var sprites = new List<MySprite>();
        host.Draw(sprites);
        Check(Math.Abs(padded.Bounds.Height - plain.Bounds.Height - 8f) < .01f && Math.Abs(padded.Items[0].Bounds.X - padded.Bounds.X - 6f) < .01f,
            "Menu.Padding and BorderThickness inset the items (" + (padded.Bounds.Height - plain.Bounds.Height) + ")");
        Check(sprites.Any(sp => sp.Color == new Color(0, 255, 0)), "Menu.BorderBrush draws the border");
        padded.CornerRadius = new Vector4(4);
        padded.Background = new T.Styling.SolidColorBrush(new Color(70, 71, 72));
        var rounded = new List<MySprite>();
        host.InvalidateFrame();
        host.Draw(rounded);
        Check(rounded.Any(sp => sp.Color == new Color(70, 71, 72)) && rounded.Any(sp => sp.Color == new Color(0, 255, 0)),
            "a Menu with CornerRadius still draws its background and border (rounded)");

        var context = new T.Controls.ContextMenu { Padding = new Vector4(7), BorderBrush = new Color(1, 2, 3) };
        var chrome = (T.Controls.Border)typeof(T.Controls.ContextMenu).GetField("_chrome", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(context);
        Check(chrome.Padding == new Vector4(7) && chrome.BorderBrush == new Color(1, 2, 3), "ContextMenu's chrome properties go to its dropdown");
        context.ClearValue(T.Controls.ContextMenu.PaddingProperty);
        Check(chrome.Padding != new Vector4(7), "a cleared ContextMenu chrome property gives the dropdown back the theme's");
    }

    // Inline: Background, BaselineAlignment, Name, DataContext, Parent, TemplatedParent.
    static void InlineElementChecks()
    {
        var big = new T.Controls.Documents.Run("BIG") { FontSize = 6f };
        var top = new T.Controls.Documents.Run("top") { BaselineAlignment = T.Controls.Documents.BaselineAlignment.Top,
            Background = new T.Styling.SolidColorBrush(new Color(9, 8, 7)), Name = "topRun" };
        var bottom = new T.Controls.Documents.Run("bottom") { BaselineAlignment = T.Controls.Documents.BaselineAlignment.Bottom };
        var span = new T.Controls.Documents.Span { DataContext = "spanData" };
        span.Inlines.Add(top);
        span.Inlines.Add(bottom);
        var text = new T.Controls.TextBlock { DataContext = "blockData" };
        text.Inlines.Add(big);
        text.Inlines.Add(span);
        var sprites = Frame(text);
        MySprite bigSprite = sprites.First(sp => sp.Data == "BIG"), topSprite = sprites.First(sp => sp.Data == "top"),
            bottomSprite = sprites.First(sp => sp.Data == "bottom");
        Check(Math.Abs(topSprite.Position.Value.Y - bigSprite.Position.Value.Y) < .5f && bottomSprite.Position.Value.Y > topSprite.Position.Value.Y + 2f,
            "BaselineAlignment Top and Bottom place the runs at the line's top and bottom (" + topSprite.Position.Value.Y + ", " + bottomSprite.Position.Value.Y + ")");
        Check(sprites.Any(sp => sp.Type == SpriteType.TEXTURE && sp.Color == new Color(9, 8, 7)), "an inline's Background is filled behind it");
        Check(top.Parent == span && span.Parent == text && Equals(top.DataContext, "spanData") && Equals(big.DataContext, "blockData")
            && top.Name == "topRun" && top.TemplatedParent == null, "inlines know their Parent and take its DataContext");
    }

    // TextPresenter: Background, CaretBlinkInterval.
    static void TextPresenterChecks()
    {
        var presenter = new T.Controls.TextPresenter { Text = "abc", Width = 50, Height = 12, Background = new T.Styling.SolidColorBrush(new Color(4, 5, 6)) };
        Check(Frame(presenter).Any(sp => sp.Color == new Color(4, 5, 6)), "TextPresenter.Background is filled behind the text");
        var box = new T.Controls.TextBox { Width = 100, CaretBlinkInterval = TimeSpan.FromMilliseconds(300) };
        Frame(box);
        var inner = Descendants<T.Controls.TextPresenter>(box).FirstOrDefault();
        Check(inner != null && inner.CaretBlinkInterval == TimeSpan.FromMilliseconds(300), "a TextBox keeps its CaretBlinkInterval on its presenter");
    }

    // Control.FocusAdorner: drawn over the element while its focus is visible; set in code or by a style.
    static void FocusAdornerChecks()
    {
        var ring = new Color(250, 0, 250);
        var first = new T.Controls.Button { Content = "one", FocusAdorner = new T.Styling.Template(() =>
            new T.Controls.Border { BorderBrush = ring, BorderThickness = new Vector4(2) }) };
        var second = new T.Controls.Button { Content = "two" };
        var panel = new T.Layout.StackPanel();
        panel.Add(first);
        panel.Add(second);
        var host = Host(panel, 200, 200);
        var sprites = new List<MySprite>();
        host.Draw(sprites);
        Check(!sprites.Any(sp => sp.Color == ring), "no focus adorner without focus");
        host.VisualTree.Focus(first, true);
        sprites.Clear();
        host.InvalidateFrame();
        host.Draw(sprites);
        Check(first.IsFocused && first.IsFocusVisible && sprites.Any(sp => sp.Color == ring && sp.Position.HasValue &&
                sp.Position.Value.Y < first.Bounds.Bottom + 1f),
            "visible focus shows the FocusAdorner over the focused control (" + first.IsFocused + ", " + first.IsFocusVisible + ")");

        // IsTemplateFocusTarget: the adorner surrounds the marked template part.
        var targeted = new T.Controls.Button { Content = "t", Width = 80, Height = 30, FocusAdorner = new T.Styling.Template(() =>
            new T.Controls.Border { BorderBrush = ring, BorderThickness = new Vector4(1) }) };
        var targetedPanel = new T.Layout.StackPanel();
        targetedPanel.Add(targeted);
        var targetedHost = Host(targetedPanel, 200, 200);
        var part = Descendants<T.Controls.ContentPresenter>(targeted).FirstOrDefault();
        if (part != null)
            T.Core.TemplatedControl.SetIsTemplateFocusTarget(part, true);
        targetedHost.VisualTree.Focus(targeted, true);
        var targetedSprites = new List<MySprite>();
        targetedHost.InvalidateFrame();
        targetedHost.Draw(targetedSprites);
        var ringSprites = targetedSprites.Where(sp => sp.Color == ring && sp.Size.HasValue).ToList();
        float ringWidth = ringSprites.Count == 0 ? -1f : ringSprites.Max(sp => sp.Size.Value.X);
        Check(part != null && ringSprites.Count > 0 && ringWidth < targeted.Bounds.Width - .5f,
            "the FocusAdorner surrounds the template part marked IsTemplateFocusTarget (" + ringWidth + " vs " + targeted.Bounds.Width + ")");

        var styled = T.Styling.StyleSheet.Load(
            "<Styles xmlns=\"https://github.com/ArthurGamerHD/AcruxUI\"><Style Selector=\"Button\"><Setter Property=\"FocusAdorner\">" +
            "<Template><Border BorderBrush=\"#0A0B0C\" BorderThickness=\"1\" /></Template></Setter></Style></Styles>");
        var styledButton = new T.Controls.Button { Content = "s" };
        var styledPanel = new T.Layout.StackPanel { Styles = styled };
        styledPanel.Add(styledButton);
        Host(styledPanel, 100, 100);
        var built = styledButton.FocusAdorner == null ? null : styledButton.FocusAdorner.Build() as T.Controls.Border;
        Check(built != null && built.BorderBrush == new Color(10, 11, 12), "a style setter's <Template> sets FocusAdorner");
    }

    // Popup, ContextMenu: CustomPopupPlacementCallback (Placement Custom).
    static void CustomPlacementChecks()
    {
        var target = new T.Controls.Border { Width = 20, Height = 10 };
        var content = new T.Controls.Border { Width = 30, Height = 15 };
        Vector2 seenSize = Vector2.Zero;
        object seenTarget = null;
        var popup = new T.Controls.Primitives.Popup { Child = content, PlacementTarget = target, Placement = T.Controls.Primitives.PlacementMode.Custom,
            CustomPopupPlacementCallback = p =>
            {
                seenSize = p.PopupSize;
                seenTarget = p.Target;
                p.AnchorRectangle = new RectangleF(100, 50, 0, 0);
                p.Anchor = T.Controls.Primitives.PopupAnchor.Top | T.Controls.Primitives.PopupAnchor.Left;
                p.Gravity = T.Controls.Primitives.PopupGravity.Bottom | T.Controls.Primitives.PopupGravity.Right;
                p.Offset = new Vector2(3, 4);
            } };
        var panel = new T.Layout.StackPanel();
        panel.Add(target);
        panel.Add(popup);
        var host = Host(panel, 300, 200);
        popup.Open();
        host.Draw(new List<MySprite>());
        Check(seenSize == new Vector2(30, 15) && seenTarget == target && Math.Abs(content.Bounds.X - 103f) < .01f && Math.Abs(content.Bounds.Y - 54f) < .01f,
            "CustomPopupPlacementCallback places a Custom popup (" + content.Bounds + ", size " + seenSize + ")");
        var menu = new T.Controls.ContextMenu { CustomPopupPlacementCallback = p => { } };
        Check(menu.CustomPopupPlacementCallback != null, "ContextMenu has CustomPopupPlacementCallback");
    }

    // "_File": Alt+F opens the menu, then the letter alone picks an item; keys held with Ctrl or without a menu do not.
    static void MenuAccessKeyChecks()
    {
        int opened = 0, saved = 0, clicked = 0;
        var open = new T.Controls.MenuItem { Header = "_Open" };
        open.Click += (s, e) => opened++;
        var save = new T.Controls.MenuItem { Header = "Save _as" };
        save.Click += (s, e) => saved++;
        var recent = new T.Controls.MenuItem { Header = "_Recent" };
        recent.Items.Add(save);
        var file = new T.Controls.MenuItem { Header = "_File" };
        file.Items.Add(open);
        file.Items.Add(recent);
        var bar = new T.Controls.Menu();
        bar.Items.Add(file);
        bar.Items.Add(new T.Controls.MenuItem { Header = "my__name" });
        var box = new T.Controls.TextBox();
        var button = new T.Controls.Button
        {
            Content = new T.Controls.ContentPresenter { Content = "_Go", RecognizesAccessKey = true }
        };
        button.Click += (s, e) => clicked++;
        var panel = new T.Layout.StackPanel();
        panel.AddChild(bar);
        panel.AddChild(box);
        panel.AddChild(button);
        var host = Host(panel, 400, 400);
        var frame = new List<MySprite>();
        host.InvalidateFrame();
        host.Draw(frame);
        var texts = frame.Where(sp => sp.Type == SpriteType.TEXT).Select(sp => sp.Data).ToList();
        Check(texts.Contains("F") && texts.Contains("my_name") && !texts.Any(t => t.Contains("_File")),
            "a menu header hides its access key marker and '__' shows one '_' (" + string.Join("|", texts) + ")");

        // The sprites Alt adds are the lines under the keys.
        var input = new ScriptedInput();
        Func<int> sprites = () =>
        {
            frame.Clear();
            host.InvalidateFrame();
            host.Draw(frame);
            return frame.Count;
        };
        int plain = sprites();
        input.Press(host, T.Core.Input.Key.Alt);
        bool redraws = host.NeedsRender;
        int underlined = sprites();
        input.Press(host);
        Check(redraws && host.NeedsRender && underlined == plain + 2 && sprites() == plain,
            "access keys are underlined only while Alt is held (" + plain + ", " + underlined + ")");
        input.Press(host, T.Core.Input.Key.Alt);
        host.VisualTree.ReleasePointer();
        Check(sprites() == plain, "and not once the pointer has left the surface");
        Click(host, file);
        int clickedOpen = sprites();
        bar.Close();
        input.Press(host);
        input.Press(host, T.Core.Input.Key.Alt, T.Core.Input.Key.F);
        input.Press(host);
        int keyOpen = sprites();
        bar.Close();
        input.Press(host);
        Check(keyOpen > clickedOpen && sprites() == plain,
            "a menu opened with Alt keeps them until it closes; one opened with the mouse shows none (" + clickedOpen + ", " + keyOpen + ")");

        input.Press(host, T.Core.Input.Key.F);
        input.Press(host, T.Core.Input.Key.Control, T.Core.Input.Key.Alt, T.Core.Input.Key.F);
        input.Press(host);
        Check(!bar.IsOpen, "an access key needs Alt, and Alt alone");
        host.VisualTree.Focus(box);
        input.Text = "f";
        input.Press(host, T.Core.Input.Key.Alt, T.Core.Input.Key.F);
        input.Text = "";
        input.Press(host);
        Check(bar.IsOpen && file.IsSubMenuOpen && string.IsNullOrEmpty(box.Text), "Alt+F opens _File from a text box, typing nothing");
        input.Press(host, T.Core.Input.Key.R);
        input.Press(host);
        Check(recent.IsSubMenuOpen, "in an open menu the letter alone opens a submenu");
        input.Press(host, T.Core.Input.Key.A);
        input.Press(host);
        Check(saved == 1 && opened == 0 && !bar.IsOpen, "and picks an item, closing the menu");
        open.IsEnabled = false;
        input.Press(host, T.Core.Input.Key.Alt, T.Core.Input.Key.F);
        input.Press(host);
        input.Press(host, T.Core.Input.Key.O);
        input.Press(host);
        Check(opened == 0 && bar.IsOpen, "a disabled item's key does nothing");
        bar.Close();
        input.Press(host, T.Core.Input.Key.Alt, T.Core.Input.Key.G);
        Check(clicked == 1, "Alt and the key click a button whose content recognizes access keys");
    }

    // ContentPresenter.RecognizesAccessKey.
    static void AccessKeyChecks()
    {
        var presenter = new T.Controls.ContentPresenter { Content = "_Save as__copy", RecognizesAccessKey = true };
        var sprites = Frame(presenter);
        var texts = sprites.Where(sp => sp.Type == SpriteType.TEXT).Select(sp => sp.Data).ToList();
        Check(string.Concat(texts).Replace(" ", "") == "Saveas_copy" && texts.Contains("S"),
            "RecognizesAccessKey drops the marker and sets the key apart (" + string.Join("|", texts) + ")");
        var plain = new T.Controls.ContentPresenter { Content = "_Save" };
        Check(Frame(plain).Any(sp => sp.Data == "_Save"), "without it the text shows as is");
    }

    // ComboBox.ItemsPanel.
    static void ComboBoxItemsPanelChecks()
    {
        var combo = new T.Controls.ComboBox { Width = 200, ItemsSource = new List<object> { "a", "b", "c", "d" },
            ItemsPanel = new T.Styling.ItemsPanelTemplate(() => new T.Layout.UniformGrid { Columns = 2 }) };
        var host = Host(combo, 300, 400);
        combo.IsDropDownOpen = true;
        host.Draw(new List<MySprite>());
        var items = (System.Collections.IList)typeof(T.Controls.ComboBox).GetField("_items",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(combo);
        var first = (T.Core.VisualElement)items[0];
        var second = (T.Core.VisualElement)items[1];
        var third = (T.Core.VisualElement)items[2];
        Check(Math.Abs(first.Bounds.Y - second.Bounds.Y) < .01f && second.Bounds.X > first.Bounds.X && third.Bounds.Y > first.Bounds.Y,
            "ComboBox.ItemsPanel lays the options out in its panel (" + first.Bounds + ", " + second.Bounds + ")");
        combo.ItemsPanel = null;
        host.Draw(new List<MySprite>());
        Check(second.Bounds.Y > first.Bounds.Y, "without it the options stack again");
    }

    // Menu, ContextMenu, MenuItem: ItemsPanel.
    static void MenuItemsPanelChecks()
    {
        var menu = new T.Controls.Menu();
        menu.Items.Add(new T.Controls.MenuItem { Header = "File" });
        menu.Items.Add(new T.Controls.MenuItem { Header = "Edit" });
        var host = Host(menu, 300, 200);
        Check(Math.Abs(menu.Items[0].Bounds.Y - menu.Items[1].Bounds.Y) < .01f, "a menu bar lays its items in a row");
        menu.ItemsPanel = new T.Styling.ItemsPanelTemplate(() => new T.Layout.StackPanel());
        host.Draw(new List<MySprite>());
        Check(menu.Items[1].Bounds.Y > menu.Items[0].Bounds.Y && menu.Items[0].Parent is T.Layout.StackPanel,
            "Menu.ItemsPanel lays the items out in its panel (" + menu.Items[0].Bounds + ", " + menu.Items[1].Bounds + ")");
        menu.ItemsPanel = null;
        host.Draw(new List<MySprite>());
        Check(menu.Items[0].Parent == menu && Math.Abs(menu.Items[0].Bounds.Y - menu.Items[1].Bounds.Y) < .01f, "cleared, the row is back");

        var context = new T.Controls.ContextMenu { ItemsPanel = new T.Styling.ItemsPanelTemplate(() => new T.Layout.UniformGrid { Columns = 2 }) };
        context.Items.Add(new T.Controls.MenuItem { Header = "Cut" });
        Check(context.Items[0].Parent is T.Layout.UniformGrid, "ContextMenu.ItemsPanel holds the items");
        var parent = new T.Controls.MenuItem { Header = "More" };
        parent.Items.Add(new T.Controls.MenuItem { Header = "One" });
        parent.ItemsPanel = new T.Styling.ItemsPanelTemplate(() => new T.Layout.WrapPanel());
        Check(parent.Items[0].Parent is T.Layout.WrapPanel, "MenuItem.ItemsPanel holds the submenu's items");
    }

    // Gestures.Holding: IsHoldingEnabled, IsHoldWithMouseEnabled.
    static void HoldingChecks()
    {
        var target = new T.Controls.Button { Content = "hold", Width = 50, Height = 50 };
        var panel = new T.Layout.StackPanel();
        panel.Add(target);
        var host = Host(panel, 100, 100);
        var states = new List<T.Core.Input.HoldingState>();
        panel.Holding += (sender, e) => states.Add(e.HoldingState);
        var input = new ScriptedInput { Pointer = target.Bounds.Center };
        Action hold = () =>
        {
            input.Primary = input.NewPrimary = true;
            host.VisualTree.HandleInput(input);
            input.NewPrimary = false;
            System.Threading.Thread.Sleep(550);
            host.VisualTree.HandleInput(input);
            input.Primary = false;
            input.NewPrimaryReleased = true;
            host.VisualTree.HandleInput(input);
            input.NewPrimaryReleased = false;
        };
        hold();
        Check(states.Count == 0, "a held mouse press raises no Holding unless IsHoldWithMouseEnabled (as Avalonia)");
        panel.IsHoldWithMouseEnabled = true;
        hold();
        Check(states.SequenceEqual(new[] { T.Core.Input.HoldingState.Started, T.Core.Input.HoldingState.Completed }),
            "with IsHoldWithMouseEnabled on a container, holding starts after the hold time and completes on release (" + string.Join(",", states) + ")");
        states.Clear();
        target.IsHoldingEnabled = false;
        hold();
        Check(states.Count == 0, "IsHoldingEnabled false turns it off");
        target.IsHoldingEnabled = true;
        input.Primary = input.NewPrimary = true;
        host.VisualTree.HandleInput(input);
        input.NewPrimary = false;
        System.Threading.Thread.Sleep(550);
        host.VisualTree.HandleInput(input);
        input.Pointer = target.Bounds.Center + new Vector2(10, 0);
        host.VisualTree.HandleInput(input);
        input.Primary = false;
        input.NewPrimaryReleased = true;
        host.VisualTree.HandleInput(input);
        Check(states.SequenceEqual(new[] { T.Core.Input.HoldingState.Started, T.Core.Input.HoldingState.Cancelled }),
            "moving away cancels a started hold (" + string.Join(",", states) + ")");
    }

    // InputElement: LosingFocus, GettingFocus (cancel, redirect).
    static void FocusChangingChecks()
    {
        var a = new T.Controls.Button { Content = "a" };
        var b = new T.Controls.Button { Content = "b" };
        var c = new T.Controls.Button { Content = "c" };
        var panel = new T.Layout.StackPanel();
        panel.Add(a);
        panel.Add(b);
        panel.Add(c);
        var host = Host(panel, 100, 100);
        var log = new List<string>();
        panel.LosingFocus += (sender, e) => log.Add("losing " + ((T.Controls.Button)e.OldFocusedElement).Content);
        panel.GettingFocus += (sender, e) => log.Add("getting " + ((T.Controls.Button)e.NewFocusedElement).Content);
        a.Focus();
        b.Focus();
        Check(b.IsFocused && string.Join(",", log) == "getting a,losing a,getting b", "LosingFocus then GettingFocus are raised before focus moves (" + string.Join(",", log) + ")");
        Action<object, T.Core.Input.FocusChangingEventArgs> cancel = (sender, e) => e.Cancel = true;
        c.GettingFocus += cancel;
        c.Focus();
        Check(b.IsFocused && !c.IsFocused, "Cancel in GettingFocus keeps focus where it was");
        c.GettingFocus -= cancel;
        b.LosingFocus += (sender, e) => { if (e.NewFocusedElement == c) e.NewFocusedElement = a; };
        c.Focus();
        Check(a.IsFocused && !c.IsFocused, "setting NewFocusedElement redirects focus");
    }

    // StackPanel snap points; ScrollViewer snapping on the wheel.
    static void SnapPointsChecks()
    {
        var stack = new T.Layout.StackPanel();
        for (int i = 0; i < 10; i++)
            stack.Add(new T.Controls.Border { Height = 30 });
        var viewer = new T.Layout.ScrollViewer { Child = stack, Height = 50, Width = 100,
            VerticalSnapPointsType = T.Controls.Primitives.SnapPointsType.MandatorySingle };
        var host = Host(viewer, 100, 50);
        var points = stack.GetIrregularSnapPoints(T.Core.Orientation.Vertical, T.Controls.Primitives.SnapPointsAlignment.Near);
        Check(points.Count == 10 && Math.Abs(points[1] - 30d) < .01d, "StackPanel reports each item's start as a snap point (" + string.Join(",", points) + ")");
        double first;
        double interval = stack.GetRegularSnapPoints(T.Core.Orientation.Vertical, T.Controls.Primitives.SnapPointsAlignment.Center, out first);
        Check(Math.Abs(interval - 30d) < .01d && Math.Abs(first - 15d) < .01d, "and regular ones at the first item's size");
        var input = new ScriptedInput { Pointer = new Vector2(50, 25), Wheel = -120 };
        host.VisualTree.HandleInput(input);
        Check(Math.Abs(viewer.Offset.Y - 30f) < .01f, "MandatorySingle: one wheel step goes to the next snap point (" + viewer.Offset.Y + ")");
        host.VisualTree.HandleInput(input);
        Check(Math.Abs(viewer.Offset.Y - 60f) < .01f, "and the next (" + viewer.Offset.Y + ")");
        int changed = 0;
        stack.VerticalSnapPointsChanged += (sender, e) => changed++;
        ((T.Controls.Border)stack.VisualChildren[0]).Height = 40;
        host.Draw(new List<MySprite>());
        Check(changed == 1, "VerticalSnapPointsChanged is raised when an item's size changes (" + changed + ")");

        var virtualList = new T.Controls.ListBox { ItemsSource = Enumerable.Range(0, 50).Select(i => (object)("row " + i)).ToList(),
            ItemsPanel = new T.Styling.ItemsPanelTemplate(() => new T.Layout.VirtualizingStackPanel()) };
        Host(virtualList, 100, 80);
        var panelOfList = Descendants<T.Layout.VirtualizingStackPanel>(virtualList).FirstOrDefault();
        var listPoints = panelOfList == null ? null : panelOfList.GetIrregularSnapPoints(T.Core.Orientation.Vertical, T.Controls.Primitives.SnapPointsAlignment.Near);
        Check(listPoints != null && listPoints.Count == 50 && listPoints[1] > 0d, "VirtualizingStackPanel reports a snap point per item, realized or not");
    }

    // Window (TopLevel): ClientSize, FrameSize.
    static void WindowSizeChecks()
    {
        var window = new T.Controls.Window { Title = "w", Width = 200, Height = 150 };
        Check(window.FrameSize == null, "FrameSize is null before layout");
        Host(window, 400, 300);
        Check(window.FrameSize.HasValue && window.FrameSize.Value.X >= window.ClientSize.X && window.FrameSize.Value.Y > window.ClientSize.Y &&
              window.ClientSize.X > 0f, "ClientSize is the area inside the frame and title bar (" + window.ClientSize + " in " + window.FrameSize + ")");
    }

    // Label: BorderBrush, BorderThickness, CornerRadius.
    static void LabelBorderChecks()
    {
        var plain = new T.Controls.Label { Content = "name" };
        var bordered = new T.Controls.Label { Content = "name", BorderThickness = new Vector4(3), BorderBrush = new Color(1, 200, 3),
            Background = new T.Styling.SolidColorBrush(new Color(9, 9, 90)), CornerRadius = new Vector4(4) };
        var panel = new T.Layout.StackPanel();
        panel.Add(plain);
        panel.Add(bordered);
        var host = Host(panel, 200, 200);
        var sprites = new List<MySprite>();
        host.Draw(sprites);
        Check(Math.Abs(bordered.DesiredSize.Y - plain.DesiredSize.Y - 6f) < .01f, "a label's BorderThickness moves its text in (" + bordered.DesiredSize + " vs " + plain.DesiredSize + ")");
        Check(sprites.Any(sp => sp.Color == new Color(1, 200, 3)) && sprites.Any(sp => sp.Color == new Color(9, 9, 90)),
            "the border and background are drawn");
    }

    // ListBox.Scroll.
    static void ListBoxScrollChecks()
    {
        var list = new T.Controls.ListBox { ItemsSource = new List<object> { "a" } };
        Check(list.Scroll == null, "a list outside any scroll viewer has no Scroll");
        var viewer = new T.Layout.ScrollViewer { Child = list };
        Check(list.Scroll == viewer, "ListBox.Scroll is the scroll viewer around it");
    }

    // Grid: ColumnSpacing, RowSpacing, ShowGridLines.
    static void GridParityChecks()
    {
        var grid = new T.Layout.Grid { ColumnSpacing = 10, RowSpacing = 4 };
        grid.ColumnDefinitions = new[] { T.Layout.GridLength.Star, T.Layout.GridLength.Star };
        grid.RowDefinitions = new[] { new T.Layout.GridLength(20), new T.Layout.GridLength(20) };
        var a = new T.Controls.Border();
        var b = new T.Controls.Border();
        var wide = new T.Controls.Border();
        T.Layout.Grid.SetColumn(b, 1);
        T.Layout.Grid.SetRow(wide, 1);
        T.Layout.Grid.SetColumnSpan(wide, 2);
        grid.AddChild(a);
        grid.AddChild(b);
        grid.AddChild(wide);
        Host(grid, 110, 60);
        Check(Math.Abs(a.Bounds.Width - 50f) < .01f && Math.Abs(b.Bounds.X - 60f) < .01f && Math.Abs(b.Bounds.Width - 50f) < .01f,
            "ColumnSpacing leaves a gap between columns (" + a.Bounds + ", " + b.Bounds + ")");
        Check(Math.Abs(wide.Bounds.Y - 24f) < .01f && Math.Abs(wide.Bounds.Width - 110f) < .01f,
            "RowSpacing leaves a gap between rows and a span covers the column gap (" + wide.Bounds + ")");
        var sized = new T.Layout.Grid { ColumnSpacing = 6 };
        sized.ColumnDefinitions = new[] { new T.Layout.GridLength(10), new T.Layout.GridLength(10), new T.Layout.GridLength(10) };
        Frame(sized);
        Check(Math.Abs(sized.DesiredSize.X - 42f) < .01f, "the gaps add to the desired size (" + sized.DesiredSize + ")");
        var lined = new T.Layout.Grid { ShowGridLines = true, Width = 40, Height = 40 };
        lined.ColumnDefinitions = new[] { T.Layout.GridLength.Star, T.Layout.GridLength.Star };
        Check(Frame(lined).Any(sp => sp.Color == new Color(255, 255, 0, 200)), "ShowGridLines draws the boundaries");
    }

    // Border: BoxShadow (offset, spread, blur, several shadows, inset ones skipped).
    static void BorderParityChecks()
    {
        var parsed = T.Media.BoxShadows.Parse("inset 1 1 2 3 Red, 4 5 6 7 #80102030");
        Check(parsed.Count == 2 && parsed[0].IsInset && parsed[1].OffsetX == 4f && parsed[1].OffsetY == 5f && parsed[1].Blur == 6f &&
              parsed[1].Spread == 7f && parsed[1].Color == new Color(0x10, 0x20, 0x30, 0x80), "BoxShadows parses Avalonia's syntax (" + parsed + ")");
        var shadowColor = new Color(10, 20, 30);
        var sharp = new T.Controls.Border { Width = 10, Height = 10, Background = new T.Styling.SolidColorBrush(Color.White),
            BoxShadow = T.Media.BoxShadows.Parse("3 4 0 1 #FF0A141E") };
        var shadow = Frame(sharp, 40, 40).Where(sp => sp.Color == shadowColor).ToList();
        Check(shadow.Count == 1 && Math.Abs(shadow[0].Size.Value.X - 12f) < .01f,
            "a BoxShadow is drawn offset and grown by its spread (" + string.Join(", ", shadow.Select(sp => sp.Position + " " + sp.Size)) + ")");
        var soft = new T.Controls.Border { Width = 10, Height = 10, Background = new T.Styling.SolidColorBrush(Color.White),
            BoxShadow = T.Media.BoxShadows.Parse("0 0 8 0 #FF0A141E") };
        var layers = Frame(soft, 40, 40).Where(sp => sp.Color.HasValue && sp.Color.Value.R == 10 && sp.Color.Value.G == 20 && sp.Color.Value.B == 30).ToList();
        Check(layers.Count == 4 && layers[0].Size.Value.X > layers[3].Size.Value.X, "a blurred BoxShadow fades out in layers (" + layers.Count + ")");
        var inset = new T.Controls.Border { Width = 10, Height = 10, BoxShadow = T.Media.BoxShadows.Parse("inset 0 0 0 0 #FF0A141E") };
        Check(!Frame(inset, 40, 40).Any(sp => sp.Color == shadowColor), "an inset BoxShadow alone draws nothing");
    }

    // Image: StretchDirection.
    static void ImageParityChecks()
    {
        var previous = T.Lcd.LcdTextureResolver.TextureSize;
        var previousDefined = T.Lcd.LcdTextureResolver.IsTextureDefined;
        T.Lcd.LcdTextureResolver.TextureSize = name => new Vector2(10, 10);
        T.Lcd.LcdTextureResolver.IsTextureDefined = name => name == "SquareSimple";
        try
        {
            var down = new T.Controls.Image { Source = "SquareSimple", Width = 40, Height = 40, StretchDirection = T.Styling.StretchDirection.DownOnly };
            var sprite = Frame(down, 60, 60).FirstOrDefault(sp => sp.Data == "SquareSimple");
            Check(sprite.Size.HasValue && Math.Abs(sprite.Size.Value.X - 10f) < .01f,
                "StretchDirection DownOnly keeps a small source at its size (" + sprite.Size + ")");
            var both = new T.Controls.Image { Source = "SquareSimple", Width = 40, Height = 40 };
            sprite = Frame(both, 60, 60).FirstOrDefault(sp => sp.Data == "SquareSimple");
            Check(sprite.Size.HasValue && Math.Abs(sprite.Size.Value.X - 40f) < .01f, "StretchDirection Both grows it (" + sprite.Size + ")");
            var up = new T.Controls.Image { Source = "SquareSimple", Width = 5, Height = 5, StretchDirection = T.Styling.StretchDirection.UpOnly };
            sprite = Frame(up, 60, 60).FirstOrDefault(sp => sp.Data == "SquareSimple");
            Check(sprite.Size.HasValue && Math.Abs(sprite.Size.Value.X - 10f) < .01f,
                "StretchDirection UpOnly keeps a large source at its size, clipped (" + sprite.Size + ")");
        }
        finally
        {
            T.Lcd.LcdTextureResolver.TextureSize = previous;
            T.Lcd.LcdTextureResolver.IsTextureDefined = previousDefined;
        }
    }

    // Thumb: DragStarted, DragDelta, DragCompleted.
    static void ThumbParityChecks()
    {
        var thumb = new T.Controls.Primitives.Thumb { Width = 20, Height = 20 };
        var events = new List<string>();
        thumb.DragStarted += (sender, e) => events.Add("start " + e.Vector.X + "," + e.Vector.Y);
        thumb.DragDelta += (sender, e) => events.Add("delta " + e.Vector.X + "," + e.Vector.Y);
        thumb.DragCompleted += (sender, e) => events.Add("done " + e.Vector.X + "," + e.Vector.Y);
        var panel = new T.Layout.StackPanel();
        panel.AddChild(thumb);
        var host = Host(panel, 100, 100);
        Vector2 at = thumb.Bounds.Position + new Vector2(10, 10);
        host.MovePointer(at);
        host.SetPrimaryButton(true);
        host.MovePointer(at + new Vector2(5, 2));
        host.MovePointer(at + new Vector2(15, 10));
        host.SetPrimaryButton(false);
        string log = string.Join(" | ", events);
        Check(log == "start " + at.X + "," + at.Y + " | delta 5,2 | delta 10,8 | done 15,10",
            "Thumb raises DragStarted, DragDelta per move and DragCompleted with the whole movement (" + log + ")");
    }

    // GridSplitter: DragIncrement, KeyboardIncrement, ResizeBehavior, ShowsPreview.
    static T.Layout.GridLength[] SplitterGrid(out T.Layout.Grid grid, out T.Controls.GridSplitter splitter, out T.Lcd.LcdGuiHost host,
        Action<T.Controls.GridSplitter> configure)
    {
        grid = new T.Layout.Grid();
        grid.ColumnDefinitions = new[] { new T.Layout.GridLength(100), new T.Layout.GridLength(10), new T.Layout.GridLength(100) };
        splitter = new T.Controls.GridSplitter();
        T.Layout.Grid.SetColumn(splitter, 1);
        configure(splitter);
        grid.AddChild(splitter);
        host = Host(grid, 210, 50);
        return grid.ColumnDefinitions;
    }

    static string Widths(T.Layout.Grid grid) => string.Join(",", grid.ColumnDefinitions.Select(d => d.Value));

    static void Drag(T.Lcd.LcdGuiHost host, Vector2 from, float dx, Action midway = null)
    {
        host.MovePointer(from);
        host.SetPrimaryButton(true);
        host.MovePointer(from + new Vector2(dx, 0));
        if (midway != null)
            midway();
        host.SetPrimaryButton(false);
    }

    static void GridSplitterParityChecks()
    {
        T.Layout.Grid grid;
        T.Controls.GridSplitter splitter;
        T.Lcd.LcdGuiHost host;
        var drags = new List<string>();
        SplitterGrid(out grid, out splitter, out host, sp =>
        {
            sp.DragStarted += (o, e) => drags.Add("start");
            sp.DragDelta += (o, e) => drags.Add("delta:" + e.Vector.X);
            sp.DragCompleted += (o, e) => drags.Add("done:" + e.Vector.X);
        });
        Drag(host, new Vector2(105, 25), 12);
        Check(string.Join(",", drags) == "start,delta:12,done:12" && Widths(grid) == "112,10,88",
            "GridSplitter raises Thumb's DragStarted, DragDelta, DragCompleted while it resizes (" + string.Join(",", drags) + ")");

        SplitterGrid(out grid, out splitter, out host, sp => sp.DragIncrement = 5);
        Drag(host, new Vector2(105, 25), 13);
        Check(Widths(grid) == "115,10,85", "DragIncrement rounds a drag to its multiples (" + Widths(grid) + ")");

        SplitterGrid(out grid, out splitter, out host, sp => sp.ResizeBehavior = T.Controls.GridResizeBehavior.CurrentAndNext);
        Drag(host, new Vector2(105, 25), 20);
        Check(Widths(grid) == "100,30,80", "ResizeBehavior CurrentAndNext resizes the splitter's own column and the next (" + Widths(grid) + ")");

        SplitterGrid(out grid, out splitter, out host, sp => { sp.HorizontalAlignment = T.Core.HorizontalAlignment.Left; sp.Width = 4; });
        Drag(host, new Vector2(102, 25), -20);
        Check(Widths(grid) == "80,30,100", "BasedOnAlignment with Left alignment resizes the previous column and its own (" + Widths(grid) + ")");

        SplitterGrid(out grid, out splitter, out host, sp => sp.ShowsPreview = true);
        string during = null;
        bool previewDrawn = false;
        T.Lcd.LcdGuiHost previewHost = host;
        T.Layout.Grid previewGrid = grid;
        Drag(host, new Vector2(105, 25), 20, () =>
        {
            during = Widths(previewGrid);
            var sprites = new List<MySprite>();
            previewHost.InvalidateFrame();
            previewHost.Draw(sprites);
            previewDrawn = sprites.Any(sp => sp.Color == new Color(128, 128, 128, 160) && sp.Position.HasValue && sp.Position.Value.X > 115);
        });
        Check(during == "100,10,100" && previewDrawn && Widths(grid) == "120,10,80",
            "ShowsPreview draws a preview while dragging and resizes on release (" + during + " -> " + Widths(grid) + ", preview " + previewDrawn + ")");

        // PreviewContent replaces the gray bar with the template's control, placed at the split.
        T.Controls.Border previewBorder = null;
        SplitterGrid(out grid, out splitter, out host, sp => { sp.ShowsPreview = true;
            sp.PreviewContent = new T.Styling.Template(() => previewBorder = new T.Controls.Border { Background = new T.Styling.SolidColorBrush(new Color(200, 10, 10)) }); });
        bool contentDrawn = false, grayDrawn = true;
        T.Lcd.LcdGuiHost contentHost = host;
        Drag(host, new Vector2(105, 25), 20, () =>
        {
            var sprites = new List<MySprite>();
            contentHost.InvalidateFrame();
            contentHost.Draw(sprites);
            contentDrawn = sprites.Any(sp => sp.Color == new Color(200, 10, 10) && sp.Position.HasValue && sp.Position.Value.X > 115);
            grayDrawn = sprites.Any(sp => sp.Color == new Color(128, 128, 128, 160));
        });
        Check(contentDrawn && !grayDrawn && previewBorder != null && !previewBorder.IsVisible && Widths(grid) == "120,10,80",
            "PreviewContent shows its control at the split while dragging, then hides it (" + contentDrawn + ", gray " + grayDrawn + ")");

        SplitterGrid(out grid, out splitter, out host, sp => sp.KeyboardIncrement = 7);
        var input = new ScriptedInput();
        splitter.Focus();
        input.Press(host, T.Core.Input.Key.Left);
        Check(splitter.IsFocused && Widths(grid) == "93,10,107", "the arrow keys move the split by KeyboardIncrement (" + Widths(grid) + ")");
    }

    // Expander: Header, Content, IsExpanded, ExpandDirection, Expanding/Expanded/Collapsing/Collapsed, ContentTransition.
    static void ExpanderChecks()
    {
        if (T.Styling.StyleSheet.Application == null)
            T.Styling.StyleSheet.Application = T.Styling.StyleSheet.LoadFromSource("/Data/Gui/Styles/Acrux/Fluent/FluentStyle.xaml");
        var content = new T.Controls.Border { Height = 40 };
        var expander = new T.Controls.Expander { Header = "Details", Content = content };
        var events = new List<string>();
        expander.Expanding += (sender, e) => events.Add("expanding");
        expander.Expanded += (sender, e) => events.Add("expanded");
        expander.Collapsing += (sender, e) => events.Add("collapsing");
        expander.Collapsed += (sender, e) => events.Add("collapsed");
        var panel = new T.Layout.StackPanel { Width = 200 };
        panel.AddChild(expander);
        var host = Host(panel, 200, 200);
        var toggle = expander.GetTemplateChild("PART_ToggleButton") as T.Controls.Primitives.ToggleButton;
        float collapsed = expander.Bounds.Height;
        Func<T.Controls.Expander, bool> shown = ex => ex.GetTemplateChild("PART_ContentPresenter").IsVisible;
        Check(toggle != null && !expander.IsExpanded && !shown(expander) && collapsed > 0f && collapsed < 40f,
            "a new Expander is collapsed: only its header shows (" + collapsed + ")");

        Vector2 header = toggle.Bounds.Center;
        host.MovePointer(header);
        host.SetPrimaryButton(true);
        host.SetPrimaryButton(false);
        host.Arrange(new RectangleF(0, 0, 200, 200));
        Check(expander.IsExpanded && toggle.IsChecked == true && shown(expander) && expander.Bounds.Height >= collapsed + 40f,
            "clicking the header expands it and shows the content (" + expander.Bounds.Height + ")");
        Check(string.Join(",", events) == "expanding,expanded", "Expanding then Expanded are raised (" + string.Join(",", events) + ")");

        events.Clear();
        Action<object, T.Interactivity.CancelRoutedEventArgs> cancel = (sender, e) => e.Cancel = true;
        expander.Collapsing += cancel;
        host.SetPrimaryButton(true);
        host.SetPrimaryButton(false);
        Check(expander.IsExpanded && toggle.IsChecked == true && string.Join(",", events) == "collapsing",
            "a cancelled Collapsing keeps it expanded and the header checked (" + string.Join(",", events) + ")");
        expander.Collapsing -= cancel;
        events.Clear();
        expander.IsExpanded = false;
        host.Arrange(new RectangleF(0, 0, 200, 200));
        Check(!shown(expander) && toggle.IsChecked == false && string.Join(",", events) == "collapsing,collapsed",
            "IsExpanded false collapses it, raising Collapsing then Collapsed (" + string.Join(",", events) + ")");

        var upContent = new T.Controls.Border { Height = 30 };
        var up = new T.Controls.Expander { Header = "Up", Content = upContent, ExpandDirection = T.Controls.ExpandDirection.Up, IsExpanded = true };
        var upPanel = new T.Layout.StackPanel { Width = 200 };
        upPanel.AddChild(up);
        Host(upPanel, 200, 200);
        var upToggle = up.GetTemplateChild("PART_ToggleButton");
        Check(upToggle != null && upContent.Bounds.Bottom <= upToggle.Bounds.Y + .01f,
            "ExpandDirection Up puts the content above the header (" + upContent.Bounds + ", header " + (upToggle == null ? "none" : upToggle.Bounds.ToString()) + ")");

        var text = new T.Controls.Expander { Header = "Text", Content = "plain text", IsExpanded = true };
        var textPanel = new T.Layout.StackPanel { Width = 200 };
        textPanel.AddChild(text);
        Check(Frame(textPanel, 200, 200).Any(sp => sp.Data == "plain text") && Frame(textPanel, 200, 200).Any(sp => sp.Data == "Text"),
            "text Header and Content are drawn as text");

        // Header is a styled property, as Avalonia's: a template binds it, and a later change reaches the binding.
        var bound = new T.Controls.Expander
        {
            Header = "Bound",
            IsExpanded = true,
            Styles = T.Styling.StyleSheet.Load(
                "<Styles xmlns=\"https://github.com/ArthurGamerHD/AcruxUI\"><Style Selector=\"Expander\"><Setter Property=\"Template\"><ControlTemplate>" +
                "<StackPanel><ToggleButton Name=\"PART_ToggleButton\" /><TextBlock Text=\"{TemplateBinding Header}\" />" +
                "<ContentPresenter Name=\"PART_ContentPresenter\" /></StackPanel></ControlTemplate></Setter></Style></Styles>")
        };
        var boundPanel = new T.Layout.StackPanel { Width = 200 };
        boundPanel.AddChild(bound);
        bool boundFirst = Frame(boundPanel, 200, 200).Count(sp => sp.Data == "Bound") == 2;
        bound.Header = "Renamed";
        Check(boundFirst && Frame(boundPanel, 200, 200).Count(sp => sp.Data == "Renamed") == 2,
            "{TemplateBinding Header} shows the header and follows it");

        long frame = 0;
        var queued = new List<Action>();
        var clock = new T.Animation.AnimationController(() => frame, queued.Add, () => { });
        Action<long> runTo = target =>
        {
            for (; frame <= target; frame++)
            {
                Action[] callbacks = queued.ToArray();
                queued.Clear();
                foreach (Action callback in callbacks)
                    callback();
            }
        };
        var slideContent = new T.Controls.Border { Height = 60 };
        var slide = new T.Controls.Expander { Header = "Slide", Content = slideContent,
            ContentTransition = new T.Animation.PageSlide(TimeSpan.FromSeconds(0.5)) };
        var slidePanel = new T.Layout.StackPanel { Width = 200 };
        slidePanel.AddChild(slide);
        var slideHost = new T.Lcd.LcdGuiHost(SurfaceMock.Create(new Vector2(200, 200)), slidePanel, clock);
        slideHost.Input.KeyboardEnabled = false;
        slideHost.Arrange(new RectangleF(0, 0, 200, 200));
        float shut = slide.Bounds.Height;
        slide.IsExpanded = true;
        runTo(15);
        slideHost.Arrange(new RectangleF(0, 0, 200, 200));
        float midway = slide.Bounds.Height;
        runTo(40);
        slideHost.Arrange(new RectangleF(0, 0, 200, 200));
        float open = slide.Bounds.Height;
        Check(midway > shut + 1f && midway < open - 1f && open >= shut + 60f,
            "ContentTransition slides the content open over its duration (" + shut + " -> " + midway + " -> " + open + ")");
        slide.IsExpanded = false;
        runTo(50);
        slideHost.Arrange(new RectangleF(0, 0, 200, 200));
        Check(shown(slide) && slide.Bounds.Height < open - 1f, "it slides shut with the content still shown (" + slide.Bounds.Height + ")");
        runTo(80);
        slideHost.Arrange(new RectangleF(0, 0, 200, 200));
        Check(!shown(slide) && Math.Abs(slide.Bounds.Height - shut) < .5f, "and hides the content once shut (" + slide.Bounds.Height + ")");
    }

    // Label: Target.
    static void LabelParityChecks()
    {
        var box = new T.Controls.TextBox { Width = 100 };
        var label = new T.Controls.Label { Text = "Name", Target = box };
        var panel = new T.Layout.StackPanel { Width = 200 };
        panel.AddChild(label);
        panel.AddChild(box);
        var host = Host(panel, 200, 100);
        host.MovePointer(label.Bounds.Center);
        host.SetPrimaryButton(true);
        host.SetPrimaryButton(false);
        Check(box.IsFocused, "clicking a Label focuses its Target (" + host.VisualTree.FocusedElement + ")");
    }

    // LayoutTransformControl: UseRenderTransform.
    static void LayoutTransformParityChecks()
    {
        var child = new T.Controls.Border { Width = 40, Height = 20, Background = new T.Styling.SolidColorBrush(new Color(1, 2, 3)) };
        var control = new T.Layout.LayoutTransformControl { LayoutTransform = T.Styling.Transform.Parse("scale(2)"), UseRenderTransform = true,
            HorizontalAlignment = T.Core.HorizontalAlignment.Left, VerticalAlignment = T.Core.VerticalAlignment.Top };
        control.Child = child;
        var sprites = Frame(control, 200, 200);
        var fill = sprites.FirstOrDefault(sp => sp.Color == new Color(1, 2, 3));
        Check(Math.Abs(control.DesiredSize.X - 40f) < .01f && fill.Size.HasValue && Math.Abs(fill.Size.Value.X - 80f) < .5f,
            "UseRenderTransform keeps the layout size and scales the drawing (" + control.DesiredSize + ", drawn " + fill.Size + ")");
        control.UseRenderTransform = false;
        Frame(control, 200, 200);
        Check(Math.Abs(control.DesiredSize.X - 80f) < .01f, "without it the layout is scaled (" + control.DesiredSize + ")");
    }

    // ToolTip: ShowOnDisabled, BetweenShowDelay, ServiceEnabled.
    static void ToolTipParityChecks()
    {
        var a = new T.Controls.Border { Width = 50, Height = 50 };
        var b = new T.Controls.Border { Width = 50, Height = 50 };
        T.Controls.ToolTip.SetTip(a, "tip a");
        T.Controls.ToolTip.SetTip(b, "tip b");
        T.Controls.ToolTip.SetShowDelay(a, 0);
        T.Controls.ToolTip.SetShowDelay(b, 100000);
        var panel = new T.Layout.StackPanel { Orientation = T.Layout.StackOrientation.Horizontal };
        panel.AddChild(a);
        panel.AddChild(b);
        var host = Host(panel, 200, 100);
        host.MovePointer(a.Bounds.Center);
        Check(ReferenceEquals(host.VisualTree.OpenToolTipTarget, a), "a tip with ShowDelay 0 opens at once");
        host.MovePointer(b.Bounds.Center);
        Check(ReferenceEquals(host.VisualTree.OpenToolTipTarget, b),
            "moving straight on to another tip shows it within BetweenShowDelay, before its ShowDelay");
        host.MovePointer(new Vector2(150, 50));
        T.Controls.ToolTip.SetBetweenShowDelay(b, 0);
        System.Threading.Thread.Sleep(5);
        host.MovePointer(a.Bounds.Center);
        host.MovePointer(b.Bounds.Center);
        Check(host.VisualTree.OpenToolTipTarget == null, "BetweenShowDelay 0 waits for the ShowDelay again");

        host.MovePointer(new Vector2(150, 50));
        a.IsEnabled = false;
        host.MovePointer(a.Bounds.Center);
        Check(host.VisualTree.OpenToolTipTarget == null, "a disabled control shows no tip");
        T.Controls.ToolTip.SetShowOnDisabled(a, true);
        host.MovePointer(a.Bounds.Center + new Vector2(1, 0));
        Check(ReferenceEquals(host.VisualTree.OpenToolTipTarget, a), "ShowOnDisabled shows it anyway");
        a.IsEnabled = true;

        host.MovePointer(new Vector2(150, 50));
        T.Controls.ToolTip.SetServiceEnabled(panel, false);
        host.MovePointer(a.Bounds.Center);
        Check(host.VisualTree.OpenToolTipTarget == null, "ServiceEnabled false on a panel turns its controls' tips off");

        var placed = new T.Controls.Border { Width = 50, Height = 50 };
        T.Controls.ToolTip.SetTip(placed, "placed tip");
        T.Controls.ToolTip.SetShowDelay(placed, 0);
        T.Controls.ToolTip.SetPlacement(placed, T.Controls.Primitives.PlacementMode.Custom);
        T.Controls.ToolTip.SetCustomPopupPlacementCallback(placed, p =>
        {
            p.AnchorRectangle = new RectangleF(120, 10, 0, 0);
            p.Anchor = T.Controls.Primitives.PopupAnchor.Top | T.Controls.Primitives.PopupAnchor.Left;
            p.Gravity = T.Controls.Primitives.PopupGravity.Bottom | T.Controls.Primitives.PopupGravity.Right;
            p.Offset = Vector2.Zero;
        });
        var placedHost = Host(placed, 300, 200);
        placedHost.MovePointer(placed.Bounds.Center);
        var tipSprites = new List<MySprite>();
        placedHost.Draw(tipSprites);
        var tipText = tipSprites.Where(sp => sp.Data == "placed tip").ToList();
        Check(tipText.Count == 1 && tipText[0].Position.Value.X >= 120f && tipText[0].Position.Value.Y >= 10f,
            "ToolTip.CustomPopupPlacementCallback places a Custom tip (" + (tipText.Count == 1 ? tipText[0].Position.Value.ToString() : "none") + ")");
    }

    // InputElement events: KeyDown, KeyUp, TextInput, GotFocus, LostFocus, PointerWheelChanged, Tapped, DoubleTapped, RightTapped.
    // Strokes one polyline into a w x h canvas with the toolkit's StrokeRasterizer; returns the alpha at each probe.
    static byte[] StrokeAlpha(int w, int h, Vector2[] points, bool closed, float width, T.Controls.Shapes.PenLineCap cap,
        T.Controls.Shapes.PenLineJoin join, float miterLimit, float[] dashes, float dashOffset, params Vector2I[] probes)
    {
        var pixels = new byte[w * h * 4];
        var canvas = new T.Rendering.PixelCanvas(pixels, w, h);
        Type rasterizer = typeof(T.Rendering.PixelCanvas).Assembly.GetType("Acrux.Rendering.StrokeRasterizer");
        var polylines = new List<KeyValuePair<Vector2[], bool>> { new KeyValuePair<Vector2[], bool>(points, closed) };
        rasterizer.GetMethod("Stroke", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public)
            .Invoke(null, new object[] { canvas, polylines, width, cap, join, miterLimit, dashes, dashOffset, Color.White });
        return probes.Select(p => pixels[(p.Y * w + p.X) * 4 + 3]).ToArray();
    }

    static void ShapeParityChecks()
    {
        var flat = T.Controls.Shapes.PenLineCap.Flat;
        var miter = T.Controls.Shapes.PenLineJoin.Miter;
        var line = new[] { new Vector2(5, 10), new Vector2(15, 10) };
        byte[] a = StrokeAlpha(30, 20, line, false, 4f, flat, miter, 10f, null, 0f, new Vector2I(3, 10), new Vector2I(10, 10));
        byte[] b = StrokeAlpha(30, 20, line, false, 4f, T.Controls.Shapes.PenLineCap.Square, miter, 10f, null, 0f, new Vector2I(3, 10));
        byte[] c = StrokeAlpha(30, 20, line, false, 4f, T.Controls.Shapes.PenLineCap.Round, miter, 10f, null, 0f, new Vector2I(4, 10));
        Check(a[0] == 0 && a[1] == 255 && b[0] == 255 && c[0] > 200,
            "StrokeLineCap: flat ends at the point, square goes half the width past it, round rounds it (" + a[0] + "," + b[0] + "," + c[0] + ")");

        var corner = new[] { new Vector2(5, 5), new Vector2(15, 5), new Vector2(15, 15) };
        var outer = new Vector2I(17, 2);
        byte mitered = StrokeAlpha(30, 20, corner, false, 6f, flat, miter, 10f, null, 0f, outer)[0];
        byte beveled = StrokeAlpha(30, 20, corner, false, 6f, flat, T.Controls.Shapes.PenLineJoin.Bevel, 10f, null, 0f, outer)[0];
        byte limited = StrokeAlpha(30, 20, corner, false, 6f, flat, miter, 1f, null, 0f, outer)[0];
        byte rounded = StrokeAlpha(30, 20, corner, false, 6f, flat, T.Controls.Shapes.PenLineJoin.Round, 10f, null, 0f, new Vector2I(17, 3))[0];
        Check(mitered > 200 && beveled < 50 && limited < 50 && rounded > 100,
            "StrokeJoin: a miter fills the corner, a bevel cuts it, past StrokeMiterLimit it bevels, round rounds it (" +
            mitered + "," + beveled + "," + limited + "," + rounded + ")");

        var dashLine = new[] { new Vector2(0, 10), new Vector2(30, 10) };
        byte[] dashed = StrokeAlpha(30, 20, dashLine, false, 2f, flat, miter, 10f, new[] { 4f, 4f }, 0f,
            new Vector2I(1, 10), new Vector2I(5, 10), new Vector2I(9, 10));
        byte[] shifted = StrokeAlpha(30, 20, dashLine, false, 2f, flat, miter, 10f, new[] { 4f, 4f }, 4f, new Vector2I(1, 10), new Vector2I(5, 10));
        Check(dashed[0] == 255 && dashed[1] == 0 && dashed[2] == 255 && shifted[0] == 0 && shifted[1] == 255,
            "dashes alternate on and off; the offset shifts the pattern (" + string.Join(",", dashed) + " / " + string.Join(",", shifted) + ")");

        var dashArray = T.Media.DashArray.Parse("4,2 1");
        var path = new T.Controls.Shapes.Path { StrokeDashArray = dashArray, StrokeThickness = 2f };
        Check(dashArray.Count == 3 && dashArray[2] == 1f && path.StrokeJoin == miter && path.StrokeMiterLimit == 10f &&
              path.Stretch == T.Styling.Stretch.None,
            "StrokeDashArray parses \"4,2 1\"; StrokeJoin defaults to Miter, StrokeMiterLimit to 10, Stretch to None");

        foreach (var stretch in new[] { T.Styling.Stretch.None, T.Styling.Stretch.Uniform, T.Styling.Stretch.Fill })
        {
            var shape = new T.Controls.Shapes.Path
            {
                Data = T.Media.Geometry.Parse("M 0 0 L 40 20"),
                Stretch = stretch,
                HorizontalAlignment = T.Core.HorizontalAlignment.Left,
                VerticalAlignment = T.Core.VerticalAlignment.Top
            };
            Host(new T.Controls.Border { Child = shape }, 200, 200);
            Vector2 expected = stretch == T.Styling.Stretch.None ? new Vector2(40, 20)
                : stretch == T.Styling.Stretch.Uniform ? new Vector2(200, 100) : new Vector2(200, 200);
            Check(shape.Bounds.Size == expected, "a Path with Stretch " + stretch + " sizes to " + expected + " (" + shape.Bounds.Size + ")");
        }

        var scaledData = T.Media.Geometry.Parse("M 0 0 L 40 20");
        scaledData.Transform = new T.Styling.ScaleTransform(2f, 2f);
        var scaled = new T.Controls.Shapes.Path
        {
            Data = scaledData,
            HorizontalAlignment = T.Core.HorizontalAlignment.Left,
            VerticalAlignment = T.Core.VerticalAlignment.Top
        };
        Host(new T.Controls.Border { Child = scaled }, 200, 200);
        Check(scaled.Bounds.Size == new Vector2(80, 40), "Geometry.Transform scales the path's points (" + scaled.Bounds.Size + ")");
    }

    // A left click at point with these keys held, through the scripted input.
    static void ClickWith(T.Lcd.LcdGuiHost host, ScriptedInput input, Vector2 point, params T.Core.Input.Key[] held)
    {
        input.Pointer = point;
        input.Held.Clear();
        foreach (var key in held) input.Held.Add(key);
        input.Primary = input.NewPrimary = true;
        host.VisualTree.HandleInput(input);
        input.Primary = input.NewPrimary = false;
        input.NewPrimaryReleased = true;
        host.VisualTree.HandleInput(input);
        input.NewPrimaryReleased = false;
        input.Held.Clear();
    }

    static void ListBoxParityChecks()
    {
        var log = new List<string>();
        var list = new T.Controls.ListBox { ItemsSource = new[] { "a", "b", "c", "d" } };
        list.SelectionChanged += (sender, e) => log.Add("+" + string.Join("", e.AddedItems) + " -" + string.Join("", e.RemovedItems));
        var host = Host(list, 200, 200);
        var input = new ScriptedInput();

        list.SelectedIndex = 1;
        Check(string.Join(" | ", log) == "+b -" && list.SelectedItems.Count == 1 && (string)list.SelectedItems[0] == "b",
            "code selecting raises SelectionChanged with the added item; SelectedItems follows (" + string.Join(" | ", log) + ")");
        log.Clear();
        Vector2 Center(int i) => list.GetContainerAt(i).Bounds.Center;
        ClickWith(host, input, Center(2), T.Core.Input.Key.LeftControl);
        Check((string)list.SelectedItem == "c" && list.SelectedItems.Count == 1 && log.SequenceEqual(new[] { "+c -b" }),
            "in Single mode Ctrl+click still selects just the item (" + string.Join(" | ", log) + ")");

        list.SelectionMode = T.Controls.SelectionMode.Multiple;
        log.Clear();
        ClickWith(host, input, Center(0), T.Core.Input.Key.LeftControl);
        Check(string.Join("", list.SelectedItems) == "ca" && log.SequenceEqual(new[] { "+a -" }), "Multiple: Ctrl+click adds an item (" + string.Join("", list.SelectedItems) + ")");
        ClickWith(host, input, Center(2), T.Core.Input.Key.LeftControl);
        Check(string.Join("", list.SelectedItems) == "a", "Multiple: Ctrl+click on a selected item removes it");
        ClickWith(host, input, Center(3), T.Core.Input.Key.LeftShift);
        Check(string.Join("", list.SelectedItems) == "cd", "Multiple: Shift+click selects the range from the last click (" + string.Join("", list.SelectedItems) + ")");
        ClickWith(host, input, Center(1));
        Check(string.Join("", list.SelectedItems) == "b", "Multiple: a plain click selects only the item");
        list.SelectedItems.Add("d");
        list.SelectedItems.Add("zz");
        Check(string.Join("", list.SelectedItems) == "bd", "adding to SelectedItems selects (an item not in the list is refused)");

        list.SelectionMode = T.Controls.SelectionMode.Toggle | T.Controls.SelectionMode.AlwaysSelected;
        Check(string.Join("", list.SelectedItems) == "b", "leaving Multiple keeps one item");
        ClickWith(host, input, Center(1));
        Check((string)list.SelectedItem == "b", "AlwaysSelected keeps the last item when a toggle would clear it");
        list.SelectionMode = T.Controls.SelectionMode.Toggle;
        ClickWith(host, input, Center(1));
        Check(list.SelectedItem == null && list.SelectedIndex == -1, "Toggle: a click on the selected item deselects it");

        list.SelectionMode = T.Controls.SelectionMode.Single;
        list.WrapSelection = true;
        list.SelectedIndex = 3;
        list.GetContainerAt(3).Focus();
        input.Press(host, T.Core.Input.Key.Down);
        Check(list.SelectedIndex == 0, "WrapSelection: Down on the last item goes to the first (" + list.SelectedIndex + ")");
        list.WrapSelection = false;
        input.Press(host, T.Core.Input.Key.Up);
        Check(list.SelectedIndex == 0, "without WrapSelection, Up on the first item stays");

        var many = new string[30];
        for (int i = 0; i < many.Length; i++) many[i] = "item " + i;
        var scrolledList = new T.Controls.ListBox { ItemsSource = many };
        var scroller = new T.Layout.ScrollViewer { Child = scrolledList, Height = 100 };
        var scrolledHost = Host(scroller, 200, 100);
        scrolledList.SelectedIndex = 25;
        scrolledHost.Draw(new List<MySprite>());
        Check(scroller.Offset.Y > 0f, "AutoScrollToSelectedItem scrolls the selected item into view (" + scroller.Offset.Y + ")");

        var combo = new T.Controls.ComboBox { ItemsSource = new[] { "x", "y" } };
        string comboLog = "";
        combo.SelectionChanged += (sender, e) => comboLog += "+" + string.Join("", e.AddedItems) + "-" + string.Join("", e.RemovedItems) + " ";
        Host(combo, 200, 40);
        string initial = (string)combo.SelectedItem;
        combo.SelectedItem = "y";
        combo.SelectedIndex = -1;
        Check(comboLog == (initial == null ? "+y- +-y " : "+y-" + initial + " +-y "),
            "ComboBox raises SelectionChanged for each change (" + comboLog + ", started at " + (initial ?? "none") + ")");
    }

    static void Click(T.Lcd.LcdGuiHost host, T.Core.VisualElement element)
    {
        host.Draw(new List<MySprite>());
        host.MovePointer(element.Bounds.Center);
        host.SetPrimaryButton(true);
        host.SetPrimaryButton(false);
        host.Draw(new List<MySprite>());
    }

    static void MenuParityChecks()
    {
        var log = new List<string>();
        var menu = new T.Controls.Menu();
        var file = new T.Controls.MenuItem { Header = "File" };
        var wrap = new T.Controls.MenuItem { Header = "Wrap", ToggleType = T.Controls.MenuItemToggleType.CheckBox, StaysOpenOnClick = true };
        var small = new T.Controls.MenuItem { Header = "Small", ToggleType = T.Controls.MenuItemToggleType.Radio, IsChecked = true };
        var large = new T.Controls.MenuItem { Header = "Large", ToggleType = T.Controls.MenuItemToggleType.Radio };
        var save = new T.Controls.MenuItem { Header = "Save", InputGesture = T.Core.Input.KeyGesture.Parse("ctrl+shift+s") };
        var templated = new T.Controls.MenuItem
        {
            Header = 42,
            HeaderTemplate = new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "#" + value })
        };
        foreach (var item in new[] { wrap, small, large, save, templated })
            file.Items.Add(item);
        menu.Items.Add(file);
        menu.Opened += (sender, e) => log.Add("opened");
        menu.Closed += (sender, e) => log.Add("closed");
        file.SubmenuOpened += (sender, e) => log.Add("submenu " + ((T.Controls.MenuItem)e.Source).Header);
        wrap.PointerEnteredItem += (sender, e) => log.Add("entered wrap");
        file.PointerEnteredItem += (sender, e) => log.Add("entered under file");
        var menuPanel = new T.Layout.StackPanel();
        menuPanel.AddChild(menu);
        var host = Host(menuPanel, 300, 300);

        Click(host, file);
        Check(file.IsSubMenuOpen && log.Where(l => !l.StartsWith("entered")).SequenceEqual(new[] { "submenu File", "opened" }),
            "opening a submenu raises SubmenuOpened and the menu's Opened (" + string.Join(" | ", log) + ")");
        log.Clear();
        Click(host, wrap);
        Check(wrap.IsChecked && menu.IsOpen && log.Contains("entered wrap") && log.Contains("entered under file") && !log.Contains("closed"),
            "a check box item toggles; StaysOpenOnClick keeps the menu open; PointerEnteredItem bubbles (" + string.Join(" | ", log) + ")");
        Click(host, large);
        Check(large.IsChecked && !small.IsChecked && !menu.IsOpen && log.Contains("closed"),
            "a radio item checks itself, unchecks its sibling and closes the menu (" + string.Join(" | ", log) + ")");
        Check(save.InputGesture.ToString() == "Ctrl+Shift+S" && save.InputGesture.Matches(T.Core.Input.Key.S,
                  T.Core.Input.KeyModifiers.Control | T.Core.Input.KeyModifiers.Shift),
            "KeyGesture parses and prints \"Ctrl+Shift+S\" (" + save.InputGesture + ")");
        bool templatedText = false, gestureText = false;
        Action<T.Core.VisualElement> scan = null;
        scan = element =>
        {
            var text = element as T.Controls.TextBlock;
            if (text != null && text.Text == "#42") templatedText = true;
            if (text != null && text.Text == "Ctrl+Shift+S" && text.IsVisible) gestureText = true;
            foreach (var child in element.VisualChildren) scan(child);
        };
        scan(templated);
        scan(save);
        Check(templatedText && gestureText, "HeaderTemplate builds the header; the gesture shows beside it");

        var bar = new T.Controls.Menu();
        var edit = new T.Controls.MenuItem { Header = "Edit" };
        var undo = new T.Controls.MenuItem { Header = "Undo" };
        var line = new T.Controls.MenuItem { Header = "-" };
        int linePicked = 0;
        line.Command = new T.Core.Input.DelegateCommand(_ => linePicked++);
        foreach (var item in new[] { undo, line, new T.Controls.MenuItem { Header = "Cut" } })
            edit.Items.Add(item);
        bar.Items.Add(edit);
        var barPanel = new T.Layout.StackPanel();
        barPanel.AddChild(bar);
        var barHost = Host(barPanel, 300, 300);
        Click(barHost, edit);
        Click(barHost, line);
        Check(bar.IsOpen && linePicked == 0 && line.Bounds.Height > 0f && line.Bounds.Height < undo.Bounds.Height &&
              Math.Abs(line.Bounds.Width - undo.Bounds.Width) < 0.5f,
            "a MenuItem with the header \"-\" is a separator: a thin line across the menu that cannot be picked (" + line.Bounds + " / " + undo.Bounds + ")");
        bool dash = false;
        scan = element =>
        {
            var text = element as T.Controls.TextBlock;
            if (text != null && text.Text == "-") dash = true;
            foreach (var child in element.VisualChildren) scan(child);
        };
        scan(line);
        line.Header = "Redo";
        Click(barHost, line);
        Check(!dash && linePicked == 1 && !bar.IsOpen, "a separator shows no text; with another header it is an item again");
        var ruled = new T.Controls.MenuItem { Header = new T.Controls.Separator() };
        edit.Items.Insert(1, ruled);
        Click(barHost, edit);
        Click(barHost, ruled);
        Check(bar.IsOpen && !ruled.Focusable && ruled.Bounds.Height > 0f && ruled.Bounds.Height < undo.Bounds.Height,
            "a menu takes a Separator, which cannot be picked or focused (" + ruled.Bounds + ")");
        bar.Close();
        var loose = new T.Controls.Separator();
        var loosePanel = new T.Layout.StackPanel();
        loosePanel.AddChild(loose);
        Host(loosePanel, 300, 300);
        Check(loose.Bounds.Width > 290f && loose.Bounds.Height == 1f,
            "a Separator in a panel is a line across it (" + loose.Bounds + ")");
        MenuAccessKeyChecks();

        var target = new T.Controls.Button { Content = "target", Height = 30, Width = 100 };
        var context = new T.Controls.ContextMenu { Placement = T.Controls.Primitives.PlacementMode.Bottom };
        var stay = new T.Controls.MenuItem { Header = "Stay", StaysOpenOnClick = true };
        context.Items.Add(stay);
        context.Items.Add(new T.Controls.MenuItem { Header = "Go" });
        target.ContextMenu = context;
        string contextLog = "";
        context.Opened += (sender, e) => contextLog += "opened ";
        context.Closed += (sender, e) => contextLog += "closed ";
        var targetPanel = new T.Layout.StackPanel();
        targetPanel.AddChild(target);
        var contextHost = Host(targetPanel, 300, 300);
        contextHost.MovePointer(target.Bounds.Position + new Vector2(80, 5));
        contextHost.ClickSecondary();
        contextHost.Draw(new List<MySprite>());
        Check(context.IsOpen && contextLog == "opened " && stay.Bounds.Y >= target.Bounds.Bottom - 1f &&
              Math.Abs(stay.Bounds.Center.X - target.Bounds.Center.X) < 15f,
            "ContextMenu Placement Bottom centers it under its control, not at the pointer; Opened is an event (" + stay.Bounds + " / " + target.Bounds + ")");
        Click(contextHost, stay);
        Check(context.IsOpen, "StaysOpenOnClick keeps a context menu open");
        context.Close();
        Check(contextLog == "opened closed ", "ContextMenu raises Closed (" + contextLog + ")");
    }

    sealed class PrefixConverter : T.Data.Converters.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) => "v=" + value;

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            string text = (string)value;
            return text.StartsWith("v=") ? (object)double.Parse(text.Substring(2), System.Globalization.CultureInfo.InvariantCulture) : null;
        }
    }

    static List<TElement> Descendants<TElement>(T.Core.VisualElement root) where TElement : T.Core.VisualElement
    {
        var found = new List<TElement>();
        foreach (var child in root.VisualChildren)
        {
            if (child is TElement match) found.Add(match);
            found.AddRange(Descendants<TElement>(child));
        }
        return found;
    }

    static void NumericUpDownParityChecks()
    {
        var log = new List<string>();
        var number = new T.Controls.NumericUpDown { Minimum = 0, Maximum = 10, Value = 8, Increment = 5 };
        number.ValueChanged += (sender, e) => log.Add(e.OldValue + ">" + e.NewValue);
        var host = Host(number, 200, 40);
        Check(number.Text == "8", "Text shows the value (" + number.Text + ")");
        number.Value = 9;
        Check(log.SequenceEqual(new[] { "8>9" }) && number.Text == "9", "setting Value raises ValueChanged with the old and new value; Text follows");
        log.Clear();
        host.MovePointer(number.Bounds.Center);
        host.Scroll(120);
        Check(number.Value == 9 && log.Count == 0, "without ClipValueToMinMax a step past Maximum is refused (" + number.Value + ")");
        number.ClipValueToMinMax = true;
        host.Scroll(120);
        Check(number.Value == 10, "with ClipValueToMinMax a step past Maximum stops at it (" + number.Value + ")");
        number.ClipValueToMinMax = false;
        number.Text = "50";
        Check(number.Value == 10 && number.Text == "10", "typed text past Maximum is refused and the text reverts (" + number.Text + ")");
        number.Text = "3";
        Check(number.Value == 3, "setting Text parses the value");
        number.IsReadOnly = true;
        host.Scroll(-120);
        number.IsReadOnly = false;
        number.AllowSpin = false;
        host.Scroll(-120);
        number.AllowSpin = true;
        Check(number.Value == 3, "IsReadOnly and AllowSpin=false stop the wheel");

        number.TextConverter = new PrefixConverter();
        Check(number.Text == "v=3", "TextConverter makes the text (" + number.Text + ")");
        number.Text = "v=4";
        Check(number.Value == 4, "TextConverter parses the text back");
        number.TextConverter = null;
        number.NumberFormat = new System.Globalization.NumberFormatInfo { NumberDecimalSeparator = "," };
        number.FormatString = "0.00";
        number.Value = 1.5;
        number.Text = "2,25";
        Check(number.Value == 2.25 && number.Text == "2,25", "NumberFormat formats and parses (" + number.Text + ")");

        number.ButtonSpinnerLocation = T.Controls.Location.Left;
        host.Draw(new List<MySprite>());
        var buttons = Descendants<T.Controls.Button>(number).Where(b => b.Bounds.Width > 0f).ToList();
        var box = Descendants<T.Controls.TextBox>(number).FirstOrDefault();
        Check(box != null && buttons.Count == 2 && buttons.All(b => b.Bounds.Right <= box.Bounds.X + 1f),
            "ButtonSpinnerLocation Left puts both step buttons left of the text (" + string.Join(" ", buttons.Select(b => b.Bounds.ToString())) + " / " + (box == null ? "no box" : box.Bounds.ToString()) + ")");
        number.PlaceholderText = "none";
        number.Watermark = "empty";
        Check(box != null && box.PlaceholderText == "empty" && number.PlaceholderText == "empty", "Watermark is PlaceholderText, passed to the text box");
    }

    static void FlyoutParityChecks()
    {
        var target = new T.Controls.Button { Content = "target", Width = 60, Height = 30 };
        var panel = new T.Layout.StackPanel();
        panel.AddChild(target);
        var host = Host(panel, 300, 300);

        var templated = new T.Controls.Flyout
        {
            Content = 5,
            ContentTemplate = new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "n" + value })
        };
        templated.ShowAt(target);
        host.Draw(new List<MySprite>());
        Check(Descendants<T.Controls.TextBlock>(templated.Child).Any(t => t.Text == "n5"), "ContentTemplate builds a non-visual Content");
        templated.ContentTemplate = null;
        Check(Descendants<T.Controls.TextBlock>(templated.Child).Any(t => t.Text == "5"), "without a template, Content shows as text");
        templated.Hide();

        var box = new T.Controls.TextBox { Width = 80 };
        var standard = new T.Controls.Flyout { Content = box };
        standard.ShowAt(target);
        host.Draw(new List<MySprite>());
        host.MovePointer(new Vector2(1, 1));
        bool focused = box.IsFocused;
        standard.Hide();
        var other = new T.Controls.TextBox { Width = 80 };
        var transient = new T.Controls.Flyout { Content = other, ShowMode = T.Controls.FlyoutShowMode.Transient };
        transient.ShowAt(target);
        host.Draw(new List<MySprite>());
        host.MovePointer(new Vector2(2, 2));
        Check(focused && !other.IsFocused, "ShowMode Standard focuses the content, Transient leaves focus alone");
        transient.Hide();

        var away = new T.Controls.Flyout
        {
            Content = new T.Controls.TextBlock { Text = "away", Width = 40, Height = 20 },
            ShowMode = T.Controls.FlyoutShowMode.TransientWithDismissOnPointerMoveAway,
            Placement = T.Controls.Primitives.PlacementMode.Bottom
        };
        T.Controls.Flyout.SetAttachedFlyout(target, away);
        T.Controls.Flyout.ShowAttachedFlyout(target);
        host.Draw(new List<MySprite>());
        host.MovePointer(target.Bounds.Center + new Vector2(0, 20));
        bool stayedNear = away.IsOpen;
        host.MovePointer(new Vector2(290, 290));
        Check(T.Controls.Flyout.GetAttachedFlyout(target) == away && stayedNear && !away.IsOpen,
            "ShowAttachedFlyout opens the attached flyout; the move-away mode closes it only when the pointer strays far (" +
            stayedNear + " " + away.IsOpen + " " + target.Bounds + " " + away.Child.Bounds + ")");
    }

    static void DataTemplatesParityChecks()
    {
        var root = new T.Layout.StackPanel();
        root.DataTemplates.Add(new T.Styling.DataTemplate<int>(value => new T.Controls.TextBlock { Text = "int " + value }));
        root.DataTemplates.Add(new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "str " + value }, value => value is string));
        var items = new T.Controls.ItemsControl { ItemsSource = new List<object> { 1, "a" } };
        var tabs = new T.Controls.TabControl { ItemsSource = new List<object> { "x" } };
        var content = new T.Controls.ContentControl { Content = 7 };
        root.AddChild(items);
        root.AddChild(tabs);
        root.AddChild(content);
        var host = Host(root, 300, 300);
        var sprites = new List<MySprite>();
        host.Draw(sprites);
        Check(sprites.Any(sp => sp.Data == "int 1") && sprites.Any(sp => sp.Data == "str a"),
            "ItemsControl items without ItemTemplate take the matching ancestor DataTemplates entry");
        Check(sprites.Count(sp => sp.Data == "str x") >= 1, "TabControl content without ContentTemplate takes the matching DataTemplates entry");
        Check(sprites.Any(sp => sp.Data == "int 7"), "ContentControl content takes the matching DataTemplates entry");
        content.ContentTemplate = new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "own " + value });
        sprites.Clear();
        host.Draw(sprites);
        Check(sprites.Any(sp => sp.Data == "own 7") && T.Styling.DataTemplateExtensions.FindDataTemplate(content, "q") != null &&
              T.Styling.DataTemplateExtensions.FindDataTemplate(content, 2.5) == null,
            "ContentTemplate wins over DataTemplates; FindDataTemplate returns the match or null");
    }

    static void TranslateAndHitTestChecks()
    {
        var inner = new T.Controls.Button { Content = "in", Width = 50, Height = 50 };
        var box = new T.Layout.Viewbox { Child = inner, Width = 100, Height = 100 };
        var front = new T.Controls.Button { Content = "front", Width = 40, Height = 20 };
        var panel = new T.Layout.StackPanel();
        panel.AddChild(front);
        panel.AddChild(box);
        var host = Host(panel, 300, 300);
        host.Draw(new List<MySprite>());
        Vector2? inPanel = inner.TranslatePoint(new Vector2(10, 10), panel);
        Vector2? back = panel.TranslatePoint(inPanel ?? Vector2.Zero, inner);
        Vector2 expected = box.Bounds.Position - panel.Bounds.Position + new Vector2(20, 20);
        Check(inPanel.HasValue && Vector2.Distance(inPanel.Value, expected) < 0.01f && back.HasValue && Vector2.Distance(back.Value, new Vector2(10, 10)) < 0.01f,
            "TranslatePoint maps through a Viewbox's scale both ways (" + inPanel + " / " + expected + ", back " + back + ")");
        Check(inner.TranslatePoint(Vector2.Zero, new T.Controls.Button()) == null, "TranslatePoint between two trees is null");
        Vector2 overInner = expected + new Vector2(5, 5);
        Check(panel.InputHitTest(overInner) == inner || IsInside(panel.InputHitTest(overInner), inner),
            "InputHitTest finds the element under a point relative to the panel, through the scale");
        Check(panel.InputHitTest(overInner, element => element != inner) == null &&
              panel.InputHitTest(front.Bounds.Center - panel.Bounds.Position) != null,
            "InputHitTest's filter skips an element and its children");
    }

    static bool IsInside(T.Core.VisualElement element, T.Core.VisualElement ancestor)
    {
        for (var current = element; current != null; current = current.Parent)
            if (current == ancestor) return true;
        return false;
    }

    static void TabControlParityChecks()
    {
        var tabs = new T.Controls.TabControl { ItemsSource = new List<object> { "one", "two" }, TabStripPlacement = T.Controls.Dock.Left };
        var host = Host(new T.Controls.Border { Child = tabs }, 300, 200);
        host.Draw(new List<MySprite>());
        var first = tabs.GetContainerAt(0) as T.Controls.TabItem;
        var second = tabs.GetContainerAt(1) as T.Controls.TabItem;
        Check(first != null && second != null && second.Bounds.Y >= first.Bounds.Bottom - 0.5f && Math.Abs(first.Bounds.X - second.Bounds.X) < 0.5f &&
              first.TabStripPlacement == T.Controls.Dock.Left,
            "TabStripPlacement Left stacks the tabs vertically and tells each tab (" + first?.Bounds + " " + second?.Bounds + ")");
        var page = Descendants<T.Controls.TextBlock>(tabs).FirstOrDefault(t => t.Text == "one" && !IsInside(t, first));
        Check(page != null && page.Bounds.X >= first.Bounds.Right - 0.5f, "the page sits right of a Left strip (" + page?.Bounds + ")");
        tabs.TabStripPlacement = T.Controls.Dock.Bottom;
        host.Draw(new List<MySprite>());
        page = Descendants<T.Controls.TextBlock>(tabs).FirstOrDefault(t => t.Text == "one" && !IsInside(t, first));
        Check(first.Bounds.Y > page.Bounds.Y && second.Bounds.X >= first.Bounds.Right - 0.5f,
            "TabStripPlacement Bottom puts a horizontal strip below the page (" + first.Bounds + " / " + page.Bounds + ")");

        tabs.ContentTemplate = new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "page " + value });
        Check(tabs.SelectedContentTemplate == tabs.ContentTemplate, "SelectedContentTemplate is the template the page was built with");
        first.HeaderTemplate = new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "head " + value });
        first.Header = "x";
        first.Icon = new T.Controls.TextBlock { Text = "icon" };
        var sprites = new List<MySprite>();
        host.Draw(sprites);
        Check(sprites.Any(sp => sp.Data == "head x") && sprites.Any(sp => sp.Data == "icon"),
            "TabItem.HeaderTemplate builds a value header and Icon shows beside it");

        long frame = 0;
        var queued = new List<Action>();
        var clock = new T.Animation.AnimationController(() => frame, queued.Add, () => { });
        Action<long> runTo = target =>
        {
            for (; frame <= target; frame++)
            {
                Action[] callbacks = queued.ToArray();
                queued.Clear();
                foreach (Action callback in callbacks)
                    callback();
            }
        };
        var sliding = new T.Controls.TabControl
        {
            ItemsSource = new List<object> { "one", "two" },
            ContentTemplate = new T.Styling.DataTemplate(value => new T.Controls.TextBlock { Text = "page " + value }),
            PageTransition = new T.Animation.PageSlide(TimeSpan.FromSeconds(0.5))
        };
        var slideHost = new T.Lcd.LcdGuiHost(SurfaceMock.Create(new Vector2(300, 200)), sliding, clock);
        slideHost.Input.KeyboardEnabled = false;
        slideHost.Arrange(new RectangleF(0, 0, 300, 200));
        sliding.SelectedIndex = 1;
        runTo(10);
        slideHost.Arrange(new RectangleF(0, 0, 300, 200));
        var both = Descendants<T.Controls.TextBlock>(sliding).Where(t => t.Text == "page one" || t.Text == "page two").ToList();
        runTo(60);
        slideHost.Arrange(new RectangleF(0, 0, 300, 200));
        var after = Descendants<T.Controls.TextBlock>(sliding).Where(t => t.Text == "page one" || t.Text == "page two").ToList();
        Check(both.Count == 2 && after.Count == 1 && after[0].Text == "page two",
            "PageTransition slides the old page out and the new one in, then drops the old (" + both.Count + ", " + after.Count + ")");
    }

    static void CarouselSwipeChecks()
    {
        var carousel = new T.Controls.Carousel { ItemsSource = new List<object> { "p1", "p2", "p3" }, IsSwipeEnabled = true };
        var host = Host(carousel, 200, 100);
        host.Draw(new List<MySprite>());
        host.MovePointer(new Vector2(150, 50));
        host.SetPrimaryButton(true);
        host.MovePointer(new Vector2(120, 50));
        bool swiping = carousel.IsSwiping;
        host.MovePointer(new Vector2(60, 50));
        host.SetPrimaryButton(false);
        Check(swiping && !carousel.IsSwiping && carousel.SelectedIndex == 1,
            "a swipe left past a quarter page goes to the next page; IsSwiping while dragging (" + carousel.SelectedIndex + ")");
        host.MovePointer(new Vector2(100, 50));
        host.SetPrimaryButton(true);
        host.MovePointer(new Vector2(120, 50));
        host.SetPrimaryButton(false);
        Check(carousel.SelectedIndex == 1, "a short swipe settles back on the page");
        host.MovePointer(new Vector2(20, 50));
        host.SetPrimaryButton(true);
        host.MovePointer(new Vector2(190, 50));
        host.SetPrimaryButton(false);
        Check(carousel.SelectedIndex == 0, "a swipe right goes to the previous page (" + carousel.SelectedIndex + ")");
        carousel.IsSwipeEnabled = false;
        host.MovePointer(new Vector2(150, 50));
        host.SetPrimaryButton(true);
        host.MovePointer(new Vector2(20, 50));
        host.SetPrimaryButton(false);
        Check(carousel.SelectedIndex == 0, "without IsSwipeEnabled a drag does nothing");
    }

    static void RotateCenterChecks()
    {
        Func<T.Styling.Transform, Vector2> spriteAt = transform =>
        {
            var image = new T.Controls.Image { Source = "SquareSimple", Width = 40, Height = 40, RenderTransform = transform };
            var host = Host(new T.Controls.Border { Child = image, HorizontalAlignment = T.Core.HorizontalAlignment.Left, VerticalAlignment = T.Core.VerticalAlignment.Top }, 100, 100);
            var sprites = new List<MySprite>();
            host.Draw(sprites);
            MySprite sprite = sprites.Last(sp => sp.Type == SpriteType.TEXTURE);
            return sprite.Position ?? Vector2.Zero;
        };
        Vector2 plain = spriteAt(new T.Styling.RotateTransform(180f));
        Vector2 centered = spriteAt(new T.Styling.RotateTransform(180f, 10f, 0f));
        Check(Math.Abs(centered.X - plain.X - 20f) < 0.5f && Math.Abs(centered.Y - plain.Y) < 0.5f,
            "RotateTransform.CenterX turns the image about a point beside its center (" + plain + " -> " + centered + ")");
    }

    static void SolidBrushOpacityChecks()
    {
        var border = new T.Controls.Border { Width = 20, Height = 20, Background = new T.Styling.SolidColorBrush(new Color(255, 0, 0, 200), 0.5f) };
        Check(Frame(border).Any(sp => sp.Type == SpriteType.TEXTURE && sp.Color == new Color(255, 0, 0, 100)),
            "SolidColorBrush.Opacity multiplies the color's alpha");
        Check(!new T.Styling.SolidColorBrush(Color.Red, 0.5f).Equals(new T.Styling.SolidColorBrush(Color.Red)),
            "brushes of different opacity are not equal");
    }

    static void ImageBrushMarkupChecks()
    {
        const string brush = "<ImageBrush Source=\"SquareSimple\" DestinationRect=\"-5.6,-7.8,25.6,25.6\" TileMode=\"None\" TransformOrigin=\"50%,50%\" Transform=\"scale(2)\" />";
        var sheet = T.Styling.StyleSheet.Load(
            "<Styles xmlns=\"https://github.com/ArthurGamerHD/AcruxUI\">" +
            "<Style Selector=\"Border.arrow\"><Setter Property=\"Background\">" + brush + "</Setter></Style>" +
            "<Style Selector=\"ContentControl.arrow\"><Setter Property=\"Template\"><ControlTemplate>" +
            "<Border Width=\"14.4\" Height=\"10\" ClipToBounds=\"True\"><Border.Background>" + brush + "</Border.Background></Border>" +
            "</ControlTemplate></Setter></Style></Styles>");
        var styled = new T.Controls.Border { Width = 14.4f, Height = 10f, ClipToBounds = true };
        styled.Classes.Add("arrow");
        var templated = new T.Controls.ContentControl();
        templated.Classes.Add("arrow");
        var panel = new T.Layout.StackPanel { Styles = sheet };
        panel.AddChild(styled);
        panel.AddChild(templated);
        var sprites = Frame(panel);
        var expected = new T.Styling.RelativeRect(-5.6f, -7.8f, 25.6f, 25.6f, T.Styling.RelativeUnit.Absolute);
        var fromSetter = styled.Background as T.Styling.ImageBrush;
        var inner = Descendants<T.Controls.Border>(templated).FirstOrDefault();
        var fromTemplate = inner == null ? null : inner.Background as T.Styling.ImageBrush;
        Check(fromSetter != null && fromSetter.DestinationRect.Equals(expected) && fromSetter.Transform is T.Styling.ScaleTransform &&
              fromTemplate != null && fromTemplate.DestinationRect.Equals(expected),
            "ImageBrush DestinationRect, TileMode, Transform and TransformOrigin parse in style setters and templates");
        Check(sprites.Any(sp => sp.Type == SpriteType.CLIP_RECT && sp.Size.HasValue && Math.Abs(sp.Size.Value.X - 14.4f) < 1f),
            "an ImageBrush drawn past its element is clipped to the element's bounds (" + string.Join("; ", sprites.Select(sp => sp.Type + ":" + sp.Data + "@" + sp.Position + "x" + sp.Size)) + ")");
        var cropBrush = new T.Styling.ImageBrush("SquareSimple") { SourceRect = T.Styling.RelativeRect.Parse("25%,25%,50%,50%") };
        var crop = new T.Controls.Border { Width = 20, Height = 20, Background = cropBrush };
        var previousSize = T.Lcd.LcdTextureResolver.TextureSize;
        T.Lcd.LcdTextureResolver.TextureSize = name => new Vector2(64, 64);
        List<MySprite> cropSprites;
        try
        {
            cropSprites = Frame(crop);
        }
        finally
        {
            T.Lcd.LcdTextureResolver.TextureSize = previousSize;
        }
        Check(T.Styling.RelativeRect.Parse("25%,25%,50%,50%").Equals(new T.Styling.RelativeRect(.25f, .25f, .5f, .5f, T.Styling.RelativeUnit.Relative)) &&
              cropSprites.Any(sp => sp.Type == SpriteType.TEXTURE && sp.Size.HasValue && Math.Abs(sp.Size.Value.X - 40f) < 1f),
            "ImageBrush.SourceRect stretches the texture's part over the element (" + string.Join("; ", cropSprites.Select(sp => sp.Type + "@" + sp.Position + "x" + sp.Size)) + ")");
        var unsized = Frame(new T.Controls.Border { Width = 20, Height = 20, Background = new T.Styling.ImageBrush("SquareSimple") { SourceRect = T.Styling.RelativeRect.Parse("25%,25%,50%,50%") } });
        Check(unsized.Any(sp => sp.Type == SpriteType.TEXTURE && sp.Size.HasValue && Math.Abs(sp.Size.Value.X - 40f) < 1f),
            "a SourceRect in % crops without knowing the texture's size");
    }

    // A dock collapse button (the dock library's): style setters reach Path template parts when the button's class
    // changes from code, a Path honours RenderTransform, and a ContentPresenter takes the button's content.
    static void TemplatePartStyleChecks()
    {
        var sheet = T.Styling.StyleSheet.Load(
            "<Styles xmlns=\"https://github.com/ArthurGamerHD/AcruxUI\">" +
            "<Style Selector=\"Button.dock-collapse\"><Setter Property=\"Template\"><ControlTemplate>" +
            "<Border Background=\"{TemplateBinding Background}\"><StackPanel>" +
            "<Path Classes=\"dock-collapse-glyph\" Width=\"14\" Height=\"8\" Data=\"M1,1 L7,7 L13,1\" Stroke=\"{TemplateBinding Foreground}\" StrokeThickness=\"2\" />" +
            "<Path Classes=\"dock-collapse-open\" Width=\"14\" Height=\"8\" Data=\"M1,1 L7,7 L13,1\" Stroke=\"White\" StrokeThickness=\"2\" />" +
            "<Path Classes=\"dock-collapse-folded\" Width=\"14\" Height=\"8\" Data=\"M1,1 L7,7 L13,1\" Stroke=\"White\" StrokeThickness=\"2\" />" +
            "</StackPanel></Border></ControlTemplate></Setter></Style>" +
            "<Style Selector=\"Button.dock-collapse.collapsed Path.dock-collapse-glyph\"><Setter Property=\"RenderTransform\" Value=\"rotate(-90deg)\" /></Style>" +
            "<Style Selector=\"Button.dock-collapse Path.dock-collapse-folded\"><Setter Property=\"IsVisible\" Value=\"False\" /></Style>" +
            "<Style Selector=\"Button.dock-collapse.collapsed Path.dock-collapse-open\"><Setter Property=\"IsVisible\" Value=\"False\" /></Style>" +
            "<Style Selector=\"Button.content-host\"><Setter Property=\"Template\"><ControlTemplate>" +
            "<Border><ContentPresenter Content=\"{TemplateBinding Content}\" /></Border>" +
            "</ControlTemplate></Setter></Style>" +
            "</Styles>");
        var button = new T.Controls.Button();
        button.Classes.Add("dock-collapse");
        var hosted = new T.Controls.Button { Content = "hosted text" };
        hosted.Classes.Add("content-host");
        var panel = new T.Layout.StackPanel { Styles = sheet };
        panel.AddChild(button);
        panel.AddChild(hosted);
        var host = Host(panel, 200, 200);
        host.Draw(new List<MySprite>());
        Func<string, T.Controls.Shapes.Path> part = name => Descendants<T.Controls.Shapes.Path>(button).FirstOrDefault(p => p.Classes.Contains(name));
        Check(part("dock-collapse-glyph") != null && part("dock-collapse-glyph").RenderTransform == null &&
              part("dock-collapse-open").IsVisible && !part("dock-collapse-folded").IsVisible,
            "descendant selectors reach Path template parts (folded hidden, open shown)");
        button.Classes.Set("collapsed", true);
        host.Draw(new List<MySprite>());
        Check(part("dock-collapse-glyph").RenderTransform is T.Styling.RotateTransform && !part("dock-collapse-open").IsVisible,
            "a class set from code restyles the template parts (glyph rotated, open hidden: " +
            part("dock-collapse-glyph").RenderTransform + ", " + part("dock-collapse-open").IsVisible + ")");
        var sprites = new List<MySprite>();
        host.Draw(sprites);
        // Path draws a dynamic texture through context.DrawTexture (none in this host): an Image stands in.
        // Left-top in its 40x20 parent: center (7,4), turned 90° about the parent's center (20,10) lands at (26,-3).
        var child = new T.Controls.Image { Width = 14, Height = 8, Source = "SquareSimple", Stretch = T.Styling.Stretch.Fill,
            HorizontalAlignment = T.Core.HorizontalAlignment.Left, VerticalAlignment = T.Core.VerticalAlignment.Top };
        var turned = new T.Controls.Border { Width = 40, Height = 20, Child = child, RenderTransform = new T.Styling.RotateTransform(90f),
            HorizontalAlignment = T.Core.HorizontalAlignment.Left, VerticalAlignment = T.Core.VerticalAlignment.Top };
        var turnedHost = Host(new T.Controls.Border { Child = turned }, 100, 100);
        var turnedSprites = new List<MySprite>();
        turnedHost.Draw(turnedSprites);
        MySprite pathSprite = turnedSprites.LastOrDefault(sp => sp.Type == SpriteType.TEXTURE);
        Check(Math.Abs(pathSprite.RotationOrScale - (float)Math.PI / 2f) < 0.01f &&
              pathSprite.Position.HasValue && Math.Abs(pathSprite.Position.Value.X - 26f) < 1f && Math.Abs(pathSprite.Position.Value.Y + 3f) < 1f,
            "a child turns with its rotated parent, about the parent's origin (" + pathSprite.Position + ", " + pathSprite.RotationOrScale + ")");
        sprites = new List<MySprite>();
        host.Draw(sprites);
        Check(sprites.Count(sp => sp.Data == "hosted text") == 1,
            "{TemplateBinding Content} on a Button's ContentPresenter shows its content once (" + sprites.Count(sp => sp.Data == "hosted text") + ")");
    }

    static void PointerCaptureChecks()
    {
        var log = new List<string>();
        var source = new T.Controls.Button { Content = "b", Width = 50, Height = 30 };
        var sink = new T.Controls.Button { Content = "b", Width = 50, Height = 30 };
        var other = new T.Controls.Button { Content = "b", Width = 50, Height = 30 };
        var panel = new T.Layout.StackPanel();
        panel.AddChild(source);
        panel.AddChild(sink);
        panel.AddChild(other);
        var host = Host(panel, 200, 200);
        T.Core.VisualElement implicitCapture = null;
        source.PointerPressed += (sender, e) => { implicitCapture = e.Pointer.Captured; e.Pointer.Capture(sink); };
        source.PointerCaptureLost += (sender, e) => log.Add("source lost");
        sink.PointerMoved += (sender, e) => log.Add("sink moved " + (e.Pointer.Captured == sink));
        sink.PointerReleased += (sender, e) => log.Add("sink released");
        sink.PointerCaptureLost += (sender, e) => log.Add("sink lost");
        other.PointerMoved += (sender, e) => log.Add("other moved");

        host.MovePointer(source.Bounds.Center);
        host.SetPrimaryButton(true);
        Check(implicitCapture == null || implicitCapture == source, "inside PointerPressed nothing else holds the pointer yet");
        host.MovePointer(other.Bounds.Center);
        host.SetPrimaryButton(false);
        Check(string.Join(" | ", log) == "sink moved True | sink released | sink lost",
            "Capture sends moves and the release to the captured element wherever the pointer is, then releases it (" + string.Join(" | ", log) + ")");

        log.Clear();
        sink.PointerPressed += (sender, e) => e.Pointer.Capture(sink);
        host.MovePointer(sink.Bounds.Center);
        host.SetPrimaryButton(true);
        panel.RemoveChild(sink);
        panel.AddChild(sink);
        host.MovePointer(other.Bounds.Center + new Vector2(0, 3));
        bool keptWhileReparented = log.Contains("sink moved True");
        panel.RemoveChild(sink);
        host.MovePointer(other.Bounds.Center);
        host.SetPrimaryButton(false);
        Check(keptWhileReparented && log.Contains("sink lost") && !log.Contains("sink released"),
            "a captured element moved in the tree keeps the pointer; one taken out of the tree loses it (" + string.Join(" | ", log) + ")");
    }

    static void PointerEventChecks()
    {
        var log = new List<string>();
        int clicks = 0;
        var button = new T.Controls.Button { Content = "one", Height = 30 };
        button.Click += (sender, e) => clicks++;
        var panel = new T.Layout.StackPanel { Width = 200 };
        panel.AddChild(new T.Controls.TextBlock { Text = "above", Height = 20 });
        panel.AddChild(button);
        button.PointerPressed += (sender, e) => log.Add("pressed " + e.GetPosition(button).X + " " + e.ClickCount + " " +
                                                          e.GetCurrentPoint(button).Properties.PointerUpdateKind);
        panel.PointerPressed += (sender, e) => log.Add("panel pressed " + e.GetPosition(panel).Y);
        button.PointerMoved += (sender, e) => log.Add("moved " + e.Properties.IsLeftButtonPressed);
        button.PointerReleased += (sender, e) => log.Add("released " + e.InitialPressMouseButton);
        button.PointerCaptureLost += (sender, e) => log.Add("lost");
        var host = Host(panel, 200, 200);

        host.MovePointer(button.Bounds.Position + new Vector2(7, 5));
        log.Clear();
        host.SetPrimaryButton(true);
        Check(string.Join(" | ", log) == "pressed 7 1 LeftButtonPressed | panel pressed 25",
            "PointerPressed bubbles from the element under the pointer, positions relative to each (" + string.Join(" | ", log) + ")");
        log.Clear();
        host.MovePointer(button.Bounds.Position + new Vector2(9, 5));
        Check(string.Join(" | ", log) == "moved True", "PointerMoved comes to the pressed element (" + string.Join(" | ", log) + ")");
        log.Clear();
        host.SetPrimaryButton(false);
        Check(string.Join(" | ", log) == "released Left | lost" && clicks == 1,
            "PointerReleased, then PointerCaptureLost; the button's own click still works (" + string.Join(" | ", log) + ", " + clicks + ")");
        log.Clear();
        host.SetPrimaryButton(true);
        host.SetPrimaryButton(false);
        Check(log.Contains("pressed 9 2 LeftButtonPressed"), "the second press of a double click has ClickCount 2 (" + string.Join(" | ", log) + ")");

        Action<object, T.Core.Input.PointerPressedEventArgs> eat = (sender, e) => e.Handled = true;
        button.PointerPressed += eat;
        log.Clear();
        host.ClickSecondary();
        Check(log.Contains("pressed 9 1 RightButtonPressed") && !log.Any(l => l.StartsWith("panel")) && log.Contains("released Right"),
            "a right press raises PointerPressed too; handling it stops the bubbling (" + string.Join(" | ", log) + ")");
        button.PointerPressed -= eat;

        log.Clear();
        host.MovePointer(new Vector2(5, 5));
        Check(log.Count == 0, "a move over another element does not reach the button (" + string.Join(" | ", log) + ")");
        // Scaled content: a tap and a press at the same spot report the same position, mapped through the scale.
        var scaled = new T.Controls.Button { Content = "s", Width = 50, Height = 50 };
        var viewbox = new T.Layout.Viewbox { Width = 200, Height = 200, Child = scaled };
        var scaledHost = Host(viewbox, 200, 200);
        Vector2 pressedAt = Vector2.Zero, tappedAt = Vector2.One * -1;
        scaled.PointerPressed += (sender, e) => pressedAt = e.GetPosition(scaled);
        scaled.Tapped += (sender, e) => tappedAt = e.GetPosition(scaled);
        scaledHost.MovePointer(new Vector2(30, 20));
        scaledHost.SetPrimaryButton(true);
        scaledHost.SetPrimaryButton(false);
        Check(pressedAt == tappedAt && Math.Abs(pressedAt.X - 7.5f) < .01f && Math.Abs(pressedAt.Y - 5f) < .01f,
            "positions map through a scale, the same for Tapped and PointerPressed (" + pressedAt + " / " + tappedAt + ")");
    }

    static void InputEventChecks()
    {
        var log = new List<string>();
        var first = new T.Controls.Button { Content = "one", Height = 30 };
        var second = new T.Controls.Button { Content = "two", Height = 30 };
        var box = new T.Controls.TextBox { Width = 100 };
        var panel = new T.Layout.StackPanel { Width = 200 };
        panel.AddChild(first);
        panel.AddChild(second);
        panel.AddChild(box);
        panel.KeyDown += (sender, e) => log.Add("panel down " + e.Key + " from " + ((T.Controls.Button)e.Source).Content);
        first.KeyDown += (sender, e) => log.Add("down " + e.Key + " " + e.KeyModifiers);
        first.KeyUp += (sender, e) => log.Add("up " + e.Key);
        first.GotFocus += (sender, e) => log.Add("got " + e.NavigationMethod);
        first.LostFocus += (sender, e) => log.Add("lost");
        panel.GotFocus += (sender, e) => log.Add("panel got");
        var host = Host(panel, 200, 200);
        var input = new ScriptedInput();

        first.Focus();
        Check(string.Join(" | ", log) == "got Unspecified | panel got", "GotFocus is raised and bubbles (" + string.Join(" | ", log) + ")");
        log.Clear();
        input.Press(host, T.Core.Input.Key.A);
        input.Press(host);
        Check(string.Join(" | ", log) == "down A None | panel down A from one | up A",
            "KeyDown bubbles from the focused control, KeyUp follows the release (" + string.Join(" | ", log) + ")");
        log.Clear();
        input.Press(host, T.Core.Input.Key.Tab);
        Check(second.IsFocused && log.Contains("lost") && log.Contains("panel down Tab from one"), "Tab raises KeyDown, then LostFocus as focus moves");
        input.Press(host);
        first.Focus();
        log.Clear();
        Action<object, T.Core.Input.KeyEventArgs> eatTab = (sender, e) => { if (e.Key == T.Core.Input.Key.Tab) e.Handled = true; };
        first.KeyDown += eatTab;
        input.Press(host, T.Core.Input.Key.Tab);
        input.Press(host);
        Check(first.IsFocused && !log.Contains("panel down Tab from one"), "a handled KeyDown stops bubbling and keeps Tab from moving focus");
        first.KeyDown -= eatTab;

        log.Clear();
        host.MovePointer(second.Bounds.Center);
        host.SetPrimaryButton(true);
        host.SetPrimaryButton(false);
        Check(second.IsFocused && log.Contains("lost"), "a click moves focus with LostFocus");
        first.Tapped += (sender, e) => log.Add("tapped " + e.GetPosition(first).X);
        first.DoubleTapped += (sender, e) => log.Add("double");
        first.RightTapped += (sender, e) => { log.Add("right"); e.Handled = true; };
        first.GotFocus += (sender, e) => log.Add("got by " + e.NavigationMethod);
        log.Clear();
        host.MovePointer(first.Bounds.Position + new Vector2(7, 5));
        host.SetPrimaryButton(true);
        host.SetPrimaryButton(false);
        Check(log.Contains("got by Pointer") && log.Contains("tapped 7"), "a click raises Tapped with its position, GotFocus says Pointer (" + string.Join(" | ", log) + ")");
        log.Clear();
        host.SetPrimaryButton(true);
        host.SetPrimaryButton(false);
        Check(string.Join(" | ", log) == "double", "a second click at once raises DoubleTapped and no Tapped (" + string.Join(" | ", log) + ")");
        log.Clear();
        first.ContextMenu = new T.Controls.ContextMenu();
        host.ClickSecondary();
        Check(log.Contains("right") && host.VisualTree.OpenToolTipTarget == null && !first.ContextMenu.IsOpen,
            "a secondary click raises RightTapped; handling it keeps the context menu shut");

        float wheel = 0f;
        first.PointerWheelChanged += (sender, e) => { wheel = e.Delta.Y; };
        host.Scroll(120);
        Check(Math.Abs(wheel - 1f) < .001f, "the wheel raises PointerWheelChanged in notches (" + wheel + ")");

        box.Focus();
        box.TextInput += (sender, e) => { if (e.Text == "x") e.Handled = true; };
        input.Type(host, "x");
        input.Type(host, "y");
        Check(box.Text == "y", "a handled TextInput keeps the text from the TextBox (" + box.Text + ")");
    }
}
