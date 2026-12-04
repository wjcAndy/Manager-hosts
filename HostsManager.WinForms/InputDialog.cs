using System.Drawing;
using System.Windows.Forms;

namespace HostsManager;

internal sealed class InputDialog : Form
{
    private readonly TextBox input = new() { Dock = DockStyle.Fill };

    private InputDialog(string title, string prompt)
    {
        Text = title; Width = 460; Height = 145; StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        var label = new Label { Text = prompt, Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(0, 4, 0, 4) };
        var ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Width = 80 };
        var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Width = 80 };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.Add(cancel); buttons.Controls.Add(ok);
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), RowCount = 3, ColumnCount = 1 };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize)); panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28)); panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        panel.Controls.Add(label, 0, 0); panel.Controls.Add(input, 0, 1); panel.Controls.Add(buttons, 0, 2);
        Controls.Add(panel); AcceptButton = ok; CancelButton = cancel;
    }

    public static string? Show(IWin32Window owner, string title, string prompt)
    {
        using var dialog = new InputDialog(title, prompt);
        return dialog.ShowDialog(owner) == DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.input.Text)
            ? dialog.input.Text.Trim() : null;
    }
}
