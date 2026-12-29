using System.Collections.Specialized;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Wisej.Core;
using Wisej.Web;
#if F17_RDL
using Passero.Framework.NT.Reports;
using System.Text;
#endif

namespace Passero.Framework.NT.Wisej.RuntimeSmoke;

// This is a loopback-only automated test fixture, NOT an authentication example or production host.
public static class Host
{
    public static void Main(string[] args)
    {
#if F17_RDL
        // ReportViewerCore-NT uses Windows Uniscribe by default; opt into its
        // managed text/PDF backend before creating any reports on other OSes.
        if (!OperatingSystem.IsWindows())
            AppContext.SetSwitch("ReportViewerCore.NT.ManagedTextLayout", true);
#endif
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, WebRootPath = "./" });
        var app = builder.Build();
        app.Urls.Clear();
        app.Urls.Add("http://127.0.0.1:5187");
        app.UseWisej();
        app.UseFileServer();
        app.Run();
    }
}

public static class AppEntry
{
    public static void Main(NameValueCollection args)
    {
        bool capture = Environment.GetEnvironmentVariable("PASSERO_SMOKE_CAPTURE") == "1";
        var form = new Form { Text = "F17 Wisej runtime", Width = capture ? 1180 : 900, Height = 680 };
        if (capture)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new System.Drawing.Point(30, 145);
        }
        var actions = new FlowLayoutPanel { Dock = capture ? DockStyle.Bottom : DockStyle.Top, Height = 56 };
        var run = new Button { Text = "Run F17", AutoSize = true };
        var status = new Label { Text = "Ready F17", AutoSize = true };
        actions.Controls.Add(run);
        actions.Controls.Add(status);
        form.Controls.Add(actions);
        bool running = false;
        form.FormClosing += (_, e) => { if (running) e.Cancel = true; };
        run.Click += async (_, _) =>
        {
            if (running) return;
            running = true; run.Enabled = false;
            status.Text = "Running F17";
            try
            {
                var engine = Environment.GetEnvironmentVariable("PASSERO_SMOKE_ORM") == "EF"
                    ? OrmEngine.EntityFrameworkCore : OrmEngine.Dapper;
                await ExerciseAsync(form, engine, capture ? status : null);
                status.Text = "PASS F17 " + engine;
                Console.WriteLine(status.Text);
            }
            catch (Exception ex)
            {
                status.Text = "FAIL F17";
                Console.Error.WriteLine(ex);
            }
            finally
            {
                running = false;
                run.Enabled = true;
                // The capture pauses resume outside the original request. Publish
                // the terminal result only after ExerciseAsync (including teardown).
                if (capture)
                    global::Wisej.Web.Application.Update(form);
            }
        };
        form.Show();
    }

    private static async Task ExerciseAsync(Form form, OrmEngine engine, Label? captureStatus)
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
            var idBox = new TextBox { Width = 120 };
            var description = new TextBox { Width = 260 };
            var error = new Label { AutoSize = true };
            var editor = window.Own(new FlowLayoutPanel { Dock = DockStyle.Top, Height = 64 });
            if (capture) editor.Controls.Add(new Label { Text = "ID", AutoSize = true });
            editor.Controls.Add(idBox);
            if (capture) editor.Controls.Add(new Label { Text = "Description", AutoSize = true });
            editor.Controls.Add(description); editor.Controls.Add(error);
            form.Controls.Add(editor);
            var rowSource = window.Own(new BindingSource());
            var rows = window.Own(new CommittedRowsBinding<Item>(vm, rowSource));
            var grid = window.Own(new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = true });
            grid.DataSource = rowSource;
            form.Controls.Add(grid);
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
#if F17_RDL
                var template = Environment.GetEnvironmentVariable("PASSERO_SMOKE_RDLC")
                    ?? throw new InvalidOperationException("Set PASSERO_SMOKE_RDLC.");
                var renderer = new SsrsReportRenderer();
                var reportSession = new QbeSession<Item>(query, vm.Repository);
                var report = new QbeReport<Item>("F17", "Runtime smoke", template, "Items", reportSession, renderer,
                    parameters: new Dictionary<string, IReadOnlyList<string>> { ["Title"] = new[] { "F17 smoke" } });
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
#endif
            });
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
        finally { File.Delete(db); }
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

[Table("F17_ITEMS")]
public sealed class Item
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None)] public int Id { get; set; }
    public int TenantId { get; set; }
    [Required] public string Description { get; set; } = "";
    public decimal Price { get; set; }
    public int Qty { get; set; }
    [NotMapped] public decimal Total => Price * Qty;
}

internal sealed class ScopePolicy : IDataAuthorizationPolicy
{
    public DataGrant? GetGrant(PasseroSessionContext identity, Type model, DataOperation operation)
        => identity.TenantId == "7" && model == typeof(Item) && operation is DataOperation.Read or DataOperation.Update
            ? new(false, [new RowScope(nameof(Item.TenantId), 7)]) : null;
}
