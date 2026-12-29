using System.Drawing;
using System.Windows.Forms;

namespace Passero.Framework.NT.PasseroDemo.WinFormsNTHost;

partial class LauncherForm
{
    private Button publishersButton = null!;
    private Button authorsButton = null!;
    private Label status = null!;

    private void InitializeComponent()
    {
        publishersButton = new Button();
        authorsButton = new Button();
        status = new Label();
        SuspendLayout();
        publishersButton.Name = "publishersButton";
        publishersButton.Text = "Publishers";
        publishersButton.Location = new Point(24, 24);
        publishersButton.Size = new Size(160, 38);
        publishersButton.Click += PublishersClick;
        authorsButton.Name = "authorsButton";
        authorsButton.Text = "Authors";
        authorsButton.Location = new Point(200, 24);
        authorsButton.Size = new Size(160, 38);
        authorsButton.Click += AuthorsClick;
        status.Name = "status";
        status.Location = new Point(24, 80);
        status.Size = new Size(500, 60);
        Controls.Add(publishersButton);
        Controls.Add(authorsButton);
        Controls.Add(status);
        Name = "LauncherForm";
        Text = "PasseroDemo";
        StartPosition = FormStartPosition.Manual;
        Location = new Point(30, 145);
        ClientSize = new Size(544, 180);
        MinimumSize = new Size(560, 220);
        ResumeLayout(false);
    }
}
