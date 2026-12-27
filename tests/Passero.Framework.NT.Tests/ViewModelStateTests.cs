using System.ComponentModel;
using Passero.Framework.NT;
using Passero.Framework.NT.Sample;

internal static class ViewModelStateTests
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception($"F05: {message}");
    }

    private static async Task Expect<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new Exception($"F05: expected {typeof(T).Name}");
    }

    public static async Task RunAsync()
    {
        var repository = new MemoryRepository();
        var vm = new ViewModel<Customer>(repository);
        var notifications = new List<string?>();
        var errors = new List<string?>();
        var commands = 0;
        var before = 0;
        vm.PropertyChanged += (_, e) => notifications.Add(e.PropertyName);
        vm.PropertyChanging += (_, e) => { if (e.PropertyName == nameof(vm.ModelItem)) before++; };
        vm.ErrorsChanged += (_, e) => errors.Add(e.PropertyName);
        vm.CommandsChanged += (_, _) => commands++;

        Check(vm.State == ViewModelState.Empty && !vm.CanExecute(ViewModelCommand.Delete), "empty");
        await vm.LoadAsync();
        Check(vm.State == ViewModelState.Browsing && vm.CanExecute(ViewModelCommand.Next), "loaded");
        await vm.ExecuteAsync(ViewModelCommand.Next);
        Check(vm.Position == 1 && !vm.CanExecute(ViewModelCommand.Next), "end boundary");
        vm.BeginEdit();
        Check(vm.State == ViewModelState.Editing && vm.CanExecute(ViewModelCommand.Undo), "edit state");
        vm.CancelEdit();
        vm.AddNew();
        Check(vm.State == ViewModelState.Adding && vm.ModelItem!.Id == 0 && vm.ModelItemShadow is null, "blank add");
        vm.NotifyEdited();
        Check(vm.HasErrors && errors.Contains(nameof(Customer.Name)) &&
            vm.GetErrors(nameof(Customer.Name)).Cast<string>().Any(), "member validation");
        vm.ModelItem!.Name = "Third";
        vm.ModelItem.Id = 3;
        vm.NotifyEdited();
        Check(!vm.HasErrors && vm.CanExecute(ViewModelCommand.Save), "validation cleared");
        vm.CancelEdit();
        Check(vm.Position == 1 && vm.ModelItem!.Id == 2 && !vm.HasErrors, "cancel restores currency");

        vm.ModelItem.Name = "Edited";
        vm.NotifyEdited();
        Check(vm.ChangedMembers.Contains(nameof(Customer.Name)) && !vm.CanExecute(ViewModelCommand.Next), "dirty tracking");
        repository.Fail = true;
        await Expect<InvalidOperationException>(() => vm.SaveAsync());
        Check(vm.LastOperationError is InvalidOperationException && vm.IsDirty && !vm.IsBusy &&
            vm.ModelItemShadow!.Name == "Second", "failed save preserves shadow");
        repository.Fail = false;
        await vm.SaveAsync();
        Check(vm.LastOperationError is null && vm.State == ViewModelState.Browsing &&
            vm.ModelItemShadow!.Name == "Edited", "retry commits");

        repository.Block = true;
        var pending = vm.ReloadAsync();
        Check(vm.IsBusy && vm.Operation == ViewModelOperation.Reload &&
            vm.CanExecute(ViewModelCommand.CancelOperation) && !vm.CanExecute(ViewModelCommand.AddNew), "busy state");
        await Expect<InvalidOperationException>(() => vm.SaveAsync());
        vm.CancelOperation();
        await Expect<OperationCanceledException>(() => pending);
        Check(vm.WasOperationCanceled && !vm.IsBusy && vm.Operation == ViewModelOperation.None &&
            vm.LastOperationError is null && vm.ModelItem!.Name == "Edited", "canceled reload preserves state");
        repository.Block = false;

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Expect<OperationCanceledException>(() => vm.ReloadAsync(cts.Token));
        Check(vm.WasOperationCanceled && !vm.IsBusy, "external cancellation");
        await vm.ReloadAsync();
        Check(!vm.WasOperationCanceled && before > 0 && commands > 0 &&
            notifications.Contains(nameof(vm.Operation)) && notifications.Contains(nameof(vm.State)), "notifications");
        Console.WriteLine("PASS F05 ViewModel states, validation, commands, Shadow, failure and cancellation");
    }

    private sealed class MemoryRepository : IPasseroRepository<Customer>
    {
        private readonly List<Customer> _rows = [new() { Id = 1, Name = "First" }, new() { Id = 2, Name = "Second" }];
        public bool Fail { get; set; }
        public bool Block { get; set; }

        public async Task<IReadOnlyList<Customer>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
        {
            if (Block) await Task.Delay(Timeout.Infinite, cancellationToken);
            return _rows.Select(EntityMap<Customer>.Instance.Clone).ToArray();
        }
        public async Task ApplyAsync(IReadOnlyList<Change<Customer>> changes, CancellationToken cancellationToken = default) =>
            _ = await ApplyAndReturnAsync(changes, cancellationToken);

        public Task<IReadOnlyList<Customer>> ApplyAndReturnAsync(IReadOnlyList<Change<Customer>> changes, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Fail) throw new InvalidOperationException("Simulated failure");
            var item = EntityMap<Customer>.Instance.Clone(changes.Single().Item);
            _rows[_rows.FindIndex(x => x.Id == item.Id)] = item;
            return Task.FromResult<IReadOnlyList<Customer>>([item]);
        }
    }
}
