using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Acrux.Generator;

/// <summary>
/// ACRUX024: an override of one of VisualElement's released pointer hooks (PointerPressed(Vector2), PointerMoved,
/// PointerReleased, PointerCaptureLost), which the ClientApi no longer declares: Avalonia's events of those names took
/// their place. The toolkit still serves the hooks to mods built with an older ClientApi; a mod built now moves to
/// Avalonia's On* method. There is no code fix on purpose: a mechanical conversion would carry the old hooks'
/// behavior (left button only, own events only, layout-space points) into new code.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PointerHookMigrationAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "ACRUX024";
    const string VisualElement = "Acrux.Core.VisualElement";
    const string Vector2 = "VRageMath.Vector2";

    static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
        DiagnosticId,
        "Released pointer hooks were replaced by Avalonia's",
        "'{0}' no longer exists: override {1} instead",
        "Acrux.Generator",
        DiagnosticSeverity.Error,
        true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeMethod, SymbolKind.Method);
    }

    /// <summary>The Avalonia method replacing a released hook of this name and parameter types, or null.</summary>
    public static string Replacement(string name, ImmutableArray<IParameterSymbol> parameters)
    {
        string[] types = parameters.Select(p => p.Type.ToDisplayString()).ToArray();
        switch (name)
        {
            case "PointerPressed" when types.SequenceEqual(new[] { Vector2 }):
                return "OnPointerPressed(PointerPressedEventArgs e)";
            case "PointerMoved" when types.SequenceEqual(new[] { Vector2, Vector2 }):
                return "OnPointerMoved(PointerEventArgs e)";
            case "PointerReleased" when types.SequenceEqual(new[] { Vector2, "bool" }):
                return "OnPointerReleased(PointerReleasedEventArgs e)";
            case "PointerCaptureLost" when types.Length == 0:
                return "OnPointerCaptureLost(PointerCaptureLostEventArgs e)";
            default:
                return null;
        }
    }

    static void AnalyzeMethod(SymbolAnalysisContext context)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (!method.IsOverride || method.OverriddenMethod != null || !method.ReturnsVoid)
            return;
        string replacement = Replacement(method.Name, method.Parameters);
        if (replacement == null || !DerivesFromVisualElement(method.ContainingType))
            return;
        foreach (Location location in method.Locations)
            context.ReportDiagnostic(Diagnostic.Create(Rule, location, method.Name, replacement));
    }

    static bool DerivesFromVisualElement(INamedTypeSymbol type)
    {
        for (INamedTypeSymbol current = type?.BaseType; current != null; current = current.BaseType)
        {
            if (current.ToDisplayString() == VisualElement)
                return true;
        }
        return false;
    }
}
