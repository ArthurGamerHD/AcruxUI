using System;
using System.Collections.Generic;

namespace Acrux.Generator;

/// <summary>
/// Framework internals Acrux keeps public on types Avalonia also has, so advanced mods can drive the framework
/// directly (resource lookup, template and container plumbing, invalidation, the window platform). They are not
/// Avalonia's API and not a styling or convenience surface: anything that is belongs on Avalonia's name or in an
/// Acrux.Extensions class instead (ACRUX022).
///
/// Keep this list short and deliberate: a member goes here only when it is plumbing a mod may need to call or override,
/// never a visual knob or a renamed Avalonia member.
/// </summary>
internal static class AdvancedMemberWhitelist
{
    // Type|Member,Member,... (the type's simple name, as ACRUX022 reports it)
    static readonly string[] Table =
    {
        // Resource and style resolution.
        "Control|ChangeTrace,OnResourceChanged,ResolveResource,ResolveStyleSheet,ResourceParent,SetDynamicResource," +
        "TryFindResource,TryGetContextResource,WatchDynamicResource",
        "ResourceDictionary|Changed,Parent",

        // Rendering invalidation and lifetime.
        "Visual|ClearInvalidation,Dispose,Invalidate,InvalidationParent,PendingInvalidation",
        "Panel|DrawBackground",
        "Decorator|GetLayoutPadding,IsAuxiliaryChild",

        // Templates.
        "Control|UpdatePseudoClasses",
        "TemplatedControl|ArrangeTemplate,GetTemplateChild,IsApplyingTemplate,OnTemplateChanging,TemplateRoot",
        "ITemplate|Build",
        "IDataTemplate|Build",
        "ControlTemplate|Parse,ToUntyped",
        "ItemsPanelTemplate|Parse",
        "CompiledBinding|Dispose",

        // Item containers.
        "ItemsControl|AttachItemsPanel,CreateContainer,CreateDefaultItemsPanel,DetachItemsPanel,GetContainerAt," +
        "GetItemAt,IndexOfItem,ItemKeyComparer,ItemKeySelector,OnItemsRefreshed,PrepareContainer,RefreshItems",
        "ListBoxItem|Clicked,Item,MoveSelection",
        "ComboBox|OnDropDownOpenChanged,OnItemTemplateChanged",

        // Value coercion and change notification.
        "RangeBase|Coerce,EffectiveMaximum,RaiseValueChanged",
        "ToggleButton|CurrentCheckedValue",

        // Scroll bar parts, driven by their ScrollBar.
        "Track|LargeChange,MinimumThumbLength,MinimumThumbLengthProperty,Scroll,SmallChange",

        // Text layout.
        "TextBlock|InvalidateInlines",
        "TextPresenter|AlignmentWidth,CaretWidth,Color,GetCaretIndexAt,GetCaretOffset,Scale",
        "TextBox|HorizontalOffset",

        // Scrolling geometry.
        "ScrollViewer|IsHorizontallyScrollable,IsVerticallyScrollable,ViewportBounds",

        // Rendering of transforms.
        "Transform|RotationRadians",

                // Popups and the window platform.
        "Popup|OnOpening",
        "Window|BindOpen,FrameBounds,Platform,UnbindOpen",
        "IWindowImpl|BindOpen,Close,IsOpen,Open,UnbindOpen",
    };

    static readonly Dictionary<string, HashSet<string>> Members = Load();

    static Dictionary<string, HashSet<string>> Load()
    {
        var members = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (string row in Table)
        {
            // A type may have several rows (one per topic): they add up.
            string[] parts = row.Split('|');
            HashSet<string> names;
            if (!members.TryGetValue(parts[0], out names))
                members[parts[0]] = names = new HashSet<string>(StringComparer.Ordinal);
            names.UnionWith(parts[1].Split(','));
        }
        return members;
    }

    public static bool IsAllowed(string type, string member)
    {
        HashSet<string> names;
        return Members.TryGetValue(type, out names) && names.Contains(member);
    }
}
