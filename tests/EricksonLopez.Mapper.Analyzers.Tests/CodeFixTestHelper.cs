// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mapper.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace EricksonLopez.Mapper.Analyzers.Tests;

public static class CodeFixTestHelper
{
    public static DiagnosticDescriptor CreateDescriptor(string id, string messageFormat)
        => new(id, "Test Diagnostic", messageFormat, "EricksonLopez.Mapper", DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly ImmutableArray<MetadataReference> StandardReferences = ImmutableArray.Create<MetadataReference>(
        MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(Console).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(System.Collections.Immutable.ImmutableArray).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(EricksonLopez.Mapper.MapperAttribute).Assembly.Location),
        MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("System.Runtime").Location),
        MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("System.Collections").Location));

    private static Document CreateDocument(AdhocWorkspace workspace, string sourceText)
    {
        var projectId = ProjectId.CreateNewId();
        var solution = workspace.CurrentSolution
            .AddProject(projectId, "TestProject", "TestProject", LanguageNames.CSharp)
            .WithProjectCompilationOptions(
                projectId,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
            .WithProjectMetadataReferences(projectId, StandardReferences);

        var docId = DocumentId.CreateNewId(projectId);
        solution = solution.AddDocument(docId, "Test.cs", SourceText.From(sourceText));
        return solution.GetDocument(docId)!;
    }

    /// <summary>
    /// Synthesizes an adhoc document and invokes <see cref="CodeFixProvider.RegisterCodeFixesAsync"/> with a diagnostic built directly from a descriptor and text span.
    /// <para><b>Usage:</b> Preferred for standard single-location diagnostics when the exact character span within <paramref name="sourceText"/> is known.</para>
    /// </summary>
    public static async Task<List<CodeAction>> GetRegisteredCodeActionsAsync(
        CodeFixProvider provider,
        string sourceText,
        DiagnosticDescriptor descriptor,
        TextSpan span,
        params object[] messageArgs)
    {
        using var adhocWorkspace = new AdhocWorkspace();
        var document = CreateDocument(adhocWorkspace, sourceText);
        var syntaxTree = await document.GetSyntaxTreeAsync().ConfigureAwait(false);

        var diagnostic = Diagnostic.Create(
            descriptor,
            Location.Create(syntaxTree!, span),
            messageArgs);

        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None);

        await provider.RegisterCodeFixesAsync(context).ConfigureAwait(false);

        return actions;
    }

    public static async Task<List<CodeAction>> GetRegisteredCodeActionsForDiagnosticsAsync(
        CodeFixProvider provider,
        string sourceText,
        Func<SyntaxTree, IReadOnlyList<Diagnostic>> diagnosticsFactory,
        string? filePath = null)
    {
        using var adhocWorkspace = new AdhocWorkspace();
        var projectId = ProjectId.CreateNewId();
        var solution = adhocWorkspace.CurrentSolution
            .AddProject(projectId, "TestProject", "TestProject", LanguageNames.CSharp)
            .WithProjectCompilationOptions(
                projectId,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
            .WithProjectMetadataReferences(projectId, StandardReferences);

        var docId = DocumentId.CreateNewId(projectId);
        solution = solution.AddDocument(docId, filePath ?? "Test.cs", SourceText.From(sourceText), filePath: filePath ?? "Test.cs");
        var document = solution.GetDocument(docId)!;
        var syntaxTree = await document.GetSyntaxTreeAsync().ConfigureAwait(false);

        var diagnostics = diagnosticsFactory(syntaxTree!);
        var actions = new List<CodeAction>();
        var span = diagnostics.Count > 0 ? diagnostics[0].Location.SourceSpan : TextSpan.FromBounds(0, 0);
        var context = new CodeFixContext(
            document,
            span,
            diagnostics.ToImmutableArray(),
            (action, _) => actions.Add(action),
            CancellationToken.None);

        await provider.RegisterCodeFixesAsync(context).ConfigureAwait(false);
        return actions;
    }

    /// <summary>
    /// Synthesizes an adhoc document and invokes <see cref="CodeFixProvider.RegisterCodeFixesAsync"/> with a custom diagnostic factory.
    /// <para><b>Usage:</b> Preferred when the diagnostic location or properties must be dynamically resolved from the parsed <see cref="SyntaxTree"/> (e.g. node-relative location).</para>
    /// </summary>
    public static async Task<List<CodeAction>> GetRegisteredCodeActionsAsync(
        CodeFixProvider provider,
        string sourceText,
        Func<SyntaxTree, Diagnostic> diagnosticFactory)
    {
        using var adhocWorkspace = new AdhocWorkspace();
        var document = CreateDocument(adhocWorkspace, sourceText);
        var syntaxTree = await document.GetSyntaxTreeAsync().ConfigureAwait(false);

        var diagnostic = diagnosticFactory(syntaxTree!);

        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None);

        await provider.RegisterCodeFixesAsync(context).ConfigureAwait(false);

        return actions;
    }

    public static async Task<(List<CodeAction> Actions, string? UpdatedSource, ImmutableArray<Diagnostic> PostFixCompileErrors)> RunRealGeneratorCodeFixAsync(
        CodeFixProvider provider,
        string sourceText,
        string diagnosticId,
        bool applyFirstFix = true)
    {
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, sourceText);
        var compilation = (await document.Project.GetCompilationAsync().ConfigureAwait(false))!;

        var generator = new MapperGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out var generatorDiagnostics);

        var targetDiagnostic = generatorDiagnostics.FirstOrDefault(d => d.Id == diagnosticId);
        if (targetDiagnostic == null)
        {
            return (new List<CodeAction>(), null, ImmutableArray<Diagnostic>.Empty);
        }

        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, targetDiagnostic, (action, _) => actions.Add(action), CancellationToken.None);
        await provider.RegisterCodeFixesAsync(context).ConfigureAwait(false);

        if (!applyFirstFix || actions.Count == 0)
        {
            return (actions, null, ImmutableArray<Diagnostic>.Empty);
        }

        var ops = await actions[0].GetOperationsAsync(CancellationToken.None).ConfigureAwait(false);
        var applyOp = ops.OfType<ApplyChangesOperation>().Single();
        var updatedDoc = applyOp.ChangedSolution.GetDocument(document.Id)!;
        var updatedText = (await updatedDoc.GetTextAsync().ConfigureAwait(false)).ToString();

        var updatedCompilation = (await updatedDoc.Project.GetCompilationAsync().ConfigureAwait(false))!;
        GeneratorDriver postFixDriver = CSharpGeneratorDriver.Create(new MapperGenerator());
        postFixDriver.RunGeneratorsAndUpdateCompilation(updatedCompilation, out var finalCompilation, out var postFixGenDiags);
        var compileErrors = finalCompilation.GetDiagnostics()
            .Concat(postFixGenDiags)
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToImmutableArray();

        return (actions, updatedText, compileErrors);
    }
}
