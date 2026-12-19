// Compiled at design time only into obj/acrux-intellisense/Avalonia.Base.dll (see AcruxIntellisense.props). Never shipped.
// Rider's XAML engine turns on its Avalonia support for a project that references an assembly named "Avalonia.Base",
// and recognises the types below by full name. They stand in for markup Acrux handles itself (the view generator and
// the toolkit's parser), so Rider can resolve and complete it; members mirror what Acrux accepts.
using System;
using System.Globalization;

namespace Avalonia
{
    // Base Rider looks for on a property's static "XProperty" descriptor field (Setter Property="X" and the like).
    // The client's StyledProperty<T> derives from it at design time (AcruxClientDesign.AcruxDesign.cs).
    public abstract class AvaloniaProperty
    {
        protected AvaloniaProperty() { }
    }
}

namespace Avalonia.Metadata
{
    // Maps an xmlns URI to a CLR namespace; AssemblyName points at another assembly (this one for the stand-ins).
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    public sealed class XmlnsDefinitionAttribute : Attribute
    {
        public XmlnsDefinitionAttribute(string xmlNamespace, string clrNamespace)
        {
            XmlNamespace = xmlNamespace;
            ClrNamespace = clrNamespace;
        }

        public string XmlNamespace { get; private set; }
        public string ClrNamespace { get; private set; }
        public string AssemblyName { get; set; }
    }

    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    public sealed class XmlnsPrefixAttribute : Attribute
    {
        public XmlnsPrefixAttribute(string xmlNamespace, string prefix)
        {
            XmlNamespace = xmlNamespace;
            Prefix = prefix;
        }

        public string XmlNamespace { get; private set; }
        public string Prefix { get; private set; }
    }

    // Marks the property child elements go to. Rider uses it only where a type has one (see AcruxClientDesign.AcruxDesign.cs).
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class ContentAttribute : Attribute
    {
    }
}

namespace Avalonia.Data
{
    // Acrux accepts OneWay (the default) and TwoWay.
    public enum BindingMode
    {
        OneWay,
        TwoWay
    }

    // {Binding Path, Mode=, Converter={StaticResource key}, ConverterParameter=, ConverterCulture=, StringFormat=}
    public class Binding
    {
        public Binding() { }
        public Binding(string path) { Path = path; }

        public string Path { get; set; }
        public BindingMode Mode { get; set; }
        public object Converter { get; set; }
        public object ConverterParameter { get; set; }
        public CultureInfo ConverterCulture { get; set; }
        public string StringFormat { get; set; }

        public object ProvideValue(IServiceProvider serviceProvider) { return this; }
    }

    // {TemplateBinding Property, Converter={StaticResource key}, ConverterParameter=, ConverterCulture=}
    public class TemplateBinding
    {
        public TemplateBinding() { }
        public TemplateBinding(string property) { Property = property; }

        public string Property { get; set; }
        public object Converter { get; set; }
        public object ConverterParameter { get; set; }
        public CultureInfo ConverterCulture { get; set; }

        public object ProvideValue(IServiceProvider serviceProvider) { return this; }
    }
}

namespace Avalonia.Markup.Xaml.MarkupExtensions
{
    public class DynamicResourceExtension
    {
        public DynamicResourceExtension() { }
        public DynamicResourceExtension(object resourceKey) { ResourceKey = resourceKey; }

        public object ResourceKey { get; set; }

        public object ProvideValue(IServiceProvider serviceProvider) { return this; }
    }

    public class StaticResourceExtension
    {
        public StaticResourceExtension() { }
        public StaticResourceExtension(object resourceKey) { ResourceKey = resourceKey; }

        public object ResourceKey { get; set; }

        public object ProvideValue(IServiceProvider serviceProvider) { return this; }
    }
}

namespace Avalonia.Controls
{
    // "Classes" in XAML: Rider handles Classes.name="{Binding Flag}" (a conditional style class) only when the name
    // resolves to this type. Acrux's own type is ClassesInternal in C# for that reason (on the bridge it is still
    // Acrux.Controls.Classes); Classes="a b" sets the control's Classes property, whatever its type.
    public sealed class Classes : System.Collections.Generic.List<string>
    {
    }

    // Design.* markup, read by the preview only (the view generator drops every Design.*): what DesignViewBuilder reads.
    public static class Design
    {
        // The view's data context in the preview.
        public static object GetDataContext(object target) { return null; }
        public static void SetDataContext(object target, object value) { }

        // The preview's size for the view.
        public static double GetWidth(object target) { return 0; }
        public static void SetWidth(object target, double value) { }
        public static double GetHeight(object target) { return 0; }
        public static void SetHeight(object target, double value) { }

        // What the preview shows instead of the bare control (a style file's sample, a control in a host).
        public static object GetPreviewWith(object target) { return null; }
        public static void SetPreviewWith(object target, object value) { }

        // Styles the preview applies to the view: StyleInclude and Style children.
        public static System.Collections.Generic.List<object> GetStyles(object target) { return null; }
        public static void SetStyles(object target, System.Collections.Generic.List<object> value) { }
    }
}

namespace Avalonia.Styling
{
    // The <Styles> root of a style file (the toolkit's style parser reads it): styles and style includes.
    public class Styles : System.Collections.Generic.List<object>
    {
    }
}
