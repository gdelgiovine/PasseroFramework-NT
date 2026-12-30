using System.Drawing;
using System.Windows.Forms;

namespace Passero.Framework.NT.PasseroDemo.WinFormsNTHost;

partial class LauncherForm
{
    private Button publishersButton = null!;
    private Button authorsButton = null!;
    private Button TitleAuthorsFormButton = null!;
    private Button RoyaltyFormButton = null!;
    private Button SalesFormButton = null!;
    private Label status = null!;

    private void InitializeComponent()
    {
        publishersButton = new Button();
        authorsButton = new Button();
        TitleAuthorsFormButton = new Button();
        RoyaltyFormButton = new Button();
        SalesFormButton = new Button();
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
        TitleAuthorsFormButton.Name = "TitleAuthorsFormButton";
        TitleAuthorsFormButton.Text = "Titles and Authors";
        TitleAuthorsFormButton.Location = new Point(24, 80);
        TitleAuthorsFormButton.Size = new Size(225, 38);
        TitleAuthorsFormButton.Click += TitleAuthorsFormClick;
        Controls.Add(TitleAuthorsFormButton);
        RoyaltyFormButton.Name = "RoyaltyFormButton";
        RoyaltyFormButton.Text = "Titles and Royalties";
        RoyaltyFormButton.Location = new Point(264, 80);
        RoyaltyFormButton.Size = new Size(225, 38);
        RoyaltyFormButton.Click += RoyaltyFormClick;
        Controls.Add(RoyaltyFormButton);
        SalesFormButton.Name = "SalesFormButton";
        SalesFormButton.Text = "Sales Orders";
        SalesFormButton.Location = new Point(24, 130);
        SalesFormButton.Size = new Size(225, 38);
        SalesFormButton.Click += SalesFormClick;
        Controls.Add(SalesFormButton);
        status.Name = "status";
        status.Location = new Point(24, 184);
        status.Size = new Size(500, 60);
        Controls.Add(publishersButton);
        Controls.Add(authorsButton);
        Controls.Add(status);
        Name = "LauncherForm";
        Text = "PasseroDemo";
        StartPosition = FormStartPosition.Manual;
        Location = new Point(30, 145);
        ClientSize = new Size(544, 260);
        MinimumSize = new Size(560, 300);
        ResumeLayout(false);
    }
}
