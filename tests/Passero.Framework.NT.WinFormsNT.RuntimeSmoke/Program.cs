using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Diagnostics;
using System.Drawing;
using System.Security.Claims;
using System.Windows.Forms;
using System.Windows.Forms.Platform.Headless;
using Microsoft.EntityFrameworkCore;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
#if F18_RDL
using Passero.Framework.NT.Reports.WinFormsNT;
using System.Text;
#endif

namespace Passero.Framework.NT.WinFormsNT.RuntimeSmoke;

// A test-only desktop host using actual WinForms-NT controls and its message pump.
internal static class Program
{
    private static bool Recording => Environment.GetEnvironmentVariable("F18_RECORD_VIDEO") == "1";

    private static async Task StageAsync(Form form, string label, CancellationToken ct)
    {
        if (!Recording) return;
        form.Text = "F18 WinForms-NT — " + label;
        Console.WriteLine("CAPTURE " + label);
        await Task.Delay(TimeSpan.FromSeconds(1), ct);
        var directory = Environment.GetEnvironmentVariable("F18_CAPTURE_DIR");
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
            var file = Path.Combine(directory, string.Concat(label.Select(c => char.IsLetterOrDigit(c) ? c : '_')) + ".png");
            var start = new ProcessStartInfo("ffmpeg") { UseShellExecute = false };
            foreach (var argument in new[] { "-hide_banner", "-loglevel", "error", "-y", "-f", "x11grab",
                "-video_size", "1280x800", "-i", Environment.GetEnvironmentVariable("DISPLAY") ?? throw new InvalidOperationException("DISPLAY missing."),
                "-frames:v", "1", "-threads", "1", file }) start.ArgumentList.Add(argument);
            using var screenshot = Process.Start(start) ?? throw new InvalidOperationException("Unable to start screenshot capture.");
            await screenshot.WaitForExitAsync(ct);
            if (screenshot.ExitCode != 0 || !File.Exists(file) || new FileInfo(file).Length == 0)
                throw new InvalidOperationException("Screenshot capture failed: " + label);
        }
        await Task.Delay(TimeSpan.FromSeconds(1), ct);
    }

    [STAThread]
    public static void Main(string[] args)
    {
        var engine = Environment.GetEnvironmentVariable("PASSERO_SMOKE_ORM") == "EF"
            ? OrmEngine.EntityFrameworkCore : OrmEngine.Dapper;
#if F18_RDL
        if (!OperatingSystem.IsWindows())
            AppContext.SetSwitch("ReportViewerCore.NT.ManagedTextLayout", true);
#endif
        if (!Recording) Application.SetPlatform(new HeadlessPlatform(new Size(1200, 800)));
        using var form = new RuntimeSmokeForm();
        form.Editor.Visible = false;
        form.Grid.Visible = false;
        form.Show();
        var previous = SynchronizationContext.Current;
        // The fixture pumps continuations on the same thread that owns the controls.
        // Do not depend on the headless runtime installing a UI synchronization context.
        var context = new PumpContext();
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            var task = ExerciseAsync(form, engine);
            var timer = Stopwatch.StartNew();
            while (!task.IsCompleted && timer.Elapsed < TimeSpan.FromMinutes(3))
            {
                Application.DoEvents();
                context.Drain();
                Thread.Sleep(10);
            }
            if (!task.IsCompleted) throw new TimeoutException("F18 runtime smoke timed out.");
            task.GetAwaiter().GetResult();
            Console.WriteLine("PASS F18 " + engine);
        }
        finally { SynchronizationContext.SetSynchronizationContext(previous); form.Close(); }
    }

    private sealed class PumpContext : SynchronizationContext
    {
        private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _queue = new();
        public override void Post(SendOrPostCallback callback, object? state) => _queue.Enqueue((callback, state));
        public void Drain()
        {
            while (_queue.TryDequeue(out var work)) work.Callback(work.State);
        }
    }

    private static async Task ExerciseAsync(RuntimeSmokeForm form, OrmEngine engine)
    {
        var db = Path.Combine(Path.GetTempPath(), $"passero-f18-{Guid.NewGuid():N}.db");
        var options = new DatabaseOptions(DatabaseProvider.Sqlite, $"Data Source={db};Pooling=False");
        try
        {
            await using (var context = new PasseroDbContext<Item>(EfRepositoryFactory.CreateOptions<Item>(options)))
            {
                await context.Database.EnsureCreatedAsync();
                context.Set<Item>().AddRange(
                    new Item { Id = 1, TenantId = 7, Description = "F18 initial", Price = 2m, Qty = 4 },
                    new Item { Id = 2, TenantId = 9, Description = "F18 hidden", Price = 3m, Qty = 1 },
                    new Item { Id = 3, TenantId = 7, Description = "Other item", Price = 4m, Qty = 2 });
                await context.SaveChangesAsync();
            }
            // Synthetic test-only principal. Every invocation gets a fresh scope and DB.
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString("N")), new Claim("tenant", "7")], "fixture"));
            Reject(() => WinFormsNtEditSession.OpenAuthenticated(new ClaimsPrincipal(new ClaimsIdentity()), new ScopePolicy(),
                authorization => Factory(engine, options with { Authorization = authorization })));
            Reject(() => WinFormsNtEditSession.OpenAuthenticated(principal, new ScopePolicy(), _ => Factory(engine, options)));
            await using var window = WinFormsNtEditSession.OpenAuthenticated(principal, new ScopePolicy(),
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
            if (Recording)
            {
                // Explicit staging for video only, retaining the actual shared adapters.
                toolbar.Dock = DockStyle.None;
                toolbar.SetBounds(8, 8, 1060, 90);
                editor.Dock = DockStyle.None;
                editor.SetBounds(8, 105, 1060, 70);
                grid.Dock = DockStyle.None;
                grid.SetBounds(8, 182, 1060, 445);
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
                Require(vm.Count == 2 && vm.ModelItem!.Id == 1 && rowSource.Count == 2 && description.Text == "F18 initial", "row scope and committed binding");
                Require(!nav.CanExecute(NavigationAction.Delete) && !nav.CanExecute(NavigationAction.New), "deny delete and add");
                Require(toolbar.TryInvokeHostAction(NavigatorHostAction.Find) && hostFind == 1 &&
                    toolbar.TryInvokeHostAction(NavigatorHostAction.Print) && hostPrint == 1 &&
                    toolbar.TryInvokeHostAction(NavigatorHostAction.Close) && hostClose == 1, "host actions route on clean state");
                using (var multi = new DataNavigatorBar())
                {
                    multi.ConfigureHostActions(find: () => hostFind++);
                    Require(!multi.TryInvokeHostAction(NavigatorHostAction.Find) && hostFind == 1, "no active multi-VM host action");
                }

                await StageAsync(form, "Loaded / " + engine, ct);
                await nav.ExecuteWithResultAsync(NavigationAction.Next, ct);
                Require(vm.ModelItem!.Id == 3 && description.Text == "Other item", "navigate next");
                await StageAsync(form, "Next record", ct);
                await nav.ExecuteWithResultAsync(NavigationAction.First, ct);
                Require(vm.ModelItem!.Id == 1 && description.Text == "F18 initial", "navigate first");
                idBox.Text = "bad"; description.Text = "F18 saved"; nav.MarkEditorPending();
                Require(!toolbar.TryInvokeHostAction(NavigatorHostAction.Find) &&
                    !toolbar.TryInvokeHostAction(NavigatorHostAction.Print) &&
                    !toolbar.TryInvokeHostAction(NavigatorHostAction.Close) &&
                    hostFind == 1 && hostPrint == 1 && hostClose == 1, "pending editor blocks host actions");

                await StageAsync(form, "Pending edit", ct);
                var invalid = await nav.ExecuteWithResultAsync(NavigationAction.Save, ct);
                Require(invalid.Error is FormatException && validation.HasConversionErrors && error.Text.Length > 0 &&
                    vm.ModelItem!.Description == "F18 initial", "native editor conversion");
                await StageAsync(form, "Validation error", ct);
                idBox.Text = "1";
                var saved = await nav.ExecuteWithResultAsync(NavigationAction.Save, ct);
                Require(saved.Outcome == OperationOutcome.Committed && !validation.HasErrors && rowSource.Count == 2 &&
                    vm.ModelItem!.Description == "F18 saved", "corrected save");
                await StageAsync(form, "Saved", ct);
                var query = QbeQuery<Item>.ForEntity(fields:
                    Recording ? [QbeField<Item>.Create(nameof(Item.Description), i => i.Description),
                        QbeField<Item>.Create(nameof(Item.Id), i => i.Id), QbeField<Item>.Create(nameof(Item.Price), i => i.Price),
                        QbeField<Item>.Create(nameof(Item.Qty), i => i.Qty)] : [QbeField<Item>.Create(nameof(Item.Description), i => i.Description)]);
                var qbe = new QbeSession<Item>(query, vm.Repository, vm, nav.FlushEditors, () => !nav.HasPendingEditor);
                using (var dialog = new QBEForm<Item>(qbe))
                {
                    Require(dialog.QueryGrid.Columns.Count == 2 &&
                        dialog.QueryGrid.Columns[0].HeaderText == "Column" &&
                        dialog.QueryGrid.Columns[1].HeaderText == "Value/Condition", "legacy QBE grid layout");
                    dialog.SetCondition(nameof(Item.Description), "F18*");
                    if (Recording) dialog.Show();
                    await StageAsync(dialog, "QBE criteria", ct);
                    await dialog.SearchAsync(ct);
                    Require(dialog.Results.Count == 1 && dialog.Results[0].Id == 1, "legacy condition and authorized preview");
                    var csv = System.Text.Encoding.UTF8.GetString(dialog.ExportResults(QbeExportFormat.CSV));
                    Require(csv.Contains("F18 saved") && !csv.Contains("F18 hidden"), "export authorized preview");
                    var workbook = dialog.ExportResults(QbeExportFormat.Excel);
                    Require(workbook.Length > 100 && workbook.AsSpan().StartsWith("PK"u8), "XLSX preview export");
                    dialog.SetFilter(nameof(Item.Description), FilterOperator.StartsWith, "F18");
                    var preset = dialog.SaveGridRules();
                    dialog.ClearFilters();
                    dialog.LoadGridRules(preset);
                    await dialog.SearchAsync(ct);
                    Require(dialog.Results.Count == 1 && dialog.Results[0].Id == 1, "QBE scoped preview");
                    await StageAsync(dialog, "QBE results", ct);
                    if (Recording)
                    {
                        dialog.UseQueryBuilder = true;
                        await StageAsync(dialog, "QBE builder", ct);
                        Require(SelectExportTab(dialog), "QBE Export tab");
                        await StageAsync(dialog, "QBE export", ct);
                        dialog.UseQueryBuilder = false;
                    }
                    var outcome = await dialog.ApplyAsync(ct);
                    Require(outcome == OperationOutcome.Succeeded && vm.Count == 1, "QBE scoped apply");
                }
                using (var picker = new QBEForm<Item>(qbe, QbeResultMode.SingleRowItem))
                {
                    picker.SetCondition(nameof(Item.Description), "F18*");
                    await picker.SearchAsync(ct);
                    picker.ResultGrid.ClearSelection();
                    picker.ResultGrid.Rows[0].Selected = true;
                    var picked = await picker.CompleteResultAsync(ct);
                    Require(picked.Success && picker.AcceptedResult!.Rows.Single().Id == 1 &&
                        picker.AcceptedSelection!.Count == 1 && !picker.ResultGrid.MultiSelect, "QBE single item result");
                }
                using (var picker = new QBEForm<Item>(qbe, QbeResultMode.AllRowsItems))
                {
                    picker.SetCondition(nameof(Item.Description), "F18*");
                    await picker.SearchAsync(ct);
                    picker.ResultGrid.ClearSelection();
                    var picked = await picker.CompleteResultAsync(ct);
                    Require(picked.Success && picker.AcceptedResult!.Rows.Count == 1, "QBE all items ignores selection");
                }
#if F18_RDL
                var template = Environment.GetEnvironmentVariable("PASSERO_SMOKE_RDLC")
                    ?? throw new InvalidOperationException("Set PASSERO_SMOKE_RDLC.");
                var renderer = new SsrsReportRenderer();
                var reportSession = new QbeSession<Item>(query, vm.Repository);
                var outputPolicy = new OutputPolicyProbe();
                var report = new QbeReport<Item>("F18", "Runtime smoke", template, "Items", reportSession, renderer,
                    secondary: null, parameters: new Dictionary<string, IReadOnlyList<string>> { ["Title"] = new[] { "F18 smoke" } }, outputPolicy: outputPolicy);
                var presenter = new PreviewProbe();
                using var reportForm = new QBEReport<Item>(report, presenter);
                var reportTabs = reportForm.Controls.OfType<SplitContainer>().Single().Panel2.Controls.OfType<TabControl>().Single();
                Require(reportTabs.TabPages.Cast<TabPage>().Select(t => t.Text)
                    .SequenceEqual(new[] { "Query Criteria", "Query Builder", "Sort", "Export" }), "report criteria/sort/export tabs");
                Require(reportTabs.TabPages[2].Controls.Cast<Control>().Any(c => c.Name == "ReportSortActions") &&
                    reportTabs.TabPages[3].Controls.Cast<Control>().Any(c => c.Name == "ReportExportActions"), "report-specific tab content");

                if (Recording) reportForm.Show();
                reportForm.SetFilter(nameof(Item.Description), FilterOperator.StartsWith, "F18");
                await StageAsync(reportForm, "QBE report criteria", ct);
                await reportForm.PreviewAsync(ct);
                Require(reportForm.LastNativePreview is not null && reportForm.LastOutput is null &&
                    presenter.Count == 1, "QBE native viewer route, no intermediate export");
                var html = await reportForm.RenderAsync(renderer.Formats.Single(f => f.Name == "HTML5"), ct: ct);
                var content = Encoding.UTF8.GetString(html.Bytes);
                Require(content.Contains("F18 saved") && !content.Contains("F18 hidden") && !content.Contains("Other item"), "scoped report HTML");
                var pdf = await reportForm.RenderAsync(QbeReportFormat.Pdf, ct: ct);
                Require(pdf.Bytes.AsSpan().StartsWith("%PDF-"u8) && presenter.Exports == 2, "scoped report PDF");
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
            await using var second = WinFormsNtEditSession.OpenAuthenticated(principal, new ScopePolicy(),
                authorization => Factory(engine, options with { Authorization = authorization }), tenantClaimType: "tenant");
            Require(second.Session.Context.SessionId != window.Session.Context.SessionId, "fresh edit scope");
            var pending = second.RunAsync(ct => Task.Delay(Timeout.Infinite, ct));
            await second.DisposeAsync();
            try { await pending; throw new InvalidOperationException("F18 missing close cancellation"); }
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
        throw new InvalidOperationException("F18 untrusted identity or factory accepted.");
    }
    private static void Require(bool value, string what)
    { if (!value) throw new InvalidOperationException("F18 " + what); }

#if F18_RDL
    private sealed class OutputPolicyProbe : IReportOutputPolicy
    {
        public bool Allowed { get; set; } = true;
        public bool IsAllowed(ReportOutputAccess request) => Allowed;
    }

    private sealed class PreviewProbe : IQbeNativeReportPresenter
    {
        public int Count { get; private set; }
        public int Exports { get; private set; }
        public Task PresentAsync(QbeReportOutput output, bool export, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Exports++;
            return Task.CompletedTask;
        }

        public async Task PresentNativeAsync(QbeReportRequest request, CancellationToken ct)
        {
            Require(request.DataSets["Items"].Count == 1, "native viewer scoped dataset");
            using var preview = new ReportPreviewForm() { Text = request.Name };
            using var viewer = SsrsReportPresenter.CreateViewer(request, ct);
            Exception? error = null;
            var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            viewer.RenderingComplete += (_, e) => { error = e.Exception; rendered.TrySetResult(); };
            viewer.ReportError += (_, e) => { error = e.Exception; e.Handled = true; rendered.TrySetResult(); };
            preview.Controls.Add(viewer);
            preview.Show();
            viewer.RefreshReport();
            await rendered.Task.WaitAsync(TimeSpan.FromSeconds(60), ct);
            ct.ThrowIfCancellationRequested();
            if (error is not null) throw new InvalidOperationException("Native report rendering failed.", error);
            Require(viewer.GetTotalPages() > 0, "native report pages");
            await StageAsync(preview, "Native ReportViewer", ct);
            preview.Close();
            Count++;
        }
    }
#endif
}

[Table("F18_ITEMS")]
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

