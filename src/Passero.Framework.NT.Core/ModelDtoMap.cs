using System.Linq.Expressions;

namespace Passero.Framework.NT;

/// <summary>Explicit reverse mapping to a direct mapped property; no convention-based assignments.</summary>
public sealed class ModelDtoMember<TModel, TDto> where TModel : class, new() where TDto : class
{
    internal string Name { get; }
    internal Type ValueType { get; }
    internal Func<TDto, object?> Read { get; }

    private ModelDtoMember(string name, Type valueType, Func<TDto, object?> read)
    { Name = name; ValueType = valueType; Read = read; }

    public static ModelDtoMember<TModel, TDto> Create<TValue>(
        Expression<Func<TModel, TValue>> model, Func<TDto, TValue> dto)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(dto);
        if (model.Body is not MemberExpression property || property.Expression != model.Parameters[0])
            throw new ArgumentException("Select a direct mapped Model property.", nameof(model));
        return new(property.Member.Name, typeof(TValue), value => dto(value));
    }
}

/// <summary>Explicit bidirectional projection and staged reverse mapping. DTOs are caller-owned;
/// the ViewModel remains the only editor and no repository operation is implicit.</summary>
public sealed class ModelDtoMap<TModel, TDto> where TModel : class, new() where TDto : class
{
    private readonly Func<TModel, TDto> _project;
    private readonly ModelDtoMember<TModel, TDto>[] _reverse;

    public ModelDtoMap(Func<TModel, TDto> project, params ModelDtoMember<TModel, TDto>[] reverse)
    {
        _project = project ?? throw new ArgumentNullException(nameof(project));
        ArgumentNullException.ThrowIfNull(reverse);
        if (reverse.Any(m => m is null) || reverse.Select(m => m.Name).Distinct(StringComparer.Ordinal).Count() != reverse.Length)
            throw new ArgumentException("Specify distinct reverse mapping members.", nameof(reverse));
        _reverse = reverse.ToArray();
    }

    /// <summary>Project a caller-provided snapshot; this is not a data-access API.</summary>
    public TDto Project(TModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return _project(EntityRuntime<TModel>.Resolve().Clone(model)) ??
            throw new InvalidOperationException("The projection returned null.");
    }

    public TDto ProjectCurrent(ViewModel<TModel> editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ObjectDisposedException.ThrowIf(editor.IsDisposed, editor);
        if (editor.IsBusy || editor.RequiresReconciliation || editor.ModelItem is not { } current)
            throw new InvalidOperationException("No available current edit buffer.");
        if (!editor.CanAccess(editor.IsReadOnlyQuery ? DataOperation.SqlRead : DataOperation.Read))
            throw new PasseroAuthorizationException();
        return _project(editor.Runtime.Clone(current)) ??
            throw new InvalidOperationException("The projection returned null.");
    }

    /// <summary>Stage only declared reverse fields. The expected buffer must be the current one;
    /// resolve deferred UI edits first. Validation stays on the ViewModel; Save remains explicit.</summary>
    public ExecutionResult Apply(ViewModel<TModel> editor, TModel expectedItem, TDto dto,
        bool allowExistingKeyEdit = false, CancellationToken cancellationToken = default)
    {
        const string context = "ModelDtoMap.Apply";
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(expectedItem);
        ArgumentNullException.ThrowIfNull(dto);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(editor.IsDisposed, editor);
            if (editor.IsBusy || editor.RequiresReconciliation || editor.IsReadOnlyQuery ||
                !ReferenceEquals(editor.ModelItem, expectedItem))
                throw new InvalidOperationException("The destination editor is unavailable or stale.");
            if (_reverse.Length == 0) throw new InvalidOperationException("No reverse mapping was configured.");
            var values = _reverse.Select(mapping =>
            {
                var member = editor.Metadata.Member(mapping.Name);
                if (member.ValueType != mapping.ValueType)
                    throw new ArgumentException("Mapped Model and DTO value types must match.");
                if (!editor.CanEditMember(member.Name, allowExistingKeyEdit))
                    throw new PasseroAuthorizationException();
                var value = mapping.Read(dto);
                return (Member: member, Value: value is byte[] bytes ? bytes.ToArray() : value);
            }).ToArray();
            cancellationToken.ThrowIfCancellationRequested();
            editor.EditCurrent(expectedItem, target =>
            {
                foreach (var (member, value) in values)
                {
                    if (!editor.CanEditMember(member.Name, allowExistingKeyEdit))
                        throw new PasseroAuthorizationException();
                    member.SetValue(target, value);
                }
            });
            return editor.LastExecutionResult!;
        }
        catch (Exception error) { return ExecutionResult.FromException(context, error, cancellationToken.IsCancellationRequested); }
    }
}
