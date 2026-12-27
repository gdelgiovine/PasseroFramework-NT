using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT;

internal static class MetadataTests
{
    private const string Switch = "Passero.Framework.NT.DisableCompiledAccessors";
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        AppContext.TryGetSwitch(Switch, out var previous);
        try
        {
            AppContext.SetSwitch(Switch, false);
            CheckAccessors<CompiledModel>(RuntimeFeature.IsDynamicCodeSupported && RuntimeFeature.IsDynamicCodeCompiled);
            AppContext.SetSwitch(Switch, true);
            CheckAccessors<FallbackModel>(false);
        }
        finally { AppContext.SetSwitch(Switch, previous); }
        Console.WriteLine("PASS F04.1 metadata and compiled/reflection accessor parity");
    }

    private static void CheckAccessors<T>(bool expectCompiled) where T : MetadataModel, new()
    {
        var map = EntityMap<T>.Instance;
        IEntityMetadata<T> metadata = map;
        Check(ReferenceEquals(map, EntityMap<T>.Instance), "Metadata singleton");
        Check(metadata.Table == "METADATA_TEST" && metadata.Schema == "test", "Table mapping");
        Check(metadata.KeyMembers.Select(m => m.Name).SequenceEqual(new[] { "Id", "Code" }), "Composite key order");
        var code = metadata.Member("Code");
        Check(ReferenceEquals(code, metadata.Member("Code")) && code.Column == "code name" &&
            code.MaxLength == 5 && code.Unicode == false && code.Required && code.IsKey, "Column facets");
        Check(map.Column(map.Property("Code")) == code.Column, "Legacy column API");
        Check(metadata.Member("Amount").Precision == 6 && metadata.Member("Amount").Scale == 2, "Precision");
        Check(metadata.Members.All(m => m.Name != "Transient"), "NotMapped excluded");
        var property = map.Property("Optional");
        var accessor = new PropertyAccessor<T>(property);
        Check(accessor.IsCompiled == expectCompiled, "Expected accessor backend");
        var item = new T { Id = 7, Code = "ABC", Optional = 9, Payload = [1, 2], Transient = [3], Amount = 12.34m, Initial = "changed" };
        Check((int?)accessor.GetValue(item) == 9, "Nullable boxing");
        metadata.Member("Optional").SetValue(item, null);
        Check(item.Optional is null, "Nullable null setter");
        map.SetValue(property, item, 17);
        Check((int?)map.GetValue(property, item) == 17, "Nullable value setter");
        metadata.Member("Status").SetValue(item, MetadataStatus.Active);
        Check(item.Status == MetadataStatus.Active, "Enum setter");
        var clone = map.Clone(item);
        Check(map.Equal(item, clone) && !ReferenceEquals(item.Payload, clone.Payload) &&
            !ReferenceEquals(item.Transient, clone.Transient) && item.Transient.SequenceEqual(clone.Transient),
            "Clone preserves scalars, init-only and independent binary arrays");
        Check(clone.Initial == item.Initial, "Init-only clone");
        clone.Transient[0]++;
        Check(map.Equal(item, clone), "NotMapped excluded from equality");
        clone.Payload[0]++;
        Check(!map.Equal(item, clone), "Binary structural equality");
        var changed = map.Clone(item);
        changed.Code = "DEF";
        var change = new Change<T>(ChangeKind.Update, changed, item);
        Check(map.HasKeyChange(change) && map.UpdateProperties(change).Contains(map.Property("Code")), "Mutable key tracking");
        Check(map.ValidateModel(item).Count == 0, "Validation preserved");
        changed.Amount = 12345.678m;
        Check(map.ValidateModel(changed).Any(e => e.MemberNames.Contains("Amount")), "Precision validation preserved");
        var throwing = metadata.Member("Throwing");
        try { throwing.SetValue(item, -1); throw new Exception("Setter should throw"); }
        catch (TargetInvocationException e) when (e.InnerException is InvalidOperationException) { }
    }

    public enum MetadataStatus { Inactive, Active }

    [Table("METADATA_TEST", Schema = "test")]
    public abstract class MetadataModel
    {
        [Key, Column("id", Order = 0)] public int Id { get; set; }
        [Key, Column("code name", Order = 1), MaxLength(5), Unicode(false)] public string Code { get; set; } = "";
        public int? Optional { get; set; }
        public MetadataStatus Status { get; set; }
        public byte[] Payload { get; set; } = [];
        [NotMapped] public byte[] Transient { get; set; } = [];
        [Precision(6, 2)] public decimal Amount { get; set; }
        public string Initial { get; init; } = "initial";
        private int _throwing;
        public int Throwing { get => _throwing; set => _throwing = value >= 0 ? value : throw new InvalidOperationException(); }
    }

    [Table("METADATA_TEST", Schema = "test")] public sealed class CompiledModel : MetadataModel { }
    [Table("METADATA_TEST", Schema = "test")] public sealed class FallbackModel : MetadataModel { }
}
