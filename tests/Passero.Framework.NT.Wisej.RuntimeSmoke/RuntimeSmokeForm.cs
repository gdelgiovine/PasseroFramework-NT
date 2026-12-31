using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Wisej.Web;
#if F17_RDL
using Passero.Framework.NT.Reports;
using System.Text;
#endif

namespace Passero.Framework.NT.Wisej.RuntimeSmoke
{
    public partial class RuntimeSmokeForm : Form
    {
        private readonly bool _capture;
        private bool _running;

        public RuntimeSmokeForm()
        {
            InitializeComponent();
        }

        public RuntimeSmokeForm(bool capture) : this()
        {
            _capture = capture;
            Editor.Visible = false;
            Grid.Visible = false;
            _idLabel.Visible = capture;
            _descriptionLabel.Visible = capture;
            if (capture)
            {
                Width = 1180;
                StartPosition = FormStartPosition.Manual;
                Location = new System.Drawing.Point(30, 145);
                _actions.Dock = DockStyle.Bottom;
            }
            FormClosing += (_, e) => { if (_running) e.Cancel = true; };
        }

        private async void RunClick(object? sender, EventArgs e)
        {
            if (_running) return;
            _running = true; _run.Enabled = false;
            _status.Text = "Running F17";
            try
            {
                var engine = Environment.GetEnvironmentVariable("PASSERO_SMOKE_ORM") == "EF"
                    ? OrmEngine.EntityFrameworkCore : OrmEngine.Dapper;
                await ExerciseAsync(this, engine, _capture ? _status : null);
                _status.Text = "PASS F17 " + engine;
                Console.WriteLine(_status.Text);
            }
            catch (Exception ex)
            {
                _status.Text = "FAIL F17";
                Console.Error.WriteLine(ex);
            }
            finally
            {
                _running = false;
                _run.Enabled = true;
                if (_capture) global::Wisej.Web.Application.Update(this);
            }
        }

        private static async Task ExerciseAsync(RuntimeSmokeForm form, OrmEngine engine, Label? captureStatus)
        {
            var capture = captureStatus is not null;
            var expectedRows = capture ? 3 : 1;
            async Task CaptureAsync(string stage, CancellationToken ct, Form? popup = null)
            {
                if (captureStatus is null) return;
                captureStatus.Text = stage;
                // The async continuation needs an explicit Wisej WebSocket push.
                if (popup is not null) global::Wisej.Web.Application.Update(popup);
                global::Wisej.Web.Application.Update(form);
                // Give browser time to see the actual rendered controls before continuing.
                await Task.Delay(TimeSpan.FromSeconds(8), ct);
            }
            var db = Path.Combine(Path.GetTempPath(), $"passero-f17-{Guid.NewGuid():N}.db");
            var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={db};Pooling=False");
            try
            {
                await using (var context = new PasseroDbContext<Item>(EfRepositoryFactory.CreateOptions<Item>(options)))
                {
                    await context.Database.EnsureCreatedAsync();
                    context.Set<Item>().AddRange(
                        new Item { Id = 1, TenantId = 7, Description = "F17 initial", Price = 2m, Qty = 4 },
                        new Item { Id = 2, TenantId = 9, Description = "F17 hidden", Price = 3m, Qty = 1 });
                    if (capture)
                        context.Set<Item>().AddRange(
                            new Item { Id = 3, TenantId = 7, Description = "Demo item B", Price = 12.50m, Qty = 2 },
                            new Item { Id = 4, TenantId = 7, Description = "Demo item C", Price = 7.25m, Qty = 5 });
                    await context.SaveChangesAsync();
                }
                // Test principal generated solely on the server. Every browser gets a fresh scope and DB.
                var principal = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString("N")), new Claim("tenant", "7")], "fixture"));
                Reject(() => WisejEditSession.OpenAuthenticated(new ClaimsPrincipal(new ClaimsIdentity()), new ScopePolicy(),
                    authorization => Factory(engine, options with { Authorization = authorization })));
                Reject(() => WisejEditSession.OpenAuthenticated(principal, new ScopePolicy(), _ => Factory(engine, options)));
                await using var window = WisejEditSession.OpenAuthenticated(principal, new ScopePolicy(),
                    authorization => Factory(engine, options with { Authorization = authorization }), tenantClaimType: "tenant");
                var vm = window.Session.CreateViewModel<Item>();
                var idBox = form.IdBox;
                var description = form.DescriptionBox;
                var error = form.ErrorLabel;
                var editor = form.Editor;
                error.Text = "";
                editor.Visible = true;
                var rowSource = window.Own(new BindingSource());
                var rows = window.Own(new CommittedRowsBinding<Item>(vm, rowSource));
                var grid = form.Grid;
                grid.DataSource = rowSource;
                grid.Visible = true;
                var validation = window.Own(new ValidationAdapter<Item>(vm));
                validation.BindSummary(message => error.Text = message);
                var fields = window.Own(new DirectBindingAdapter<Item>(vm));
                fields.BindValidated(validation, nameof(Item.Id), i => i.Id, v => idBox.Text = v.ToString(),
                    () => int.Parse(idBox.Text), (i, v) => i.Id = v, errorMessage: "Enter an integer.");
                fields.Bind(i => i.Description, v => description.Text = v,
                    () => description.Text, (i, v) => i.Description = v, "");
                var toolbar = window.Own(new DataNavigatorBar<Item>(vm, fields.ReadControls, fields.WriteControls) { Dock = DockStyle.Top });
                toolbar.Navigator.AttachValidation(validation);
                form.Controls.Add(toolbar);
                if (capture)
                {
                    // Diagnostic host layout only. The actual controls and their implementation are unchanged.
                    toolbar.Dock = DockStyle.None; toolbar.SetBounds(12, 12, 1140, 84);
                    editor.Dock = DockStyle.None; editor.SetBounds(12, 106, 1140, 56);
                    grid.Dock = DockStyle.None; grid.SetBounds(12, 170, 1140, 390);
                }
                var nav = toolbar.Navigator;
                int hostFind = 0, hostPrint = 0, hostClose = 0;
                toolbar.ConfigureHostActions(() => hostFind++, () => hostPrint++, () => hostClose++);
                var layout = toolbar.Controls[0].Controls;
                var order = layout.Cast<Control>().Select(c => c.Name).ToArray();
                Require(order.SequenceEqual(new[] { "NavigatorFirst", "NavigatorPrevious", "NavigatorRecordStatus",
                    "NavigatorNext", "NavigatorLast", "NavigatorRefresh", "NavigatorNew", "NavigatorDelete",
                    "NavigatorFind", "NavigatorPrint", "NavigatorUndo", "NavigatorSave", "NavigatorClose",
                    "NavigatorEdit", "NavigatorCancelOperation", "NavigatorReconcile" }), "Dev toolbar order and NT recovery");
                await window.RunAsync(async ct =>
                {
                    await vm.LoadAsync(ct: ct);
                    Require(vm.Count == expectedRows && vm.ModelItem!.Id == 1 && rowSource.Count == expectedRows && description.Text == "F17 initial", "row scope and committed binding");
                    Require(!nav.CanExecute(NavigationAction.Delete), "deny delete");
                    Require(toolbar.TryInvokeHostAction(NavigatorHostAction.Find) && hostFind == 1 &&
                        toolbar.TryInvokeHostAction(NavigatorHostAction.Print) && hostPrint == 1 &&
                        toolbar.TryInvokeHostAction(NavigatorHostAction.Close) && hostClose == 1, "host actions route on clean state");
                    using (var multi = new DataNavigatorBar())
                    {
                        multi.ConfigureHostActions(find: () => hostFind++);
                        Require(!multi.TryInvokeHostAction(NavigatorHostAction.Find) && hostFind == 1, "no active multi-VM host action");
                    }

                    await CaptureAsync("Capture 01 - loaded", ct);
                    if (capture)
                    {
                        await nav.ExecuteWithResultAsync(NavigationAction.Next, ct);
                        Require(vm.ModelItem!.Id == 3, "next row");
                        await CaptureAsync("Capture 02 - next record", ct);
                        await nav.ExecuteWithResultAsync(NavigationAction.First, ct);
                        Require(vm.ModelItem!.Id == 1, "first row");
                    }
                    idBox.Text = "bad"; description.Text = "F17 saved"; nav.MarkEditorPending();
                    Require(!toolbar.TryInvokeHostAction(NavigatorHostAction.Find) &&
                        !toolbar.TryInvokeHostAction(NavigatorHostAction.Print) &&
                        !toolbar.TryInvokeHostAction(NavigatorHostAction.Close) &&
                        hostFind == 1 && hostPrint == 1 && hostClose == 1, "pending editor blocks host actions");

                    await CaptureAsync("Capture 03 - pending edit", ct);
                    var invalid = await nav.ExecuteWithResultAsync(NavigationAction.Save, ct);
                    Require(invalid.Error is FormatException && validation.HasConversionErrors && error.Text.Length > 0 &&
                        vm.ModelItem!.Description == "F17 initial", "native editor conversion");
                    await CaptureAsync("Capture 04 - validation error", ct);
                    idBox.Text = "1";
                    var saved = await nav.ExecuteWithResultAsync(NavigationAction.Save, ct);
                    Require(saved.Outcome == OperationOutcome.Committed && !validation.HasErrors && rowSource.Count == expectedRows &&
                        vm.ModelItem!.Description == "F17 saved", "corrected save");
                    await CaptureAsync("Capture 05 - saved", ct);
                    var query = QbeQuery<Item>.ForEntity(fields:
                        capture ? [QbeField<Item>.Create(nameof(Item.Description), i => i.Description),
                            QbeField<Item>.Create(nameof(Item.Id), i => i.Id), QbeField<Item>.Create(nameof(Item.Price), i => i.Price),
                            QbeField<Item>.Create(nameof(Item.Qty), i => i.Qty)] : [QbeField<Item>.Create(nameof(Item.Description), i => i.Description)]);
                    var qbe = new QbeSession<Item>(query, vm.Repository, vm, nav.FlushEditors, () => !nav.HasPendingEditor);
                    using (var dialog = new QBEForm<Item>(qbe))
                    {
                        Require(dialog.QueryGrid.Columns.Count == 2 &&
                            dialog.QueryGrid.Columns[0].HeaderText == "Column" &&
                            dialog.QueryGrid.Columns[1].HeaderText == "Value/Condition", "legacy QBE grid layout");
                        dialog.SetCondition(nameof(Item.Description), "F17*");
                        if (capture) dialog.Show();
                        await CaptureAsync("Capture 06 - QBE criteria", ct, dialog);
                        await dialog.SearchAsync(ct);
                        Require(dialog.Results.Count == 1 && dialog.Results[0].Id == 1, "legacy condition and authorized preview");
                        var csv = System.Text.Encoding.UTF8.GetString(dialog.ExportResults(QbeExportFormat.CSV));
                        Require(csv.Contains("F17 saved") && !csv.Contains("F17 hidden"), "export authorized preview");
                        var workbook = dialog.ExportResults(QbeExportFormat.Excel);
                        Require(workbook.Length > 100 && workbook.AsSpan().StartsWith("PK"u8), "XLSX preview export");
                        dialog.SetFilter(nameof(Item.Description), FilterOperator.StartsWith, "F17");
                        var preset = dialog.SaveGridRules();
                        dialog.ClearFilters();
                        dialog.LoadGridRules(preset);
                        await dialog.SearchAsync(ct);
                        Require(dialog.Results.Count == 1 && dialog.Results[0].Id == 1, "QBE scoped preview");
                        await CaptureAsync("Capture 07 - QBE results", ct, dialog);
                        if (capture)
                        {
                            dialog.UseQueryBuilder = true;
                            await CaptureAsync("Capture 08 - QBE builder", ct, dialog);
                            Require(SelectExportTab(dialog), "QBE Export tab");
                            await CaptureAsync("Capture 09 - QBE export", ct, dialog);
                            dialog.UseQueryBuilder = false;
                        }
                        var outcome = await dialog.ApplyAsync(ct);
                        Require(outcome == OperationOutcome.Succeeded && vm.Count == 1, "QBE scoped apply");
                    }
                    using (var picker = new QBEForm<Item>(qbe, QbeResultMode.SingleRowItem))
                    {
                        picker.SetCondition(nameof(Item.Description), "F17*");
                        await picker.SearchAsync(ct);
                        picker.ResultGrid.ClearSelection();
                        picker.ResultGrid.Rows[0].Selected = true;
                        var picked = await picker.CompleteResultAsync(ct);
                        Require(picked.Success && picker.AcceptedResult!.Rows.Single().Id == 1 &&
                            picker.AcceptedSelection!.Count == 1 && !picker.ResultGrid.MultiSelect, "QBE single item result");
                    }
                    using (var picker = new QBEForm<Item>(qbe, QbeResultMode.AllRowsItems))
                    {
                        picker.SetCondition(nameof(Item.Description), "F17*");
                        await picker.SearchAsync(ct);
                        picker.ResultGrid.ClearSelection();
                        var picked = await picker.CompleteResultAsync(ct);
                        Require(picked.Success && picker.AcceptedResult!.Rows.Count == 1, "QBE all items ignores selection");
                    }
    #if F17_RDL
                    var template = Environment.GetEnvironmentVariable("PASSERO_SMOKE_RDLC")
                        ?? throw new InvalidOperationException("Set PASSERO_SMOKE_RDLC.");
                    var renderer = new SsrsReportRenderer();
                    var reportSession = new QbeSession<Item>(query, vm.Repository);
                    var outputPolicy = new OutputPolicyProbe();
                    var report = new QbeReport<Item>("F17", "Runtime smoke", template, "Items", reportSession, renderer,
                        secondary: null, parameters: new Dictionary<string, IReadOnlyList<string>> { ["Title"] = new[] { "F17 smoke" } }, outputPolicy: outputPolicy);
                    var presenter = new PreviewProbe();
                    using var reportForm = new QBEReport<Item>(report, presenter);
                    var reportTabs = reportForm.Controls.OfType<SplitContainer>().Single().Panel2.Controls.OfType<TabControl>().Single();
                    Require(reportTabs.TabPages.Cast<TabPage>().Select(t => t.Text)
                        .SequenceEqual(new[] { "Query Criteria", "Query Builder", "Sort", "Export" }), "report criteria/sort/export tabs");
                    Require(reportTabs.TabPages[2].Controls.Cast<Control>().Any(c => c.Name == "ReportSortActions") &&
                        reportTabs.TabPages[3].Controls.Cast<Control>().Any(c => c.Name == "ReportExportActions"), "report-specific tab content");

                    reportForm.SetFilter(nameof(Item.Description), FilterOperator.StartsWith, "F17");
                    var html = await reportForm.RenderAsync(renderer.Formats.Single(f => f.Name == "HTML5"), ct: ct);
                    var content = Encoding.UTF8.GetString(html.Bytes);
                    Require(content.Contains("F17 saved") && !content.Contains("F17 hidden"), "scoped report HTML");
                    var pdf = await reportForm.RenderAsync(QbeReportFormat.Pdf, ct: ct);
                    Require(pdf.Bytes.AsSpan().StartsWith("%PDF-"u8) && presenter.Count == 2, "native PDF preview");
                    outputPolicy.Allowed = false;
                    reportForm.RefreshOutputOptions();
                    Require(reportForm.LastOutput is null, "revoked output clears report cache");
                    try { await reportForm.RenderAsync(QbeReportFormat.Pdf, true, ct); throw new InvalidOperationException("Denied export accepted."); }
                    catch (PasseroAuthorizationException) { }
                    try { await reportForm.PreviewAsync(ct); throw new InvalidOperationException("Denied preview accepted."); }
                    catch (PasseroAuthorizationException) { }
                    Reject(() => reportForm.ExportResults(QbeExportFormat.CSV));
                    using var manager = new QBEReportManager { DefaultReport = "Restricted" };
                    int created = 0;
                    manager.Register<Item>("Restricted", () => { created++; return new QBEReport<Item>(report, presenter); }, () => outputPolicy.Allowed);
                    Require(manager.AvailableReports.Count == 0, "denied catalog hidden");
                    Reject(manager.OpenDefault);
                    outputPolicy.Allowed = true;
                    manager.RefreshReports();
                    Require(manager.AvailableReports.SequenceEqual(new[] { "Restricted" }), "catalog permission refreshed");
                    outputPolicy.Allowed = false;
                    Reject(manager.OpenSelected);
                    Require(created == 0, "catalog rechecks before factory");
                    Console.WriteLine("PASS F21.4.7 report output and catalog authorization");
    #endif
                });
                grid.DataSource = null;
                await window.DisposeAsync();
                Require(vm.IsDisposed && window.IsClosing, "window teardown");
                await using var second = WisejEditSession.OpenAuthenticated(principal, new ScopePolicy(),
                    authorization => Factory(engine, options with { Authorization = authorization }), tenantClaimType: "tenant");
                Require(second.Session.Context.SessionId != window.Session.Context.SessionId, "fresh edit scope");
                var pending = second.RunAsync(ct => Task.Delay(Timeout.Infinite, ct));
                await second.DisposeAsync();
                try { await pending; throw new InvalidOperationException("F17 missing close cancellation"); }
                catch (OperationCanceledException) { }
            }
            finally
            {
                form.Grid.DataSource = null;
                form.Grid.Visible = false;
                form.Editor.Visible = false;
                File.Delete(db);
            }
        }

        private static bool SelectExportTab(Control root)
        {
            if (root is TabControl tabs)
                for (int i = 0; i < tabs.TabPages.Count; i++)
                    if (tabs.TabPages[i].Text == "Export") { tabs.SelectedIndex = i; return true; }
            foreach (Control child in root.Controls)
                if (SelectExportTab(child)) return true;
            return false;
        }

        private static IRepositoryFactory Factory(OrmEngine engine, DatabaseOptions options)
            => engine == OrmEngine.Dapper ? new DapperRepositoryFactory(options) : new EfRepositoryFactory(options);
        private static void Reject(Action action)
        {
            try { action(); } catch (PasseroAuthorizationException) { return; }
            throw new InvalidOperationException("F17 untrusted identity or factory accepted.");
        }
        private static void Require(bool value, string what)
        { if (!value) throw new InvalidOperationException("F17 " + what); }

    #if F17_RDL
        private sealed class OutputPolicyProbe : IReportOutputPolicy
        {
            public bool Allowed { get; set; } = true;
            public bool IsAllowed(ReportOutputAccess request) => Allowed;
        }

        private sealed class PreviewProbe : IQbeReportPresenter
        {
            public int Count { get; private set; }
            public Task PresentAsync(QbeReportOutput output, bool export, CancellationToken ct)
            {
                ct.ThrowIfCancellationRequested();
                using var preview = new WisejReportPresenter().CreatePreview(output);
                Require(!export && preview.Controls.Count == 1 &&
                    (output.Request.Format == QbeReportFormat.Pdf ? preview.Controls[0] is PdfViewer : preview.Controls[0] is HtmlPanel),
                    "native Wisej preview control");
                preview.Show();
                preview.Close();
                Count++;
                return Task.CompletedTask;
            }
        }
    #endif
    }
}
