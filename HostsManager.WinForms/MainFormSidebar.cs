using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Windows.Forms;

namespace HostsManager;

public sealed class MainFormSidebar : Form
{
    private static readonly Color Navy = Color.FromArgb(28, 45, 73);
    private static readonly Color Blue = Color.FromArgb(47, 111, 237);
    private static readonly Color Pale = Color.FromArgb(244, 247, 251);
    private static readonly Color Green = Color.FromArgb(25, 135, 84);
    private static readonly Color Red = Color.FromArgb(220, 53, 69);
    private readonly HostsService service = new();
    private readonly Panel content = new() { Dock = DockStyle.Fill, BackColor = Pale };
    private readonly Label title = new() { Dock = DockStyle.Top, Height = 64, Font = new Font("Microsoft YaHei UI", 16, FontStyle.Bold), ForeColor = Navy, Padding = new Padding(24, 18, 0, 0) };
    private readonly Label status = new() { Dock = DockStyle.Bottom, Height = 30, BackColor = Color.White, ForeColor = Color.DimGray, Padding = new Padding(18, 7, 0, 0) };
    private readonly DataGridView grid = new();
    private readonly RichTextBox batchInput = new();

    public MainFormSidebar()
    {
        Text = "Windows Hosts 管理器"; Width = 1120; Height = 720; MinimumSize = new Size(900, 580);
        StartPosition = FormStartPosition.CenterScreen; Font = new Font("Microsoft YaHei UI", 9F);
        BuildShell(); ShowHostsPage();
    }

    private void BuildShell()
    {
        var sidebar = new Panel { Dock = DockStyle.Left, Width = 190, BackColor = Navy };
        sidebar.Controls.Add(Nav("使用说明", (_, _) => ShowHelpPage()));
        sidebar.Controls.Add(Nav("备份还原", (_, _) => ShowBackupsPage()));
        sidebar.Controls.Add(Nav("批量添加", (_, _) => ShowBatchPage()));
        sidebar.Controls.Add(Nav("Hosts 列表", (_, _) => ShowHostsPage()));
        sidebar.Controls.Add(new Label { Dock = DockStyle.Top, Height = 84, Text = "  HOSTS\n  MANAGER", ForeColor = Color.White, Font = new Font("Segoe UI", 14, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft });
        Controls.Add(content); Controls.Add(title); Controls.Add(status); Controls.Add(sidebar);
    }

    private Button Nav(string text, EventHandler click)
    {
        var button = new Button { Dock = DockStyle.Top, Height = 52, Text = "  " + text, TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, BackColor = Navy, ForeColor = Color.White, Font = new Font(Font, FontStyle.Bold), Cursor = Cursors.Hand };
        button.FlatAppearance.BorderSize = 0; button.FlatAppearance.MouseOverBackColor = Color.FromArgb(42, 67, 105); button.Click += click; return button;
    }

    private void SetPage(string heading, Control body)
    {
        title.Text = heading; content.Controls.Clear(); body.Dock = DockStyle.Fill; content.Controls.Add(body);
    }

    private static void Action(Control parent, string text, Color color, EventHandler click)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 34, Padding = new Padding(10, 0, 10, 0), Margin = new Padding(4), FlatStyle = FlatStyle.Flat, BackColor = color, ForeColor = Color.White, Cursor = Cursors.Hand };
        button.FlatAppearance.BorderSize = 0; button.Click += click; parent.Controls.Add(button);
    }

    private void ShowHostsPage()
    {
        var page = new Panel { Padding = new Padding(22), BackColor = Pale };
        var actions = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48 };
        Action(actions, "刷新", Blue, (_, _) => RefreshGrid());
        Action(actions, "手动添加", Green, (_, _) => AddManual());
        Action(actions, "删除选中", Red, (_, _) => DeleteSelected());
        Action(actions, "按 IP 删除", Red, (_, _) => DeleteByIp());
        Action(actions, "按域名删除", Red, (_, _) => DeleteByDomain());
        Action(actions, "清理文件", Color.Gray, (_, _) => CleanFile());
        Action(actions, "刷新 DNS", Color.MediumPurple, (_, _) => FlushDns());
        ConfigureGrid(); page.Controls.Add(grid); page.Controls.Add(actions); SetPage("Hosts 列表", page); RefreshGrid();
    }

    private void ConfigureGrid()
    {
        if (grid.Columns.Count != 0) return;
        grid.Dock = DockStyle.Fill; grid.ReadOnly = true; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.MultiSelect = true; grid.AutoGenerateColumns = false; grid.RowHeadersVisible = false;
        grid.BackgroundColor = Color.White; grid.BorderStyle = BorderStyle.None; grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.EnableHeadersVisualStyles = false; grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(225, 233, 245); grid.ColumnHeadersDefaultCellStyle.ForeColor = Navy; grid.ColumnHeadersHeight = 38;
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(214, 229, 255); grid.DefaultCellStyle.SelectionForeColor = Navy; grid.RowTemplate.Height = 32;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 253);
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "行号", DataPropertyName = nameof(HostEntry.LineNumber), Width = 80 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "IP 地址", DataPropertyName = nameof(HostEntry.Ip), Width = 180 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "域名", DataPropertyName = nameof(HostEntry.Domain), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
    }

    private void ShowBatchPage()
    {
        var page = new TableLayoutPanel { Padding = new Padding(24), BackColor = Pale, RowCount = 3, ColumnCount = 1 };
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 125)); page.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); page.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        var rules = new Label { Dock = DockStyle.Fill, BackColor = Color.FromArgb(232, 240, 254), ForeColor = Navy, Padding = new Padding(16, 10, 12, 6), Text = "批量添加规则\r\n每行一条：IP 域名 / 域名 IP，两段均可写 URL\r\n示例 1：192.168.1.10  app.example.com\r\n示例 2：http://app.example.com/  192.0.2.10 → 192.0.2.10 app.example.com\r\n空行会忽略，以 # 开头的行为注释。绿色有效，红色错误。" };
        batchInput.Dock = DockStyle.Fill; batchInput.Font = new Font("Consolas", 11); batchInput.BorderStyle = BorderStyle.FixedSingle; batchInput.AcceptsTab = true; batchInput.WordWrap = false;
        batchInput.TextChanged -= BatchChanged; batchInput.TextChanged += BatchChanged;
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        Action(buttons, "添加到系统 Hosts", Green, (_, _) => AddBatch()); Action(buttons, "清空文本框", Color.Gray, (_, _) => batchInput.Clear());
        page.Controls.Add(rules, 0, 0); page.Controls.Add(batchInput, 0, 1); page.Controls.Add(buttons, 0, 2); SetPage("批量添加", page); HighlightBatch();
    }

    private void BatchChanged(object? sender, EventArgs e) => HighlightBatch();

    private void HighlightBatch()
    {
        var position = batchInput.SelectionStart; var selectionLength = batchInput.SelectionLength;
        batchInput.SuspendLayout(); batchInput.SelectAll(); batchInput.SelectionColor = Color.Black;
        var index = 0;
        foreach (var line in batchInput.Lines)
        {
            var text = line.Trim(); var color = text.Length == 0 || text.StartsWith('#') ? Color.Gray : IsValidLine(text) ? Green : Red;
            batchInput.Select(index, line.Length); batchInput.SelectionColor = color; index += line.Length + 1;
        }
        batchInput.Select(Math.Min(position, batchInput.TextLength), Math.Min(selectionLength, Math.Max(0, batchInput.TextLength - position)));
        batchInput.SelectionColor = Color.Black; batchInput.ResumeLayout();
        var valid = batchInput.Lines.Count(line => IsValidLine(line.Trim()));
        var invalid = batchInput.Lines.Count(line => { var text = line.Trim(); return text.Length > 0 && !text.StartsWith('#') && !IsValidLine(text); });
        status.Text = $"有效 {valid} 条，格式错误 {invalid} 条";
    }

    private static bool IsValidLine(string line) => HostsService.TryParsePair(line, out _);

    private void AddBatch()
    {
        var invalid = batchInput.Lines.Count(line => { var text = line.Trim(); return text.Length > 0 && !text.StartsWith('#') && !IsValidLine(text); });
        if (invalid > 0) { MessageBox.Show(this, $"存在 {invalid} 行格式错误，请修正红色行后再添加。", "格式检查", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        var pairs = new List<HostPair>(); foreach (var line in batchInput.Lines) pairs.AddRange(HostsService.ParseManualInput(line));
        if (pairs.Count == 0) { MessageBox.Show(this, "文本框为空，请先粘贴要添加的 Hosts 记录。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        try { var count = service.AddEntries(pairs); status.Text = $"成功添加 {count} 条，重复项已跳过"; MessageBox.Show(this, $"成功添加 {count} 条记录。\n重复记录已自动跳过。", "批量添加完成", MessageBoxButtons.OK, MessageBoxIcon.Information); }
        catch (Exception ex) { ShowError(ex); }
    }

    private void ShowBackupsPage()
    {
        var page = new TableLayoutPanel { Padding = new Padding(24), BackColor = Pale, RowCount = 3, ColumnCount = 1 };
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));

        var settings = new GroupBox { Text = "备份保留设置", Dock = DockStyle.Fill, ForeColor = Navy, Padding = new Padding(12) };
        var limited = new RadioButton { Text = "保留最近", AutoSize = true, Checked = !BackupSettings.KeepAll, Location = new Point(18, 36) };
        var count = new NumericUpDown { Minimum = 1, Maximum = 9999, Value = BackupSettings.RetentionCount, Width = 76, Location = new Point(112, 34) };
        var unit = new Label { Text = "份", AutoSize = true, Location = new Point(194, 38) };
        var keepAll = new RadioButton { Text = "保留全部", AutoSize = true, Checked = BackupSettings.KeepAll, Location = new Point(250, 36) };
        var saveSetting = new Button { Text = "保存设置", Width = 96, Height = 30, Location = new Point(365, 29), FlatStyle = FlatStyle.Flat, BackColor = Blue, ForeColor = Color.White };
        saveSetting.FlatAppearance.BorderSize = 0;
        limited.CheckedChanged += (_, _) => count.Enabled = limited.Checked;
        count.Enabled = limited.Checked;
        settings.Controls.Add(limited); settings.Controls.Add(count); settings.Controls.Add(unit); settings.Controls.Add(keepAll); settings.Controls.Add(saveSetting);

        var list = new ListBox { Dock = DockStyle.Fill, Font = new Font("Microsoft YaHei UI", 10), DisplayMember = nameof(FileInfo.Name) };
        void ReloadBackups()
        {
            list.Items.Clear();
            foreach (var file in service.GetBackups()) list.Items.Add(file);
            status.Text = $"共 {list.Items.Count} 个备份";
        }
        ReloadBackups();

        saveSetting.Click += (_, _) =>
        {
            try
            {
                BackupSettings.Save(keepAll.Checked, (int)count.Value);
                var removed = service.ApplyBackupRetention();
                ReloadBackups();
                status.Text = keepAll.Checked ? "已设置为保留全部备份" : $"已设置保留最近 {count.Value} 份，清理 {removed} 份旧备份";
            }
            catch (Exception ex) { ShowError(ex); }
        };

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true };
        Action(buttons, "还原选中备份", Blue, (_, _) =>
        {
            if (list.SelectedItem is not FileInfo file) { MessageBox.Show(this, "请先选择备份文件。", "提示"); return; }
            if (MessageBox.Show(this, $"确定还原 {file.Name} 吗？", "确认还原", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try { service.Restore(file); ReloadBackups(); status.Text = "备份还原成功"; } catch (Exception ex) { ShowError(ex); }
        });
        Action(buttons, "导出当前 Hosts", Green, (_, _) => ExportCurrentHosts());
        Action(buttons, "导出选中备份", Color.FromArgb(13, 110, 253), (_, _) => ExportSelectedBackup(list));
        Action(buttons, "导出全部备份", Color.FromArgb(111, 66, 193), (_, _) => ExportAllBackups());

        page.Controls.Add(settings, 0, 0); page.Controls.Add(list, 0, 1); page.Controls.Add(buttons, 0, 2);
        SetPage("备份设置、还原与导出", page);
    }

    private void ExportCurrentHosts()
    {
        using var dialog = new SaveFileDialog { Title = "导出当前 Hosts 文件", FileName = $"hosts_{DateTime.Now:yyyyMMdd_HHmmss}.txt", Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { File.Copy(service.HostsPath, dialog.FileName, true); status.Text = $"当前 Hosts 已导出：{dialog.FileName}"; }
        catch (Exception ex) { ShowError(ex); }
    }

    private void ExportSelectedBackup(ListBox list)
    {
        if (list.SelectedItem is not FileInfo file) { MessageBox.Show(this, "请先选择要导出的备份。", "提示"); return; }
        using var dialog = new SaveFileDialog { Title = "导出备份文件", FileName = file.Name, Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { File.Copy(file.FullName, dialog.FileName, true); status.Text = $"备份已导出：{dialog.FileName}"; }
        catch (Exception ex) { ShowError(ex); }
    }

    private void ExportAllBackups()
    {
        using var dialog = new FolderBrowserDialog { Description = "选择全部备份的导出目录", UseDescriptionForTitle = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var files = service.GetBackups();
            foreach (var file in files) File.Copy(file.FullName, Path.Combine(dialog.SelectedPath, file.Name), true);
            status.Text = $"已导出 {files.Count} 个备份到：{dialog.SelectedPath}";
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void ShowHelpPage()
    {
        var help = new Label { Padding = new Padding(30), BackColor = Pale, ForeColor = Navy, Font = new Font("Microsoft YaHei UI", 11), Text = "使用说明\r\n\r\n1. Hosts 列表：查看、手动添加、删除和清理系统 Hosts。\r\n\r\n2. 手动 / 批量添加：接受“IP 域名”或“域名 IP”；域名可写 http:// 或 https:// URL，路径、端口和尾随斜杠会自动去掉。例如 http://app.example.com/  192.0.2.10 会写入 192.0.2.10 app.example.com。确认没有红色错误行后点击添加。\r\n\r\n3. 备份还原：每次修改前自动备份，保留最近 3 个文件。\r\n\r\n4. 程序启动时申请管理员权限，用于修改 Windows 系统 Hosts 文件。" };
        SetPage("使用说明", help); status.Text = "就绪";
    }

    private void RefreshGrid() { try { grid.DataSource = null; grid.DataSource = service.ReadEntries(); status.Text = $"共 {grid.Rows.Count} 条有效记录"; } catch (Exception ex) { ShowError(ex); } }
    private void AddManual() { var text = InputDialog.Show(this, "手动添加", "输入“IP 域名”或“域名 IP”，支持 http://域名/，多条用逗号分隔："); if (text is null) return; try { var count = service.AddEntries(HostsService.ParseManualInput(text)); RefreshGrid(); status.Text = $"已添加 {count} 条记录"; } catch (Exception ex) { ShowError(ex); } }
    private void DeleteSelected() { var lines = grid.SelectedRows.Cast<DataGridViewRow>().Select(row => Convert.ToInt32(row.Cells[0].Value)).ToList(); if (lines.Count == 0) { MessageBox.Show(this, "请先选择记录。", "提示"); return; } if (MessageBox.Show(this, $"确定删除 {lines.Count} 条记录吗？", "确认删除", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) { try { service.DeleteLines(lines); RefreshGrid(); } catch (Exception ex) { ShowError(ex); } } }
    private void DeleteByIp() { var value = InputDialog.Show(this, "按 IP 删除", "输入 IPv4 地址："); if (value is not null) ConfirmDelete(() => service.DeleteByIp(value)); }
    private void DeleteByDomain() { var value = InputDialog.Show(this, "按域名删除", "输入域名关键词："); if (value is not null) ConfirmDelete(() => service.DeleteByDomain(value)); }
    private void ConfirmDelete(Func<int> action) { if (MessageBox.Show(this, "确定删除匹配记录吗？", "确认删除", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return; try { var count = action(); RefreshGrid(); status.Text = $"已删除 {count} 条记录"; } catch (Exception ex) { ShowError(ex); } }
    private void CleanFile() { if (MessageBox.Show(this, "确定清理空行和首尾空白吗？", "确认清理", MessageBoxButtons.YesNo) != DialogResult.Yes) return; try { var count = service.Clean(); RefreshGrid(); status.Text = $"清理完成，删除 {count} 个空行"; } catch (Exception ex) { ShowError(ex); } }
    private void FlushDns() { try { using var process = Process.Start(new ProcessStartInfo("ipconfig.exe", "/flushdns") { CreateNoWindow = true, UseShellExecute = false }); process?.WaitForExit(5000); status.Text = "DNS 缓存刷新完成"; } catch (Exception ex) { ShowError(ex); } }
    private void ShowError(Exception ex) => MessageBox.Show(this, ex.Message, "操作失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
}
