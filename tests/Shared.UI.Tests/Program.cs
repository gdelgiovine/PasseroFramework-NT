using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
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

#if WINFORMS_NT
BindingSmokeHost.Run(RunAllAsync);
#else
await RunAllAsync();
#endif

static async Task RunAllAsync()
{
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

    // Check serialization metadata without constructing runtime-bound generic forms.
    var qbeProps = TypeDescriptor.GetProperties(typeof(QBEForm<Row>));
    Check(qbeProps[nameof(QBEForm<Row>.UseQueryBuilder)]!.Attributes[typeof(DefaultValueAttribute)] is DefaultValueAttribute { Value: false }, "QBE query builder designer default");
    Check(qbeProps[nameof(QBEForm<Row>.UseContainsOperator)]!.Attributes[typeof(DefaultValueAttribute)] is DefaultValueAttribute { Value: true }, "QBE contains designer default");
    Check(qbeProps[nameof(QBEForm<Row>.ShowFilterPresetButtons)]!.Attributes[typeof(DefaultValueAttribute)] is DefaultValueAttribute { Value: false }, "QBE preset button designer default");
    foreach (var prop in new[] { nameof(QBEForm<Row>.FilterCulture), nameof(QBEForm<Row>.PageLimit),
        nameof(QBEForm<Row>.LastResult), nameof(QBEForm<Row>.AcceptedResult) })
        Check(qbeProps[prop] is { IsBrowsable: false, SerializationVisibility: DesignerSerializationVisibility.Hidden }, $"QBE runtime property {prop} must not serialize");
    var reportProps = TypeDescriptor.GetProperties(typeof(QBEReport<Row>));
    Check(reportProps[nameof(QBEReport<Row>.PreviewFormat)] is { IsBrowsable: false, SerializationVisibility: DesignerSerializationVisibility.Hidden }, "runtime preview format must not serialize");
    Check(TypeDescriptor.GetProperties(typeof(QBEReportManager))[nameof(QBEReportManager.DefaultReport)]!.Attributes[typeof(DefaultValueAttribute)] is DefaultValueAttribute { Value: null }, "report manager designer default");
    var navigatorProps = TypeDescriptor.GetProperties(typeof(DataNavigatorBar));
    Check(navigatorProps[nameof(DataNavigatorBar.Navigator)] is { IsBrowsable: false, SerializationVisibility: DesignerSerializationVisibility.Hidden }, "runtime navigator must not serialize");
    Check(qbeProps[nameof(QBEForm<Row>.AcceptedSelection)] is { IsBrowsable: false, SerializationVisibility: DesignerSerializationVisibility.Hidden }, "runtime selection must not serialize");
    Console.WriteLine("PASS QBE/QBEReport and navigator designer serialization metadata");

    RunTextBoxFramedTests();
    static void RunTextBoxFramedTests()
    {
        using var framed = new TextBoxFramed();
        var props = TypeDescriptor.GetProperties(framed);
        Check(TypeDescriptor.GetAttributes(framed)[typeof(DefaultBindingPropertyAttribute)] is DefaultBindingPropertyAttribute { Name: "Text" },
            "framed Text binding metadata");
        Check(Equals(TypeDescriptor.GetAttributes(framed)[typeof(ToolboxItemAttribute)], ToolboxItemAttribute.Default), "framed toolbox");
        foreach (var (name, value) in new (string, object)[]
        {
            (nameof(framed.MaxLength), 10), (nameof(framed.VerticalLineHeight), 100),
            (nameof(framed.PenColor), Color.LightGray), (nameof(framed.PenSize), 1f),
            (nameof(framed.PenStyle), DashStyle.Solid), (nameof(framed.VerticalLineStep), 1),
            (nameof(framed.AutoFitWidth), true)
        })
        {
            Check(props[name]!.Attributes[typeof(DefaultValueAttribute)] is DefaultValueAttribute attr && Equals(attr.Value, value),
                $"framed designer default {name}");
            Check(Equals(props[name]!.GetValue(framed), value), $"framed runtime default {name}");
        }
        Reject<ArgumentOutOfRangeException>(() => framed.MaxLength = 0);
        Reject<ArgumentOutOfRangeException>(() => framed.VerticalLineHeight = 101);
        Reject<ArgumentOutOfRangeException>(() => framed.VerticalLineHeight = -1);
        Reject<ArgumentOutOfRangeException>(() => framed.VerticalLineStep = 0);
        Reject<ArgumentOutOfRangeException>(() => framed.PenSize = 0);
        Reject<ArgumentOutOfRangeException>(() => framed.PenSize = float.NaN);
        Reject<ArgumentOutOfRangeException>(() => framed.PenStyle = DashStyle.Custom);
        int initial = framed.Width;
        framed.MaxLength = 20;
        Check(framed.Width > initial, "framed automatic width");
        int beforeRefresh = framed.Width;
        framed.RefreshFrameLayout();
        framed.RefreshFrameLayout();
        Check(framed.Width == beforeRefresh, "framed layout idempotent");
        var originalFont = framed.Font;
        using (var larger = new Font(originalFont.FontFamily, originalFont.Size * 2))
        {
            framed.Font = larger;
            Check(framed.Width > beforeRefresh, "framed width updated on font change");
            framed.Font = originalFont;
            Check(framed.Width == beforeRefresh, "framed width restored on font change");
        }
        framed.AutoFitWidth = false;
        framed.Width = 200;
        framed.MaxLength = 40;
        Check(framed.Width == 200, "framed manual width");
        framed.Text = "ABC";
        framed.ReadOnly = true;
        Check(framed.Text == "ABC" && framed.ReadOnly, "framed native editor");
        framed.TextAlign = HorizontalAlignment.Center;
        framed.VerticalLineHeight = 0;

        static FrameSeparator[] Lines(FrameAlignment align, int height = 50, int length = 4, double right = 84) =>
            TextBoxFrameGeometry.Separators(length, 2, height, 10, 4, right, 0, 20, align).ToArray();
        var left = Lines(FrameAlignment.Left);
        Check(left.Select(x => x.X).SequenceEqual(new float[] { 4, 14, 24, 34, 44 }), "framed left positions");
        Check(left.Select(x => x.Major).SequenceEqual(new[] { true, false, true, false, true }), "framed group positions");
        Check(left.All(x => x.Top == 10 && x.Bottom == 20), "framed relative height");
        Check(Lines(FrameAlignment.Right).Select(x => x.X).SequenceEqual(new float[] { 84, 74, 64, 54, 44 }), "framed right positions");
        Check(Lines(FrameAlignment.Center).Select(x => x.X).SequenceEqual(new float[] { 24, 34, 44, 54, 64 }), "framed centered positions");
        Check(Lines(FrameAlignment.Left, 0).Length == 0, "framed hidden separators");
        Check(Lines(FrameAlignment.Center, length: int.MaxValue).Length <= 9, "framed bounded large length");
        Check(Lines(FrameAlignment.Left, right: 24).Length == 3, "framed clipped positions");
        Check(TextBoxFrameGeometry.FitWidth(int.MaxValue, 10, 3, 3) == 32767, "framed width bounded");
#if WISEJ
        Check(framed.ToolSlotWidth == 40, "framed DEV tool reservation");
        Reject<ArgumentOutOfRangeException>(() => framed.ToolSlotWidth = -1);
#endif
        Console.WriteLine("PASS F21.4.8.6 TextBoxFramed geometry, metadata and editor");
    }

    await RunResidualDevTests();
    static async Task RunResidualDevTests()
    {
        using var tree = new TreeView();
        ControlsUtilities.TreeViewLoad(tree, new[]
        {
            TreeItem<string>.Child("child", "root", "Child"),
            TreeItem<string>.Root("root", "Root")
        });
        Check(tree.Nodes.Count == 1 && tree.Nodes[0].Nodes.Count == 1 &&
            ControlsUtilities.GetTreeNodeByName(tree.Nodes, "child")?.Tag is string key && key == "child", "typed tree");
        Reject<ArgumentException>(() => ControlsUtilities.TreeViewLoad(tree, new[] { TreeItem<int>.Child(1, 2, "Missing") }));
        Reject<ArgumentException>(() => ControlsUtilities.TreeViewLoad(tree, new[] { TreeItem<int>.Child(1, 2, "A"), TreeItem<int>.Child(2, 1, "B") }));
        Reject<ArgumentException>(() => ControlsUtilities.TreeViewLoad(tree, new[] { TreeItem<int>.Root(1, "A"), TreeItem<int>.Root(1, "B") }));
        Reject<ArgumentException>(() => ControlsUtilities.TreeViewLoad(tree, new[] { TreeItem<int>.Root(1, "A"), TreeItem<int>.Child(2, 1, "B") }, maxDepth: 1));
        Check(tree.Nodes.Count == 1 && tree.Nodes[0].Name == "root", "invalid tree preserves existing content");
        using var combo = new ComboBox();
        ControlsUtilities.LoadChoices(combo, ChoiceList.Boolean("Yes", "No"));
        combo.SelectedIndex = 0;
        Check(ControlsUtilities.TryGetSelectedChoice<bool>(combo, out var selected) && selected, "typed choice");
        combo.SelectedIndex = -1;
        Check(!ControlsUtilities.TryGetSelectedChoice<bool>(combo, out _), "no choice");
        using var panel = new Panel { Width = 200, Height = 120 };
        using var control = new TextBox { Width = 40, Left = 7 };
        panel.Controls.Add(control);
        ControlsUtilities.CenterControlInParent(control, ControlsUtilities.ControlCenteringMode.Horizontal);
        Check(control.Left == (panel.ClientSize.Width - control.Width) / 2, "centering");
        using var builder = new QbeQueryBuilder<Row>([QbeField<Row>.Create(nameof(Row.Name), x => x.Name)]);
        builder.LoadTree(new(FilterMatch.All, [new(nameof(Row.Name), FilterOperator.Equal, "First")], []));
        var json = builder.GetRulesJson();
        builder.SetOperatorCaptions((op, culture) => op == FilterOperator.Equal ? "Uguale" : null,
            System.Globalization.CultureInfo.GetCultureInfo("it-IT"));
        Check(builder.GetOperatorCaption(FilterOperator.Equal) == "Uguale" &&
            builder.GetRulesJson() == json, "localized label preserves rule and value");
        builder.SetOperatorCaptions(null);
        Check(builder.GetOperatorCaption(FilterOperator.Equal) == "Equal" && builder.GetRulesJson() == json, "label fallback");

        var repo = new MemoryRepository();
        await using var model = new ViewModel<Row>(repo);
        using var validation = new ValidationAdapter<Row>(model);
        using var secured = new GDGTextBox { BusinessSystemName = "Sales", BusinessObjectName = "Name" };
        var policy = new TestFieldPolicy();
        using var unprotected = new RadBinding<Row>(model, validation);
        Reject<ArgumentException>(() => secured.BindSecurityPolicy(unprotected, nameof(Row.Name)));
        using var binding = new RadBinding<Row>(model, validation, null, null, policy);
        secured.BindSecurityPolicy(binding, nameof(Row.Name));
        await model.LoadAsync();
        Check(secured.Text == "First" && secured.Visible && !secured.ReadOnly, "GDGTextBox uses policy editor");
        secured.Text = "Pending";
        policy.NameState = FieldPresentation.Hidden;
        secured.VisibilityAllowedUsers.Add("legacy");
        secured.EnableVisibilityCheck = false;
        secured.ApplySecurityRules();
        Check(!secured.Visible && secured.ReadOnly && secured.Text == "", "legacy metadata cannot bypass revoked access");
        Reject<PasseroAuthorizationException>(binding.Flush);
        binding.Dispose();
        Check(secured.Text == "", "policy disposal clears control");
        var props = TypeDescriptor.GetProperties(typeof(GDGTextBox));
        Check(props[nameof(GDGTextBox.BusinessSystemName)]!.Attributes[typeof(DefaultValueAttribute)] is DefaultValueAttribute { Value: "" } &&
            props[nameof(GDGTextBox.VisibilityAllowedUsers)]!.SerializationVisibility == DesignerSerializationVisibility.Content, "GDGTextBox designer metadata");
        Console.WriteLine("PASS F21.4.8.7 native tree, choices, QBE captions and GDGTextBox");
    }

    await RunLookupTests();
    static async Task RunLookupTests()
    {
        var repo = new MemoryRepository();
        using var editor = new DbLookUpTextBoxN { ValueMember = nameof(Row.Id), DisplayMember = nameof(Row.Name), ShowClearTool = true };
        var props = TypeDescriptor.GetProperties(editor);
        Check(props[nameof(DbLookUpTextBox.Value)] is { SerializationVisibility: DesignerSerializationVisibility.Hidden }, "lookup runtime key serialization");
        var outcomes = new List<LookupOutcome?>();
        editor.LookUpCompleted += (_, e) => outcomes.Add(e.Outcome);
        editor.Attach(repo, search: _ => Task.FromResult<Row?>(new() { Id = 2, Name = "tampered" }));
        editor.Value = 1;
        Check((await editor.RefreshValueAsync()).Success && editor.DisplayText == "First" && editor.ValidLookUp, "lookup value/display");
        editor.SearchText = "missing";
        Check((await editor.LookUpAsync()).Warning && outcomes.Last() == LookupOutcome.NotFound && !editor.ValidLookUp, "missing lookup");
        Reject<FormatException>(() => editor.ReadValue<int>());
        editor.SearchText = "Second";
        Check((await editor.LookUpAsync()).Success && editor.ReadValue<int>() == 2, "typed lookup");
        Check((await editor.SearchAsync()).Success && editor.DisplayText == "Second", "QBE picker re-read");
        // A real UI pumps its owning synchronization context. Complete the fake provider on
        // this same headless test thread instead of posting a timer continuation to an idle loop.
        var late = new TaskCompletionSource();
        repo.LookupGate = late;
        editor.SearchText = "First";
        var stale = editor.LookUpAsync();
        Check(!stale.IsCompleted, "lookup actually pending");
        editor.ClearLookup();
        late.SetResult();
        Check(stale.IsCompleted, "headless late lookup completed on owning test context");
        Check((await stale).IsCanceled && editor.Value is null && editor.DisplayText == "", "clear cancels old lookup");
        repo.LookupGate = null;
        repo.Denied = DataOperation.Read;
        editor.SearchText = "First";
        Check((await editor.LookUpAsync()).ErrorKind == ExecutionErrorKind.Authorization, "source permission");
        repo.Denied = null;
        editor.ReadOnly = true;
        Check(editor.ClearLookup().ErrorKind == ExecutionErrorKind.Authorization && repo.WriteCalls == 0, "readonly blocks clear");
        Console.WriteLine("PASS F21.4.3 lookup control");
    }

    await RunRadBindingTests();
    static async Task RunRadBindingTests()
    {
        var repo = new MemoryRepository();
        await using var vm = new ViewModel<Row>(repo);
        using var source = new BindingSource();
        using var validation = new ValidationAdapter<Row>(vm);
        using var panel = new Panel();
        using var name = new TextBoxFramed { Tag = "passero:Name" };
        using var id = new TextBox();
        panel.Controls.Add(name);
        panel.Controls.Add(id);
        using var component = new ModelComponent { DataSource = source, Name = "Rows" };
        var binding = component.Attach(vm, validation);
        id.DataBindings.Add("Text", source, nameof(Row.Id), true, DataSourceUpdateMode.OnPropertyChanged);
        Check(binding.BindControls(panel) == 1 && binding.BindDesignerControls(panel) == 1, "RAD tag and designer discovery");
        using var nav = new DataNavigator<Row>(vm, binding.Flush, binding.WriteControls);
        nav.AttachValidation(validation);
        binding.EditorPending += (_, _) => nav.MarkEditorPending();
        await vm.LoadAsync();
        Check(id.ReadOnly && name.Text == "First" && source.Count == 1, "RAD bound existing row and key locked");
        vm.AddNew();
        Check(!id.ReadOnly && name.Text == "", "RAD blank New and explicit key editable");
        name.Text = "Third";
        id.Text = "bad";
        Check(nav.HasPendingEditor && vm.ModelItem!.Name == "", "RAD edits remain staged");
        Reject<FormatException>(binding.Flush);
        Check(vm.ModelItem!.Name == "" && validation.HasConversionErrors, "RAD conversion atomic");
        id.Text = "3";
        binding.Flush();
        Check(vm.ModelItem!.Id == 3 && vm.ModelItem.Name == "Third" && !validation.HasConversionErrors, "RAD typed stage");
        await vm.SaveAsync();
        Check(id.ReadOnly && vm.ModelItem!.Id == 3 && repo.WriteCalls == 1, "RAD explicit Save");
        repo.Denied = DataOperation.Update;
        binding.RefreshState();
        Check(name.ReadOnly, "RAD permission change");
        component.Detach();
        Check(!name.ReadOnly && source.DataSource is null, "RAD detach state and source");
        Console.WriteLine("PASS F21.4.2 RAD binding and designer component");
    }

    await RunPresentationPolicyTests();
    static async Task RunPresentationPolicyTests()
    {
        var repo = new MemoryRepository();
        await using var vm = new ViewModel<Row>(repo);
        using var validation = new ValidationAdapter<Row>(vm);
        using var component = new ModelComponent();
        var policy = new TestFieldPolicy();
        var binding = component.Attach(vm, validation, policy);
        using var name = new TextBoxFramed();
        using var id = new TextBox();
        binding.BindText(name, nameof(Row.Name));
        binding.BindText(id, nameof(Row.Id));
        using var nav = new DataNavigator<Row>(vm, binding.Flush, binding.WriteControls);
        nav.AttachValidation(validation);
        binding.EditorPending += (_, _) => nav.MarkEditorPending();
        await vm.LoadAsync();
        Check(name.Text == "First" && !name.ReadOnly && id.ReadOnly, "Policy cannot grant existing key edits");
        name.Text = "Pending";
        policy.NameState = FieldPresentation.Hidden;
        binding.RefreshState();
        Check(name.Text == "" && !name.Visible && name.ReadOnly && binding.HasPendingEditor, "Revoked field clears and remains pending");
        Reject<PasseroAuthorizationException>(binding.Flush);
        policy.NameState = FieldPresentation.Editable;
        binding.RefreshState();
        Check(name.Visible && name.ReadOnly && name.Text == "First", "Regrant requires explicit discard");
        Reject<PasseroAuthorizationException>(binding.Flush);
        await nav.ExecuteAsync(NavigationAction.Undo);
        Check(!name.ReadOnly && !binding.HasPendingEditor && vm.ModelItem!.Name == "First" && repo.WriteCalls == 0,
            "Undo discards without write");
        policy.NameState = FieldPresentation.ReadOnly;
        binding.RefreshState();
        Check(name.ReadOnly && name.Visible && name.Text == "First", "Read-only policy");
        policy.NameState = FieldPresentation.Editable;
        repo.Denied = DataOperation.Read;
        binding.RefreshState();
        Check(!name.Visible && name.Text == "", "Repository read denial clears direct editor");
        repo.Denied = null;
        policy.Fault = true;
        binding.RefreshState();
        Check(!name.Visible && name.Text == "", "Policy failure closes presentation");
        policy.Fault = false;
        binding.RefreshState();
        Check(name.Visible && !name.ReadOnly && name.Text == "First", "Recovery repopulates current buffer");
        using var source = new BindingSource();
        Reject<ArgumentException>(() => new RadBinding<Row>(vm, validation, source, null, policy));
        component.Detach();
        Check(name.Visible && name.Text == "" && !name.ReadOnly, "Policy detach clears fields and restores state");

        using var panel = new ResponsiveFieldPanel { MinimumItemWidth = 100, MaximumColumns = 3, Spacing = 8, Width = 480 };
        using var first = new Panel { Height = 50 };
        using var second = new Panel { Height = 60 };
        panel.Controls.Add(first);
        panel.Controls.Add(second);
        panel.Reflow();
        Check(panel.CurrentPlan.Columns == 3 && first.Width == second.Width && first.Height == 50 && second.Height == 60,
            "Native responsive layout preserves heights");
        panel.Width = 180;
        panel.Reflow();
        Check(panel.CurrentPlan.Columns == 1 && first.Width == panel.CurrentPlan.ItemWidth, "Narrow native layout");
        panel.Width = 480;
        panel.Reflow();
        Check(panel.CurrentPlan.Columns == 3 && first.Width == panel.CurrentPlan.ItemWidth, "Layout reflow is reversible");
        var props = TypeDescriptor.GetProperties(typeof(ResponsiveFieldPanel));
        Check(props[nameof(ResponsiveFieldPanel.MinimumItemWidth)]!.Attributes[typeof(DefaultValueAttribute)] is DefaultValueAttribute { Value: 240 } &&
            props[nameof(ResponsiveFieldPanel.CurrentPlan)]!.SerializationVisibility == DesignerSerializationVisibility.Hidden,
            "Responsive designer contract");
        Console.WriteLine("PASS F21.4.7 restrictive field policy and native responsive layout");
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
    var detached = vm.GetModelItem(0);
    detached.Name = "local single only";
    Check(((Row)((System.Collections.IList)rowsSource.DataSource!)[0]!).Name == "A" && vm.GetModelItem(0).Name == "A", "F20.1 direct snapshot isolation after reset");
    edit.Dispose(); rows.Dispose(); direct.Dispose();
    Check(editSource.DataSource is null && rowsSource.DataSource is null, "detach sources");
    var previousText = text;
    vm.MoveNext();
    Check(text == previousText && editSource.DataSource is null && rowsSource.DataSource is null, "disposed handlers detached");
    edit.Dispose(); rows.Dispose(); direct.Dispose();
    Console.WriteLine("PASS F09 BindingSource and direct binding, edit isolation, delta publication, disposal");

    // F10 tests use real platform BindingSource; button capability callbacks need no graphical host.
    Console.WriteLine("START F10 Navigator binding and cancellation");
    await RunNavigatorTests();
    Console.WriteLine("START F10 direct navigator");
    await RunDirectNavigatorTests();
    Console.WriteLine("START F15 navigator validation");
    await RunValidationTests();
    Console.WriteLine("START F10.1 multi navigator");
    await RunMultiNavigatorTests();
    Console.WriteLine("START F21.3.3 collection navigator");
    await RunCollectionNavigatorTests();
    Console.WriteLine("START F21.4.4 RAD navigator");
    await RunRadNavigatorTests();
    Console.WriteLine("PASS all shared UI binding and navigator tests");

    static async Task RunRadNavigatorTests()
    {
        var repo = new MemoryRepository();
        await using var master = new ViewModel<Row>(repo);
        await using var detail = new ViewModel<OtherRow>(new OtherRepository());
        using var source = new BindingSource();
        using var detailSource = new BindingSource();
        using var rowsSource = new BindingSource();
        using var rows = new CommittedRowsBinding<Row>(master, rowsSource);
        using var bar = new DataNavigatorBar();
        var nav = bar.Navigator;
        var masterEntry = nav.AddViewModel(master, source, name: "master");
        var detailEntry = nav.AddViewModel(detail, detailSource, name: "detail");
        await master.LoadAsync();
        await detail.LoadAsync();
        Check(nav.SetActiveViewModel(master), "RAD activate master");
        int customCalls = 0, nextCalls = 0, allCalls = 0;
        bar.RegisterCustomAction("Inspect", "Inspect", () => customCalls++);
        nav.ConfigureAfterDispatch((_, _, _) => { allCalls++; return Task.CompletedTask; });
        nav.ConfigureAfterDispatch(NavigationAction.Next, (entry, _, _) =>
        {
            Check(ReferenceEquals(entry, masterEntry), "command callback captures registration");
            nextCalls++;
            return Task.CompletedTask;
        });
        bar.ConfigureButtons([
            new("Next", "Avanti", Keys.F7), new("Previous", "Indietro", Keys.Shift | Keys.F7),
            new("Inspect", "Inspect", Keys.F8), new("Undo", "Annulla", Keys.F9)
        ], compact: true);
        Reject<ArgumentException>(() => bar.ConfigureButtons([new("Next", Shortcut: Keys.F7), new("Inspect", Shortcut: Keys.F7)]));
        var shortcut = new KeyEventArgs(Keys.F7);
        Check(await bar.HandleShortcutAsync(shortcut) && shortcut.Handled && master.Position == 1 &&
            detail.Position == 0 && nextCalls == 1 && allCalls == 1, "one shortcut dispatch and command hook");
        Check(!await bar.HandleShortcutAsync(shortcut) && allCalls == 1, "already handled event not dispatched twice");
        Check(await bar.HandleShortcutAsync(new KeyEventArgs(Keys.Shift | Keys.F7)) && master.Position == 0 &&
            nextCalls == 1 && allCalls == 2, "modified shortcut and scoped callback");
        Check(await bar.HandleShortcutAsync(new KeyEventArgs(Keys.F8)) && customCalls == 1, "custom action");
        nav.MarkEditorPending();
        Check(await bar.HandleShortcutAsync(new KeyEventArgs(Keys.F8)) && customCalls == 1 &&
            !bar.TryInvokeCustomAction("Inspect"), "pending editor prevents custom command");
        await bar.HandleShortcutAsync(new KeyEventArgs(Keys.F9));
        Check(!nav.HasPendingEditor && repo.WriteCalls == 0, "Undo shortcut has no implicit save");
        var displayed = ((System.Collections.IList)rowsSource.DataSource!)[1];
        long revision = rows.Revision;
        Check(rows.TryResolvePosition(displayed, revision, out int position) && position == 1 &&
            !rows.TryResolvePosition(new Row { Id = 2 }, revision, out _), "bound identity, not equivalent detached row");
        Check(nav.SetActiveViewModel(detail) &&
            (await rows.SelectRowAsync(nav, masterEntry, displayed, revision)).Disposition == NavigatorDisposition.Unavailable &&
            (await rows.SelectRowAsync(nav, detailEntry, displayed, revision)).Disposition == NavigatorDisposition.Unavailable,
            "foreign active registration rejected");
        Check(nav.SetActiveViewModel(master) && (await rows.SelectRowAsync(nav, masterEntry, displayed, revision)).Disposition ==
            NavigatorDisposition.Executed && master.Position == 1, "grid/repeater selection routes through active navigator");
        await master.ReloadAsync();
        Check(!rows.TryResolvePosition(displayed, revision, out _) &&
            !rows.TryResolvePosition(displayed, rows.Revision, out _), "stale row and stale revision rejected");
        bar.ConfigureButtons(null);
        Check(!await bar.HandleShortcutAsync(new KeyEventArgs(Keys.F7)), "default layout removes shortcuts");

        using var grid = new DataGridView { AllowUserToAddRows = false, AutoGenerateColumns = false };
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ReadOnly", ReadOnly = true });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Editable" });
        grid.Rows.Add("A", "B"); grid.Rows.Add("C", "D");
        var cell = GridEditorNavigation.FindNextEditableCell(grid, -1, -1);
        Check(cell is not null && cell.RowIndex == 0 && cell.ColumnIndex == 1 &&
            GridEditorNavigation.FindNextEditableCell(grid, 0, 1)?.RowIndex == 1 &&
            GridEditorNavigation.FindNextEditableCell(grid, 1, 1) is null &&
            GridEditorNavigation.FindNextEditableCell(grid, -1, -1, backwards: true)?.RowIndex == 1,
            "bounded editable-cell traversal");
        Console.WriteLine("PASS F21.4.4 navigator layout, shortcuts, command hooks and row helpers");
    }

    static async Task RunCollectionNavigatorTests()
    {
        var repo = new MemoryRepository();
        await using var vm = new ViewModel<Row>(repo);
        await vm.LoadAsync();
        vm.BeginCollectionEdit();
        using var source = new BindingSource();
        using var rows = new CollectionRowsBinding<Row>(vm, source);
        using var nav = new DataNavigator<Row>(vm, rows.EndEdit, rows.Refresh);
        var list = (System.Collections.IList)source.DataSource!;
        Check(rows.TryResolvePosition(list[1], rows.Revision, out var workingPosition) && workingPosition == 1, "working row identity");
        ((Row)list[0]!).Name = "Edited first";
        rows.EndEdit();
        Check(vm.IsDirty && vm.ModelItemsShadow[0].Name == "First" && nav.CanExecute(NavigationAction.Next),
            "F21.3.3 grid edit is staged and allows navigation");
        await nav.SelectPositionAsync(1, rows.Revision);
        Check(vm.Position == 1 && repo.WriteCalls == 0 && vm.ModelItems[0].Name == "Edited first", "selection retains edits");
        await nav.ExecuteWithResultAsync(NavigationAction.Delete);
        Check(vm.Count == 1 && source.Count == 1 && repo.WriteCalls == 0, "delete staged in binding");
        await nav.ExecuteWithResultAsync(NavigationAction.New);
        vm.ModelItem!.Id = 3; vm.ModelItem.Name = "New third"; rows.EndEdit();
        Check(vm.Count == 2 && source.Count == 2 && vm.ModelItemShadow is null && nav.CanExecute(NavigationAction.Save),
            "new working row");
        var result = await nav.ExecuteWithResultAsync(NavigationAction.Save);
        Check(result.Outcome == OperationOutcome.Committed && repo.WriteCalls == 1 && !vm.IsDirty &&
            vm.ModelItemsShadow.Select(x => x.Id).SequenceEqual([1, 3]), "one mixed commit and binding refresh");
        vm.ModelItems[0].Name = "Discard"; rows.EndEdit();
        await nav.ExecuteWithResultAsync(NavigationAction.Undo);
        Check(vm.ModelItems[0].Name == "Edited first" && !vm.IsDirty && repo.WriteCalls == 1, "Undo collection no write");
        vm.EndCollectionEdit();
        Check(source.Count == 0 && !vm.IsCollectionEditing, "working binding detaches rows on mode exit");
        Console.WriteLine("PASS F21.3.3 collection binding and DataNavigator");
    }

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
        Check(blocked.ExecutionResult is { Failed: true, ErrorKind: ExecutionErrorKind.Vetoed } && blocked.Outcome == OperationOutcome.Vetoed && model.Position == 1, "F10 veto preserved");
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
        Check(inserted.ExecutionResult is { Success: true, IsCommitted: true } && inserted.Outcome == OperationOutcome.Committed && model.Count == 3 && !model.IsDirty && store.WriteCalls == before + 1, "F10 commit");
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
        Console.WriteLine("F10: awaiting canceled refresh");
        var canceled = await pending;
#if WINFORMS_NT
        BindingSmokeHost.AssertOwnerThread();
#endif
        Console.WriteLine("F10: canceled refresh completed");
        Check(canceled.ExecutionResult.IsCanceled && canceled.Outcome == OperationOutcome.Canceled && !nav.IsBusy && !enabled[NavigationAction.CancelOperation], "F10 canceled operation");
        store.BlockRead = false;
        model.ModelItem!.Name = "Unknown";
        store.UnknownCommit = true;
        var unknown = await nav.ExecuteWithResultAsync(NavigationAction.Save);
        Check(unknown.ExecutionResult.RequiresReconciliation && unknown.Outcome == OperationOutcome.CommitOutcomeUnknown && nav.RequiresReconciliation &&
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

    static async Task RunValidationTests()
    {
        var store = new MemoryRepository();
        await using var model = new ViewModel<Row>(store);
        using var validation = new ValidationAdapter<Row>(model);
        using var fields = new DirectBindingAdapter<Row>(model);
        using var nav = new DataNavigator<Row>(model, fields.ReadControls, fields.WriteControls);
        nav.AttachValidation(validation);
        string name = "", idText = "", memberError = "", conversionError = "", summary = "", objectError = "";
        validation.BindMember(nameof(Row.Name), error => memberError = error);
        validation.BindMember(nameof(Row.Id), error => conversionError = error);
        validation.BindModel(error => objectError = error);
        validation.BindSummary(error => summary = error);
        fields.Bind(r => r.Name, v => name = v, () => name, (r, v) => r.Name = v, "");
        fields.BindValidated(validation, nameof(Row.Id), r => r.Id, v => idText = v.ToString(),
            () => int.Parse(idText), (r, v) => r.Id = v, errorMessage: "Enter an integer.");
        await model.LoadAsync();
        name = ""; idText = "bad";
        nav.MarkEditorPending();
        var failed = await nav.ExecuteWithResultAsync(NavigationAction.Save);
        Check(failed.Error is FormatException && conversionError == "Enter an integer." &&
            summary.Contains(conversionError) && nav.HasErrors && nav.HasPendingEditor &&
            model.ModelItem!.Name == "First" && store.WriteCalls == 0, "F15 conversion before any assignment");
        Check(!nav.CanExecute(NavigationAction.Next) && nav.CanExecute(NavigationAction.Undo), "F15 pending guards");
        idText = "1";
        var invalid = await nav.ExecuteWithResultAsync(NavigationAction.Save);
        Check(invalid.Disposition == NavigatorDisposition.Unavailable && !validation.HasConversionErrors &&
            conversionError == "" && memberError != "" && objectError == "" &&
            model.HasErrors && store.WriteCalls == 0, "F15 corrected conversion and member validation");
        name = "ObjectError";
        nav.MarkEditorPending();
        nav.FlushEditors();
        Check(memberError == "" && objectError == "Object rule." && summary.Contains(objectError) &&
            validation.HasErrors, "F15 separate object and member errors");
        name = "Updated";
        nav.MarkEditorPending();
        Check((await nav.ExecuteWithResultAsync(NavigationAction.Save)).Outcome == OperationOutcome.Committed &&
            summary == "" && !nav.HasErrors && store.WriteCalls == 1, "F15 valid retry and commit");
        idText = "bad";
        nav.MarkEditorPending();
        await nav.ExecuteWithResultAsync(NavigationAction.Save);
        Check((await nav.ExecuteWithResultAsync(NavigationAction.Undo)).Disposition == NavigatorDisposition.EditorDiscarded &&
            idText == "1" && !validation.HasErrors && summary == "", "F15 clean buffer undo clears conversion");
        validation.BindSummary(_ => throw new InvalidOperationException("display failure"));
        name = ""; nav.MarkEditorPending();
        nav.FlushEditors();
        Check(memberError != "" && validation.LastObserverError is InvalidOperationException, "F15 display isolation");
        await nav.ExecuteWithResultAsync(NavigationAction.Undo);
        Check(memberError == "" && objectError == "", "F15 dirty undo clears member validation");

        // Standard BindingSource pathway: native/custom validation reports conversion explicitly.
        await using var other = new ViewModel<Row>(new MemoryRepository());
        using var source = new BindingSource();
        using var multiValidation = new ValidationAdapter<Row>(other);
        using var multi = new DataNavigator();
        var entry = multi.AddValidatedViewModel(other, source, multiValidation, name: "validated");
        await other.LoadAsync();
        Check(multi.SetActiveViewModel(other) && multi.ActiveDataNavigatorViewModel == entry, "F15 validated registration");
        multiValidation.SetConversionError(nameof(Row.Id), "Enter an integer.");
        Check(multi.HasErrors && multi.HasPendingEditor && !multi.ClearActiveViewModel(), "F15 active conversion guard");
        Check((await multi.ExecuteWithResultAsync(NavigationAction.Save)).Error is FormatException,
            "F15 binding source conversion blocks save");
        await multi.ExecuteWithResultAsync(NavigationAction.Undo);
        Check(!multi.HasErrors && !multi.HasPendingEditor && multi.ClearActiveViewModel(), "F15 source undo and switch");
        multi.Dispose();
        Check(!other.IsDisposed && source.DataSource is null, "F15 borrowed resources preserved");
        nav.Dispose();
        validation.Dispose();
        Check(memberError == "" && summary == "", "F15 disposal clears display");
        Console.WriteLine("PASS F15 member/model/conversion validation and navigator guards");
    }

    static async Task RunMultiNavigatorTests()
    {
        var store = new MemoryRepository();
        await using var master = new ViewModel<Row>(store);
        await using var detail = new ViewModel<OtherRow>(new OtherRepository());
        using var source = new BindingSource();
        using var otherSource = new BindingSource();
        using var nav = new DataNavigator();
        var masterEntry = nav.AddViewModel(master, source, "Master");
        var detailEntry = nav.AddViewModel(detail, otherSource, "Detail");
        Check(nav.ViewModels.Count == 2 && nav.ViewModels["MASTER"] == masterEntry &&
            nav.ActiveViewModel is null && !nav.CanExecute(NavigationAction.New), "F10.1 registration and inactive state");
        Reject<ArgumentException>(() => nav.AddViewModel(master, otherSource, name: "duplicate"));
        await using var third = new ViewModel<Row>(new MemoryRepository());
        Reject<ArgumentException>(() => nav.AddViewModel(third, source, name: "third"));
        await master.LoadAsync();
        await detail.LoadAsync();
        int activeChanges = 0, stateChanges = 0;
        bool next = false;
        nav.ActiveViewModelChanged += (_, _) => activeChanges++;
        nav.StateChanged += (_, _) => stateChanges++;
        using var state = nav.BindState(NavigationAction.Next, enabled => next = enabled);
        Check(nav.SetActiveViewModel(master) && nav.ActiveViewModelIs(master) && next &&
            nav.ActiveViewModelKey == "master" && nav.ActiveDataNavigatorViewModel == masterEntry, "F10.1 activation identity");
        await nav.ExecuteWithResultAsync(NavigationAction.Next);
        Check(master.Position == 1 && detail.Position == 0 && !next, "F10.1 dispatch master only");
        Check(nav.SetActiveViewModel("DETAIL") && nav.ActiveViewModelIs(detail) && nav.Count == 1 &&
            nav.ActiveDataNavigatorViewModel == detailEntry && !next && activeChanges == 2, "F10.1 heterogeneous switch");
        var before = stateChanges;
        master.MoveFirst();
        Check(stateChanges == before && nav.Position == 0, "F10.1 inactive notifications ignored");
        var stale = await nav.SelectPositionAsync(masterEntry, 0, master.RowsRevision);
        Check(stale.Disposition == NavigatorDisposition.Unavailable, "F10.1 foreign grid event rejected");
        await nav.ExecuteWithResultAsync(NavigationAction.New);
        Check(detail.AddNewState && detail.ModelItem!.Id == 0 && !master.AddNewState &&
            !nav.SetActiveViewModel(master) && !nav.RemoveViewModel("detail"), "F10.1 dirty switch blocked");
        await nav.ExecuteWithResultAsync(NavigationAction.Undo);
        Check(!nav.MarkEditorPending(masterEntry) && !nav.HasPendingEditor, "F10.1 inactive editor ignored");
        Check(nav.MarkEditorPending(detailEntry), "F10.1 active editor pending");
        Check(nav.HasPendingEditor && !nav.SetActiveViewModel(master), "F10.1 pending editor switch blocked");
        await nav.ExecuteWithResultAsync(NavigationAction.Undo);
        Check(nav.SetActiveViewModel(master) && next, "F10.1 switch after undo");
        store.BlockRead = true;
        var reload = nav.ExecuteWithResultAsync(NavigationAction.Refresh);
        Check(nav.IsBusy && nav.CanExecute(NavigationAction.CancelOperation), "F10.1 running state");
        Check(!nav.SetActiveViewModel(detail), "F10.1 busy switch blocked");
        Check((await nav.ExecuteWithResultAsync(NavigationAction.CancelOperation)).Disposition ==
            NavigatorDisposition.CancellationRequested && (await reload).Outcome == OperationOutcome.Canceled, "F10.1 cancellation routing");
#if WINFORMS_NT
        BindingSmokeHost.AssertOwnerThread();
#endif
        store.BlockRead = false;
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        nav.ConfigureAfterDispatch((entry, result, ct) =>
            ReferenceEquals(entry, masterEntry) ? gate.Task : Task.CompletedTask);
        var waiting = nav.ExecuteWithResultAsync(NavigationAction.Next);
        Check(!waiting.IsCompleted && nav.IsBusy && !nav.SetActiveViewModel(detail) &&
            !nav.CanExecute(NavigationAction.New), "F19.2.5 awaited follow-up blocks commands and switching");
        gate.SetResult();
        Check((await waiting).Outcome == OperationOutcome.Succeeded && !nav.IsBusy, "F19.2.5 follow-up completion");
#if WINFORMS_NT
        BindingSmokeHost.AssertOwnerThread();
#endif
        nav.ConfigureAfterDispatch((_, _, _) => Task.FromException(new InvalidOperationException("Refresh failed")));
        var observed = await nav.ExecuteWithResultAsync(NavigationAction.Previous);
        Check(observed.Outcome == OperationOutcome.Succeeded && nav.LastObserverError is InvalidOperationException,
            "F19.2.5 follow-up failure preserves primary outcome");
        nav.ConfigureAfterDispatch(null);
        Check(nav.SetActiveViewModel(detail) && nav.RemoveViewModel("master") && source.DataSource is null &&
            !master.IsDisposed && nav.ViewModels.Count == 1, "F10.1 remove preserves VM ownership");
        Check(nav.ClearActiveViewModel() && nav.ActiveViewModel is null && !next, "F10.1 clear");
        await third.LoadAsync();
        var directEntry = nav.AddViewModel(third, () => { }, () => { }, name: "direct");
        Check(nav.SetActiveViewModel(third) && nav.ActiveDataNavigatorViewModel == directEntry &&
            directEntry.BindingSource is null && nav.CanExecute(NavigationAction.Next), "F10.1 direct controller registration");
        nav.Dispose();
        Check(otherSource.DataSource is null && !detail.IsDisposed && nav.ViewModels.Count == 0,
            "F10.1 disposal detaches all bindings");
        Console.WriteLine("PASS F10.1 heterogeneous DataNavigator registration, switching, guards and ownership");
    }
}

[Table("OtherRows")]
public sealed class OtherRow
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Id { get; set; }
    public string Description { get; set; } = "";
}

sealed class OtherRepository : IPasseroRepository<OtherRow>
{
    public Task<IReadOnlyList<OtherRow>> QueryAsync(QuerySpec query, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<OtherRow>>([new() { Id = 1 }]);
    public Task ApplyAsync(IReadOnlyList<Change<OtherRow>> changes, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
}

[Table("Rows")]
public sealed class Row : IValidatableObject
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Id { get; set; }
    [Required]
    public string Name { get; set; } = "";
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Name == "ObjectError") yield return new ValidationResult("Object rule.");
    }
}

sealed class MemoryRepository : ICollectionChangeRepository<Row>, ISqlQueryRepository<Row>, IRepositoryAuthorization
{
    private readonly List<Row> data = [new() { Id = 1, Name = "First" }, new() { Id = 2, Name = "Second" }];
    public bool Fail { get; set; }
    public bool BlockRead { get; set; }
    public TaskCompletionSource? LookupGate { get; set; }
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
        if (LookupGate is { } pending) await pending.Task;
        return data.Where(row => query.Filters is null || query.Filters.All(f =>
            f.Property == nameof(Row.Id) ? Equals(row.Id, f.Value) : Equals(row.Name, f.Value)))
            .Take(query.Limit).Select(Copy).ToArray();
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



sealed class TestFieldPolicy : IFieldPresentationPolicy
{
    public FieldPresentation NameState { get; set; } = FieldPresentation.Editable;
    public bool Fault { get; set; }
    public FieldPresentation GetPresentation(FieldPresentationContext context)
        => Fault ? throw new InvalidOperationException("Policy failed")
            : context.Member == nameof(Row.Name) ? NameState : FieldPresentation.Editable;
}
