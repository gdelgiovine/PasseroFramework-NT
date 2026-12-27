#if HISTORICAL_CORE
extern alias Historical;
#endif
using System.Reflection;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using Passero.Framework.NT;

if (args is ["--f20"]) { ViewModelMeasurements.Run(); return; }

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
#if HISTORICAL_CORE
    private Historical::Passero.Framework.NT.EntityMap<BenchModel> _historical = null!;
#else
    private PropertyInfo[] _all = null!;
    private PropertyInfo[] _mapped = null!;
#endif
    private BenchModel[] _batch = null!;

    [GlobalSetup]
    public void Setup()
    {
        AppContext.SetSwitch("Passero.Framework.NT.DisableGeneratedMetadata", true);
        _cached = EntityMap<BenchModel>.Instance;
        _generated = EntityRuntime<BenchModel>.GetGenerated();
#if HISTORICAL_CORE
        _historical = Historical::Passero.Framework.NT.EntityMap<BenchModel>.Instance;
#else
        _all = typeof(BenchModel).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        _mapped = _all.Where(p => !p.IsDefined(typeof(NotMappedAttribute))).ToArray();
#endif
        _batch = Enumerable.Range(0, 1000).Select(i => new BenchModel { Id = i + 1, Name = "value", Count = 2, Amount = 2.5m, Bytes = new byte[32] }).ToArray();
        _shadow = _generated.Clone(_item);
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Clone")]
    public BenchModel ReflectionClone() => BaselineClone(_item);
    private BenchModel BaselineClone(BenchModel item)
    {
#if HISTORICAL_CORE
        return _historical.Clone(item);
#else
        var copy = new BenchModel();
        foreach (var p in _all)
        {
            var value = p.GetValue(item);
            p.SetValue(copy, value is byte[] bytes ? bytes.ToArray() : value);
        }
        return copy;
#endif
    }
    [Benchmark, BenchmarkCategory("Clone")] public BenchModel CachedClone() => _cached.Clone(_item);
    [Benchmark, BenchmarkCategory("Clone")] public BenchModel GeneratedClone() => _generated.Clone(_item);

    [Benchmark(Baseline = true), BenchmarkCategory("Equal")]
    public bool ReflectionEqual() =>
#if HISTORICAL_CORE
        _historical.Equal(_item, _shadow);
#else
        _mapped.All(p => EntityMap<BenchModel>.ValuesEqual(p.GetValue(_item), p.GetValue(_shadow)));
#endif
    [Benchmark, BenchmarkCategory("Equal")] public bool CachedEqual() => _cached.Equal(_item, _shadow);
    [Benchmark, BenchmarkCategory("Equal")] public bool GeneratedEqual() => _generated.Equal(_item, _shadow);

    [Benchmark(Baseline = true), BenchmarkCategory("ShadowPair")]
    public (BenchModel, BenchModel) ReflectionShadowPair() => (BaselineClone(_item), BaselineClone(_shadow));
    [Benchmark, BenchmarkCategory("ShadowPair")] public (BenchModel, BenchModel) CachedShadowPair() => (_cached.Clone(_item), _cached.Clone(_shadow));
    [Benchmark, BenchmarkCategory("ShadowPair")] public (BenchModel, BenchModel) GeneratedShadowPair() => (_generated.Clone(_item), _generated.Clone(_shadow));

    [Benchmark(Baseline = true), BenchmarkCategory("Batch1000")] public BenchModel[] ReflectionBatch() => _batch.Select(BaselineClone).ToArray();
    [Benchmark, BenchmarkCategory("Batch1000")] public BenchModel[] CachedBatch() => _batch.Select(_cached.Clone).ToArray();
    [Benchmark, BenchmarkCategory("Batch1000")] public BenchModel[] GeneratedBatch() => _batch.Select(_generated.Clone).ToArray();
}

[SimpleJob(BenchmarkDotNet.Engines.RunStrategy.ColdStart, launchCount: 3, warmupCount: 0, iterationCount: 1)]
[MemoryDiagnoser]
public class ColdStartBenchmarks
{
    private readonly BenchModel _item = new() { Id = 1, Name = "value", Bytes = new byte[32] };
#if HISTORICAL_CORE
    [Benchmark(Baseline = true)]
    public BenchModel HistoricalFirstAccess() => Historical::Passero.Framework.NT.EntityMap<BenchModel>.Instance.Clone(_item);
#endif
    [GlobalSetup(Target = nameof(CachedFirstAccess))]
    public void DisableGenerated() => AppContext.SetSwitch("Passero.Framework.NT.DisableGeneratedMetadata", true);
    [Benchmark] public BenchModel CachedFirstAccess() => EntityMap<BenchModel>.Instance.Clone(_item);
    [Benchmark] public BenchModel GeneratedFirstAccess() => EntityRuntime<BenchModel>.GetGenerated().Clone(_item);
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
