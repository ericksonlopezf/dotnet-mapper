// Copyright © Erickson Lopez. MIT License.
using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace EricksonLopez.Mapper.Generator.Pipeline;

internal static class DiagnosticLocationHelper
{
    public static Models.DiagnosticInfo CreateDiagnostic(
        DiagnosticDescriptor descriptor,
        Location location,
        params string[] args)
    {
        var lineSpan = location.GetLineSpan();
        return new Models.DiagnosticInfo(
            descriptor.Id,
            descriptor.Title.ToString(CultureInfo.InvariantCulture),
            descriptor.MessageFormat.ToString(CultureInfo.InvariantCulture),
            descriptor.Category,
            (int)descriptor.DefaultSeverity,
            descriptor.IsEnabledByDefault,
            location.SourceTree != null ? location.SourceTree.FilePath : "",
            lineSpan.StartLinePosition.Line,
            lineSpan.StartLinePosition.Character,
            args.AsEquatableArray(),
            location.SourceSpan.Start,
            location.SourceSpan.Length);
    }

    public static Location GetAttributeLocation(AttributeData attr, ISymbol fallbackSymbol)
        => attr.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? RoslynInvariants.GetLocation(fallbackSymbol);

    public static void ReportDiagnostics(
        Models.DiagnosticsModel model,
        Compilation? compilation,
        SourceProductionContext context)
    {
        foreach (var diag in model.Diagnostics)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            ReportDiagnostic(diag, compilation, context.ReportDiagnostic, context.CancellationToken);
        }
    }

    public static void ReportDiagnostic(
        Models.DiagnosticInfo diag,
        Compilation? compilation,
        Action<Diagnostic> reportDiagnostic,
        CancellationToken cancellationToken)
    {
        var location = RehydrateLocation(diag, compilation, cancellationToken);
        var helpLinkUri = string.IsNullOrEmpty(diag.Id)
            ? null
            : $"https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/rules/{diag.Id.ToLowerInvariant()}.md";
        var descriptor = new DiagnosticDescriptor(
            diag.Id,
            diag.Title,
            diag.MessageFormat,
            diag.Category,
            (DiagnosticSeverity)diag.DefaultSeverity,
            diag.IsEnabledByDefault,
            helpLinkUri: helpLinkUri);
        var diagnostic = Diagnostic.Create(descriptor, location, diag.Args.ToArray());
        reportDiagnostic(diagnostic);
    }

    public static Location RehydrateLocation(
        Models.DiagnosticInfo diag,
        Compilation? compilation,
        CancellationToken cancellationToken)
    {
        var linePosition = new LinePosition(diag.Line, diag.Column);
        var fallbackLineSpan = new LinePositionSpan(linePosition, linePosition);
        var textSpan = new TextSpan(diag.TextSpanStart, diag.TextSpanLength);

        if (compilation != null)
        {
            SyntaxTree? matchingTree = FindMatchingSyntaxTree(diag, compilation);
            if (matchingTree != null)
            {
                if (textSpan.Start == 0 && textSpan.Length == 0 && (diag.Line > 0 || diag.Column > 0))
                {
                    var text = matchingTree.GetText(cancellationToken);
                    if (diag.Line >= 0 && diag.Line < text.Lines.Count)
                    {
                        var line = text.Lines[diag.Line];
                        int col = Math.Max(0, Math.Min(diag.Column, line.End - line.Start));
                        textSpan = new TextSpan(line.Start + col, 0);
                    }
                }

                if (textSpan.Start >= 0 && textSpan.End <= matchingTree.Length)
                {
                    return Location.Create(matchingTree, textSpan);
                }
            }
        }

        return Location.Create(diag.FilePath ?? "", textSpan, fallbackLineSpan);
    }

    private static SyntaxTree? FindMatchingSyntaxTree(Models.DiagnosticInfo diag, Compilation compilation)
    {
        if (!string.IsNullOrEmpty(diag.FilePath))
        {
            foreach (var tree in compilation.SyntaxTrees)
            {
                if (string.Equals(tree.FilePath, diag.FilePath, StringComparison.Ordinal))
                {
                    return tree;
                }
            }
        }
        else if (diag.TextSpanStart > 0 || diag.TextSpanLength > 0 || diag.Line > 0 || diag.Column > 0)
        {
            SyntaxTree? candidate = null;
            int emptyPathCount = 0;
            foreach (var tree in compilation.SyntaxTrees)
            {
                if (string.IsNullOrEmpty(tree.FilePath))
                {
                    candidate = tree;
                    emptyPathCount++;
                }
            }

            if (emptyPathCount == 1)
            {
                return candidate;
            }
        }

        return null;
    }
}
