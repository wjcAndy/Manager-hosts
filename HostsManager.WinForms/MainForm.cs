using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace HostsManager;

public sealed class MainForm : Form
{
    private readonly HostsService service = new();
    private readonly DataGridView grid = new();
    private readonly ToolStripStatusLabel status = new("就绪");

    public MainForm()
    {
        Text = "Windows Hosts 管理器";
        Width = 1000; Height = 650; MinimumSize = new Size(760, 480);
        StartPosition = FormStartPosition.CenterScreen;
        BuildUi();
        Shown += (_, _) => RefreshGrid();
    }

    private void BuildUi()
    {
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 82, Padding = new Padding(8), WrapContents = true, AutoScroll = true };
        AddButton(toolbar, "刷新", (_, _) => RefreshGrid());
        AddButton(toolbar, "从 hosts.txt 导入", (_, _) => AddFromTemplate());
        AddButton(toolbar, "手动添加", (_, _) => AddManual());
        AddButton(toolbar, "删除选中", (_, _) => DeleteSelected());
        AddButton(toolbar, "按 IP 删除", (_, _) => DeleteByIp());
        AddButton(toolbar, "按域名删除", (_, _) => DeleteByDomain());
        AddButton(toolbar, "清理文件", (_, _) => CleanFile());
        AddButton(toolbar, "备份 / 还原", (_, _) => ShowBackups());
        AddButton(toolbar, "刷新 DNS", (_, _) => FlushDns());
        AddButton(toolbar, "使用说明", (_, _) => ShowHelp());

        grid.Dock = DockStyle.Fill; grid.ReadOnly = true; grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = true; grid.AutoGenerateColumns = false; grid.RowHeadersVisible = false;
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "行号", DataPropertyName = nameof(HostEntry.LineNumber), Width = 70 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "IP 地址", DataPropertyName = nameof(HostEntry.Ip), Width = 150 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "域名", DataPropertyName = nameof(HostEntry.Domain), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        grid.BackgroundColor = Color.White; grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(245, 248, 252);

        var info = new Label { Dock = DockStyle.Bottom, Height = 28, Padding = new Padding(8, 5, 0, 0), Text = $"Hosts 文件：{service.HostsPath}" };
        var strip = new StatusStrip(); strip.Items.Add(status);
        Controls.Add(grid); Controls.Add(info); Controls.Add(strip); Controls.Add(toolbar);
    }

    private static void AddButton(Control parent, string text, EventHandler handler)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 30, Margin = new Padding(3) };
        button.Click += handler; parent.Controls.Add(button);
    }

    private void RefreshGrid(string? message = null)
    {
        try
        {
            grid.DataSource = null; grid.DataSource = service.ReadEntries();
            status.Text = message ?? $"共 {grid.Rows.Count} 条有效记录";
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void AddFromTemplate()
    {
        try
        {
            var pairs = service.ReadTemplateEntries();
            var count = service.AddEntries(pairs);
            RefreshGrid($"已添加 {count} 条记录（重复项已跳过）");
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void AddManual()
    {
        var text = InputDialog.Show(this, "手动添加 Hosts", "输入“IP 域名”或“域名 IP”，支持 http://域名/，多条记录用逗号分隔：");
        if (text is null) return;
        var pairs = HostsService.ParseManualInput(text);
        if (pairs.Count == 0) { MessageBox.Show(this, "没有识别到有效的 IPv4 和域名。", "输入错误", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        try { var count = service.AddEntries(pairs); RefreshGrid($"已添加 {count} 条记录"); }
        catch (Exception ex) { ShowError(ex); }
    }

    private void DeleteSelected()
    {
        var lines = grid.SelectedRows.Cast<DataGridViewRow>().Select(r => (int)r.Cells[0].Value!).ToList();
        if (lines.Count == 0) { MessageBox.Show(this, "请先选择要删除的记录。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        if (MessageBox.Show(this, $"确定删除选中的 {lines.Count} 条记录吗？删除前会自动备份。", "确认删除", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try { var count = service.DeleteLines(lines); RefreshGrid($"已删除 {count} 条记录"); }
        catch (Exception ex) { ShowError(ex); }
    }

    private void DeleteByIp()
    {
        var text = InputDialog.Show(this, "按 IP 删除", "输入要删除的 IPv4 地址：");
        if (text is null) return; ConfirmDelete(() => service.DeleteByIp(text), $"IP 为 {text} 的记录");
    }

    private void DeleteByDomain()
    {
        var text = InputDialog.Show(this, "按域名删除", "输入域名关键词（支持模糊匹配）：");
        if (text is null) return; ConfirmDelete(() => service.DeleteByDomain(text), $"域名包含“{text}”的记录");
    }

    private void ConfirmDelete(Func<int> action, string description)
    {
        if (MessageBox.Show(this, $"确定删除{description}吗？删除前会自动备份。", "确认删除", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try { var count = action(); RefreshGrid($"已删除 {count} 条记录"); } catch (Exception ex) { ShowError(ex); }
    }

    private void CleanFile()
    {
        if (MessageBox.Show(this, "清理将删除空行并去掉每行首尾空白，是否继续？", "确认清理", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try { var count = service.Clean(); RefreshGrid($"清理完成，删除 {count} 个空行"); } catch (Exception ex) { ShowError(ex); }
    }

    private void ShowBackups()
    {
        using var dialog = new Form { Text = "备份与还原", Width = 620, Height = 390, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false };
        var list = new ListBox { Dock = DockStyle.Fill, DisplayMember = nameof(FileInfo.Name) };
        foreach (var file in service.GetBackups()) list.Items.Add(file);
        var restore = new Button { Text = "还原选中备份", Width = 120, Height = 30, Enabled = false };
        list.SelectedIndexChanged += (_, _) => restore.Enabled = list.SelectedIndex >= 0;
        restore.Click += (_, _) => { if (list.SelectedItem is FileInfo file && MessageBox.Show(dialog, $"确定从 {file.Name} 还原吗？当前文件会先备份。", "确认还原", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) { try { service.Restore(file); dialog.DialogResult = DialogResult.OK; dialog.Close(); } catch (Exception ex) { ShowError(ex); } } };
        var close = new Button { Text = "关闭", Width = 80, Height = 30, DialogResult = DialogResult.Cancel };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) }; buttons.Controls.Add(close); buttons.Controls.Add(restore);
        dialog.Controls.Add(list); dialog.Controls.Add(buttons);
        if (dialog.ShowDialog(this) == DialogResult.OK) RefreshGrid("已从备份还原");
    }

    private void FlushDns()
    {
        try { using var process = Process.Start(new ProcessStartInfo("ipconfig.exe", "/flushdns") { CreateNoWindow = true, UseShellExecute = false }); process?.WaitForExit(5000); status.Text = "DNS 缓存刷新完成"; }
        catch (Exception ex) { ShowError(ex); }
    }

    private void ShowHelp() => MessageBox.Show(this, "添加：从程序目录 hosts.txt 导入，或手动输入“IP 域名”/“域名 IP”。\n域名可写成 http:// 或 https:// URL，路径、端口和尾随斜杠会自动去掉；例如 http://app.example.com/  192.0.2.10 会写入 192.0.2.10 app.example.com。\n删除：可多选记录，也可按 IP 或域名关键词删除。\n每次修改前都会自动备份，最多保留最近 3 个备份。\n程序需要管理员权限才能修改系统 hosts 文件。", "使用说明", MessageBoxButtons.OK, MessageBoxIcon.Information);

    private void ShowError(Exception ex) => MessageBox.Show(this, ex.Message, "操作失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
}
