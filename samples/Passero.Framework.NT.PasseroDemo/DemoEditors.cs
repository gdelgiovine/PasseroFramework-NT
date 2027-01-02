using Passero.Framework.NT;

namespace Passero.Framework.NT.PasseroDemo;

/// <summary>Portable application composition. The caller owns the session and must dispose
/// coordinated editors before closing it. No UI, connection or concrete ORM dependency.</summary>
public sealed class DemoEditors(PasseroSession session)
{
    private readonly PasseroSession _session = session ?? throw new ArgumentNullException(nameof(session));
    public ViewModel<T> Create<T>() where T : class, new() => _session.CreateViewModel<T>();

    public LinkedEditor<Title, Titleauthor> TitleAuthors(Func<bool>? canLeave = null)
        => Link(Create<Title>(), Create<Titleauthor>(), nameof(Title.title_id), nameof(Titleauthor.title_id), canLeave);
    public LinkedEditor<Title, Roysched> TitleRoyalties(Func<bool>? canLeave = null)
        => Link(Create<Title>(), Create<Roysched>(), nameof(Title.title_id), nameof(Roysched.title_id), canLeave);
    public LinkedEditor<Salesmaster, Salesdetail> Sales(Func<bool>? canLeave = null)
        => Link(_session.CreateViewModel<Salesmaster, SalesMasterViewModel>(r => new(r)),
            Create<Salesdetail>(), nameof(Salesmaster.ord_num), nameof(Salesdetail.ord_num), canLeave);

    private static LinkedEditor<TMaster, TDetail> Link<TMaster, TDetail>(
        ViewModel<TMaster> master, ViewModel<TDetail> detail, string parentKey, string childKey, Func<bool>? canLeave)
        where TMaster : class, new() where TDetail : class, new()
        => new(master, detail, new MasterDetailCoordinator<TMaster, TDetail>(
            master, detail, _ => new QuerySpec(), [new ForeignKeyBinding(parentKey, childKey)], canLeave));

    /// <summary>Explicit atomic alternative to saving a header and its details independently.
    /// The caller supplies detached records; the generated order key is propagated only inside the transaction.</summary>
    public async Task<(Salesmaster Header, Salesdetail Line)> CreateOrderWithLineAsync(
        Salesmaster header, Salesdetail line, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(line);
        await using var unit = _session.CreateUnitOfWork();
        var parent = unit.Enqueue<Salesmaster>([new(ChangeKind.Insert, header)]);
        var child = unit.EnqueueDependent<Salesmaster, Salesdetail>(parent, 0,
            [new(ChangeKind.Insert, line)], new ForeignKeyBinding(nameof(Salesmaster.ord_num), nameof(Salesdetail.ord_num)));
        var committed = await unit.CommitWithResultAsync(ct);
        committed.ThrowIfFailed();
        if (!committed.IsCommitted) throw new InvalidOperationException(committed.ResultMessage);
        if (committed.Warning) Console.WriteLine(committed.ResultMessage);
        return (parent.Values.Single(), child.Values.Single());
    }

    public DemoLookups Lookups() => new(_session);
}

/// <summary>Master and detail are independent edit buffers. The host explicitly refreshes
/// after master navigation and disables detail controls while the scope is stale.</summary>
public sealed class LinkedEditor<TMaster, TDetail>(ViewModel<TMaster> master,
    ViewModel<TDetail> detail, MasterDetailCoordinator<TMaster, TDetail> coordinator) : IDisposable
    where TMaster : class, new() where TDetail : class, new()
{
    public ViewModel<TMaster> Master { get; } = master;
    public ViewModel<TDetail> Detail { get; } = detail;
    public MasterDetailCoordinator<TMaster, TDetail> Coordinator { get; } = coordinator;
    public Task<OperationOutcome> RefreshDetailAsync(CancellationToken ct = default) => Coordinator.RefreshAsync(ct);
    public void Dispose() => Coordinator.Dispose();
}

public sealed class SalesMasterViewModel(IPasseroRepository<Salesmaster> repository) : ViewModel<Salesmaster>(repository)
{
    public Task LoadOrdersAsync(string? storeId = null, DateTime? from = null, DateTime? through = null,
        CancellationToken ct = default)
    {
        if (from > through) throw new ArgumentException("The date interval is reversed.");
        var filters = new List<Filter>();
        if (!string.IsNullOrWhiteSpace(storeId)) filters.Add(new(nameof(Salesmaster.stor_id), storeId));
        if (from.HasValue) filters.Add(new(nameof(Salesmaster.ord_date), from.Value, FilterOperator.GreaterOrEqual));
        if (through.HasValue) filters.Add(new(nameof(Salesmaster.ord_date), through.Value, FilterOperator.LessOrEqual));
        return LoadAsync(new QuerySpec(Filters: filters), ct);
    }
}

/// <summary>Read-only, typed, parameterized lookup use cases. Session owns all repositories.
/// Result mapping stays in the caller's current edit buffer; no implicit persistence.</summary>
public sealed class DemoLookups
{
    private readonly PasseroSession _session;
    private readonly RecordLookup<Author> _authors;
    private readonly RecordLookup<Publisher> _publishers;
    private readonly RecordLookup<Store> _stores;
    private readonly RecordLookup<Title> _titles;
    private readonly RecordLookup<Job> _jobs;

    internal DemoLookups(PasseroSession session)
    {
        _session = session;
        _authors = new(session.CreateRepository<Author>());
        _publishers = new(session.CreateRepository<Publisher>());
        _stores = new(session.CreateRepository<Store>());
        _titles = new(session.CreateRepository<Title>());
        _jobs = new(session.CreateRepository<Job>());
    }

    private async Task<LookupResult<T>> FindAsync<T>(RecordLookup<T> lookup, string member, object? key,
        CancellationToken ct) where T : class, new()
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _session.LifetimeToken);
        return await lookup.FindAsync(member, key, linked.Token);
    }

    public Task<LookupResult<Author>> AuthorAsync(string? id, CancellationToken ct = default)
        => FindAsync(_authors, nameof(Author.au_id), id, ct);
    public Task<LookupResult<Publisher>> PublisherAsync(string? id, CancellationToken ct = default)
        => FindAsync(_publishers, nameof(Publisher.pub_id), id, ct);
    public Task<LookupResult<Store>> StoreAsync(string? id, CancellationToken ct = default)
        => FindAsync(_stores, nameof(Store.stor_id), id, ct);
    public Task<LookupResult<Title>> TitleAsync(string? id, CancellationToken ct = default)
        => FindAsync(_titles, nameof(Title.title_id), id, ct);
    public Task<LookupResult<Job>> JobAsync(int id, CancellationToken ct = default)
        => FindAsync(_jobs, nameof(Job.job_id), id, ct);

    public static void ApplyTitle(ViewModel<Salesdetail> editor, Salesdetail expected, Title selected)
    {
        ArgumentNullException.ThrowIfNull(selected);
        if (!editor.AddNewState) throw new InvalidOperationException("Select the title while creating a sale line.");
        if (selected.price is null) throw new InvalidOperationException("The selected title has no price.");
        editor.EditCurrent(expected, row => { row.title_id = selected.title_id; row.price = selected.price.Value; });
    }
}
