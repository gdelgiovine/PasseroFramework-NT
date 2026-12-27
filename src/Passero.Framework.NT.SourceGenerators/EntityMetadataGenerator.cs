using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Passero.Framework.NT.SourceGenerators;

[Generator]
public sealed class EntityMetadataGenerator : IIncrementalGenerator
{
    private const string Da = "System.ComponentModel.DataAnnotations.";
    private const string Schema = Da + "Schema.";
    private const string Ef = "Microsoft.EntityFrameworkCore.";
    private const string Marker = "Passero.Framework.NT.GenerateEntityMetadataAttribute";
    private static readonly DiagnosticDescriptor Unsupported = new("PASSERO001", "Generated metadata not supported",
        "Model '{0}' uses unsupported generated metadata features ({1}); reflection fallback remains available",
        "Passero.Metadata", DiagnosticSeverity.Warning, true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var models = context.SyntaxProvider.ForAttributeWithMetadataName(Marker,
            static (node, _) => node is ClassDeclarationSyntax,
            static (ctx, _) => (INamedTypeSymbol)ctx.TargetSymbol);
        context.RegisterSourceOutput(models, static (spc, model) => Generate(spc, model));
    }

    private static string? AttrName(AttributeData a) => a.AttributeClass?.ToDisplayString();
    private static AttributeData? Attr(ISymbol s, string name) => s.GetAttributes().FirstOrDefault(a => AttrName(a) == name);
    private static bool Has(ISymbol s, string name) => Attr(s, name) is not null;
    private static object? Arg(AttributeData? a, int i = 0) => a is not null && i < a.ConstructorArguments.Length
        ? a.ConstructorArguments[i].Value : null;
    private static object? Named(AttributeData? a, string name) =>
        a?.NamedArguments.FirstOrDefault(x => x.Key == name).Value.Value;
    private static string Literal(string value) => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(value, true);
    private static string Bool(bool b) => b ? "true" : "false";
    private static string Num(int? n) => n?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "null";
    private static ITypeSymbol Underlying(ITypeSymbol t) =>
        t is INamedTypeSymbol n && n.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? n.TypeArguments[0] : t;
    private static bool Binary(ITypeSymbol t) => t is IArrayTypeSymbol a && a.Rank == 1 && a.ElementType.SpecialType == SpecialType.System_Byte;
    private static bool Scalar(ITypeSymbol t)
    {
        t = Underlying(t);
        if (t.TypeKind == TypeKind.Enum || Binary(t)) return true;
        return t.SpecialType is SpecialType.System_Boolean or SpecialType.System_Char or SpecialType.System_Byte or
            SpecialType.System_SByte or SpecialType.System_Int16 or SpecialType.System_UInt16 or SpecialType.System_Int32 or
            SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Single or
            SpecialType.System_Double or SpecialType.System_Decimal or SpecialType.System_String or SpecialType.System_DateTime
            || t.ToDisplayString() is "System.Guid" or "System.DateTimeOffset" or "System.DateOnly" or "System.TimeOnly" or "System.TimeSpan";
    }

    private static void Generate(SourceProductionContext context, INamedTypeSymbol model)
    {
        void Reject(string reason) => context.ReportDiagnostic(Diagnostic.Create(Unsupported, model.Locations.FirstOrDefault(),
            model.ToDisplayString(), reason));
        if (model.IsAbstract || model.IsGenericType || model.ContainingType is not null ||
            model.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal) ||
            model.BaseType?.SpecialType != SpecialType.System_Object ||
            model.AllInterfaces.Any(x => x.ToDisplayString() == Da + "IValidatableObject" || x.ToDisplayString() == "System.ComponentModel.ICustomTypeDescriptor") ||
            !model.InstanceConstructors.Any(c => c.Parameters.Length == 0 && c.DeclaredAccessibility == Accessibility.Public) ||
            model.GetMembers().OfType<IPropertySymbol>().Any(p => p.IsRequired) ||
            model.GetMembers().OfType<IFieldSymbol>().Any(f => f.IsRequired))
        { Reject("class shape, inheritance or custom validation"); return; }

        if (model.GetAttributes().Any(a => AttrName(a) is not (Marker or Schema + "TableAttribute" or Ef + "PrimaryKeyAttribute")))
        { Reject("class attributes"); return; }

        var props = model.GetMembers().OfType<IPropertySymbol>().Where(p => !p.IsStatic && p.DeclaredAccessibility == Accessibility.Public).ToArray();
        // Preserve the reflection validator's behavior for other public properties by opting out.
        if (props.Any(p => p.IsIndexer || p.GetMethod?.DeclaredAccessibility != Accessibility.Public ||
            p.SetMethod?.DeclaredAccessibility != Accessibility.Public || p.SetMethod.IsInitOnly || !Scalar(p.Type)))
        { Reject("non-scalar, indexer, init-only or non-public accessor"); return; }

        var mapped = props.Where(p => !Has(p, Schema + "NotMappedAttribute")).ToArray();
        var primary = Attr(model, Ef + "PrimaryKeyAttribute");
        string[] keys;
        if (primary is not null)
        {
            var names = new List<string>();
            foreach (var argument in primary.ConstructorArguments)
                if (argument.Kind == TypedConstantKind.Array) names.AddRange(argument.Values.Select(x => (string)x.Value!));
                else if (argument.Value is string name) names.Add(name);
            keys = names.ToArray();
        }
        else
        {
            keys = mapped.Where(p => Has(p, Da + "KeyAttribute"))
                .OrderBy(p => (int?)Named(Attr(p, Schema + "ColumnAttribute"), "Order") ?? -1)
                .ThenBy(p => p.Name, StringComparer.Ordinal).Select(p => p.Name).ToArray();
            if (keys.Length == 0)
            {
                var conventional = mapped.FirstOrDefault(p => p.Name.Equals("Id", StringComparison.OrdinalIgnoreCase)) ??
                    mapped.FirstOrDefault(p => p.Name.Equals(model.Name + "Id", StringComparison.OrdinalIgnoreCase));
                if (conventional is not null) keys = new[] { conventional.Name };
            }
        }
        if (keys.Length == 0 || keys.Distinct().Count() != keys.Length ||
            keys.Any(k => !mapped.Any(p => p.Name == k && !Binary(p.Type) &&
                SymbolEqualityComparer.Default.Equals(p.Type, Underlying(p.Type)))))
        { Reject("invalid or nullable/binary key"); return; }

        int? Generated(IPropertySymbol p) => (int?)Arg(Attr(p, Schema + "DatabaseGeneratedAttribute"));
        bool Stamp(IPropertySymbol p) => Has(p, Da + "TimestampAttribute");
        bool Computed(IPropertySymbol p) => Generated(p) == 2 || Stamp(p);
        bool Identity(IPropertySymbol p) => Generated(p) == 1;
        string Column(IPropertySymbol p) => (string?)Arg(Attr(p, Schema + "ColumnAttribute")) ?? p.Name;
        var identities = mapped.Where(Identity).ToArray();
        var stamps = mapped.Where(Stamp).ToArray();
        var versions = mapped.Where(p => Has(p, Da + "ConcurrencyCheckAttribute") && !Stamp(p)).ToArray();
        if (mapped.Select(Column).Distinct(StringComparer.OrdinalIgnoreCase).Count() != mapped.Length ||
            mapped.Any(p => keys.Contains(p.Name) && Computed(p)) ||
            identities.Length > 1 || identities.Length == 1 && (keys.Length != 1 || keys[0] != identities[0].Name ||
                identities[0].Type.SpecialType is not (SpecialType.System_Int32 or SpecialType.System_Int64)) ||
            stamps.Length > 1 || stamps.Any(p => !Binary(p.Type) || keys.Contains(p.Name) || Generated(p) is not (null or 2)) ||
            versions.Length > 1 || versions.Any(p => keys.Contains(p.Name) || Computed(p) || p.Type.SpecialType != SpecialType.System_Int64) ||
            versions.Length != 0 && stamps.Length != 0 || !mapped.Any(p => !Identity(p) && !Computed(p)))
        { Reject("invalid mapped columns, generated values or concurrency"); return; }

        var type = model.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var entries = new List<string>();
        foreach (var p in props)
        {
            var attrs = p.GetAttributes();
            var validators = new List<string>();
            int? max = null, precision = null, scale = null;
            bool? unicode = null;
            foreach (var a in attrs)
            {
                var name = AttrName(a);
                switch (name)
                {
                    case Da + "RequiredAttribute":
                        if (a.NamedArguments.Any(x => x.Key != "AllowEmptyStrings")) { Reject(p.Name + " custom required"); return; }
                        validators.Add("new global::" + name + " { AllowEmptyStrings = " + Bool(Named(a, "AllowEmptyStrings") is true) + " }");
                        break;
                    case Da + "StringLengthAttribute":
                        if (p.Type.SpecialType != SpecialType.System_String || a.NamedArguments.Any(x => x.Key != "MinimumLength") ||
                            Arg(a) is not int len || len < 0 || (int?)Named(a, "MinimumLength") > len || (int?)Named(a, "MinimumLength") < 0)
                        { Reject(p.Name + " string length"); return; }
                        max = max.HasValue ? Math.Min(max.Value, len) : len;
                        validators.Add("new global::" + name + "(" + Num(len) + ") { MinimumLength = " + Num((int?)Named(a, "MinimumLength") ?? 0) + " }");
                        break;
                    case Da + "RangeAttribute":
                        if (a.NamedArguments.Length != 0 || p.Type.SpecialType != SpecialType.System_Int32 ||
                            Arg(a) is not int minRange || Arg(a, 1) is not int maxRange || minRange > maxRange)
                        { Reject(p.Name + " range"); return; }
                        validators.Add("new global::" + name + "(" + Num(minRange) + ", " + Num(maxRange) + ")");
                        break;
                    case Da + "MaxLengthAttribute":
                        if ((p.Type.SpecialType != SpecialType.System_String && !Binary(p.Type)) || a.NamedArguments.Length != 0)
                        { Reject(p.Name + " max length"); return; }
                        int length = (int?)Arg(a) ?? -1;
                        if (length == 0 || length < -1) { Reject(p.Name + " max length"); return; }
                        if (length >= 0) max = max.HasValue ? Math.Min(max.Value, length) : length;
                        validators.Add("new global::" + name + "(" + Num(length) + ")");
                        break;
                    case Ef + "PrecisionAttribute":
                        precision = (int?)Arg(a); scale = (int?)Arg(a, 1);
                        if (precision is null || precision <= 0 || precision > 255 || scale < 0 || scale > precision)
                        { Reject(p.Name + " precision"); return; }
                        break;
                    case Ef + "UnicodeAttribute": unicode = (bool?)Arg(a) ?? true; break;
                    case Da + "KeyAttribute":
                    case Schema + "ColumnAttribute":
                    case Schema + "DatabaseGeneratedAttribute":
                    case Schema + "NotMappedAttribute":
                    case Da + "TimestampAttribute":
                    case Da + "ConcurrencyCheckAttribute": break;
                    default: Reject(p.Name + " attribute " + name); return;
                }
            }
            bool isMapped = mapped.Any(x => SymbolEqualityComparer.Default.Equals(x, p));
            bool key = keys.Contains(p.Name);
            bool required = key || Stamp(p) || Has(p, Da + "RequiredAttribute") ||
                p.Type.IsValueType && SymbolEqualityComparer.Default.Equals(p.Type, Underlying(p.Type)) ||
                p.Type.IsReferenceType && p.NullableAnnotation == NullableAnnotation.NotAnnotated;
            var valueType = p.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
                SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));
            entries.Add("new global::Passero.Framework.NT.GeneratedMember<" + type + ", " + valueType + ">(" +
                string.Join(", ", new[] {Literal(p.Name), Literal(Column(p)), Bool(isMapped), Bool(required), Num(max),
                    Num(precision), Num(scale), unicode.HasValue ? Bool(unicode.Value) : "null", Bool(key),
                    Bool(isMapped && Computed(p)), Bool(isMapped && Identity(p)), Bool(isMapped && (Stamp(p) || Has(p, Da + "ConcurrencyCheckAttribute"))),
                    "new global::System.ComponentModel.DataAnnotations.ValidationAttribute[] {" + string.Join(", ", validators) + "}",
                    "static x => x.@" + p.Name, "static (x, v) => x.@" + p.Name + " = v"}) + ")");
        }
        var table = Attr(model, Schema + "TableAttribute");
        var schema = (string?)Named(table, "Schema");
        // Encode the fully qualified name without collisions or punctuation in identifiers.
        string id = string.Concat(type.Select(c => ((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture)));
        var source = "// <auto-generated/>\n#nullable enable\nnamespace Passero.Framework.NT.Generated {\ninternal static class Model_" + id + " {\n" +
            "[global::System.Runtime.CompilerServices.ModuleInitializer] internal static void Register() {\n" +
            "global::Passero.Framework.NT.EntityRuntime<" + type + ">.RegisterGenerated(new global::Passero.Framework.NT.GeneratedEntityRuntime<" + type + ">(" +
            Literal((string?)Arg(table) ?? model.Name) + ", " + (schema is null ? "null" : Literal(schema)) + ",\n" +
            "new global::Passero.Framework.NT.GeneratedMember<" + type + ">[] {\n" + string.Join(",\n", entries) + "\n},\n" +
            "new string[] {" + string.Join(", ", keys.Select(Literal)) + "}));\n}\n}\n}\n";
        context.AddSource("Model_" + id + ".g.cs", SourceText.From(source, Encoding.UTF8));
    }
}
