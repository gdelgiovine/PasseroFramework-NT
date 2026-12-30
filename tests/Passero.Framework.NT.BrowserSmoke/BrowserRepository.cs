using System.ComponentModel.DataAnnotations;
using Passero.Framework.NT;

namespace Passero.BrowserSmoke;

[GenerateEntityMetadata]
public sealed class BrowserRow
{
    [Key] public int Id { get; set; }
    [Required, StringLength(20)] public string Name { get; set; } = "";
}

// In-memory browser fixture, not a database provider.
public sealed class BrowserRepository : IPasseroRepository<BrowserRow>
{
    private readonly IEntityRuntime<BrowserRow> metadata = EntityRuntime<BrowserRow>.GetGenerated();
    private List<BrowserRow> rows = [new() { Id = 1, Name = "seed" }];

    public Task<IReadOnlyList<BrowserRow>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var compiled = QueryCompiler<BrowserRow>.ForEntity(query, metadata);
        return Task.FromResult<IReadOnlyList<BrowserRow>>(rows.Where(row => Matches(row, compiled.Predicate))
            .OrderBy(row => row.Id).Skip(query.Offset).Take(query.Limit).Select(metadata.Clone).ToArray());
    }

    private bool Matches(BrowserRow row, Criterion? criterion) => criterion switch
    {
        null => true,
        FilterCriterion { Filter.Operator: FilterOperator.Equal } f =>
            Equals(metadata.Member(f.Filter.Property).GetValue(row), f.Filter.Value),
        CriterionGroup { Match: FilterMatch.All } g => g.Children.All(c => Matches(row, c)),
        CriterionGroup { Match: FilterMatch.Any } g => g.Children.Any(c => Matches(row, c)),
        _ => throw new NotSupportedException("Only equality criteria are used in this fixture.")
    };

    public async Task ApplyAsync(IReadOnlyList<Change<BrowserRow>> changes, CancellationToken cancellationToken = default) =>
        _ = await ApplyAndReturnAsync(changes, cancellationToken);

    public Task<IReadOnlyList<BrowserRow>> ApplyAndReturnAsync(IReadOnlyList<Change<BrowserRow>> changes, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var staged = rows.Select(metadata.Clone).ToList();
        foreach (var change in changes)
        {
            var index = staged.FindIndex(row => row.Id == (change.Original ?? change.Item).Id);
            switch (change.Kind)
            {
                case ChangeKind.Insert when index < 0: staged.Add(metadata.Clone(change.Item)); break;
                case ChangeKind.Update when index >= 0: staged[index] = metadata.Clone(change.Item); break;
                case ChangeKind.Delete when index >= 0: staged.RemoveAt(index); break;
                default: throw new InvalidOperationException("Unexpected fixture change.");
            }
        }
        rows = staged;
        return Task.FromResult<IReadOnlyList<BrowserRow>>(changes.Select(c => metadata.Clone(c.Item)).ToArray());
    }
}
