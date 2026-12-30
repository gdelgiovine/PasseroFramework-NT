using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

if (args.Length != 3 || !Regex.IsMatch(args[1], "^[0-9a-f]{40}$"))
    throw new ArgumentException("Usage: Passero.ApiCatalog <repository-root> <source-sha> <output.md>");

var root = Path.GetFullPath(args[0]);
var revision = args[1];
var src = Path.Combine(root, "src");
const string repo = "https://github.com/gdelgiovine/PasseroFramework-NT";
var prefix = "Passero.Framework.NT.";
var shared = Path.Combine(src, "Shared.UI");
var reportRenderer = Path.Combine(src, prefix + "Reports", "SsrsReportRenderer.cs");
var catalog = new StringBuilder();
catalog.AppendLine("# Source API catalog").AppendLine()
    .AppendLine("This reference is generated from the checked-out C# source using the .NET SDK's Roslyn parser. It includes declared public and protected types and members (including interface members, overloads, enum values, record declarations and public/protected accessors) by source module, with source line links and XML summaries where present. It omits inherited or compiler-synthesized members (a positional record's parameters are included in its type declaration), private/internal declarations, explicit interface implementations, external binaries and generated consumer-specific code. This is a source contract catalog, not a reflection-based binary ABI or a promise of API availability in every TFM. Optional report adapters are source-only projects. Each entry links to its exact declaration.")
    .AppendLine().AppendLine("Repository revision: [" + revision + "](" + repo + "/tree/" + revision + ").").AppendLine();

var types = 0;
var members = 0;
var modules = 0;
foreach (var dir in Directory.GetDirectories(src, prefix + "*").OrderBy(d => d, StringComparer.Ordinal))
{
    var module = Path.GetFileName(dir);
    var suffix = module[prefix.Length..];
    if (!File.Exists(Path.Combine(dir, module + ".csproj")))
        continue;
    var paths = Files(dir).ToList();
    var symbols = new List<string> { "NET", "NET10_0", "NET10_0_OR_GREATER" };
    switch (suffix)
    {
        case "Wisej":
            symbols.Add("WISEJ");
            paths.AddRange(Files(shared));
            break;
        case "WinFormsNT":
            symbols.Add("WINFORMS_NT");
            paths.AddRange(Files(shared));
            break;
        case "Reports":
            paths.RemoveAll(p => p == reportRenderer);
            break;
        case "Reports.Wisej":
            paths.Add(reportRenderer);
            break;
        case "Reports.WinFormsNT":
            symbols.Add("WFINREPORT");
            paths.Add(reportRenderer);
            break;
    }
    var declarations = new List<MemberDeclarationSyntax>();
    foreach (var path in paths.Distinct().OrderBy(p => p, StringComparer.Ordinal))
    {
        var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(path),
            new CSharpParseOptions(LanguageVersion.Preview, DocumentationMode.Parse,
                preprocessorSymbols: symbols), path: path);
        var errors = tree.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0)
            throw new InvalidDataException(path + ": " + string.Join("; ", errors.Select(e => e.ToString())));
        declarations.AddRange(tree.GetRoot().DescendantNodes().OfType<MemberDeclarationSyntax>()
            .Where(n => IsType(n) && Visible(n) &&
                n.Ancestors().OfType<MemberDeclarationSyntax>().Where(IsType).All(Visible)));
    }
    if (declarations.Count == 0)
        throw new InvalidDataException("No declared public API found for " + module);
    modules++;
    catalog.AppendLine("## " + module).AppendLine();
    foreach (var group in declarations.GroupBy(FullName).OrderBy(g => g.Key, StringComparer.Ordinal))
    {
        types++;
        catalog.AppendLine("### " + Inline(group.Key)).AppendLine();
        foreach (var declaration in group)
        {
            catalog.AppendLine(Inline(Signature(declaration)));
            catalog.AppendLine();
            catalog.AppendLine("[Type declaration](" + SourceLink(declaration) + ")");
            catalog.AppendLine();
            var summary = Summary(declaration);
            if (summary.Length != 0)
                catalog.AppendLine(summary).AppendLine();

            IEnumerable<MemberDeclarationSyntax> direct = declaration switch
            {
                TypeDeclarationSyntax t => t.Members.Where(m => !IsType(m) && Visible(m)),
                EnumDeclarationSyntax e => e.Members,
                _ => []
            };
            foreach (var member in direct)
            {
                var signature = Signature(member);
                if (string.IsNullOrWhiteSpace(signature))
                    throw new InvalidDataException("Empty signature: " + SourceLink(member));
                members++;
                catalog.Append("- ").Append(Inline(signature))
                    .Append(" — [source](").Append(SourceLink(member)).Append(')');
                var description = Summary(member);
                if (description.Length != 0)
                    catalog.Append(". ").Append(description);
                catalog.AppendLine();
            }
            catalog.AppendLine();
        }
    }
}
if (modules < 11 || types < 100 || members < 200)
    throw new InvalidDataException($"Incomplete source catalog: {modules} modules, {types} types, {members} members.");
catalog.AppendLine("## Catalog coverage").AppendLine()
    .AppendLine($"Generated coverage: **{modules} source modules, {types} distinct module-qualified type entries, {members} declared member entries**.")
    .AppendLine("Shared UI declarations appear separately for Wisej and WinFormsNT; shared renderer declarations appear in both optional RDL adapters. Counts intentionally describe source declarations, not unique assembly metadata symbols or all inherited members.");
File.WriteAllText(args[2], catalog.ToString(), new UTF8Encoding(false));
Console.WriteLine($"PASS API catalog: {modules} modules, {types} types, {members} members");

string SourceLink(SyntaxNode node)
{
    var position = node.GetLocation().GetLineSpan();
    var path = Path.GetRelativePath(root, position.Path).Replace('\\', '/');
    return $"{repo}/blob/{revision}/{path}#L{position.StartLinePosition.Line + 1}";
}

static IEnumerable<string> Files(string dir) =>
    Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories)
        .Where(path => !Path.GetRelativePath(dir, path).Split(Path.DirectorySeparatorChar)
            .Any(part => part is "bin" or "obj"));

static bool IsType(MemberDeclarationSyntax member) =>
    member is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax;

static bool Visible(MemberDeclarationSyntax member)
{
    var tokens = member.ChildTokens().ToArray();
    bool Has(SyntaxKind kind) => tokens.Any(t => t.IsKind(kind));
    if (Has(SyntaxKind.PrivateKeyword))
        return false;
    return Has(SyntaxKind.PublicKeyword) || Has(SyntaxKind.ProtectedKeyword) ||
        (member.Parent is InterfaceDeclarationSyntax && !Has(SyntaxKind.InternalKeyword));
}

static string TypeName(MemberDeclarationSyntax declaration) => declaration switch
{
    TypeDeclarationSyntax t => t.Identifier.Text + t.TypeParameterList?.ToString(),
    EnumDeclarationSyntax e => e.Identifier.Text,
    DelegateDeclarationSyntax d => d.Identifier.Text + d.TypeParameterList?.ToString(),
    _ => throw new InvalidOperationException("Not a type declaration.")
};

static string FullName(MemberDeclarationSyntax declaration)
{
    var namespaces = declaration.Ancestors().OfType<BaseNamespaceDeclarationSyntax>()
        .Reverse().Select(n => n.Name.ToString());
    var enclosing = declaration.Ancestors().OfType<MemberDeclarationSyntax>().Where(IsType)
        .Reverse().Select(TypeName);
    return string.Join(".", namespaces.Concat(enclosing).Append(TypeName(declaration)));
}

static string Inline(string value)
{
    var tick = new string((char)96, 1 + Regex.Matches(value, "\x60+").Select(m => m.Length).DefaultIfEmpty(0).Max());
    return tick + " " + value + " " + tick;
}

static string OneLine(string value) =>
    string.Join(" ", value.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
        .Select(line => line.Trim()).Where(line => line.Length != 0));

static string Signature(MemberDeclarationSyntax member)
{
    if (member is EnumMemberDeclarationSyntax enumMember)
        return enumMember.Identifier.Text + (enumMember.EqualsValue is null ? "" : " " + OneLine(enumMember.EqualsValue.ToString()));
    // Field initializers are implementation details, except a constant's declared value.
    if (member is BaseFieldDeclarationSyntax field)
    {
        var modifiers = field.Modifiers.ToString();
        var keyword = member is EventFieldDeclarationSyntax ? "event " : "";
        var values = string.Join(", ", field.Declaration.Variables.Select(v =>
            v.Identifier.Text + (field.Modifiers.Any(t => t.IsKind(SyntaxKind.ConstKeyword)) && v.Initializer is not null
                ? " " + OneLine(v.Initializer.ToString()) : "")));
        return OneLine($"{modifiers} {keyword}{field.Declaration.Type} {values};").Trim();
    }
    var start = member.ChildNodes().OfType<AttributeListSyntax>().LastOrDefault()?.Span.End
        ?? member.SpanStart;
    var end = member.Span.End;
    foreach (var node in member.ChildNodes())
        if (node is BlockSyntax or ArrowExpressionClauseSyntax or AccessorListSyntax or ConstructorInitializerSyntax)
            end = Math.Min(end, node.SpanStart);
    foreach (var tok in member.ChildTokens())
        if (tok.IsKind(SyntaxKind.OpenBraceToken) || tok.IsKind(SyntaxKind.SemicolonToken))
            end = Math.Min(end, tok.SpanStart);
    var text = OneLine(member.SyntaxTree.GetText().ToString(TextSpan.FromBounds(start, end))).Trim();
    if (member is BasePropertyDeclarationSyntax property)
    {
        if (property.AccessorList is { } list)
            return text + " { " + string.Join(" ", list.Accessors.Select(a =>
                (a.Modifiers.Count == 0 ? "" : a.Modifiers.ToString() + " ") + a.Keyword.Text + ";")) + " }";
        return text + " { get; }";
    }
    return IsType(member) && member is not DelegateDeclarationSyntax ? text : text + ";";
}

static string Summary(SyntaxNode node)
{
    var xml = string.Join("\n", node.GetLeadingTrivia().ToFullString().Split('\n')
        .Where(l => l.TrimStart().StartsWith("///", StringComparison.Ordinal))
        .Select(l => l.TrimStart()[3..]));
    if (string.IsNullOrWhiteSpace(xml))
        return "";
    try
    {
        var summary = XElement.Parse("<doc>" + xml + "</doc>").Element("summary");
        if (summary is null)
            return "";
        foreach (var element in summary.Descendants().Where(e => e.Name.LocalName is "see" or "paramref" or "typeparamref").ToArray())
            element.ReplaceWith(new XText((string?)element.Attribute("cref") ??
                (string?)element.Attribute("name") ?? element.Value));
        return WebUtility.HtmlEncode(Regex.Replace(summary.Value, @"\s+", " ").Trim());
    }
    catch (System.Xml.XmlException)
    {
        // Malformed comments are not fabricated; the declaration link remains present.
        return "";
    }
}
