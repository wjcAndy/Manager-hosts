using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Windows.Forms;

namespace HostsManager;

public sealed class MainFormProfiles : Form
{
    private static readonly Color Navy = Color.FromArgb(28, 45, 73);
    private static readonly Color Blue = Color.FromArgb(47, 111, 237);
    private static readonly Color Pale = Color.FromArgb(244, 247, 251);
    private static readonly Color Green = Color.FromArgb(25, 135, 84);
    private static readonly Color Red = Color.FromArgb(220, 53, 69);
    private readonly HostsServiceFinal service = new();
    private readonly ProfileService profiles;
    private readonly Panel content = new() { Dock = DockStyle.Fill, BackColor = Pale };
    private readonly Label title = new() { Dock = DockStyle.Top, Height = 64, Font = new Font("Microsoft YaHei UI", 16, FontStyle.Bold), ForeColor = Navy, Padding = new Padding(24, 18, 0, 0) };
    private readonly Label status = new() { Dock = DockStyle.Bottom, Height = 30, BackColor = Color.White, ForeColor = Color.DimGray, Padding = new Padding(18, 7, 0, 0) };
    private readonly DataGridView grid = new();
    private readonly RichTextBox batch = new();
    private readonly TextBox search = new() { Width = 220, Height = 30 };
    private List<HostEntryFinal> entries = new();
    private int sortColumn = -1;
    private bool ascending = true;

    public MainFormProfiles()
    {
        profiles = new ProfileService(service);
        Text = "Windows Hosts 管理器";
        Width = 1160; Height = 740; MinimumSize = new Size(940, 600); StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft YaHei UI", 9F);
        BuildShell(); ShowHosts();
    }

    private void BuildShell()
    {
        var sidebar = new Panel { Dock = DockStyle.Left, Width = 205, BackColor = Navy };
        sidebar.Controls.Add(Nav("使用说明", (_, _) => Help()));
        sidebar.Controls.Add(Nav("备份设置 / 导出", (_, _) => Backups()));
        sidebar.Controls.Add(Nav("Hosts 配置切换", (_, _) => Profiles()));
        sidebar.Controls.Add(Nav("批量添加", (_, _) => Batch()));
        sidebar.Controls.Add(Nav("Hosts 列表", (_, _) => ShowHosts()));
        sidebar.Controls.Add(new Label { Dock = DockStyle.Top, Height = 84, Text = "  HOSTS\n  MANAGER", ForeColor = Color.White, Font = new Font("Segoe UI", 14, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft });
        Controls.Add(content); Controls.Add(title); Controls.Add(status); Controls.Add(sidebar);
    }

    private Button Nav(string text, EventHandler action)
    {
        var button = new Button { Dock = DockStyle.Top, Height = 52, Text = "  " + text, TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, BackColor = Navy, ForeColor = Color.White, Font = new Font(Font, FontStyle.Bold) };
        button.FlatAppearance.BorderSize = 0; button.FlatAppearance.MouseOverBackColor = Color.FromArgb(42, 67, 105); button.Click += action; return button;
    }

    private static void Action(Control parent, string text, Color color, EventHandler action)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 34, Padding = new Padding(10, 0, 10, 0), Margin = new Padding(4), FlatStyle = FlatStyle.Flat, BackColor = color, ForeColor = Color.White, Cursor = Cursors.Hand };
        button.FlatAppearance.BorderSize = 0; button.Click += action; parent.Controls.Add(button);
    }

    private void SetPage(string heading, Control body) { title.Text = heading; content.Controls.Clear(); body.Dock = DockStyle.Fill; content.Controls.Add(body); }

    private void ShowHosts()
    {
        var page = new Panel { Padding = new Padding(22), BackColor = Pale };
        var actions = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48 };
        actions.Controls.Add(new Label { Text = "搜索:", AutoSize = true, Padding = new Padding(4, 9, 0, 0), ForeColor = Navy });
        search.TextChanged -= SearchChanged; search.TextChanged += SearchChanged; actions.Controls.Add(search);
        Action(actions, "清除搜索", Color.Gray, (_, _) => search.Clear()); Action(actions, "刷新", Blue, (_, _) => RefreshGrid());
        Action(actions, "手动添加", Green, (_, _) => ManualAdd()); Action(actions, "删除选中", Red, (_, _) => DeleteSelected());
        Action(actions, "按 IP 删除", Red, (_, _) => DeleteIp()); Action(actions, "按域名删除", Red, (_, _) => DeleteDomain());
        Action(actions, "清理文件", Color.Gray, (_, _) => CleanHosts()); Action(actions, "刷新 DNS", Color.MediumPurple, (_, _) => FlushDns());
        ConfigureGrid(); page.Controls.Add(grid); page.Controls.Add(actions); SetPage("Hosts 列表", page); RefreshGrid();
    }

    private void ConfigureGrid()
    {
        if (grid.Columns.Count != 0) return;
        grid.Dock = DockStyle.Fill; grid.ReadOnly = true; grid.AllowUserToAddRows = false; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.MultiSelect = true; grid.AutoGenerateColumns = false; grid.RowHeadersVisible = false; grid.BackgroundColor = Color.White; grid.BorderStyle = BorderStyle.None; grid.EnableHeadersVisualStyles = false; grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(225, 233, 245); grid.ColumnHeadersDefaultCellStyle.ForeColor = Navy; grid.ColumnHeadersHeight = 38; grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(214, 229, 255); grid.DefaultCellStyle.SelectionForeColor = Navy; grid.RowTemplate.Height = 32; grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 253);
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "行号", DataPropertyName = nameof(HostEntryFinal.LineNumber), Width = 80 }); grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "IP 地址", DataPropertyName = nameof(HostEntryFinal.Ip), Width = 180 }); grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "域名", DataPropertyName = nameof(HostEntryFinal.Domain), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill }); grid.ColumnHeaderMouseClick += SortHeader;
    }

    private void Batch()
    {
        var page = new TableLayoutPanel { Padding = new Padding(24), BackColor = Pale, RowCount = 3, ColumnCount = 1 }; page.RowStyles.Add(new RowStyle(SizeType.Absolute, 125)); page.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); page.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        page.Controls.Add(new Label { Dock = DockStyle.Fill, BackColor = Color.FromArgb(232, 240, 254), ForeColor = Navy, Padding = new Padding(16, 10, 12, 6), Text = "批量添加规则\r\n每行一条：IP 域名 / 域名 IP，两段均可写 URL\r\n示例 1：192.168.1.10  app.example.com\r\n示例 2：http://app.example.com/  192.0.2.10 → 192.0.2.10 app.example.com\r\n空行和 # 注释会忽略；绿色有效，红色错误。" }, 0, 0);
        batch.Dock = DockStyle.Fill; batch.Font = new Font("Consolas", 11); batch.BorderStyle = BorderStyle.FixedSingle; batch.WordWrap = false; batch.TextChanged -= BatchChanged; batch.TextChanged += BatchChanged; page.Controls.Add(batch, 0, 1);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft }; Action(buttons, "添加到系统 Hosts", Green, (_, _) => AddBatch()); Action(buttons, "清空文本框", Color.Gray, (_, _) => batch.Clear()); page.Controls.Add(buttons, 0, 2); SetPage("批量添加", page); HighlightBatch();
    }

    private void BatchChanged(object? sender, EventArgs e) => HighlightBatch();
    private void HighlightBatch()
    {
        var pos = batch.SelectionStart; var len = batch.SelectionLength; batch.SuspendLayout(); var offset = 0; foreach (var line in batch.Lines) { var text = line.Trim(); batch.Select(offset, line.Length); batch.SelectionColor = text.Length == 0 || text.StartsWith('#') ? Color.Gray : HostsServiceFinal.TryParsePair(text, out _) ? Green : Red; offset += line.Length + 1; } batch.Select(Math.Min(pos, batch.TextLength), Math.Min(len, Math.Max(0, batch.TextLength - pos))); batch.ResumeLayout();
        status.Text = $"有效 {batch.Lines.Count(line => HostsServiceFinal.TryParsePair(line.Trim(), out _))} 条，错误 {batch.Lines.Count(line => line.Trim().Length > 0 && !line.Trim().StartsWith('#') && !HostsServiceFinal.TryParsePair(line.Trim(), out _))} 条";
    }
    private void AddBatch()
    {
        var invalid = batch.Lines.Count(line => line.Trim().Length > 0 && !line.Trim().StartsWith('#') && !HostsServiceFinal.TryParsePair(line.Trim(), out _)); if (invalid > 0) { MessageBox.Show(this, $"存在 {invalid} 行错误，请修正红色内容。", "格式检查", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        var pairs = service.ParseInput(batch.Text); if (pairs.Count == 0) { MessageBox.Show(this, "文本框为空，请先粘贴内容。", "提示"); return; } try { var count = service.Add(pairs); status.Text = $"成功添加 {count} 条，重复项已跳过"; MessageBox.Show(this, $"成功添加 {count} 条记录。", "完成"); } catch (Exception ex) { Error(ex); }
    }

    private void Profiles()
    {
        var page = new TableLayoutPanel { Padding = new Padding(24), BackColor = Pale, RowCount = 3, ColumnCount = 1 }; page.RowStyles.Add(new RowStyle(SizeType.Absolute, 64)); page.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); page.RowStyles.Add(new RowStyle(SizeType.Absolute, 105));
        page.Controls.Add(new Label { Dock = DockStyle.Fill, BackColor = Color.FromArgb(232, 240, 254), ForeColor = Navy, Padding = new Padding(15, 10, 10, 5), Text = "把不同用途的 Hosts 文件保存为命名配置，需要时选择配置并切换到系统 Hosts。\r\n切换前会自动备份当前系统 Hosts。配置文件保存在 hosts_profiles 文件夹。" }, 0, 0);
        var list = new ListBox { Dock = DockStyle.Fill, DisplayMember = nameof(HostsProfile.Name), Font = new Font("Microsoft YaHei UI", 10) }; void Reload() { list.Items.Clear(); foreach (var profile in profiles.GetProfiles()) list.Items.Add(profile); status.Text = $"共 {list.Items.Count} 个 Hosts 配置"; } Reload(); page.Controls.Add(list, 0, 1);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true };
        Action(buttons, "保存当前为配置", Green, (_, _) => SaveCurrentProfile(Reload)); Action(buttons, "导入 Hosts 文件", Blue, (_, _) => ImportProfile(Reload)); Action(buttons, "切换到系统 Hosts", Red, (_, _) => ActivateProfile(list, Reload)); Action(buttons, "编辑配置", Color.FromArgb(108, 117, 125), (_, _) => EditProfile(list)); Action(buttons, "导出配置", Color.FromArgb(13, 110, 253), (_, _) => ExportProfile(list)); Action(buttons, "删除配置", Color.FromArgb(220, 53, 69), (_, _) => DeleteProfile(list, Reload));
        page.Controls.Add(buttons, 0, 2); SetPage("Hosts 配置切换", page);
    }

    private void SaveCurrentProfile(Action reload)
    {
        var name = InputDialog.Show(this, "保存 Hosts 配置", "输入配置名称，例如：办公网络、测试环境、生产环境："); if (name is null) return;
        try { profiles.SaveCurrent(name); reload(); status.Text = $"已保存配置：{name}"; } catch (Exception ex) { Error(ex); }
    }
    private void ImportProfile(Action reload)
    {
        using var dialog = new OpenFileDialog { Title = "选择 Hosts 文件", Filter = "Hosts/文本文件 (*.hosts;*.txt)|*.hosts;*.txt|所有文件 (*.*)|*.*" }; if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var name = InputDialog.Show(this, "命名 Hosts 配置", "输入这个 Hosts 文件的配置名称："); if (name is null) return;
        try { profiles.Import(dialog.FileName, name); reload(); status.Text = $"已导入配置：{name}"; } catch (Exception ex) { Error(ex); }
    }
    private void ActivateProfile(ListBox list, Action reload)
    {
        if (list.SelectedItem is not HostsProfile profile) { MessageBox.Show(this, "请先选择一个配置。", "提示"); return; }
        if (MessageBox.Show(this, $"确定切换到“{profile.Name}”吗？当前系统 Hosts 会先备份。", "确认切换", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try { profiles.Activate(profile); reload(); RefreshGrid(); status.Text = $"已切换到配置：{profile.Name}"; } catch (Exception ex) { Error(ex); }
    }
    private void EditProfile(ListBox list) { if (list.SelectedItem is HostsProfile profile) try { profiles.Open(profile); } catch (Exception ex) { Error(ex); } else MessageBox.Show(this, "请先选择一个配置。", "提示"); }
    private void ExportProfile(ListBox list)
    {
        if (list.SelectedItem is not HostsProfile profile) { MessageBox.Show(this, "请先选择一个配置。", "提示"); return; }
        using var dialog = new SaveFileDialog { FileName = profile.Name + ".hosts", Filter = "Hosts 文件 (*.hosts;*.txt)|*.hosts;*.txt|所有文件 (*.*)|*.*" }; if (dialog.ShowDialog(this) == DialogResult.OK) try { profiles.Export(profile, dialog.FileName); status.Text = "配置已导出"; } catch (Exception ex) { Error(ex); }
    }
    private void DeleteProfile(ListBox list, Action reload)
    {
        if (list.SelectedItem is not HostsProfile profile) { MessageBox.Show(this, "请先选择一个配置。", "提示"); return; }
        if (MessageBox.Show(this, $"确定删除配置“{profile.Name}”吗？", "确认删除", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) { try { profiles.Delete(profile); reload(); } catch (Exception ex) { Error(ex); } }
    }

    private void Backups()
    {
        var page = new TableLayoutPanel { Padding = new Padding(24), BackColor = Pale, RowCount = 3, ColumnCount = 1 }; page.RowStyles.Add(new RowStyle(SizeType.Absolute, 92)); page.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); page.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        var settings = new GroupBox { Text = "备份保留设置", Dock = DockStyle.Fill, ForeColor = Navy, Padding = new Padding(12) }; var limited = new RadioButton { Text = "保留最近", AutoSize = true, Checked = !BackupSettings.KeepAll, Location = new Point(18, 36) }; var count = new NumericUpDown { Minimum = 1, Maximum = 9999, Value = BackupSettings.RetentionCount, Width = 76, Location = new Point(112, 34) }; var unit = new Label { Text = "份", AutoSize = true, Location = new Point(194, 38) }; var all = new RadioButton { Text = "保留全部", AutoSize = true, Checked = BackupSettings.KeepAll, Location = new Point(250, 36) }; var save = new Button { Text = "保存设置", Width = 96, Height = 30, Location = new Point(365, 29), BackColor = Blue, ForeColor = Color.White, FlatStyle = FlatStyle.Flat }; save.FlatAppearance.BorderSize = 0; limited.CheckedChanged += (_, _) => count.Enabled = limited.Checked; count.Enabled = limited.Checked; settings.Controls.Add(limited); settings.Controls.Add(count); settings.Controls.Add(unit); settings.Controls.Add(all); settings.Controls.Add(save);
        var list = new ListBox { Dock = DockStyle.Fill, DisplayMember = nameof(FileInfo.Name) }; void Reload() { list.Items.Clear(); foreach (var file in service.GetBackups()) list.Items.Add(file); status.Text = $"共 {list.Items.Count} 个备份"; } Reload(); save.Click += (_, _) => { try { BackupSettings.Save(all.Checked, (int)count.Value); var removed = service.ApplyRetention(); Reload(); status.Text = all.Checked ? "已设置保留全部备份" : $"保留最近 {count.Value} 份，清理 {removed} 份"; } catch (Exception ex) { Error(ex); } };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true }; Action(buttons, "还原选中备份", Blue, (_, _) => { if (list.SelectedItem is not FileInfo file) { MessageBox.Show(this, "请先选择备份。", "提示"); return; } try { service.Restore(file); Reload(); } catch (Exception ex) { Error(ex); } }); Action(buttons, "导出当前 Hosts", Green, (_, _) => ExportCurrent()); Action(buttons, "导出选中备份", Blue, (_, _) => ExportSelected(list)); Action(buttons, "导出全部备份", Color.MediumPurple, (_, _) => ExportAll()); page.Controls.Add(settings, 0, 0); page.Controls.Add(list, 0, 1); page.Controls.Add(buttons, 0, 2); SetPage("备份设置、还原与导出", page);
    }
    private void ExportCurrent() { using var dialog = new SaveFileDialog { FileName = $"hosts_{DateTime.Now:yyyyMMdd_HHmmss}.txt", Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*" }; if (dialog.ShowDialog(this) == DialogResult.OK) try { File.Copy(service.HostsPath, dialog.FileName, true); status.Text = "当前 Hosts 已导出"; } catch (Exception ex) { Error(ex); } }
    private void ExportSelected(ListBox list) { if (list.SelectedItem is not FileInfo file) { MessageBox.Show(this, "请先选择备份。", "提示"); return; } using var dialog = new SaveFileDialog { FileName = file.Name, Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*" }; if (dialog.ShowDialog(this) == DialogResult.OK) try { File.Copy(file.FullName, dialog.FileName, true); status.Text = "备份已导出"; } catch (Exception ex) { Error(ex); } }
    private void ExportAll() { using var dialog = new FolderBrowserDialog { Description = "选择全部备份导出目录", UseDescriptionForTitle = true }; if (dialog.ShowDialog(this) != DialogResult.OK) return; try { var files = service.GetBackups(); foreach (var file in files) File.Copy(file.FullName, Path.Combine(dialog.SelectedPath, file.Name), true); status.Text = $"已导出 {files.Count} 个备份"; } catch (Exception ex) { Error(ex); } }

    private void Help() => SetPage("使用说明", new Label { Dock = DockStyle.Fill, Padding = new Padding(30), BackColor = Pale, ForeColor = Navy, Font = new Font("Microsoft YaHei UI", 11), Text = "使用说明\r\n\r\nHosts 列表：查看、搜索、排序、添加和删除系统 Hosts。\r\n\r\n手动 / 批量添加：接受“IP 域名”或“域名 IP”；域名可写成 http:// 或 https:// URL，路径、端口和尾随斜杠会自动去掉。例如 http://app.example.com/  192.0.2.10 会写入 192.0.2.10 app.example.com。红色行会阻止添加。\r\n\r\nHosts 配置切换：导入不同用途的 Hosts 文件并命名，选择后切换到系统 Hosts。切换前会自动备份。\r\n\r\n备份设置 / 导出：设置保留数量，或选择保留全部；可导出当前 Hosts、单个备份或全部备份。" });

    private void SearchChanged(object? sender, EventArgs e) => ApplyView();
    private void SortHeader(object? sender, DataGridViewCellMouseEventArgs e) { if (e.ColumnIndex > 2) return; if (sortColumn == e.ColumnIndex) ascending = !ascending; else { sortColumn = e.ColumnIndex; ascending = true; } ApplyView(); }
    private void ApplyView() { IEnumerable<HostEntryFinal> view = entries; var query = search.Text.Trim(); if (query.Length > 0) view = view.Where(e => e.LineNumber.ToString().Contains(query) || e.Ip.Contains(query, StringComparison.OrdinalIgnoreCase) || e.Domain.Contains(query, StringComparison.OrdinalIgnoreCase)); view = sortColumn switch { 0 => ascending ? view.OrderBy(e => e.LineNumber) : view.OrderByDescending(e => e.LineNumber), 1 => ascending ? view.OrderBy(e => IpKey(e.Ip)) : view.OrderByDescending(e => IpKey(e.Ip)), 2 => ascending ? view.OrderBy(e => e.Domain, StringComparer.OrdinalIgnoreCase) : view.OrderByDescending(e => e.Domain, StringComparer.OrdinalIgnoreCase), _ => view.OrderBy(e => e.LineNumber) }; var rows = view.ToList(); grid.DataSource = null; grid.DataSource = rows; status.Text = query.Length == 0 ? $"共 {rows.Count} 条有效记录" : $"搜索“{query}”：{rows.Count} 条结果"; }
    private static long IpKey(string value) { if (!IPAddress.TryParse(value, out var ip)) return long.MaxValue; var bytes = ip.GetAddressBytes(); return ((long)bytes[0] << 24) | ((long)bytes[1] << 16) | ((long)bytes[2] << 8) | bytes[3]; }
    private void RefreshGrid() { try { entries = service.ReadEntries(); ApplyView(); } catch (Exception ex) { Error(ex); } }
    private void ManualAdd() { var text = InputDialog.Show(this, "手动添加", "输入“IP 域名”或“域名 IP”，也支持 http://域名/ 与 IP 混用："); if (text is null) return; try { service.Add(service.ParseInput(text)); RefreshGrid(); } catch (Exception ex) { Error(ex); } }
    private void DeleteSelected() { var lines = grid.SelectedRows.Cast<DataGridViewRow>().Select(row => Convert.ToInt32(row.Cells[0].Value)).ToList(); if (lines.Count == 0) return; try { service.DeleteLines(lines); RefreshGrid(); } catch (Exception ex) { Error(ex); } }
    private void DeleteIp() { var value = InputDialog.Show(this, "按 IP 删除", "输入 IPv4 地址："); if (value is not null) try { service.DeleteByIp(value); RefreshGrid(); } catch (Exception ex) { Error(ex); } }
    private void DeleteDomain() { var value = InputDialog.Show(this, "按域名删除", "输入域名关键词："); if (value is not null) try { service.DeleteByDomain(value); RefreshGrid(); } catch (Exception ex) { Error(ex); } }
    private void CleanHosts() { try { service.Clean(); RefreshGrid(); } catch (Exception ex) { Error(ex); } }
    private void FlushDns() { try { using var process = Process.Start(new ProcessStartInfo("ipconfig.exe", "/flushdns") { CreateNoWindow = true, UseShellExecute = false }); process?.WaitForExit(5000); status.Text = "DNS 缓存刷新完成"; } catch (Exception ex) { Error(ex); } }
    private void Error(Exception ex) => MessageBox.Show(this, ex.Message, "操作失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
}
