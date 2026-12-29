using System.Text;
using System.Windows.Forms;
using Passero.Framework.NT.WinFormsNT;
using Passero.Framework.NT.Reports.WinFormsNT;

namespace Passero.Framework.NT.Pubs
{
    public partial class PubsForm
    {
        partial void ConfigureReporting()
        {
            _reportFactory = () => CreateReport();
            _reportSmoke = ExerciseReportAsync;
        }

        private QBEReport<Title> CreateReport(IQbeReportPresenter? presenter = null)
        {
            var template = Path.Combine(AppContext.BaseDirectory, "PubsTitles.rdlc");
            var query = QbeQuery<Title>.ForEntity(fields: PubsQueries.Titles, fixedQuery: _titles.Scope);
            var report = new QbeReport<Title>("Pubs", "Titles catalogue", template, "Items",
                new QbeSession<Title>(query, _titles.Vm.Repository), new SsrsReportRenderer(),
                parameters: new Dictionary<string, IReadOnlyList<string>> { ["Title"] = new[] { "Pubs titles catalogue" } });
            return new QBEReport<Title>(report, presenter ?? new SsrsReportPresenter());
        }

        private async Task ExerciseReportAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            var ct = timeout.Token;
            var renderer = new SsrsReportRenderer();
            var presenter = new ReportProbe();
            using var report = CreateReport(presenter);
            var htmlFormat = renderer.Formats.Single(f => f.Name == "HTML5");
            var scoped = await report.RenderAsync(htmlFormat, ct: ct);
            var scopedText = Encoding.UTF8.GetString(scoped.Bytes);
            Require(scoped.Request.DataSets["Items"].Count == 2 &&
                scopedText.Contains("Business data essentials") &&
                scopedText.Contains("Practical database design") &&
                !scopedText.Contains("Modern application architecture") &&
                !scopedText.Contains("Understanding organizations"), "report publisher scope");
            report.SetFilter(nameof(Title.title_id), FilterOperator.Equal, "BU1032");
            var html = await report.RenderAsync(htmlFormat, ct: ct);
            var text = Encoding.UTF8.GetString(html.Bytes);
            Require(html.Request.DataSets["Items"].Count == 1 &&
                text.Contains("Business data essentials") &&
                !text.Contains("Practical database design") &&
                !text.Contains("Modern application architecture"), "report QBE scope");
            var rows = (IReadOnlyList<Title>)html.Request.DataSets["Items"].Rows;
            Require(rows.Single().title_id == "BU1032" && rows[0].Qty == 120 &&
                rows[0].Total == 2398.80m, "report typed computed values");
            var pdf = await report.RenderAsync(QbeReportFormat.Pdf, ct: ct);
            Require(pdf.Bytes.AsSpan().StartsWith("%PDF-"u8) &&
                pdf.Request.DataSets["Items"].Count == 1, "report PDF");
            await report.PreviewAsync(ct);
            Require(report.LastNativePreview?.DataSets["Items"].Count == 1 &&
                report.LastOutput is null && presenter.NativeCount == 1 &&
                presenter.Count == 3, "WinForms-NT native report preview");
            Require(_titles.Vm.Count == 2, "report must not change target ViewModel");
            Console.WriteLine("PASS F19 reporting scope, HTML, PDF and native preview " + _engine);
        }

        private sealed class ReportProbe : IQbeNativeReportPresenter
        {
            public int Count { get; private set; }
            public int NativeCount { get; private set; }
            public Task PresentAsync(QbeReportOutput output, bool export, CancellationToken ct)
            {
                ct.ThrowIfCancellationRequested();
                Require(!export, "report preview probe");
                Count++;
                return Task.CompletedTask;
            }

            public async Task PresentNativeAsync(QbeReportRequest request, CancellationToken ct)
            {
                Require(request.DataSets["Items"].Count == 1, "native report dataset");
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
                if (error is not null) throw new InvalidOperationException("Native Pubs report rendering failed.", error);
                Require(viewer.GetTotalPages() > 0, "native report pages");
                preview.Close();
                NativeCount++;
            }
        }
    }
}
