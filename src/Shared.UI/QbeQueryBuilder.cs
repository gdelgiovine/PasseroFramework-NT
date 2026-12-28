using System.Globalization;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>QueryBuilder surface, native on WinForms-NT; Wisej 4.1 uses ordinary controls.
/// Both surfaces produce the same portable AND/OR rule tree, not SQL.</summary>
public sealed class QbeQueryBuilder<T> : UserControl where T : class, new()
{
    private readonly QbeField<T>[] _fields;
#if WISEJ
    private readonly FlowLayoutPanel _container = new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true
    };
    private GroupEditor? _root;
#else
    private readonly System.Windows.Forms.QueryBuilder _native = new() { Dock = DockStyle.Fill, MaxDepth = 8 };
    public System.Windows.Forms.QueryBuilder NativeBuilder => _native;
#endif

    public QbeQueryBuilder(IEnumerable<QbeField<T>> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        _fields = fields.Where(IsBuilderField).ToArray();
#if WISEJ
        Controls.Add(_container);
        Clear();
#else
        foreach (var field in _fields)
        {
            var t = Nullable.GetUnderlyingType(field.ValueType) ?? field.ValueType;
            var kind = t == typeof(string) ? FilterFieldType.Text :
                t == typeof(bool) ? FilterFieldType.Boolean : t.IsEnum ? FilterFieldType.Choice :
                t == typeof(DateOnly) || t == typeof(DateTime) ? FilterFieldType.Date : FilterFieldType.Number;
            _native.Fields.Add(new FilterField(field.Property, field.Caption, kind,
                t.IsEnum ? Enum.GetNames(t) : null));
        }
        Controls.Add(_native);
#endif
    }

    // Native date editors have calendar-date granularity; other time/Guid types remain in QueryGrid.
    private static bool IsBuilderField(QbeField<T> f)
    {
        var t = Nullable.GetUnderlyingType(f.ValueType) ?? f.ValueType;
        return t == typeof(string) || t == typeof(bool) || t.IsEnum || t == typeof(DateOnly) || t == typeof(DateTime) ||
            t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte) ||
            t == typeof(float) || t == typeof(double) || t == typeof(decimal);
    }

    private static FilterOperator[] BuilderOperators(QbeField<T> field) => field.Operators.Where(op => op is
        FilterOperator.Equal or FilterOperator.NotEqual or FilterOperator.GreaterThan or FilterOperator.GreaterOrEqual or
        FilterOperator.LessThan or FilterOperator.LessOrEqual or FilterOperator.Contains or FilterOperator.StartsWith or
        FilterOperator.IsNull or FilterOperator.IsNotNull).ToArray();

    public QbeGroupInput GetTree()
    {
#if WISEJ
        return _root!.Snapshot();
#else
        int count = 0;
        QbeGroupInput Read(QueryGroup group, int depth)
        {
            if (++count > 100 || depth > 8) throw new InvalidOperationException("QueryBuilder tree is too large.");
            var rules = new List<QbeInput>();
            foreach (var rule in group.Rules)
            {
                if (++count > 100) throw new InvalidOperationException("Too many rules.");
                var op = rule.Operator switch
                {
                    QueryOperator.Equal => FilterOperator.Equal,
                    QueryOperator.NotEqual => FilterOperator.NotEqual,
                    QueryOperator.GreaterThan => FilterOperator.GreaterThan,
                    QueryOperator.GreaterThanOrEqual => FilterOperator.GreaterOrEqual,
                    QueryOperator.LessThan => FilterOperator.LessThan,
                    QueryOperator.LessThanOrEqual => FilterOperator.LessOrEqual,
                    QueryOperator.Contains => FilterOperator.Contains,
                    QueryOperator.StartsWith => FilterOperator.StartsWith,
                    QueryOperator.IsNull => FilterOperator.IsNull,
                    QueryOperator.IsNotNull => FilterOperator.IsNotNull,
                    _ => throw new InvalidOperationException("Unsupported native operator.")
                };
                rules.Add(new(rule.Field, op, op is FilterOperator.IsNull or FilterOperator.IsNotNull ? null : rule.Value));
            }
            return new(group.Logic == QueryLogic.And ? FilterMatch.All : FilterMatch.Any,
                rules.AsReadOnly(), Array.AsReadOnly(group.Groups.Select(g => Read(g, depth + 1)).ToArray()));
        }
        return Read(_native.Root, 0);
#endif
    }

    public void Clear()
    {
#if WISEJ
        if (_root is not null)
        {
            _container.Controls.Remove(_root.Panel);
            _root.Panel.Dispose();
        }
        _root = new GroupEditor(_fields, 0, null);
        _container.Controls.Add(_root.Panel);
#else
        _native.Root = new QueryGroup();
#endif
    }

#if WISEJ
    // Wisej 4.1 does not support the native WinForms painting/scrolling internals.
    // Rebuild its field/rule/group interaction using normal server-side controls instead.
    private sealed class GroupEditor
    {
        private readonly List<RuleEditor> _rules = [];
        private readonly List<GroupEditor> _groups = [];
        private readonly ComboBox _logic = new() { Width = 90, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly FlowLayoutPanel _children = new()
        {
            AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false
        };
        internal FlowLayoutPanel Panel { get; } = new()
        {
            AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(6)
        };

        internal GroupEditor(QbeField<T>[] fields, int depth, Action<GroupEditor>? remove)
        {
            var header = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            _logic.Items.Add("ALL (AND)");
            _logic.Items.Add("ANY (OR)");
            _logic.SelectedIndex = 0;
            header.Controls.Add(_logic);
            var addRule = new Button { Text = "+ Rule", AutoSize = true, Enabled = fields.Length != 0 };
            var addGroup = new Button { Text = "+ Group", AutoSize = true, Enabled = depth < 8 };
            header.Controls.Add(addRule);
            header.Controls.Add(addGroup);
            if (remove is not null)
            {
                var del = new Button { Text = "Remove group", AutoSize = true };
                del.Click += (_, _) => remove(this);
                header.Controls.Add(del);
            }
            Panel.Controls.Add(header);
            Panel.Controls.Add(_children);
            addRule.Click += (_, _) =>
            {
                if (_rules.Count >= 100) return;
                var r = new RuleEditor(fields, RemoveRule);
                _rules.Add(r);
                _children.Controls.Add(r.Row);
            };
            addGroup.Click += (_, _) =>
            {
                if (_groups.Count >= 100) return;
                var g = new GroupEditor(fields, depth + 1, RemoveGroup);
                _groups.Add(g);
                _children.Controls.Add(g.Panel);
            };
        }

        private void RemoveRule(RuleEditor r)
        {
            _rules.Remove(r);
            _children.Controls.Remove(r.Row);
            r.Row.Dispose();
        }
        private void RemoveGroup(GroupEditor g)
        {
            _groups.Remove(g);
            _children.Controls.Remove(g.Panel);
            g.Panel.Dispose();
        }

        internal QbeGroupInput Snapshot()
        {
            int budget = 0;
            QbeGroupInput Read(GroupEditor g, int depth)
            {
                if (++budget > 100 || depth > 8 || (budget += g._rules.Count) > 100)
                    throw new InvalidOperationException("QueryBuilder tree is too large.");
                return new(g._logic.SelectedIndex == 1 ? FilterMatch.Any : FilterMatch.All,
                    Array.AsReadOnly(g._rules.Select(r => r.Input()).ToArray()),
                    Array.AsReadOnly(g._groups.Select(x => Read(x, depth + 1)).ToArray()));
            }
            return Read(this, 0);
        }
    }

    private sealed class RuleEditor
    {
        private readonly QbeField<T>[] _fields;
        private readonly ComboBox _field = new() { Width = 145, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox _operator = new() { Width = 155, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _value = new() { Width = 160 };
        private readonly ComboBox _choice = new() { Width = 160, DropDownStyle = ComboBoxStyle.DropDownList, Visible = false };
        private FilterOperator[] _operators = [];
        internal FlowLayoutPanel Row { get; } = new() { AutoSize = true, WrapContents = false };
        internal RuleEditor(QbeField<T>[] fields, Action<RuleEditor> remove)
        {
            _fields = fields;
            foreach (var f in fields) _field.Items.Add(f.Caption);
            Row.Controls.Add(_field);
            Row.Controls.Add(_operator);
            Row.Controls.Add(_value);
            Row.Controls.Add(_choice);
            var del = new Button { Text = "×", Width = 35 };
            Row.Controls.Add(del);
            del.Click += (_, _) => remove(this);
            _field.SelectedIndexChanged += (_, _) => SetOperators();
            _operator.SelectedIndexChanged += (_, _) =>
            {
                bool hasValue = _operator.SelectedIndex >= 0 &&
                    _operators[_operator.SelectedIndex] is not (FilterOperator.IsNull or FilterOperator.IsNotNull);
                _value.Enabled = _choice.Enabled = hasValue;
            };
            _field.SelectedIndex = 0;
        }

        private void SetOperators()
        {
            _operator.Items.Clear();
            _operators = BuilderOperators(_fields[_field.SelectedIndex]);
            foreach (var op in _operators) _operator.Items.Add(op.ToString());
            _operator.SelectedIndex = 0;
            _value.Text = "";
            _choice.Items.Clear();
            var t = Nullable.GetUnderlyingType(_fields[_field.SelectedIndex].ValueType) ?? _fields[_field.SelectedIndex].ValueType;
            _choice.Visible = t == typeof(bool) || t.IsEnum;
            _value.Visible = !_choice.Visible;
            if (t == typeof(bool)) { _choice.Items.Add("true"); _choice.Items.Add("false"); }
            else if (t.IsEnum) foreach (var name in Enum.GetNames(t)) _choice.Items.Add(name);
            if (_choice.Items.Count != 0) _choice.SelectedIndex = 0;
        }

        internal QbeInput Input()
        {
            var field = _fields[_field.SelectedIndex];
            var op = _operators[_operator.SelectedIndex];
            return new(field.Property, op, op is FilterOperator.IsNull or FilterOperator.IsNotNull ? null : _choice.Visible ? _choice.Text : _value.Text);
        }
    }
#endif
}
