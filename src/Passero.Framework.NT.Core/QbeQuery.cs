using System.Globalization;

namespace Passero.Framework.NT;

/// <summary>Invariant literal and user-facing lookup caption, independent of persistence or UI.</summary>
public sealed record QbeLookupItem(string Value, string Caption)
{
    public override string ToString() => Caption;
}

/// <summary>Explicit field allowlist and typed display accessor; no UI property discovery.</summary>
public sealed class QbeField<T> where T : class, new()
{
    public string Property { get; }
    public string Caption { get; }
    public Type ValueType { get; }
    public Func<T, object?> GetValue { get; }
    public IReadOnlyList<FilterOperator> Operators { get; }
    public IReadOnlyList<QbeLookupItem> LookupItems { get; }

    /// <summary>Opt-in for codes stored in uppercase; affects literals, never database collation.</summary>
    public bool IsCode { get; init; }

    /// <summary>Opt-in default equality instead of Contains for text grid input.</summary>
    public bool ExactText { get; init; }

    public QbeField(string property, string caption, Type valueType, Func<T, object?> getValue, IEnumerable<QbeLookupItem>? lookupItems = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(property);
        ArgumentNullException.ThrowIfNull(valueType);
        ArgumentNullException.ThrowIfNull(getValue);
        Property = property;
        Caption = string.IsNullOrWhiteSpace(caption) ? property : caption;
        ValueType = valueType;
        GetValue = getValue;
        var type = Nullable.GetUnderlyingType(valueType) ?? valueType;
        if (!IsSupported(type)) throw new NotSupportedException($"Unsupported QBE field type: {type.Name}.");
        var ops = new List<FilterOperator> { FilterOperator.Equal, FilterOperator.NotEqual, FilterOperator.In };
        if (type == typeof(string))
            ops.AddRange([FilterOperator.Contains, FilterOperator.StartsWith, FilterOperator.EndsWith, FilterOperator.Like]);
        if (IsOrdered(type))
            ops.AddRange([FilterOperator.GreaterThan, FilterOperator.GreaterOrEqual, FilterOperator.LessThan,
                FilterOperator.LessOrEqual, FilterOperator.Between]);
        if (!valueType.IsValueType || Nullable.GetUnderlyingType(valueType) is not null)
            ops.AddRange([FilterOperator.IsNull, FilterOperator.IsNotNull]);
        Operators = ops.AsReadOnly();
        var choices = (lookupItems ?? []).Take(1001).ToArray();
        if (choices.Length > 1000 || choices.Any(c => c is null || c.Value is null || c.Caption is null) ||
            choices.Select(c => c.Value).Distinct(StringComparer.Ordinal).Count() != choices.Length)
            throw new ArgumentException("Invalid QBE lookup catalog.", nameof(lookupItems));
        foreach (var choice in choices) _ = Parse(choice.Value, CultureInfo.InvariantCulture);
        LookupItems = Array.AsReadOnly(choices);
    }

    public static QbeField<T> Create<TValue>(string property, Func<T, TValue> getValue, string? caption = null, IEnumerable<QbeLookupItem>? lookupItems = null)
    {
        ArgumentNullException.ThrowIfNull(getValue);
        return new(property, caption ?? property, typeof(TValue), item => getValue(item), lookupItems);
    }

    public static QbeField<T> CreateCode(string property, Func<T, string?> getValue, string? caption = null,
        IEnumerable<QbeLookupItem>? lookupItems = null)
    {
        ArgumentNullException.ThrowIfNull(getValue);
        return new(property, caption ?? property, typeof(string), item => getValue(item), lookupItems)
        { IsCode = true, ExactText = true };
    }

    internal static bool IsOrdered(Type t) => t == typeof(byte) || t == typeof(short) || t == typeof(int) ||
        t == typeof(long) || t == typeof(float) || t == typeof(double) || t == typeof(decimal) ||
        t == typeof(DateTime) || t == typeof(DateOnly) || t == typeof(TimeOnly) || t == typeof(DateTimeOffset);

    internal static bool IsSupported(Type t) => IsOrdered(t) || t == typeof(string) || t == typeof(bool) ||
        t == typeof(Guid) || t.IsEnum;

    internal object Parse(string value, CultureInfo culture)
    {
        var t = Nullable.GetUnderlyingType(ValueType) ?? ValueType;
        if (t == typeof(string)) return IsCode ? value.ToUpperInvariant() : value;
        if (t == typeof(bool)) return bool.Parse(value);
        if (t == typeof(Guid)) return Guid.Parse(value);
        if (t == typeof(byte)) return byte.Parse(value, NumberStyles.Integer, culture);
        if (t == typeof(short)) return short.Parse(value, NumberStyles.Integer, culture);
        if (t == typeof(int)) return int.Parse(value, NumberStyles.Integer, culture);
        if (t == typeof(long)) return long.Parse(value, NumberStyles.Integer, culture);
        if (t == typeof(decimal)) return decimal.Parse(value, NumberStyles.Number, culture);
        if (t == typeof(float))
        {
            var n = float.Parse(value, NumberStyles.Float, culture);
            return float.IsFinite(n) ? n : throw new FormatException("Non-finite number.");
        }
        if (t == typeof(double))
        {
            var n = double.Parse(value, NumberStyles.Float, culture);
            return double.IsFinite(n) ? n : throw new FormatException("Non-finite number.");
        }
        if (t == typeof(DateTime)) return DateTime.Parse(value, culture, DateTimeStyles.AllowWhiteSpaces);
        if (t == typeof(DateOnly)) return DateOnly.Parse(value, culture);
        if (t == typeof(TimeOnly)) return TimeOnly.Parse(value, culture);
        if (t == typeof(DateTimeOffset)) return DateTimeOffset.Parse(value, culture);
        if (t.IsEnum && Enum.TryParse(t, value, true, out var result) && result is not null && Enum.IsDefined(t, result)) return result;
        throw new FormatException($"Invalid {t.Name} value.");
    }
}

/// <summary>IN values are separate strings (never a comma-delimited SQL expression).</summary>
public sealed record QbeInput(string Property, FilterOperator Operator, string? Value = null,
    string? Upper = null, IReadOnlyList<string>? Values = null);

/// <summary>Portable tree shared by native and compatibility query editors.</summary>
public sealed record QbeGroupInput(FilterMatch Match, IReadOnlyList<QbeInput> Rules, IReadOnlyList<QbeGroupInput> Groups);

public sealed class QbeValidationException(string property, string message, Exception? inner = null)
    : ArgumentException(message, property, inner)
{
    public string Property { get; } = property;
}

/// <summary>Build a parameterizable QuerySpec from explicit fields. Fixed criteria are always ANDed.</summary>
public sealed class QbeQuery<T> where T : class, new()
{
    private readonly Dictionary<string, QbeField<T>> _fields;
    private readonly IEntityMetadata<T>? _metadata;
    private readonly QuerySpec _fixed;
    public IReadOnlyList<QbeField<T>> Fields { get; }
    public bool IsProjection => _metadata is null;

    /// <summary>Resolve relative date tokens against the application work date.
    /// Evaluated once per query build; null keeps the legacy literal-only behavior.</summary>
    public Func<DateOnly>? WorkDateProvider { get; set; }

    private QbeQuery(IEnumerable<QbeField<T>> fields, IEntityMetadata<T>? metadata, QuerySpec? fixedQuery)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var list = fields.ToArray();
        if (list.Length is < 1 or > 100) throw new ArgumentException("QBE requires 1–100 fields.", nameof(fields));
        _fields = list.ToDictionary(f => f.Property, StringComparer.Ordinal);
        Fields = Array.AsReadOnly(list);
        _metadata = metadata;
        _fixed = fixedQuery ?? new QuerySpec();
        if (_fixed.Keyset is not null || _fixed.Offset != 0)
            throw new ArgumentException("Fixed QBE query must be unpaged; QBE controls offset and limit.", nameof(fixedQuery));
        if (metadata is not null)
            foreach (var f in list)
                if (metadata.Member(f.Property).ValueType != f.ValueType)
                    throw new ArgumentException($"Field {f.Property} type does not match entity metadata.");
    }

    public static QbeQuery<T> ForEntity(IEntityMetadata<T> metadata,
        IEnumerable<QbeField<T>>? fields = null, QuerySpec? fixedQuery = null)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        return new(fields ?? metadata.Members.Where(m => QbeField<T>.IsSupported(Nullable.GetUnderlyingType(m.ValueType) ?? m.ValueType))
            .Select(m => new QbeField<T>(m.Name, m.Name, m.ValueType, m.GetValue)), metadata, fixedQuery);
    }

    public static QbeQuery<T> ForEntity(IEnumerable<QbeField<T>>? fields = null, QuerySpec? fixedQuery = null)
        => ForEntity(EntityRuntime<T>.Resolve(), fields, fixedQuery);

    public static QbeQuery<T> ForProjection(IEnumerable<QbeField<T>> fields, QuerySpec? fixedQuery = null)
        => new(fields, null, fixedQuery);

    public QuerySpec Build(IEnumerable<QbeInput> inputs, FilterMatch match = FilterMatch.All,
        IReadOnlyList<Sort>? sorts = null, int limit = 100, int offset = 0, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        if (limit is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(limit));
        if (!Enum.IsDefined(match)) throw new ArgumentOutOfRangeException(nameof(match));
        culture ??= CultureInfo.CurrentCulture;
        var list = inputs.Take(101).ToArray();
        if (list.Length > 100) throw new ArgumentException("Too many QBE inputs.", nameof(inputs));
        var workDate = WorkDateProvider?.Invoke();
        var conditions = list.Select(i => BuildInput(i, culture, workDate)).ToArray();
        var user = conditions.Length == 0 ? null : new CriterionGroup(match, Array.AsReadOnly(conditions));
        return Finish(user, sorts, limit, offset);
    }

    /// <summary>Translate nested UI rules; empty groups contribute no predicate.</summary>
    public QuerySpec BuildTree(QbeGroupInput root, IReadOnlyList<Sort>? sorts = null, int limit = 100,
        int offset = 0, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        culture ??= CultureInfo.InvariantCulture;
        var workDate = WorkDateProvider?.Invoke();
        int budget = 0;
        Criterion? Convert(QbeGroupInput group, int depth)
        {
            if (++budget > 100 || depth > 8 || !Enum.IsDefined(group.Match) ||
                group.Rules is null || group.Groups is null || group.Rules.Count > 100 || group.Groups.Count > 100)
                throw new ArgumentException("QueryBuilder tree exceeds the supported complexity.");
            var children = new List<Criterion>();
            foreach (var rule in group.Rules)
            {
                if (++budget > 100) throw new ArgumentException("Too many QueryBuilder rules.");
                children.Add(BuildInput(rule, culture, workDate));
            }
            foreach (var child in group.Groups)
                if (Convert(child, depth + 1) is { } predicate) children.Add(predicate);
            return children.Count == 0 ? null : new CriterionGroup(group.Match, children.AsReadOnly());
        }
        return Finish(Convert(root, 0), sorts, limit, offset);
    }

    private QuerySpec Finish(Criterion? user, IReadOnlyList<Sort>? sorts, int limit, int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        if (limit is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(limit));
        var combined = _fixed.Criteria is null ? user : user is null ? _fixed.Criteria : Criterion.All(_fixed.Criteria, user);
        foreach (var sort in sorts ?? [])
            if (!_fields.ContainsKey(sort.Property)) throw new QbeValidationException(sort.Property, "Unknown QBE sort field.");
        var query = new QuerySpec(offset, limit, _fixed.Filters?.ToArray(), sorts?.ToArray() ?? _fixed.Sorts?.ToArray(), _fixed.Match)
            { Criteria = combined };
        if (_metadata is not null) _ = QueryCompiler<T>.ForEntity(query, _metadata);
        return query;
    }

    public SqlQuerySpec Compose(SqlQuerySpec source, QuerySpec query, DatabaseProvider provider)
    {
        if (!IsProjection) throw new InvalidOperationException("Use ForProjection for custom SELECT composition.");
        return QueryCompiler<T>.Compose(source, query, provider);
    }

    private Criterion BuildInput(QbeInput input, CultureInfo culture, DateOnly? workDate)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!_fields.TryGetValue(input.Property, out var field))
            throw new QbeValidationException(input.Property, "Unknown QBE field.");
        if (!field.Operators.Contains(input.Operator))
            throw new QbeValidationException(input.Property, "Operator is not supported for this field.");
        try
        {
            object Parse(string? s)
            {
                if (s is null) throw new FormatException("Value required.");
                var type = Nullable.GetUnderlyingType(field.ValueType) ?? field.ValueType;
                if (workDate is { } date && (type == typeof(DateOnly) || type == typeof(DateTime)))
                {
                    DateOnly? resolved = s.Trim().ToUpperInvariant() switch
                    {
                        "T" or "TODAY" or "W" or "WORKDATE" => date,
                        "CM" => new DateOnly(date.Year, date.Month, 1),
                        "CY" => new DateOnly(date.Year, 1, 1),
                        "CW" => date.AddDays(-((int)date.DayOfWeek + 6) % 7),
                        _ => null
                    };
                    if (resolved is { } day)
                        return type == typeof(DateOnly) ? (object)day : day.ToDateTime(TimeOnly.MinValue);
                }
                return field.Parse(s, culture);
            }
            object? value = input.Operator switch
            {
                FilterOperator.IsNull or FilterOperator.IsNotNull when input.Value is null && input.Upper is null && input.Values is null => null,
                FilterOperator.IsNull or FilterOperator.IsNotNull => throw new FormatException("Null operators take no value."),
                FilterOperator.In when input.Values is { Count: >= 1 and <= 100 } =>
                    Array.AsReadOnly(input.Values.Select(Parse).ToArray()),
                FilterOperator.In => throw new FormatException("IN requires 1–100 values."),
                FilterOperator.Between => Array.AsReadOnly(new[] { Parse(input.Value), Parse(input.Upper) }),
                _ => Parse(input.Value)
            };
            return Criterion.Where(field.Property, value, input.Operator);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
        {
            throw new QbeValidationException(field.Property, $"Invalid value for {field.Caption}.", ex);
        }
    }
}

/// <summary>Explicit row acceptance is distinct from applying a filter to a ViewModel.</summary>
public enum QbeSelectionMode { Single, Multiple }

/// <summary>One UI-context search session; preview does not modify the target ViewModel.</summary>
public sealed class QbeSession<T> where T : class, new()
{
    private readonly IPasseroRepository<T>? _repository;
    private readonly ISqlQueryRepository<T>? _sqlRepository;
    private readonly SqlQuerySpec? _source;
    private readonly DatabaseProvider _provider;
    private readonly ViewModel<T>? _target;
    private readonly Action? _flush;
    private readonly Func<bool>? _canApply;
    private CancellationTokenSource? _operation;
    private WeakReference<IReadOnlyList<T>>? _latestPreview;
    public QbeQuery<T> Definition { get; }
    public bool IsBusy => _operation is not null;
    public bool HasTarget => _target is not null;

    public QbeSession(QbeQuery<T> definition, IPasseroRepository<T> repository, ViewModel<T>? target = null,
        Action? flushEditors = null, Func<bool>? canApply = null)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        if (definition.IsProjection) throw new ArgumentException("Entity definition required.");
        if (target is not null && !ReferenceEquals(target.Repository, repository))
            throw new ArgumentException("Target and preview must share the repository.");
        _target = target; _flush = flushEditors; _canApply = canApply;
    }

    public QbeSession(QbeQuery<T> definition, ISqlQueryRepository<T> repository, SqlQuerySpec source,
        DatabaseProvider provider, ViewModel<T>? target = null, Action? flushEditors = null, Func<bool>? canApply = null)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        _sqlRepository = repository ?? throw new ArgumentNullException(nameof(repository));
        _source = source ?? throw new ArgumentNullException(nameof(source));
        if (!definition.IsProjection || !Enum.IsDefined(provider)) throw new ArgumentException("Projection definition and provider required.");
        if (target is not null && !ReferenceEquals(target.Repository, repository))
            throw new ArgumentException("Target and preview must share the repository.");
        _provider = provider; _target = target; _flush = flushEditors; _canApply = canApply;
    }

    public async Task<IReadOnlyList<T>> PreviewAsync(QuerySpec query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        using var operation = Begin(ct);
        _latestPreview = null;
        try
        {
            CheckAuthorization();
            if (_target?.IsBusy == true) throw new InvalidOperationException("The target is busy.");
            var items = _source is null
                ? await _repository!.QueryAsync(query, operation.Token)
                : await _sqlRepository!.QuerySqlAsync(Definition.Compose(_source, query, _provider), operation.Token);
            operation.Token.ThrowIfCancellationRequested();
            var preview = Array.AsReadOnly(items.ToArray());
            _latestPreview = new(preview);
            return preview;
        }
        finally { _operation = null; }
    }

    /// <summary>Accept rows from the latest successful preview only, in preview order.
    /// No persistence, target VM mutation or second query occurs.</summary>
    public IReadOnlyList<T> SelectRows(IReadOnlyList<T> preview, IEnumerable<int> positions, QbeSelectionMode mode)
    {
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(positions);
        if (IsBusy) throw new InvalidOperationException("Search already running.");
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        CheckAuthorization();
        return SelectCore(preview, positions, mode);
    }

    private void CheckPreview(IReadOnlyList<T> preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        if (_latestPreview is null || !_latestPreview.TryGetTarget(out var latest) || !ReferenceEquals(preview, latest))
            throw new InvalidOperationException("Selection is not from the latest preview.");
    }

    private IReadOnlyList<T> SelectCore(IReadOnlyList<T> preview, IEnumerable<int> positions, QbeSelectionMode mode)
    {
        CheckPreview(preview);
        var indices = positions.ToArray();
        if (indices.Length == 0 || mode == QbeSelectionMode.Single && indices.Length != 1)
            throw new ArgumentException("Select the required number of rows.", nameof(positions));
        if (indices.Any(i => i < 0 || i >= preview.Count) || indices.Distinct().Count() != indices.Length)
            throw new ArgumentException("Invalid or duplicate preview row.", nameof(positions));
        Array.Sort(indices);
        return Array.AsReadOnly(indices.Select(i => preview[i]).ToArray());
    }

    public async Task<ExecutionResult<QbeResult<T>>> CompleteResultAsync(QbeResultMode mode,
        IReadOnlyList<T>? preview = null, IEnumerable<int>? positions = null, QuerySpec? query = null,
        QbeResultTarget<T>? target = null, Func<QbeResult<T>, CancellationToken, Task>? callback = null,
        CancellationToken ct = default)
    {
        const string context = "QBE.Complete";
        CancellationTokenSource? operation = null;
        try
        {
            operation = Begin(ct);
            var token = operation.Token;
            CheckAuthorization();
            if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
            bool sql = mode is QbeResultMode.SingleRowSQLQuery or QbeResultMode.MultipleRowsSQLQuery or QbeResultMode.AllRowsSQLQuery;
            bool bound = mode == QbeResultMode.BoundControls;
            bool directQuery = mode == QbeResultMode.AllRowsSQLQuery && target is null;
            if (!directQuery && (sql || bound) && (target is null || target.IsQuery != sql) ||
                !sql && !bound && target is not null)
                throw new ArgumentException("A compatible destination is required for this result mode.", nameof(target));
            IReadOnlyList<T> rows = Array.Empty<T>();
            if (!directQuery)
            {
                ArgumentNullException.ThrowIfNull(preview);
                CheckPreview(preview);
                rows = mode is QbeResultMode.AllRowsItems or QbeResultMode.AllRowsSQLQuery ? preview :
                    SelectCore(preview, positions ?? [], mode is QbeResultMode.SingleRowItem or QbeResultMode.SingleRowSQLQuery or QbeResultMode.BoundControls
                        ? QbeSelectionMode.Single : QbeSelectionMode.Multiple);
            }
            token.ThrowIfCancellationRequested();
            ExecutionResult metadata;
            QuerySpec? resultQuery = null;
            if (directQuery)
            {
                ArgumentNullException.ThrowIfNull(query);
                var vm = _target ?? throw new InvalidOperationException("No target ViewModel.");
                CheckTarget(vm);
                if (_source is null && vm.IsReadOnlyQuery)
                    throw new InvalidOperationException("An entity search cannot replace an active custom SQL context.");
                _flush?.Invoke();
                CheckTarget(vm);
                token.ThrowIfCancellationRequested();
                metadata = _source is null ? await vm.LoadWithResultAsync(query, token) :
                    await vm.LoadSqlWithResultAsync(Definition.Compose(_source, query, _provider), token);
                resultQuery = query;
            }
            else if (target is not null)
                (resultQuery, metadata) = await target.Apply(rows, token);
            else
                metadata = ExecutionResult.FromOutcome(context, OperationOutcome.Succeeded);
            if (metadata.Failed) return ExecutionResult<QbeResult<T>>.WithoutValue(metadata);
            var value = new QbeResult<T>(mode, rows, resultQuery, sql || bound);
            if (callback is not null)
            {
                try { await callback(value, token); }
                catch (Exception ex)
                {
                    // The destination may already have changed; never report it as rolled back.
                    var warning = metadata.CleanupError is null ? ex : new AggregateException(metadata.CleanupError, ex);
                    return ExecutionResult<QbeResult<T>>.WithValue(ExecutionResult.FromOutcome(context,
                        metadata.Outcome, cleanupError: warning), value with { CallbackError = ex });
                }
            }
            return ExecutionResult<QbeResult<T>>.WithValue(metadata, value);
        }
        catch (Exception ex)
        {
            return ExecutionResult<QbeResult<T>>.WithoutValue(ExecutionResult.FromException(context, ex,
                operation?.IsCancellationRequested ?? ct.IsCancellationRequested));
        }
        finally
        {
            if (operation is not null) { _operation = null; operation.Dispose(); }
        }
    }

    public async Task<OperationOutcome> ApplyAsync(QuerySpec query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var vm = _target ?? throw new InvalidOperationException("No target ViewModel.");
        using var operation = Begin(ct);
        try
        {
            CheckAuthorization();
            CheckTarget(vm);
            if (_source is null && vm.IsReadOnlyQuery)
                throw new InvalidOperationException("An entity search cannot replace an active custom SQL context.");
            _flush?.Invoke();
            CheckTarget(vm);
            operation.Token.ThrowIfCancellationRequested();
            if (_source is null) await vm.LoadAsync(query, operation.Token);
            else await vm.LoadSqlAsync(Definition.Compose(_source, query, _provider), operation.Token);
            return vm.LastOutcome;
        }
        finally { _operation = null; }
    }

    private void CheckTarget(ViewModel<T> vm)
    {
        ObjectDisposedException.ThrowIf(vm.IsDisposed, vm);
        if (vm.IsBusy || vm.IsDirty || vm.RequiresReconciliation || _canApply?.Invoke() == false)
            throw new InvalidOperationException("Resolve pending edits or operations before applying a search.");
    }

    private void CheckAuthorization()
    {
        object repository = (object?)_repository ?? _sqlRepository!;
        if (repository is IRepositoryAuthorization auth &&
            !auth.CanAccess(_source is null ? DataOperation.Read : DataOperation.SqlRead))
            throw new PasseroAuthorizationException();
    }

    private CancellationTokenSource Begin(CancellationToken ct)
    {
        if (IsBusy) throw new InvalidOperationException("Search already running.");
        ct.ThrowIfCancellationRequested();
        return _operation = CancellationTokenSource.CreateLinkedTokenSource(ct);
    }

    public void Cancel() => _operation?.Cancel();
}
