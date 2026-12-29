using System.Drawing;
using Wisej.Web;

namespace Passero.Framework.NT.Wisej.RuntimeSmoke
{
    partial class RuntimeSmokeForm
    {
        internal TextBox IdBox = null!;
        internal TextBox DescriptionBox = null!;
        internal Label ErrorLabel = null!;
        internal FlowLayoutPanel Editor = null!;
        internal DataGridView Grid = null!;
        private Label _idLabel = null!;
        private Label _descriptionLabel = null!;
        private FlowLayoutPanel _actions = null!;
        private Button _run = null!;
        private Label _status = null!;

        private void InitializeComponent()
        {
            IdBox = new TextBox();
            DescriptionBox = new TextBox();
            ErrorLabel = new Label();
            Editor = new FlowLayoutPanel();
            Grid = new DataGridView();
            _idLabel = new Label();
            _descriptionLabel = new Label();
            _actions = new FlowLayoutPanel();
            _run = new Button();
            _status = new Label();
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
            _idLabel.Name = "_idLabel";
            _idLabel.Text = "ID";
            _idLabel.AutoSize = true;
            _descriptionLabel.Name = "_descriptionLabel";
            _descriptionLabel.Text = "Description";
            _descriptionLabel.AutoSize = true;
            _actions.Name = "_actions";
            _actions.Dock = DockStyle.Top;
            _actions.Height = 56;
            _run.Name = "_run";
            _run.Text = "Run F17";
            _run.AutoSize = true;
            _status.Name = "_status";
            _status.Text = "Ready F17";
            _status.AutoSize = true;
            Editor.Controls.Add(_idLabel);
            Editor.Controls.Add(IdBox);
            Editor.Controls.Add(_descriptionLabel);
            Editor.Controls.Add(DescriptionBox);
            Editor.Controls.Add(ErrorLabel);
            _actions.Controls.Add(_run);
            _actions.Controls.Add(_status);
            Controls.Add(_actions);
            Controls.Add(Editor);
            Controls.Add(Grid);
            _run.Click += RunClick;
            Name = "RuntimeSmokeForm";
            Text = "F17 Wisej runtime";
            Width = 900;
            Height = 680;
            ResumeLayout(false);
        }
    }
}
