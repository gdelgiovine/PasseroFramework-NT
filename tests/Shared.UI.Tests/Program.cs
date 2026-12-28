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

// F10 tests use real platform BindingSource; button capability callbacks need no graphical host.
await RunNavigatorTests();
await RunDirectNavigatorTests();

static async Task RunNavigatorTests()
{
    var store = new MemoryRepository();
    await using var model = new ViewModel<Row>(store);
    using var source = new BindingSource();
    using var nav = new DataNavigator<Row>(model, source);
    var enabled = new Dictionary<NavigationAction, bool>();
    using var first = nav.BindState(NavigationAction.First, v => enabled[NavigationAction.First] = v);
    using var next = nav.BindState(NavigationAction.Next, v => enabled[NavigationAction.Next] = v);
    using var save = nav.BindState(NavigationAction.Save, v => enabled[NavigationAction.Save] = v);
    using var cancel = nav.BindState(NavigationAction.CancelOperation, v => enabled[NavigationAction.CancelOperation] = v);
    int completed = 0, errors = 0;
    nav.ActionFinished += (_, _) => completed++;
    nav.Error += (_, _) => errors++;
    Check(!enabled[NavigationAction.First] && !enabled[NavigationAction.Next] && !enabled[NavigationAction.Save], "F10 empty capabilities");
    await model.LoadAsync();
    Check(enabled[NavigationAction.Next] && !enabled[NavigationAction.First] && !enabled[NavigationAction.Save], "F10 loaded capabilities");
    await nav.ExecuteAsync(NavigationAction.Next);
    Check(model.Position == 1 && enabled[NavigationAction.First] && !enabled[NavigationAction.Next], "F10 boundary");
    var veto = new EventHandler<TransitionRequestEventArgs>((_, e) => { if (e.Transition == ViewModelTransition.AddNew) e.Veto(); });
    model.TransitionRequested += veto;
    var blocked = await nav.ExecuteWithResultAsync(NavigationAction.New);
    Check(blocked.Outcome == OperationOutcome.Vetoed && model.Position == 1, "F10 veto preserved");
    model.TransitionRequested -= veto;
    await nav.ExecuteAsync(NavigationAction.New);
    Check(model.AddNewState && model.ModelItem!.Id == 0 && model.ModelItemShadow is null &&
        ReferenceEquals(((System.Collections.IList)source.DataSource!)[0], model.ModelItem), "F10 blank AddNew");
    // Invalid pending data must be flushed and validated before dispatch; never reach persistence.
    var before = store.WriteCalls;
    var invalid = await nav.ExecuteWithResultAsync(NavigationAction.Save);
    Check(invalid.Disposition == NavigatorDisposition.Unavailable && model.HasErrors && store.WriteCalls == before, "F10 invalid save blocked");
    model.ModelItem!.Id = 3; model.ModelItem.Name = "Third";
    nav.MarkEditorPending();
    Check(enabled[NavigationAction.Save], "F10 pending input can be flushed for correction");
    var inserted = await nav.ExecuteWithResultAsync(NavigationAction.Save);
    Check(inserted.Outcome == OperationOutcome.Committed && model.Count == 3 && !model.IsDirty && store.WriteCalls == before + 1, "F10 commit");
    model.ModelItem!.Name = "Unsaved";
    // Programmatic command also flushes, not relying on the last rendered state.
    var dirtyMove = await nav.ExecuteWithResultAsync(NavigationAction.First);
    Check(dirtyMove.Disposition == NavigatorDisposition.Unavailable && model.Position == 2 && model.IsDirty, "F10 dirty navigation guard");
    await nav.ExecuteAsync(NavigationAction.Undo);
    Check(model.ModelItem!.Name == "Third" && !model.IsDirty, "F10 undo");
    var rev = model.RowsRevision;
    Check((await nav.SelectPositionAsync(0, rev)).Outcome == OperationOutcome.Succeeded && model.Position == 0, "F10 grid selection");
    Check((await nav.SelectPositionAsync(1, rev - 1)).Error is InvalidOperationException && model.Position == 0, "F10 stale grid");
    store.Denied = DataOperation.Update;
    nav.RefreshState();
    Check(!nav.CanExecute(NavigationAction.Edit) && !nav.CanExecute(NavigationAction.Save), "F10 permission capability");
    model.ModelItem!.Name = "Unpermitted";
    var denied = await nav.ExecuteWithResultAsync(NavigationAction.Save);
    Check(denied.Disposition == NavigatorDisposition.Unavailable && store.WriteCalls == before + 1, "F10 permission dispatch");
    await nav.ExecuteAsync(NavigationAction.Undo);
    store.Denied = null;
    await model.LoadSqlAsync(new SqlQuerySpec("SELECT Id, Name FROM Rows"));
    var sqlCalls = store.SqlCalls; var readCalls = store.QueryCalls;
    Check(!nav.CanExecute(NavigationAction.New) && !nav.CanExecute(NavigationAction.Delete) && !nav.CanExecute(NavigationAction.Edit), "F10 read-only capability");
    await nav.ExecuteAsync(NavigationAction.Refresh);
    Check(model.IsReadOnlyQuery && store.SqlCalls == sqlCalls + 1 && store.QueryCalls == readCalls, "F10 reload retains custom SQL");
    await model.LoadAsync();
    store.BlockRead = true;
    var pending = nav.ExecuteWithResultAsync(NavigationAction.Refresh);
    Check(nav.IsBusy && enabled[NavigationAction.CancelOperation] && !enabled[NavigationAction.Next], "F10 running capability");
    Check((await nav.ExecuteWithResultAsync(NavigationAction.New)).Disposition == NavigatorDisposition.Unavailable, "F10 reentrant command blocked");
    var requested = await nav.ExecuteWithResultAsync(NavigationAction.CancelOperation);
    Check(requested.Disposition == NavigatorDisposition.CancellationRequested, "F10 cancel requested, not committed");
    var canceled = await pending;
    Check(canceled.Outcome == OperationOutcome.Canceled && !nav.IsBusy && !enabled[NavigationAction.CancelOperation], "F10 canceled operation");
    store.BlockRead = false;
    model.ModelItem!.Name = "Unknown";
    store.UnknownCommit = true;
    var unknown = await nav.ExecuteWithResultAsync(NavigationAction.Save);
    Check(unknown.Outcome == OperationOutcome.CommitOutcomeUnknown && nav.RequiresReconciliation &&
        !nav.CanExecute(NavigationAction.Save) && nav.CanExecute(NavigationAction.Reconcile), "F10 unknown commit guard");
    store.UnknownCommit = false;
    var reconciled = await nav.ExecuteWithResultAsync(NavigationAction.Reconcile);
    Check(reconciled.Outcome == OperationOutcome.Succeeded && !nav.RequiresReconciliation && !model.IsDirty, "F10 explicit reconcile");
    nav.ActionFinished += (_, _) => throw new InvalidOperationException("observer");
    var moved = await nav.ExecuteWithResultAsync(NavigationAction.Next);
    Check(moved.Outcome == OperationOutcome.Succeeded && nav.LastObserverError is InvalidOperationException && completed > 0 && errors == 2, "F10 observer isolation");
    nav.Dispose();
    Check(source.DataSource is null && (await nav.ExecuteWithResultAsync(NavigationAction.New)).Disposition == NavigatorDisposition.Unavailable, "F10 detach");
    Console.WriteLine("PASS F10 Navigator binding, capabilities, lifecycle, permission, cancel and reconcile");
}

static async Task RunDirectNavigatorTests()
{
    var store = new MemoryRepository();
    await using var model = new ViewModel<Row>(store);
    using var fields = new DirectBindingAdapter<Row>(model);
    string name = "";
    bool invalid = false;
    fields.Bind(r => r.Name, v => name = v, () => invalid ? throw new FormatException() : name, (r, v) => r.Name = v, "");
    using var nav = new DataNavigator<Row>(model, fields.ReadControls, fields.WriteControls);
    await model.LoadAsync();
    name = "Unflushed";
    nav.MarkEditorPending();
    Check(nav.CanExecute(NavigationAction.Save) && nav.CanExecute(NavigationAction.Undo) && !nav.CanExecute(NavigationAction.Next), "F10 deferred editor capabilities");
    invalid = true;
    var failure = await nav.ExecuteWithResultAsync(NavigationAction.Save);
    Check(failure.Error is FormatException && nav.HasPendingEditor && model.ModelItem!.Name == "First" && store.WriteCalls == 0, "F10 conversion failure");
    var discard = await nav.ExecuteWithResultAsync(NavigationAction.Undo);
    Check(discard.Disposition == NavigatorDisposition.EditorDiscarded && name == "First" && !nav.HasPendingEditor, "F10 discard unflushed text");
    invalid = false;
    name = "Saved"; nav.MarkEditorPending();
    Check((await nav.ExecuteWithResultAsync(NavigationAction.Save)).Outcome == OperationOutcome.Committed &&
        model.ModelItem!.Name == "Saved" && !nav.HasPendingEditor, "F10 direct commit");
    Console.WriteLine("PASS F10 direct editor flush, failure and discard");
}

[Table("Rows")]
public sealed class Row
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Id { get; set; }
    [Required]
    public string Name { get; set; } = "";
}

sealed class MemoryRepository : IPartialUpdateRepository<Row>, ISqlQueryRepository<Row>, IRepositoryAuthorization
{
    private readonly List<Row> data = [new() { Id = 1, Name = "First" }, new() { Id = 2, Name = "Second" }];
    public bool Fail { get; set; }
    public bool BlockRead { get; set; }
    public bool UnknownCommit { get; set; }
    public DataOperation? Denied { get; set; }
    public int QueryCalls { get; private set; }
    public int SqlCalls { get; private set; }
    public int WriteCalls { get; private set; }
    public bool CanAccess(DataOperation operation) => Denied != operation;
    static Row Copy(Row r) => new() { Id = r.Id, Name = r.Name };
    public async Task<IReadOnlyList<Row>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
    {
        QueryCalls++;
        if (BlockRead) await Task.Delay(Timeout.Infinite, cancellationToken);
        return data.Select(Copy).ToArray();
    }
    public Task<IReadOnlyList<Row>> QuerySqlAsync(SqlQuerySpec query, CancellationToken cancellationToken = default)
    {
        SqlCalls++;
        return Task.FromResult<IReadOnlyList<Row>>(data.Select(Copy).ToArray());
    }
    public async Task ApplyAsync(IReadOnlyList<Change<Row>> changes, CancellationToken cancellationToken = default)
        => _ = await ApplyAndReturnAsync(changes, cancellationToken);
    public Task<IReadOnlyList<Row>> ApplyChangedAndReturnAsync(IReadOnlyList<Change<Row>> changes, CancellationToken cancellationToken = default)
        => ApplyAndReturnAsync(changes, cancellationToken);
    public Task<IReadOnlyList<Row>> ApplyAndReturnAsync(IReadOnlyList<Change<Row>> changes, CancellationToken cancellationToken = default)
    {
        WriteCalls++;
        if (UnknownCommit) throw new CommitOutcomeUnknownException(new IOException("test uncertain commit"));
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
