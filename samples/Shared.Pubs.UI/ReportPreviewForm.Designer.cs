#if WISEJ
using Wisej.Web;
#else
using System.Windows.Forms;
#endif

namespace Passero.Framework.NT.Pubs;

internal sealed partial class ReportPreviewForm
{


    private void InitializeComponent()
    {
        SuspendLayout();
        Name = "ReportPreviewForm";
        Width = 900;
        Height = 600;
        ResumeLayout(false);
    }
}
