#if WISEJ
using Wisej.Web;
#else
using System.Windows.Forms;
#endif

namespace Passero.Framework.NT.Pubs;

internal sealed partial class ReportPreviewForm : Form
{
    public ReportPreviewForm() => InitializeComponent();
}
