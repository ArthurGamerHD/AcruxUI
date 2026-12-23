using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

/// <summary>ACRUX024 on sample mod code compiled against stand-ins for the ClientApi types.</summary>
static class Program
{
    // A stand-in VisualElement with one live hook (the real VRageMath is referenced).
    const string Stubs = @"
namespace Acrux.Core
{
    public class VisualElement
    {
        internal virtual void PointerHovered(VRageMath.Vector2 point) { }
    }
}
";

    const string Mod = @"using Acrux.Core;
using VRageMath;

namespace MyMod
{
    public sealed class Knob : VisualElement
    {
        bool _dragging;
        int e;

        internal override void PointerPressed(Vector2 point)
        {
            base.PointerPressed(point);
            _dragging = true;
        }

        internal override void PointerMoved(Vector2 point, Vector2 delta)
        {
            if (_dragging)
                e += (int)delta.X;
        }

        internal override void PointerReleased(Vector2 point, bool clicked) => _dragging = clicked;

        internal override void PointerCaptureLost()
        {
            _dragging = false;
        }

        internal override void PointerHovered(Vector2 point)
        {
        }
    }

    public class NotAnElement
    {
        public virtual void PointerPressed(Vector2 point) { }
    }

    public class Derived : NotAnElement
    {
        public override void PointerPressed(Vector2 point) { }
    }
}
";

    static int _failures;

    static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "  ok   " : "  FAIL ") + what);
        if (!ok)
            _failures++;
    }

    static async Task<int> Main()
    {
        var references = new List<MetadataReference>();
        foreach (string path in ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(System.IO.Path.PathSeparator))
            references.Add(MetadataReference.CreateFromFile(path));
        references.Add(MetadataReference.CreateFromFile(typeof(VRageMath.Vector2).Assembly.Location));

        var workspace = new AdhocWorkspace();
        Project project = workspace.AddProject(ProjectInfo.Create(ProjectId.CreateNewId(), VersionStamp.Default, "Mod", "Mod", LanguageNames.CSharp,
            compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary), metadataReferences: references));
        project = project.AddDocument("Stubs.cs", Stubs).Project;
        Document document = project.AddDocument("Knob.cs", Mod);

        var analyzer = new Acrux.Generator.PointerHookMigrationAnalyzer();
        List<Diagnostic> found = await Analyze(document, analyzer);
        Check(found.Count == 4 && found.Select(d => d.GetMessage()).All(m => m.Contains("override On")),
            "ACRUX024 flags the four released hooks, not a live override or a lookalike outside VisualElement (" + found.Count + ")");

        Console.WriteLine(_failures == 0 ? "ANALYZER CHECKS PASSED" : _failures + " ANALYZER CHECK(S) FAILED");
        return _failures == 0 ? 0 : 1;
    }

    static async Task<List<Diagnostic>> Analyze(Document document, DiagnosticAnalyzer analyzer)
    {
        Compilation compilation = await document.Project.GetCompilationAsync();
        var diagnostics = await compilation.WithAnalyzers(ImmutableArray.Create(analyzer)).GetAnalyzerDiagnosticsAsync();
        return diagnostics.Where(d => d.Id == "ACRUX024").OrderBy(d => d.Location.SourceSpan.Start).ToList();
    }
}
