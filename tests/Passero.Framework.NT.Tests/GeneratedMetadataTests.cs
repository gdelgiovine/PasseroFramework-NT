using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT;
using Passero.Framework.NT.Sample;

internal static class GeneratedMetadataTests
{
    public static void Run()
    {
        var runtime = EntityRuntime<GeneratedTestModel>.GetGenerated();
        var map = EntityMap<GeneratedTestModel>.Instance;
        var original = new GeneratedTestModel { Id = 1, Code = "ABC", Number = 2.5m, Binary = [1], Transient = [2] };
        var clone = runtime.Clone(original);
        Check(runtime.Equal(original, clone) && !ReferenceEquals(clone.Binary, original.Binary) &&
            !ReferenceEquals(clone.Transient, original.Transient), "Generated copy");
        clone.Code = "X"; clone.Binary[0] = 9;
        Check(runtime.ChangedMembers(original, clone).SequenceEqual(new[] { "Code", "Binary" }), "Generated change tracking");
        try { runtime.Member("Throwing").SetValue(clone, -1); throw new Exception("Expected wrapped setter exception"); }
        catch (System.Reflection.TargetInvocationException e) when (e.InnerException is InvalidOperationException) { }
        Check(runtime.KeyMembers.Single().Name == "Id" && runtime.Member("Code").Column == "code name" &&
            runtime.Member("Number").Precision == 6, "Generated facets");
        var invalid = new GeneratedTestModel { Code = "", Number = 123456m };
        var generatedErrors = runtime.ValidateModel(invalid).Select(e => (e.ErrorMessage, string.Join(",", e.MemberNames))).ToArray();
        AppContext.TryGetSwitch("Passero.Framework.NT.DisableGeneratedMetadata", out var previous);
        try
        {
            AppContext.SetSwitch("Passero.Framework.NT.DisableGeneratedMetadata", true);
            var baseline = map.ValidateModel(invalid).Select(e => (e.ErrorMessage, string.Join(",", e.MemberNames))).ToArray();
            Check(generatedErrors.SequenceEqual(baseline), "Generated validation parity");
            Check(map.Equal(original, runtime.Clone(original)), "Reflection/generated cloning parity");
            Check(map.ChangedMembers(original, clone).SequenceEqual(runtime.ChangedMembers(original, clone)), "Change parity");
        }
        finally { AppContext.SetSwitch("Passero.Framework.NT.DisableGeneratedMetadata", previous); }
        Check(EntityRuntime<MutableKeyRecord>.GetGenerated().KeyMembers.Select(x => x.Name).SequenceEqual(new[] { "Tenant", "Code" }), "Generated composite mapping");
        Check(EntityRuntime<GeneratedLine>.GetGenerated().Member("Token").IsConcurrencyToken, "Generated timestamp mapping");
        Check(EntityRuntime<VersionedRecord>.GetGenerated().Member("Id").IsIdentity, "Generated identity mapping");
        Check(!EntityRuntime<AnnotatedModel>.TryGetGenerated(out _), "Unsupported validation uses fallback");
        Check(EntityRuntime<Customer>.GetGenerated().Member("Name").Column == "DISPLAY_NAME", "Customer registration");
        Check(previous || ReferenceEquals(runtime, EntityRuntime<GeneratedTestModel>.Resolve()), "Registry selection");
        Console.WriteLine("PASS F04.1 generated metadata, clone, changes and validation parity");
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }
}

[GenerateEntityMetadata, Table("GENERATED_TEST")]
public sealed class GeneratedTestModel
{
    [Key] public int Id { get; set; }
    [Required, StringLength(5), Column("code name")] public string Code { get; set; } = "";
    [Precision(6, 2)] public decimal Number { get; set; }
    public byte[] Binary { get; set; } = [];
    [NotMapped] public byte[] Transient { get; set; } = [];
    private int _throwing;
    public int Throwing { get => _throwing; set => _throwing = value >= 0 ? value : throw new InvalidOperationException(); }
}
