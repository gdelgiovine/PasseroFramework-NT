using System.Windows.Forms;

namespace Passero.Framework.NT.WinFormsNT.RuntimeSmoke
{
    partial class RuntimeSmokeForm
    {
        internal TextBox IdBox = null!;
        internal TextBox DescriptionBox = null!;
        internal Label ErrorLabel = null!;
        internal FlowLayoutPanel Editor = null!;
        internal DataGridView Grid = null!;

        private void InitializeComponent()
        {
            IdBox = new TextBox();
            DescriptionBox = new TextBox();
            ErrorLabel = new Label();
            Editor = new FlowLayoutPanel();
            Grid = new DataGridView();
            SuspendLayout();
            IdBox.Name = "IdBox";
            IdBox.Width = 120;
            DescriptionBox.Name = "DescriptionBox";
            DescriptionBox.Width = 260;
            ErrorLabel.Name = "ErrorLabel";
            ErrorLabel.AutoSize = true;
            Editor.Name = "Editor";
            Editor.Dock = DockStyle.Top;
            Editor.Height = 64;
            Grid.Name = "Grid";
            Grid.Dock = DockStyle.Fill;
            Grid.ReadOnly = true;
            Grid.AutoGenerateColumns = true;
            Editor.Controls.Add(IdBox);
            Editor.Controls.Add(DescriptionBox);
            Editor.Controls.Add(ErrorLabel);
            Controls.Add(Editor);
            Controls.Add(Grid);
            Name = "RuntimeSmokeForm";
            Text = "F18 WinForms-NT runtime";
            Width = 1100;
            Height = 700;
            StartPosition = FormStartPosition.CenterScreen;
            ResumeLayout(false);
        }
    }
}
