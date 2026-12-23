using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

/// <summary>
/// Fills in classes marked [Acrux.Markup.GeneratedViewLocator]: Build and Match of IDataTemplate, mapping each view
/// model type to the generated view whose root x:DataType it is. Types are tested most derived first, so a view model
/// gets its own view, else the one of its nearest base type. No reflection: plain `is` tests and constructors.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class ViewLocatorGenerator : IIncrementalGenerator
{
    const string AttributeName = "Acrux.Markup.GeneratedViewLocatorAttribute";

    static readonly DiagnosticDescriptor InvalidLocator = new DiagnosticDescriptor(
        "ACRUX025", "Invalid generated view locator", "{0}", "Acrux.Generator", DiagnosticSeverity.Error, true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var mappings = context.AdditionalTextsProvider
            .Where(static file =>
                file.Path.EndsWith(".acrux.xaml", StringComparison.OrdinalIgnoreCase) ||
                file.Path.EndsWith("View.xaml", StringComparison.OrdinalIgnoreCase) ||
                file.Path.EndsWith(".acrux.axaml", StringComparison.OrdinalIgnoreCase) ||
                file.Path.EndsWith("View.axaml", StringComparison.OrdinalIgnoreCase))
            .Select(static (file, cancellationToken) => ReadMapping(file, cancellationToken))
            .Where(static mapping => mapping != null)
            .Collect();

        var locators = context.SyntaxProvider.ForAttributeWithMetadataName(
                AttributeName,
                static (node, _) => node is ClassDeclarationSyntax,
                static (attributeContext, _) => (INamedTypeSymbol)attributeContext.TargetSymbol)
            .Collect();

        context.RegisterSourceOutput(
            locators.Combine(mappings).Combine(context.CompilationProvider),
            static (productionContext, input) =>
                Generate(input.Left.Left, input.Left.Right, input.Right, productionContext));
    }

    // A view's backing class and its root x:DataType, as metadata names.
    sealed class ViewMapping : IEquatable<ViewMapping>
    {
        public ViewMapping(string path, string view, string dataType)
        {
            Path = path;
            View = view;
            DataType = dataType;
        }

        public string Path { get; }
        public string View { get; }
        public string DataType { get; }

        public bool Equals(ViewMapping other) =>
            other != null && Path == other.Path && View == other.View && DataType == other.DataType;

        public override bool Equals(object obj) => Equals(obj as ViewMapping);
        public override int GetHashCode() => (Path ?? "").GetHashCode() ^ (View ?? "").GetHashCode() ^ (DataType ?? "").GetHashCode();
    }

    static ViewMapping ReadMapping(AdditionalText file, CancellationToken cancellationToken)
    {
        string text = file.GetText(cancellationToken)?.ToString();
        if (string.IsNullOrWhiteSpace(text))
            return null;
        XElement root;
        try
        {
            root = XDocument.Parse(text).Root;
        }
        catch (XmlException)
        {
            return null;
        }
        if (root == null)
            return null;
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        string view = (string)root.Attribute(x + "Class");
        string dataType = (string)root.Attribute(x + "DataType");
        if (string.IsNullOrWhiteSpace(view) || string.IsNullOrWhiteSpace(dataType))
            return null;
        dataType = dataType.Trim();
        int separator = dataType.IndexOf(':');
        if (separator > 0)
        {
            XNamespace ns = root.GetNamespaceOfPrefix(dataType.Substring(0, separator));
            if (ns == null || !ns.NamespaceName.StartsWith("using:", StringComparison.Ordinal))
                return null;
            dataType = ns.NamespaceName.Substring("using:".Length) + "." + dataType.Substring(separator + 1);
        }
        return new ViewMapping(file.Path, view.Trim(), dataType);
    }

    static void Generate(ImmutableArray<INamedTypeSymbol> locators, ImmutableArray<ViewMapping> mappings,
        Compilation compilation, SourceProductionContext context)
    {
        if (locators.IsDefaultOrEmpty)
            return;
        INamedTypeSymbol dataTemplate = compilation.GetTypeByMetadataName("Acrux.Styling.IDataTemplate");
        var emitted = new HashSet<string>(StringComparer.Ordinal);
        foreach (INamedTypeSymbol locator in locators.Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default))
        {
            string name = locator.ToDisplayString();
            Location location = locator.Locations.FirstOrDefault();
            if (locator.ContainingType != null || locator.TypeParameters.Length != 0 ||
                !locator.DeclaringSyntaxReferences.All(r => ((ClassDeclarationSyntax)r.GetSyntax()).Modifiers.Any(m => m.IsKind(SyntaxKind.PartialKeyword))))
            {
                context.ReportDiagnostic(Diagnostic.Create(InvalidLocator, location,
                    "View locator '" + name + "' must be a partial, non-generic, top-level class."));
                continue;
            }
            if (dataTemplate == null || !locator.AllInterfaces.Contains(dataTemplate, SymbolEqualityComparer.Default))
            {
                context.ReportDiagnostic(Diagnostic.Create(InvalidLocator, location,
                    "View locator '" + name + "' must implement Acrux.Styling.IDataTemplate."));
                continue;
            }
            AttributeData attribute = locator.GetAttributes().First(a => a.AttributeClass?.ToDisplayString() == AttributeName);
            INamedTypeSymbol baseType = attribute.ConstructorArguments.Length == 1
                ? attribute.ConstructorArguments[0].Value as INamedTypeSymbol
                : null;

            var entries = new List<KeyValuePair<INamedTypeSymbol, INamedTypeSymbol>>();
            var seen = new Dictionary<INamedTypeSymbol, ViewMapping>(SymbolEqualityComparer.Default);
            bool failed = false;
            foreach (ViewMapping mapping in mappings.OrderBy(m => m.Path, StringComparer.Ordinal))
            {
                INamedTypeSymbol view = compilation.GetTypeByMetadataName(mapping.View);
                INamedTypeSymbol model = compilation.GetTypeByMetadataName(mapping.DataType);
                if (view == null || model == null || !HasParameterlessConstructor(view))
                    continue;
                if (baseType != null && !IsAssignable(model, baseType))
                    continue;
                ViewMapping other;
                if (seen.TryGetValue(model, out other))
                {
                    context.ReportDiagnostic(Diagnostic.Create(InvalidLocator, location,
                        "View locator '" + name + "': both " + other.View + " and " + mapping.View + " are views of " +
                        model.ToDisplayString() + "; narrow the locator with a base type, or give one view another x:DataType."));
                    failed = true;
                    continue;
                }
                seen.Add(model, mapping);
                entries.Add(new KeyValuePair<INamedTypeSymbol, INamedTypeSymbol>(model, view));
            }
            if (failed)
                continue;

            // Most derived first: classes by depth (deepest first), then interfaces.
            entries = entries
                .OrderBy(e => e.Key.TypeKind == TypeKind.Interface ? 1 : 0)
                .ThenByDescending(e => Depth(e.Key))
                .ThenBy(e => e.Key.ToDisplayString(), StringComparer.Ordinal)
                .ToList();

            var builder = new StringBuilder();
            builder.AppendLine("// <auto-generated/>");
            bool hasNamespace = !locator.ContainingNamespace.IsGlobalNamespace;
            if (hasNamespace)
                builder.Append("namespace ").AppendLine(locator.ContainingNamespace.ToDisplayString()).AppendLine("{");
            builder.Append("    partial class ").AppendLine(locator.Name);
            builder.AppendLine("    {");
            builder.AppendLine("        /// <summary>The generated view of the value's type (or of its nearest base type); null for others.</summary>");
            builder.AppendLine("        public global::Acrux.Core.VisualElement Build(object value)");
            builder.AppendLine("        {");
            foreach (var entry in entries)
                builder.Append("            if (value is ").Append(Full(entry.Key)).Append(") return new ").Append(Full(entry.Value))
                    .AppendLine(" { DataContext = value };");
            builder.AppendLine("            return null;");
            builder.AppendLine("        }");
            builder.AppendLine();
            builder.AppendLine("        public bool Match(object data)");
            builder.AppendLine("        {");
            builder.Append("            return ");
            builder.Append(entries.Count == 0 ? "false" : string.Join(" || ", entries.Select(e => "data is " + Full(e.Key))));
            builder.AppendLine(";");
            builder.AppendLine("        }");
            builder.AppendLine("    }");
            if (hasNamespace)
                builder.AppendLine("}");
            string hint = name.Replace('<', '_').Replace('>', '_') + ".ViewLocator.g.cs";
            if (emitted.Add(hint))
                context.AddSource(hint, builder.ToString());
        }
    }

    static string Full(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    static int Depth(INamedTypeSymbol type)
    {
        int depth = 0;
        for (INamedTypeSymbol current = type.BaseType; current != null; current = current.BaseType)
            depth++;
        return depth;
    }

    static bool IsAssignable(INamedTypeSymbol type, INamedTypeSymbol target)
    {
        for (INamedTypeSymbol current = type; current != null; current = current.BaseType)
            if (SymbolEqualityComparer.Default.Equals(current, target))
                return true;
        return type.AllInterfaces.Contains(target, SymbolEqualityComparer.Default);
    }

    static bool HasParameterlessConstructor(INamedTypeSymbol type)
    {
        return !type.IsAbstract && type.InstanceConstructors.Any(c => c.Parameters.Length == 0 &&
            (c.DeclaredAccessibility == Accessibility.Public || c.DeclaredAccessibility == Accessibility.Internal));
    }
}
