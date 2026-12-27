using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Passero.Framework.NT;

var metadata = EntityRuntime<SmokeModel>.GetGenerated();
var repository = new MemoryRepository();
var vm = new ViewModel<SmokeModel>(repository, metadata);
await vm.LoadAsync();
vm.AddNew();
vm.ModelItem!.Id = 1;
vm.ModelItem.Name = "hello";
vm.ModelItem.Bytes = [1, 2];
await vm.SaveAsync();
if (vm.Count != 1 || vm.IsDirty || vm.ModelItemShadow!.Bytes[0] != 1)
    throw new Exception("Committed snapshot failed");
vm.ModelItem!.Bytes[0] = 9;
if (!vm.IsDirty || vm.ModelItemShadow!.Bytes[0] != 1)
    throw new Exception("Independent shadow failed");
vm.Undo();
if (vm.IsDirty || vm.ModelItem!.Bytes[0] != 1)
    throw new Exception("Undo failed");
vm.ModelItem.Name = "";
if (vm.ValidateCurrent().Count == 0) throw new Exception("Generated validation failed");
vm.ModelItem.Name = "hello";
vm.ModelItem.Bytes = new byte[17];
if (!vm.ValidateCurrent().Any(e => e.MemberNames.Contains(nameof(SmokeModel.Bytes))))
    throw new Exception("Generated binary length validation failed");
vm.Undo();
var edit = vm.CreateBatchEdit(0);
edit.Item.Bytes[0] = 7;
if (await vm.SaveBatchAsync([edit]) != 1 || vm.ModelItemShadow!.Bytes[0] != 7 ||
    edit.Original.Bytes[0] != 1 || vm.IsDirty)
    throw new Exception("F06 generated batch shadow failed");
Console.WriteLine("PASS generated metadata ViewModel AOT smoke (including F06 batch)");

[GenerateEntityMetadata]
public sealed class SmokeModel
{
    [Key] public int Id { get; set; }
    [Required, StringLength(20), MaxLength(20)] public string Name { get; set; } = "";
    [MaxLength(16)] public byte[] Bytes { get; set; } = [];
    [NotMapped] public int Transient { get; set; }
}

public sealed class MemoryRepository : IPartialUpdateRepository<SmokeModel>
{
    private readonly List<SmokeModel> _rows = [];
    private readonly IEntityRuntime<SmokeModel> _metadata = EntityRuntime<SmokeModel>.GetGenerated();
    public Task<IReadOnlyList<SmokeModel>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<SmokeModel>>(_rows.Select(_metadata.Clone).ToArray());
    }
    public async Task ApplyAsync(IReadOnlyList<Change<SmokeModel>> changes, CancellationToken cancellationToken = default) =>
        _ = await ApplyAndReturnAsync(changes, cancellationToken);
    public Task<IReadOnlyList<SmokeModel>> ApplyChangedAndReturnAsync(IReadOnlyList<Change<SmokeModel>> changes, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var pending = changes.Select(c => _metadata.Clone(c.Item)).ToArray();
        foreach (var item in pending)
            _rows[_rows.FindIndex(row => row.Id == item.Id)] = _metadata.Clone(item);
        return Task.FromResult<IReadOnlyList<SmokeModel>>(pending);
    }
    public Task<IReadOnlyList<SmokeModel>> ApplyAndReturnAsync(IReadOnlyList<Change<SmokeModel>> changes, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var change in changes)
        {
            if (change.Kind != ChangeKind.Insert) throw new NotSupportedException("Smoke only supports insert.");
            _rows.Add(_metadata.Clone(change.Item));
        }
        return Task.FromResult<IReadOnlyList<SmokeModel>>(changes.Select(x => _metadata.Clone(x.Item)).ToArray());
    }
}
