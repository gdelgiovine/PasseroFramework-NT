using System.Drawing;
using System.Windows.Forms;

namespace Passero.BrowserSmoke;

public partial class BrowserForm
{
    private TextBox nameBox = null!;
    private Label statusLabel = null!;
    private Button runButton = null!;

    private void InitializeComponent()
    {
        nameBox = new TextBox();
        statusLabel = new Label();
        runButton = new Button();
        SuspendLayout();
        nameBox.Dock = DockStyle.Top;
        statusLabel.Dock = DockStyle.Top;
        statusLabel.Text = "Starting";
        runButton.Dock = DockStyle.Fill;
        runButton.Text = "Run browser CRUD smoke";
        runButton.Enabled = false;
        Controls.Add(runButton);
        Controls.Add(nameBox);
        Controls.Add(statusLabel);
        ClientSize = new Size(640, 420);
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Passero F21.2";
        ResumeLayout(false);
    }
}
