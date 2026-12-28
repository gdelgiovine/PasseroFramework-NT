using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Passero.Framework.NT;
#if WISEJ
using Wisej.Web;
using Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
using Passero.Framework.NT.WinFormsNT;
#endif

static void Check(bool success, string message)
{
    if (!success) throw new Exception("F09: " + message);
}
static void Reject<TException>(Action action) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new Exception("F09: expected " + typeof(TException).Name);
}

var repo = new MemoryRepository();
await using var vm = new ViewModel<Row>(repo);
using var editSource = new BindingSource();
using var rowsSource = new BindingSource();
using var edit = new BindingAdapter<Row>(vm, editSource);
using var rows = new CommittedRowsBinding<Row>(vm, rowsSource);
using var direct = new DirectBindingAdapter<Row>(vm);
string text = "stale";
int id = -1;
bool invalidRead = false;
direct.Bind(r => r.Name, v => text = v, () => text, (r, v) => r.Name = v, "");
direct.Bind(r => r.Id, v => id = v, () => invalidRead ? throw new FormatException() : id, (r, v) => r.Id = v);
Check(editSource.Count == 0 && rowsSource.Count == 0 && text == "" && id == 0, "empty bindings");
await vm.LoadAsync();
Check(editSource.Count == 1 && ReferenceEquals(((System.Collections.IList)editSource.DataSource!)[0], vm.ModelItem) && text == "First", "current buffer");
Check(rowsSource.Count == 2 && !ReferenceEquals(((System.Collections.IList)rowsSource.DataSource!)[0], vm.ModelItem), "independent committed rows");
var rowList = rowsSource.DataSource;
var firstRow = ((System.Collections.IList)rowsSource.DataSource!)[0];
var revision = rows.Revision;
var oldEdit = editSource.DataSource;
rows.SelectPosition(1, revision);
Check(vm.Position == 1 && text == "Second" && ReferenceEquals(rowList, rowsSource.DataSource) &&
    ReferenceEquals(firstRow, ((System.Collections.IList)rowsSource.DataSource!)[0]) && !ReferenceEquals(oldEdit, editSource.DataSource), "selection without cloning grid");
vm.AddNew();
Check(vm.Position == -1 && vm.ModelItemShadow is null && id == 0 && text == "" &&
    editSource.Count == 1 && ReferenceEquals(((System.Collections.IList)editSource.DataSource!)[0], vm.ModelItem) && rowsSource.Count == 2, "blank AddNew");
text = "Third";
id = 3;
invalidRead = true;
Reject<FormatException>(direct.ReadControls);
Check(vm.ModelItem!.Name == "" && vm.ModelItem.Id == 0, "stage reads before applying");
invalidRead = false;
direct.ReadControls();
Check(vm.ModelItem.Name == "Third" && vm.ModelItem.Id == 3 && vm.IsDirty, "typed write-back");
vm.Undo();
Check(text == "Second" && id == 2 && vm.Position == 1 && rows.Revision == revision, "undo add restores previous");
((Row)((System.Collections.IList)editSource.DataSource!)[0]!).Name = "Changed";
edit.EndEdit();
Check(vm.IsDirty && vm.ModelItemShadow!.Name == "Second" && ((Row)((System.Collections.IList)rowsSource.DataSource!)[1]!).Name == "Second", "isolated editing");
Reject<InvalidOperationException>(() => rows.SelectPosition(0, revision));
repo.Fail = true;
try { await vm.SaveAsync(); throw new Exception("Expected failed save"); }
catch (InvalidOperationException) { }
Check(vm.IsDirty && rows.Revision == revision && ((Row)((System.Collections.IList)rowsSource.DataSource!)[1]!).Name == "Second", "failure does not change grid");
repo.Fail = false;
await vm.SaveAsync();
Check(rows.Revision == vm.RowsRevision && rows.Revision != revision && ((Row)((System.Collections.IList)rowsSource.DataSource!)[1]!).Name == "Changed" &&
    ReferenceEquals(firstRow, ((System.Collections.IList)rowsSource.DataSource!)[0]) && ReferenceEquals(rowList, rowsSource.DataSource), "incremental replace");
Reject<InvalidOperationException>(() => rows.SelectPosition(0, revision));
vm.AddNew();
text = "Third"; id = 3; direct.ReadControls();
await vm.SaveAsync();
Check(rowsSource.Count == 3 && ((Row)((System.Collections.IList)rowsSource.DataSource!)[2]!).Id == 3 && ReferenceEquals(rowList, rowsSource.DataSource), "incremental insert");
await vm.DeleteAsync();
Check(rowsSource.Count == 2 && ReferenceEquals(rowList, rowsSource.DataSource), "incremental remove");
var a = vm.CreateBatchEdit(0);
var b = vm.CreateBatchEdit(1);
a.Item.Name = "A"; b.Item.Name = "B";
bool observedBatch = false;
((IBindingList)rowList!).ListChanged += (_, e) =>
{
    if (e.ListChangedType == ListChangedType.ItemChanged)
    {
        Check(((Row)((System.Collections.IList)rowsSource.DataSource!)[0]!).Name == "A" && ((Row)((System.Collections.IList)rowsSource.DataSource!)[1]!).Name == "B", "complete batch visible");
        observedBatch = true;
    }
};
await vm.SaveBatchAsync([a, b]);
Check(observedBatch && vm.LastObserverError is null && rows.Revision == vm.RowsRevision, "batch replace");
((Row)((System.Collections.IList)rowsSource.DataSource!)[0]!).Name = "local grid only";
Check(vm.ModelItems[0].Name == "A", "grid snapshot cannot mutate committed data");
Reject<NotSupportedException>(() => ((System.Collections.IList)editSource.DataSource!).Add(new Row()));
Reject<NotSupportedException>(() => ((System.Collections.IList)rowsSource.DataSource!).Clear());
await vm.ReloadAsync();
Check(!ReferenceEquals(rowList, rowsSource.DataSource) && ((Row)((System.Collections.IList)rowsSource.DataSource!)[0]!).Name == "A", "reload reset");
edit.Dispose(); rows.Dispose(); direct.Dispose();
Check(editSource.DataSource is null && rowsSource.DataSource is null, "detach sources");
var previousText = text;
vm.MoveNext();
Check(text == previousText && editSource.DataSource is null && rowsSource.DataSource is null, "disposed handlers detached");
edit.Dispose(); rows.Dispose(); direct.Dispose();
Console.WriteLine("PASS F09 BindingSource and direct binding, edit isolation, delta publication, disposal");

[Table("Rows")]
public sealed class Row
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Id { get; set; }
    [Required]
    public string Name { get; set; } = "";
}

sealed class MemoryRepository : IPartialUpdateRepository<Row>
{
    private readonly List<Row> data = [new() { Id = 1, Name = "First" }, new() { Id = 2, Name = "Second" }];
    public bool Fail { get; set; }
    static Row Copy(Row r) => new() { Id = r.Id, Name = r.Name };
    public Task<IReadOnlyList<Row>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Row>>(data.Select(Copy).ToArray());
    public async Task ApplyAsync(IReadOnlyList<Change<Row>> changes, CancellationToken cancellationToken = default)
        => _ = await ApplyAndReturnAsync(changes, cancellationToken);
    public Task<IReadOnlyList<Row>> ApplyChangedAndReturnAsync(IReadOnlyList<Change<Row>> changes, CancellationToken cancellationToken = default)
        => ApplyAndReturnAsync(changes, cancellationToken);
    public Task<IReadOnlyList<Row>> ApplyAndReturnAsync(IReadOnlyList<Change<Row>> changes, CancellationToken cancellationToken = default)
    {
        if (Fail) throw new InvalidOperationException("test failure");
        foreach (var change in changes)
        {
            if (change.Kind == ChangeKind.Insert) data.Add(Copy(change.Item));
            else
            {
                var idx = data.FindIndex(r => r.Id == (change.Original ?? change.Item).Id);
                if (change.Kind == ChangeKind.Delete) data.RemoveAt(idx);
                else data[idx] = Copy(change.Item);
            }
        }
        return Task.FromResult<IReadOnlyList<Row>>(changes.Select(c => Copy(c.Item)).ToArray());
    }
}
