#if WISEJ
using Wisej.Web;
using Passero.Framework.NT.Wisej;
#if DEMO_RDL
using Passero.Framework.NT.Reports;
#endif
#else
using System.Windows.Forms;
using Passero.Framework.NT.WinFormsNT;
#if DEMO_RDL
using Passero.Framework.NT.Reports.WinFormsNT;
#endif
#endif

namespace Passero.Framework.NT.PasseroDemo;

internal static class DemoQueryUi
{
    // Use modeless forms on the owning UI context on both platforms. The calling page
    // remains disabled until closure and must not dispose its session in the meantime.
    public static async Task ShowAsync(Form owner, Form child)
    {
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnClosed(object? sender, FormClosedEventArgs e) => closed.TrySetResult();
        child.FormClosed += OnClosed;
        bool enabled = owner.Enabled;
        owner.Enabled = false;
        try
        {
            child.Show();
#if WISEJ
            Application.Update(owner);
#endif
            await closed.Task;
        }
        finally
        {
            child.FormClosed -= OnClosed;
            owner.Enabled = enabled;
#if WISEJ
            Application.Update(owner);
#endif
        }
    }

    public static QBEForm<T> Find<T>(ViewModel<T> vm, Func<bool> canApply, QuerySpec? scope = null) where T : class, new()
        => new(new QbeSession<T>(QbeQuery<T>.ForEntity(fixedQuery: scope), vm.Repository, vm, canApply: canApply));

    public static QBEForm<T> Picker<T>(IPasseroRepository<T> repo, QuerySpec? scope = null) where T : class, new()
        => new(new QbeSession<T>(QbeQuery<T>.ForEntity(fixedQuery: scope), repo), QbeSelectionMode.Single);

    public static async Task<T?> PickAsync<T>(Form owner, IPasseroRepository<T> repo, string member, string current)
        where T : class, new()
    {
        using var picker = Picker(repo);
        if (!string.IsNullOrWhiteSpace(current)) picker.SetFilter(member, FilterOperator.Equal, current);
        await ShowAsync(owner, picker);
        return picker.AcceptedSelection?.SingleOrDefault();
    }

    public static QBEReport<T> Report<T>(ViewModel<T> vm, QuerySpec? scope = null, IQbeReportPresenter? presenter = null)
        where T : class, new()
    {
#if DEMO_RDL
        if (typeof(T) == typeof(Title) && presenter is null)
            return RdlReport(vm, scope);
#endif
        return new(DemoReports.Create(vm.Repository, scope), presenter ??
#if WISEJ
            new WisejReportPresenter()
#else
            new WinFormsNtReportPresenter()
#endif
        );
    }

#if DEMO_RDL
    private static QBEReport<T> RdlReport<T>(ViewModel<T> vm, QuerySpec? scope, IQbeReportPresenter? presenter = null) where T : class, new()
    {
        var report = new QbeReport<T>("PasseroDemo titles", "Titles catalogue",
            Path.Combine(AppContext.BaseDirectory, "DemoTitles.rdlc"), "Items",
            new QbeSession<T>(QbeQuery<T>.ForEntity(fixedQuery: scope), vm.Repository), new SsrsReportRenderer(),
            parameters: new Dictionary<string, IReadOnlyList<string>> { ["Title"] = ["PasseroDemo titles catalogue"] });
        return new QBEReport<T>(report, presenter ??
#if WISEJ
            new WisejReportPresenter()
#else
            new SsrsReportPresenter()
#endif
        );
    }
#endif

    // QBE fixed criteria are trusted scope, never a user-editable filter. Strip pagination.
    public static QuerySpec Scope(QuerySpec value) => value with { Offset = 0, Limit = 100, Keyset = null, Sorts = null };

    public static async Task SmokeAsync<T>(ViewModel<T> vm) where T : class, new()
    {
        var field = QbeQuery<T>.ForEntity().Fields.First(f => f.ValueType == typeof(string) && f.GetValue(vm.ModelItems[0]) is string { Length: > 0 });
        var key = field.GetValue(vm.ModelItems[0]) as string ?? throw new InvalidOperationException("Missing smoke key.");
        int originalCount = vm.Count;
        var originalQuery = vm.CurrentQuery;
        using var find = Find(vm, () => !vm.IsDirty);
        find.SetFilter(field.Property, FilterOperator.Equal, key);
        await find.SearchAsync();
        if (find.Results.Count == 0 || vm.Count != originalCount) throw new InvalidOperationException("QBE preview mutated editor.");
        using (var picker = Picker(vm.Repository))
        {
            picker.SetFilter(field.Property, FilterOperator.Equal, key);
            await picker.SearchAsync();
            picker.ResultGrid.ClearSelection();
            picker.ResultGrid.Rows[0].Selected = true;
            if (picker.AcceptSelection().Count != 1 || vm.Count != originalCount)
                throw new InvalidOperationException("QBE selection mutated editor.");
        }
        if (await find.ApplyAsync() != OperationOutcome.Succeeded || vm.Count != find.Results.Count)
            throw new InvalidOperationException("QBE apply failed.");
        var outputPolicy = new OutputProbePolicy();
        var reportDefinition = DemoReports.Create(vm.Repository, Scope(vm.CurrentQuery), outputPolicy);
        using var report = new QBEReport<T>(reportDefinition, new Probe());
        var output = await report.RenderAsync(DemoReports.Html);
        if (output.Request.DataSets["Items"].Count != vm.Count || output.Bytes.Length == 0)
            throw new InvalidOperationException("QBEReport dataset mismatch.");
        outputPolicy.Allowed = false;
        report.RefreshOutputOptions();
        if (report.LastOutput is not null) throw new InvalidOperationException("Revoked report output retained.");
        try { await report.RenderAsync(DemoReports.Html, true); throw new InvalidOperationException("Unauthorized export."); }
        catch (PasseroAuthorizationException) { }
        try { await report.PreviewAsync(); throw new InvalidOperationException("Unauthorized preview."); }
        catch (PasseroAuthorizationException) { }
        using (var manager = new QBEReportManager { DefaultReport = "Restricted" })
        {
            int created = 0;
            manager.Register<T>("Restricted", () => { created++; return new QBEReport<T>(reportDefinition, new Probe()); }, () => outputPolicy.Allowed);
            if (manager.AvailableReports.Count != 0) throw new InvalidOperationException("Denied catalog entry visible.");
            outputPolicy.Allowed = true;
            manager.RefreshReports();
            if (manager.AvailableReports.Count != 1) throw new InvalidOperationException("Catalog not refreshed.");
            outputPolicy.Allowed = false;
            try { manager.OpenSelected(); throw new InvalidOperationException("Denied catalog entry opened."); }
            catch (PasseroAuthorizationException) { }
            if (created != 0) throw new InvalidOperationException("Denied factory invoked.");
        }
#if DEMO_RDL
        if (typeof(T) == typeof(Title))
        {
            using var rdl = RdlReport(vm, Scope(vm.CurrentQuery), new Probe());
            var pdf = await rdl.RenderAsync(QbeReportFormat.Pdf);
            if (!pdf.Bytes.AsSpan().StartsWith("%PDF-"u8) || pdf.Request.DataSets["Items"].Count != vm.Count)
                throw new InvalidOperationException("RDL PDF report failed.");
        }
#endif
        var reloaded = await vm.LoadWithResultAsync(originalQuery);
        if (!reloaded.Success || reloaded.Outcome != OperationOutcome.Succeeded || vm.Count != originalCount)
            throw new InvalidOperationException("QBE smoke reload failed.");
    }

    private sealed class OutputProbePolicy : IReportOutputPolicy
    {
        public bool Allowed { get; set; } = true;
        public bool IsAllowed(ReportOutputAccess request) => Allowed;
    }

    private sealed class Probe : IQbeReportPresenter
    {
        public Task PresentAsync(QbeReportOutput output, bool export, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (output.Bytes.Length == 0) throw new InvalidOperationException("Empty report.");
            return Task.CompletedTask;
        }
    }
}
