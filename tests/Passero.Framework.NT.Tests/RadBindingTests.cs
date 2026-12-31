using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Passero.Framework.NT;

internal static class RadBindingTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception("F21.4.2: " + message);
    }

    public static async Task RunAsync()
    {
        var repo = new Repository();
        await using var vm = new ViewModel<Sample>(repo);
        await vm.LoadAsync();
        Check(vm.Metadata.Member(nameof(Sample.Name)).MaxLength == 12 &&
            !vm.CanEditMember(nameof(Sample.Id)) && vm.CanEditMember(nameof(Sample.Id), true)
            && !vm.CanEditMember(nameof(Sample.Version)), "metadata and key rules");
        var map = new ModelDtoMap<Sample, Dto>(m => new(m.Name, m.Amount, m.Buffer),
            ModelDtoMember<Sample, Dto>.Create(m => m.Name, d => d.Name),
            ModelDtoMember<Sample, Dto>.Create(m => m.Amount, d => d.Amount),
            ModelDtoMember<Sample, Dto>.Create(m => m.Buffer, d => d.Buffer));
        var projected = map.ProjectCurrent(vm);
        projected.Buffer[0] = 50;
        Check(vm.ModelItem!.Buffer[0] == 1, "projection does not alias current byte array");
        var original = vm.ModelItem;
        var dto = new Dto("Updated", 5, [3]);
        var result = map.Apply(vm, original, dto);
        dto.Buffer[0] = 99;
        Check(result.Success && vm.ModelItem!.Name == "Updated" && vm.ModelItem.Buffer[0] == 3 &&
            vm.ModelItemShadow!.Name == "Before" && repo.Writes == 0, "atomic edit only");
        Check(map.Apply(vm, original, dto).Failed, "stale DTO rejected");
        vm.Undo();
        var bad = new ModelDtoMap<Sample, Dto>(m => new(m.Name,m.Amount,m.Buffer),
            ModelDtoMember<Sample, Dto>.Create(m => m.Name, d => d.Name),
            ModelDtoMember<Sample, Dto>.Create(m => m.Amount, _ => throw new FormatException()));
        original = vm.ModelItem!;
        Check(bad.Apply(vm, original, dto).Failed && ReferenceEquals(original, vm.ModelItem) &&
            vm.ModelItem!.Name == "Before", "failed reverse conversion does not mutate buffer");
        repo.DeniedMember = nameof(Sample.Amount);
        Check(!vm.CanEditMember(nameof(Sample.Amount)) && map.Apply(vm, original, dto).Failed &&
            vm.ModelItem!.Name == "Before", "field authorization before publication");
        repo.DeniedMember = null;
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Check(map.Apply(vm, original, dto, cancellationToken: cts.Token).IsCanceled, "cancellation");
        vm.AddNew();
        Check(vm.CanEditMember(nameof(Sample.Id)) && !vm.CanEditMember(nameof(Sample.Version)), "New explicit key");
        vm.Undo();
        Console.WriteLine("PASS F21.4.2 metadata, DTO mapping and authorization");
    }

    public sealed class Sample
    {
        [Key, DatabaseGenerated(DatabaseGeneratedOption.None)] public int Id { get; set; }
        [StringLength(12)] public string Name { get; set; } = "";
        public decimal? Amount { get; set; }
        public byte[] Buffer { get; set; } = [];
        [DatabaseGenerated(DatabaseGeneratedOption.Computed)] public int Version { get; set; }
    }

    private sealed record Dto(string Name, decimal? Amount, byte[] Buffer);
    private sealed class Repository : IPasseroRepository<Sample>, IRepositoryMemberAuthorization
    {
        public int Writes { get; private set; }
        public string? DeniedMember { get; set; }
        public bool CanAccess(DataOperation operation) => true;
        public bool CanWriteMember(DataOperation operation, string member) => member != DeniedMember;
        public Task<IReadOnlyList<Sample>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Sample>>([new() { Id = 1, Name = "Before", Buffer = [1] }]);
        public Task ApplyAsync(IReadOnlyList<Change<Sample>> changes, CancellationToken cancellationToken = default)
        { Writes++; return Task.CompletedTask; }
    }
}
