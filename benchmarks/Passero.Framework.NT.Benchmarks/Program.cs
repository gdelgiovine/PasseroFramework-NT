using System.Reflection;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using Passero.Framework.NT;

BenchmarkSwitcher.FromAssembly(typeof(MetadataBenchmarks).Assembly).Run(args);

[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkDotNet.Configs.BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class MetadataBenchmarks
{
    private readonly BenchModel _item = new() { Id = 1, Name = "value", Count = 2, Amount = 2.5m, Bytes = new byte[32] };
    private BenchModel _shadow = null!;
    private EntityMap<BenchModel> _cached = null!;
    private IEntityRuntime<BenchModel> _generated = null!;
    private PropertyInfo[] _all = null!;
    private PropertyInfo[] _mapped = null!;

    [GlobalSetup]
    public void Setup()
    {
        AppContext.SetSwitch("Passero.Framework.NT.DisableGeneratedMetadata", true);
        _cached = EntityMap<BenchModel>.Instance;
        _generated = EntityRuntime<BenchModel>.GetGenerated();
        _all = typeof(BenchModel).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        _mapped = _all.Where(p => !p.IsDefined(typeof(NotMappedAttribute))).ToArray();
        _shadow = _generated.Clone(_item);
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Clone")]
    public BenchModel ReflectionClone()
    {
        var copy = new BenchModel();
        foreach (var p in _all)
        {
            var value = p.GetValue(_item);
            p.SetValue(copy, value is byte[] bytes ? bytes.ToArray() : value);
        }
        return copy;
    }
    [Benchmark, BenchmarkCategory("Clone")] public BenchModel CachedClone() => _cached.Clone(_item);
    [Benchmark, BenchmarkCategory("Clone")] public BenchModel GeneratedClone() => _generated.Clone(_item);

    [Benchmark(Baseline = true), BenchmarkCategory("Equal")]
    public bool ReflectionEqual() => _mapped.All(p => EntityMap<BenchModel>.ValuesEqual(p.GetValue(_item), p.GetValue(_shadow)));
    [Benchmark, BenchmarkCategory("Equal")] public bool CachedEqual() => _cached.Equal(_item, _shadow);
    [Benchmark, BenchmarkCategory("Equal")] public bool GeneratedEqual() => _generated.Equal(_item, _shadow);

    [Benchmark(Baseline = true), BenchmarkCategory("ShadowPair")]
    public (BenchModel, BenchModel) ReflectionShadowPair() => (ReflectionClone(), ReflectionClone());
    [Benchmark, BenchmarkCategory("ShadowPair")] public (BenchModel, BenchModel) CachedShadowPair() => (_cached.Clone(_item), _cached.Clone(_shadow));
    [Benchmark, BenchmarkCategory("ShadowPair")] public (BenchModel, BenchModel) GeneratedShadowPair() => (_generated.Clone(_item), _generated.Clone(_shadow));
}

[GenerateEntityMetadata]
public sealed class BenchModel
{
    [Key] public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Count { get; set; }
    public decimal Amount { get; set; }
    public byte[] Bytes { get; set; } = [];
    [NotMapped] public string? Transient { get; set; }
}
