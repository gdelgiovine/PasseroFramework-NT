using System.Globalization;
#if WISEJ
using Wisej.Web;
using Passero.Framework.NT.Wisej;
using EditSession = Passero.Framework.NT.Wisej.WisejEditSession;
#else
using System.Windows.Forms;
using Passero.Framework.NT.WinFormsNT;
using EditSession = Passero.Framework.NT.WinFormsNT.WinFormsNtEditSession;
#endif

namespace Passero.Framework.NT.Pubs;

internal sealed class EntityPage<T> where T : class, new()
{
    private readonly DirectBindingAdapter<T> _fields;
    private readonly ValidationAdapter<T> _validation;
    private readonly CommittedRowsBinding<T> _rows;
    private readonly bool _readOnly;
    private readonly QbeField<T>[] _queryFields;
    private bool _writing;
    public ViewModel<T> Vm { get; }
    public DataNavigator<T> Nav { get; }
    public long Revision => _rows.Revision;
    public QuerySpec? Scope { get; private set; }
    public Dictionary<string, TextBox> Boxes { get; } = new();
    public bool Clean => !Nav.IsBusy && !Nav.IsDirty && !Nav.HasPendingEditor && !Nav.RequiresReconciliation;

    public EntityPage(EditSession window, QbeField<T>[] queryFields, bool readOnly, Action<Form> showQuery, Action<string> status,
        TabPage page, DataGridView grid, Label error)
    {
        _readOnly = readOnly; _queryFields = queryFields;
        Vm = window.Session.CreateViewModel<T>();
        var source = window.Own(new BindingSource());
        _rows = window.Own(new CommittedRowsBinding<T>(Vm, source));
        grid.DataSource = source;
        _validation = window.Own(new ValidationAdapter<T>(Vm));
        _validation.BindSummary(message => error.Text = message);
        _fields = window.Own(new DirectBindingAdapter<T>(Vm));
        var toolbar = window.Own(new DataNavigatorBar<T>(Vm, _fields.ReadControls, _fields.WriteControls) { Dock = DockStyle.Top, Height = 75 });
        Nav = toolbar.Navigator; Nav.AttachValidation(_validation);
        Nav.Error += (_, e) => status(ExecutionResult.FromException("Navigator", e.Exception).ResultMessage);
        Nav.ActionFinished += (_, result) =>
        {
            var execution = result.ExecutionResult;
            if (execution.Failed || execution.Warning) status(execution.ResultMessage);
        };
        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0) await Nav.SelectPositionAsync(e.RowIndex, _rows.Revision);
        };
        toolbar.ConfigureHostActions(find: () => showQuery(CreateQbe()));
        page.Controls.Add(toolbar);
    }
    private TextBox Field(TextBox box, string caption)
    {
        box.ReadOnly = _readOnly;
        Boxes.Add(caption, box);
        box.TextChanged += (_, _) =>
        {
            if (!_writing && !_readOnly && Vm.HasCurrent && !Nav.IsBusy) Nav.MarkEditorPending();
        };
        return box;
    }
    private void Display(TextBox box, string value)
    { _writing = true; try { box.Text = value; } finally { _writing = false; } }
    public void TextField(TextBox control, string caption, Func<T,string> read, Action<T,string> write)
    {
        var box = Field(control, caption);
        _fields.Bind(read, v => Display(box, v), () => box.Text, write, "");
    }
    public void NumberField<TValue>(string member, TextBox control, string caption, Func<T,TValue> read, Action<T,TValue> write,
        Func<string, IFormatProvider, TValue> parse)
    {
        var box = Field(control, caption);
        _fields.BindValidated(_validation, member, read, v => Display(box, Convert.ToString(v, CultureInfo.CurrentCulture) ?? ""),
            () => parse(box.Text, CultureInfo.CurrentCulture), write, errorMessage: "Enter a valid number.");
    }
    public async Task LoadAsync(QuerySpec? query = null)
    {
        if (!Clean) throw new InvalidOperationException("Save or undo pending edits.");
        var result = await Vm.LoadWithResultAsync(query ?? new QuerySpec());
        result.ThrowIfFailed();
        if (result.Outcome != OperationOutcome.Succeeded) throw new InvalidOperationException(result.ResultMessage);
        Scope = query;
    }
    public QBEForm<T> CreateQbe() => new(new QbeSession<T>(QbeQuery<T>.ForEntity(fields: _queryFields, fixedQuery: Scope), Vm.Repository, Vm, Nav.FlushEditors, () => !Nav.HasPendingEditor));
}

