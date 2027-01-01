using System.Globalization;
using System.ComponentModel;
using System.Text.Json;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Shared port of the PasseroFramework.Dev QueryBuilderControl. All Core operators
/// are available on both platforms. WinForms-NT additionally offers its native subset editor.</summary>
public sealed class QbeQueryBuilder<T> : UserControl where T : class, new()
{
    private readonly QbeField<T>[] _fields;
    private readonly QbeQuery<T> _validation;
    private readonly FlowLayoutPanel _container = new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true
    };
    private readonly FlowLayoutPanel _toolbar = new() { Dock = DockStyle.Top, Height = 38, WrapContents = false };
    private GroupEditor? _root;
    private bool _loading;
    private Dictionary<FilterOperator, string> _operatorCaptions = new();
    private Control? _draggedEditor;
    internal const string DragDropToken = "PasseroNT.QueryBuilderEditorMove";
    internal const int MaxGroupDepth = 8;
    public event EventHandler? RulesChanged;
    public event EventHandler<QbeQueryRequestEventArgs>? SaveQueryRequest;
    public event EventHandler<QbeQueryRequestEventArgs>? LoadQueryRequest;
#if !WISEJ
    private readonly System.Windows.Forms.QueryBuilder _native = new() { Dock = DockStyle.Fill, MaxDepth = MaxGroupDepth, Visible = false };
    private readonly Button _switch = new() { Text = "Native editor", AutoSize = true };
    public bool UseNativeEditor { get; private set; }
    public System.Windows.Forms.QueryBuilder NativeBuilder => _native;
#endif

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<DateOnly>? WorkDateProvider
    {
        get => _validation.WorkDateProvider;
        set => _validation.WorkDateProvider = value;
    }

    public QbeQueryBuilder(IEnumerable<QbeField<T>> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        _fields = fields.ToArray();
        _validation = QbeQuery<T>.ForProjection(_fields);
        var load = new Button { Text = "Load query", AutoSize = true };
        var save = new Button { Text = "Save query", AutoSize = true };
        load.Click += (_, _) => RequestJson(true);
        save.Click += (_, _) => RequestJson(false);
        _toolbar.Controls.Add(load);
        _toolbar.Controls.Add(save);
        Controls.Add(_container);
#if !WISEJ
        foreach (var field in _fields.Where(IsNativeField))
        {
            var t = Nullable.GetUnderlyingType(field.ValueType) ?? field.ValueType;
            var kind = t == typeof(string) ? FilterFieldType.Text :
                t == typeof(bool) ? FilterFieldType.Boolean : t.IsEnum ? FilterFieldType.Choice :
                t == typeof(DateOnly) || t == typeof(DateTime) ? FilterFieldType.Date : FilterFieldType.Number;
            _native.Fields.Add(new FilterField(field.Property, field.Caption, kind,
                t.IsEnum ? Enum.GetNames(t) : null));
        }
        Controls.Add(_native);
        _toolbar.Controls.Add(_switch);
        _switch.Click += (_, _) =>
        {
            try { SetNativeEditor(!UseNativeEditor); }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or FormatException)
            { MessageBox.Show("The current rules cannot be represented in that editor. No rules were changed."); }
        };
        _native.QueryChanged += (_, _) => { if (UseNativeEditor) NotifyChanged(); };
        _switch.Enabled = _native.Fields.Count != 0;
#endif
        Controls.Add(_toolbar);
        Clear();
    }

    /// <summary>DEV-style operator caption customization scoped to this editor/session.
    /// The native WinForms-NT subset editor keeps its own labels. Rule identities and values are unchanged.</summary>
    public void SetOperatorCaptions(Func<FilterOperator, CultureInfo, string?>? resolver,
        CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentUICulture;
        var captions = new Dictionary<FilterOperator, string>();
        foreach (var op in _fields.SelectMany(field => field.Operators).Distinct())
        {
            string? caption = resolver?.Invoke(op, culture);
            captions.Add(op, string.IsNullOrEmpty(caption) ? op.ToString() : caption);
        }
        // Resolve all captions before mutating displayed controls.
        _operatorCaptions = captions;
        void Walk(Control parent)
        {
            if (parent is RuleEditor editor) { editor.RefreshOperatorCaptions(); return; }
            foreach (Control child in parent.Controls) Walk(child);
        }
        Walk(_container);
    }

    internal string GetOperatorCaption(FilterOperator op) =>
        _operatorCaptions.TryGetValue(op, out var caption) ? caption : op.ToString();

    public QbeGroupInput GetTree()
    {
#if !WISEJ
        if (UseNativeEditor) return ReadNative();
#endif
        return _root!.ToRuleSet();
    }

    public string GetRulesJson()
    {
        var tree = GetTree();
        _ = _validation.BuildTree(tree, culture: CultureInfo.InvariantCulture);
        return QbeRuleSetJson.Serialize(tree);
    }

    public void LoadRulesJson(string json) => LoadTree(QbeRuleSetJson.Deserialize(json));

    /// <summary>Validate before replacing the old tree. Presets cannot bypass registered fields.</summary>
    public void LoadTree(QbeGroupInput rules)
    {
        _ = _validation.BuildTree(rules, culture: CultureInfo.InvariantCulture);
        ReplaceTree(rules);
#if !WISEJ
        // Every imported rule remains accessible even when unsupported by the native control.
        ShowNative(false);
#endif
        NotifyChanged();
    }

    public void Clear() => LoadTree(new(FilterMatch.All, [], []));

    private void ReplaceTree(QbeGroupInput rules)
    {
        var next = new GroupEditor(this, true);
        _loading = true;
        try { next.LoadFromRuleSet(rules); }
        catch { next.Dispose(); throw; }
        finally { _loading = false; }
        var previous = _root;
        _container.Controls.Clear();
        _root = next;
        _container.Controls.Add(next);
        previous?.Dispose();
        _draggedEditor = null;
    }

    private void RequestJson(bool load)
    {
        var args = new QbeQueryRequestEventArgs();
        if (load) LoadQueryRequest?.Invoke(this, args); else SaveQueryRequest?.Invoke(this, args);
        if (args.Handled) return;
        try
        {
            string json;
            if (load)
            {
                try { json = GetRulesJson(); }
                catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException or JsonException)
                { json = ""; } // permit replacing incomplete rules with a valid preset
            }
            else json = GetRulesJson();
            var dialog = new QbeJsonEditor(load ? "Load query" : "Save query", json, load);
            void Complete(DialogResult result)
            {
                try { if (load && result == DialogResult.OK) LoadRulesJson(dialog.JsonText); }
                catch (Exception ex) when (ex is FormatException or ArgumentException or JsonException or InvalidOperationException)
                { MessageBox.Show("Invalid or incompatible query. The current rules are unchanged."); }
                finally { dialog.Dispose(); }
            }
#if WISEJ
            dialog.ShowDialog((_, result) => Complete(result));
#else
            Complete(dialog.ShowDialog());
#endif
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidOperationException or JsonException)
        { MessageBox.Show("Complete or correct the current rules first."); }
    }

    internal void NotifyChanged()
    {
        if (!_loading) RulesChanged?.Invoke(this, EventArgs.Empty);
    }

    private bool CanAdd(GroupEditor group, bool nested) =>
        _root is not null && CountNodes(_root) < 100 && (!nested || Depth(group) < MaxGroupDepth);

    private static int CountNodes(GroupEditor group) => 1 + group.ChildrenPanel.Controls.Cast<Control>()
        .Sum(c => c is GroupEditor child ? CountNodes(child) : 1);

    // Depth is determined from the current parent chain, not stale constructor values after a drag.
    private static int Depth(Control editor)
    {
        int depth = -1;
        for (Control? c = editor; c is not null; c = c.Parent)
            if (c is GroupEditor) depth++;
        return depth;
    }

    private static int HeightOfTree(GroupEditor group) => group.ChildrenPanel.Controls.OfType<GroupEditor>()
        .Select(g => HeightOfTree(g) + 1).DefaultIfEmpty(0).Max();

    private bool CanDropOn(GroupEditor target)
    {
        if (_draggedEditor is null || ReferenceEquals(target, _draggedEditor) ||
            _draggedEditor.IsDisposed || target.IsDisposed) return false;
        for (Control? parent = target; parent is not null; parent = parent.Parent)
            if (ReferenceEquals(parent, _draggedEditor)) return false;
        return _draggedEditor is not GroupEditor group ||
            (!group.IsRoot && Depth(target) + 1 + HeightOfTree(group) <= MaxGroupDepth);
    }

    private void RegisterDropTarget(Control control, GroupEditor target)
    {
        control.AllowDrop = true;
        control.DragEnter += (_, e) => e.Effect = CanDropOn(target) ? DragDropEffects.Move : DragDropEffects.None;
        control.DragOver += (_, e) => e.Effect = CanDropOn(target) ? DragDropEffects.Move : DragDropEffects.None;
        control.DragDrop += (_, e) =>
        {
            if (!CanDropOn(target) || _draggedEditor is not { } moved) return;
            moved.Parent?.Controls.Remove(moved);
            target.ChildrenPanel.Controls.Add(moved);
            _draggedEditor = null;
            NotifyChanged();
        };
    }

    private void RegisterDragHandle(Button handle, Control editor)
    {
#if WISEJ
        handle.AllowDrag = true;
        editor.AllowDrag = true;
#endif
        handle.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            _draggedEditor = editor;
            editor.DoDragDrop(DragDropToken, DragDropEffects.Move);
#if !WISEJ
            _draggedEditor = null;
#endif
        };
    }

#if !WISEJ
    private static bool IsNativeField(QbeField<T> f)
    {
        if (f.LookupItems.Count != 0) return false; // native choices cannot retain separate captions and numeric ordering
        var t = Nullable.GetUnderlyingType(f.ValueType) ?? f.ValueType;
        return t == typeof(string) || t == typeof(bool) || (t.IsEnum && Enum.GetNames(t).Length != 0) || t == typeof(DateOnly) || t == typeof(DateTime) ||
            t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte) ||
            t == typeof(float) || t == typeof(double) || t == typeof(decimal);
    }

    private static QueryOperator ToNativeOperator(FilterOperator op) => op switch
    {
        FilterOperator.Equal => QueryOperator.Equal, FilterOperator.NotEqual => QueryOperator.NotEqual,
        FilterOperator.GreaterThan => QueryOperator.GreaterThan, FilterOperator.GreaterOrEqual => QueryOperator.GreaterThanOrEqual,
        FilterOperator.LessThan => QueryOperator.LessThan, FilterOperator.LessOrEqual => QueryOperator.LessThanOrEqual,
        FilterOperator.Contains => QueryOperator.Contains, FilterOperator.StartsWith => QueryOperator.StartsWith,
        FilterOperator.IsNull => QueryOperator.IsNull, FilterOperator.IsNotNull => QueryOperator.IsNotNull,
        _ => throw new InvalidOperationException("Operator cannot be represented by native QueryBuilder.")
    };

    private static FilterOperator FromNativeOperator(QueryOperator op) => op switch
    {
        QueryOperator.Equal => FilterOperator.Equal, QueryOperator.NotEqual => FilterOperator.NotEqual,
        QueryOperator.GreaterThan => FilterOperator.GreaterThan, QueryOperator.GreaterThanOrEqual => FilterOperator.GreaterOrEqual,
        QueryOperator.LessThan => FilterOperator.LessThan, QueryOperator.LessThanOrEqual => FilterOperator.LessOrEqual,
        QueryOperator.Contains => FilterOperator.Contains, QueryOperator.StartsWith => FilterOperator.StartsWith,
        QueryOperator.IsNull => FilterOperator.IsNull, QueryOperator.IsNotNull => FilterOperator.IsNotNull,
        _ => throw new InvalidOperationException("Unsupported native operator.")
    };

    private QbeGroupInput ReadNative()
    {
        int count = 0;
        QbeGroupInput Read(QueryGroup group, int depth)
        {
            if (++count > 100 || depth > MaxGroupDepth) throw new InvalidOperationException("QueryBuilder tree is too large.");
            var rules = new List<QbeInput>();
            foreach (var rule in group.Rules)
            {
                if (++count > 100) throw new InvalidOperationException("Too many rules.");
                var op = FromNativeOperator(rule.Operator);
                rules.Add(new(rule.Field, op, op is FilterOperator.IsNull or FilterOperator.IsNotNull ? null : rule.Value));
            }
            return new(group.Logic == QueryLogic.And ? FilterMatch.All : FilterMatch.Any,
                rules.AsReadOnly(), Array.AsReadOnly(group.Groups.Select(g => Read(g, depth + 1)).ToArray()));
        }
        return Read(_native.Root, 0);
    }

    /// <summary>Switch only when the complete current tree is representable; no silent truncation.</summary>
    public void SetNativeEditor(bool enabled)
    {
        if (enabled == UseNativeEditor) return;
        var tree = GetTree();
        _ = _validation.BuildTree(tree, culture: CultureInfo.InvariantCulture);
        if (enabled)
        {
            QueryGroup ConvertGroup(QbeGroupInput g)
            {
                var result = new QueryGroup { Logic = g.Match == FilterMatch.All ? QueryLogic.And : QueryLogic.Or };
                foreach (var rule in g.Rules)
                {
                    var field = _fields.Single(f => f.Property == rule.Property);
                    if (!IsNativeField(field)) throw new InvalidOperationException("Unsupported native field.");
                    var type = Nullable.GetUnderlyingType(field.ValueType) ?? field.ValueType;
                    string? literal = rule.Value;
                    if (literal is not null && (type == typeof(DateOnly) || type == typeof(DateTime)))
                    {
                        var date = DateTime.Parse(literal, CultureInfo.InvariantCulture);
                        if (date.TimeOfDay != TimeSpan.Zero || date.Kind != DateTimeKind.Unspecified)
                            throw new InvalidOperationException("Native date comparisons have day granularity.");
                        literal = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    }
                    result.Rules.Add(new QueryRule(rule.Property, ToNativeOperator(rule.Operator), literal!));
                }
                foreach (var child in g.Groups) result.Groups.Add(ConvertGroup(child));
                return result;
            }
            _native.Root = ConvertGroup(tree); // native validation is atomic
        }
        else ReplaceTree(tree);
        ShowNative(enabled);
        NotifyChanged();
    }

    private void ShowNative(bool enabled)
    {
        UseNativeEditor = enabled;
        _container.Visible = !enabled;
        _native.Visible = enabled;
        _switch.Text = enabled ? "Full editor" : "Native editor";
    }
#endif

    // Adapted from Dev GroupEditor: own nested controls, AND/OR selector,
    // rule/group creation, deletion, recursive snapshot and restore.
    private sealed class GroupEditor : UserControl
    {
        private readonly QbeQueryBuilder<T> _owner;
        private readonly ComboBox _conditionComboBox = new() { Width = 70, DropDownStyle = ComboBoxStyle.DropDownList };
        internal FlowLayoutPanel ChildrenPanel { get; } = new()
        {
            AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false
        };
        internal bool IsRoot { get; }

        internal GroupEditor(QbeQueryBuilder<T> owner, bool isRoot)
        {
            _owner = owner; IsRoot = isRoot;
            AutoSize = true;
            Padding = new Padding(6);
#if WISEJ
            BorderStyle = global::Wisej.Web.BorderStyle.Solid;
#else
            BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
#endif
            var body = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            var header = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            _conditionComboBox.Items.Add("AND"); _conditionComboBox.Items.Add("OR");
            _conditionComboBox.SelectedIndex = 0;
            if (!isRoot)
            {
                var drag = new Button { Text = "::", Width = 32 };
                header.Controls.Add(drag); owner.RegisterDragHandle(drag, this);
            }
            header.Controls.Add(_conditionComboBox);
            var addRule = new Button { Text = "+ Rule", AutoSize = true };
            var addGroup = new Button { Text = "+ Group", AutoSize = true };
            header.Controls.Add(addRule); header.Controls.Add(addGroup);
            if (!isRoot)
            {
                var remove = new Button { Text = "- Group", AutoSize = true };
                header.Controls.Add(remove);
                remove.Click += (_, _) => { Parent?.Controls.Remove(this); Dispose(); owner.NotifyChanged(); };
            }
            body.Controls.Add(header); body.Controls.Add(ChildrenPanel);
            Controls.Add(body);
            _conditionComboBox.SelectedIndexChanged += (_, _) => owner.NotifyChanged();
            addRule.Click += (_, _) => { if (owner.CanAdd(this, false)) AddRule(); };
            addGroup.Click += (_, _) => { if (owner.CanAdd(this, true)) AddGroup(); };
            owner.RegisterDropTarget(header, this);
            owner.RegisterDropTarget(ChildrenPanel, this);
        }

        private void AddRule()
        {
            ChildrenPanel.Controls.Add(new RuleEditor(_owner));
            _owner.NotifyChanged();
        }

        private void AddGroup()
        {
            ChildrenPanel.Controls.Add(new GroupEditor(_owner, false));
            _owner.NotifyChanged();
        }

        internal QbeGroupInput ToRuleSet()
        {
            var rules = new List<QbeInput>();
            var groups = new List<QbeGroupInput>();
            foreach (Control control in ChildrenPanel.Controls)
            {
                if (control is RuleEditor rule) rules.Add(rule.ToRuleNode());
                else if (control is GroupEditor group) groups.Add(group.ToRuleSet());
            }
            return new(_conditionComboBox.SelectedIndex == 1 ? FilterMatch.Any : FilterMatch.All,
                rules.AsReadOnly(), groups.AsReadOnly());
        }

        internal void LoadFromRuleSet(QbeGroupInput rules)
        {
            _conditionComboBox.SelectedIndex = rules.Match == FilterMatch.Any ? 1 : 0;
            foreach (var node in rules.Rules)
            {
                var rule = new RuleEditor(_owner);
                try { rule.LoadFromNode(node); ChildrenPanel.Controls.Add(rule); }
                catch { rule.Dispose(); throw; }
            }
            foreach (var node in rules.Groups)
            {
                var group = new GroupEditor(_owner, false);
                try { group.LoadFromRuleSet(node); ChildrenPanel.Controls.Add(group); }
                catch { group.Dispose(); throw; }
            }
        }
    }

    // Adapted from Dev RuleEditor: column/operator binding, value and secondary value,
    // lookup selection and node snapshot/restore. Text literals preserve exact numeric
    // and temporal precision; no lossy NumericUpDown range or DateTimePicker truncation.
    private sealed class RuleEditor : UserControl
    {
        private readonly QbeQueryBuilder<T> _owner;
        private readonly ComboBox _fieldComboBox = new() { Width = 145, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox _operatorComboBox = new() { Width = 145, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox valueString = new() { Width = 200 };
        private readonly TextBox value2String = new() { Width = 145 };
        private readonly ComboBox valueEnum = new() { Width = 145, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox value2Enum = new() { Width = 145, DropDownStyle = ComboBoxStyle.DropDownList };
        private FilterOperator[] _operators = [];
        private bool _rebinding;
        private QbeField<T> SelectedColumn => _owner._fields[_fieldComboBox.SelectedIndex];
        private FilterOperator SelectedOperator => _operators[_operatorComboBox.SelectedIndex];

        internal RuleEditor(QbeQueryBuilder<T> owner)
        {
            _owner = owner;
            AutoSize = true;
            var rightPanel = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            var drag = new Button { Text = "::", Width = 32 };
            rightPanel.Controls.Add(drag); owner.RegisterDragHandle(drag, this);
            foreach (var field in owner._fields) _fieldComboBox.Items.Add(field.Caption);
            rightPanel.Controls.Add(_fieldComboBox); rightPanel.Controls.Add(_operatorComboBox);
            rightPanel.Controls.Add(valueString); rightPanel.Controls.Add(valueEnum); rightPanel.Controls.Add(value2String); rightPanel.Controls.Add(value2Enum);
            var delete = new Button { Text = "×", Width = 35 };
            rightPanel.Controls.Add(delete); Controls.Add(rightPanel);
            delete.Click += (_, _) => { Parent?.Controls.Remove(this); Dispose(); owner.NotifyChanged(); };
            _fieldComboBox.SelectedIndexChanged += (_, _) => { if (!_rebinding) RebindOperators(); };
            _operatorComboBox.SelectedIndexChanged += (_, _) => { if (!_rebinding) RecreateValueEditor(); };
            valueString.TextChanged += (_, _) => Changed();
            value2String.TextChanged += (_, _) => Changed();
            valueEnum.SelectedIndexChanged += (_, _) => Changed();
            value2Enum.SelectedIndexChanged += (_, _) => Changed();
            _fieldComboBox.SelectedIndex = 0;
        }

        private void Changed() { if (!_rebinding) _owner.NotifyChanged(); }

        private void RebindOperators()
        {
            _rebinding = true;
            try
            {
                _operatorComboBox.Items.Clear();
                _operators = SelectedColumn.Operators.ToArray();
                foreach (var op in _operators) _operatorComboBox.Items.Add(_owner.GetOperatorCaption(op));
                _operatorComboBox.SelectedIndex = 0;
            }
            finally { _rebinding = false; }
            RecreateValueEditor();
        }

        internal void RefreshOperatorCaptions()
        {
            var selected = _operatorComboBox.SelectedIndex;
            _rebinding = true;
            try
            {
                _operatorComboBox.Items.Clear();
                foreach (var op in _operators) _operatorComboBox.Items.Add(_owner.GetOperatorCaption(op));
                _operatorComboBox.SelectedIndex = selected;
            }
            finally { _rebinding = false; }
        }

        private bool UsesChoice => SelectedOperator is not (FilterOperator.In or FilterOperator.IsNull or FilterOperator.IsNotNull) &&
            (SelectedColumn.LookupItems.Count != 0 || UnderlyingType == typeof(bool) || UnderlyingType.IsEnum);
        private Type UnderlyingType => Nullable.GetUnderlyingType(SelectedColumn.ValueType) ?? SelectedColumn.ValueType;

        private void RecreateValueEditor()
        {
            _rebinding = true;
            try
            {
                var op = SelectedOperator;
                bool requiresValue = op is not (FilterOperator.IsNull or FilterOperator.IsNotNull);
                valueString.Visible = requiresValue && !UsesChoice;
                valueEnum.Visible = requiresValue && UsesChoice;
                value2String.Visible = op == FilterOperator.Between && !UsesChoice;
                value2Enum.Visible = op == FilterOperator.Between && UsesChoice;
                valueString.Text = op == FilterOperator.In ? "[\"\"]" : "";
                value2String.Text = "";
                valueEnum.Items.Clear();
                value2Enum.Items.Clear();
                if (UsesChoice)
                {
                    IEnumerable<QbeLookupItem> choices = SelectedColumn.LookupItems;
                    if (SelectedColumn.LookupItems.Count == 0)
                        choices = UnderlyingType == typeof(bool)
                            ? [new("true", "True"), new("false", "False")]
                            : Enum.GetNames(UnderlyingType).Select(n => new QbeLookupItem(n, n));
                    foreach (var choice in choices)
                    {
                        valueEnum.Items.Add(choice);
                        if (op == FilterOperator.Between) value2Enum.Items.Add(choice);
                    }
                    if (valueEnum.Items.Count > 0) valueEnum.SelectedIndex = 0;
                    if (value2Enum.Items.Count > 0) value2Enum.SelectedIndex = 0;
                }
            }
            finally { _rebinding = false; }
            Changed();
        }

        internal QbeInput ToRuleNode()
        {
            var field = SelectedColumn.Property;
            var op = SelectedOperator;
            if (op is FilterOperator.IsNull or FilterOperator.IsNotNull) return new(field, op);
            if (op == FilterOperator.In)
            {
                try
                {
                    using var json = JsonDocument.Parse(valueString.Text);
                    if (json.RootElement.ValueKind != JsonValueKind.Array) throw new FormatException("Expected a JSON array.");
                    var values = json.RootElement.EnumerateArray().Select(v =>
                        v.ValueKind == JsonValueKind.String ? v.GetString()! : throw new FormatException("Use strings in the IN array.")).ToArray();
                    return new(field, op, Values: Array.AsReadOnly(values));
                }
                catch (Exception ex) when (ex is JsonException or FormatException)
                { throw new QbeValidationException(field, "IN requires a JSON array of strings.", ex); }
            }
            return new(field, op, UsesChoice ? (valueEnum.SelectedItem as QbeLookupItem)?.Value : valueString.Text,
                op == FilterOperator.Between ? UsesChoice ? (value2Enum.SelectedItem as QbeLookupItem)?.Value : value2String.Text : null);
        }

        internal void LoadFromNode(QbeInput node)
        {
            _fieldComboBox.SelectedIndex = Array.FindIndex(_owner._fields, f => f.Property == node.Property);
            _operatorComboBox.SelectedIndex = Array.IndexOf(_operators, node.Operator);
            if (node.Operator == FilterOperator.In)
            {
                // Use explicit JSON writer: no reflection serializer dependency.
                using var buffer = new MemoryStream();
                using (var json = new Utf8JsonWriter(buffer))
                {
                    json.WriteStartArray();
                    foreach (var value in node.Values!) json.WriteStringValue(value);
                    json.WriteEndArray();
                }
                valueString.Text = System.Text.Encoding.UTF8.GetString(buffer.ToArray());
            }
            else if (UsesChoice)
            {
                SelectLookupValue(valueEnum, node.Value);
                if (node.Operator == FilterOperator.Between) SelectLookupValue(value2Enum, node.Upper);
            }
            else { valueString.Text = node.Value ?? ""; value2String.Text = node.Upper ?? ""; }
        }

        // Import uses the actual invariant value, never the displayed caption.
        private void SelectLookupValue(ComboBox editor, string? literal)
        {
            for (int i = 0; i < editor.Items.Count; i++)
            {
                if (editor.Items[i] is not QbeLookupItem item) continue;
                if (string.Equals(item.Value, literal, StringComparison.Ordinal) ||
                    (SelectedColumn.LookupItems.Count == 0 &&
                     string.Equals(item.Value, literal, StringComparison.OrdinalIgnoreCase)))
                { editor.SelectedIndex = i; return; }
            }
            if (literal is not null)
            {
                // Older presets may refer to a value removed from the current lookup.
                // Keep the literal rather than changing the condition to a different value.
                editor.Items.Add(new QbeLookupItem(literal, literal));
                editor.SelectedIndex = editor.Items.Count - 1;
                return;
            }
            throw new QbeValidationException(SelectedColumn.Property, "Invalid lookup value.");
        }
    }

    // Port of Dev JsonEditorForm without external icons/resources or SQL import.
    private sealed class QbeJsonEditor : Form
    {
        private readonly TextBox _textBox = new() { Dock = DockStyle.Fill, Multiline = true };
        internal string JsonText => _textBox.Text;
        internal QbeJsonEditor(string title, string json, bool editable)
        {
            Text = title; Width = 620; Height = 470;
            _textBox.Text = json; _textBox.ReadOnly = !editable;
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44 };
            var ok = new Button { Text = editable ? "OK" : "Close", DialogResult = DialogResult.OK, AutoSize = true };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true, Visible = editable };
            buttons.Controls.Add(ok); buttons.Controls.Add(cancel);
            Controls.Add(_textBox); Controls.Add(buttons);
            AcceptButton = ok; CancelButton = editable ? cancel : ok;
        }
    }
}

public sealed class QbeQueryRequestEventArgs : EventArgs
{
    public bool Handled { get; set; }
}
