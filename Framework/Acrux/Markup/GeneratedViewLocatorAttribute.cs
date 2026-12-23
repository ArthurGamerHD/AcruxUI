using System;

namespace Acrux.Markup
{
    /// <summary>
    /// Makes the class a generated view locator (Avalonia's ViewLocator, without reflection): on a partial class that
    /// implements <see cref="Acrux.Styling.IDataTemplate"/>, the UI generator writes Build and Match, mapping each view
    /// model type to the generated view whose root x:DataType it is (<c>new FooView { DataContext = vm }</c>). The exact
    /// type is matched first, then the nearest base type. With a base type, only view models of that type and its
    /// subclasses are covered. Put an instance in a DataTemplates collection:
    /// <c>&lt;DockControl.DataTemplates&gt;&lt;local:EditorViewLocator /&gt;&lt;/DockControl.DataTemplates&gt;</c>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class GeneratedViewLocatorAttribute : Attribute
    {
        public GeneratedViewLocatorAttribute()
        {
        }

        /// <param name="baseType">The view model base type the locator covers (read by the generator).</param>
        public GeneratedViewLocatorAttribute(Type baseType)
        {
        }
    }
}
