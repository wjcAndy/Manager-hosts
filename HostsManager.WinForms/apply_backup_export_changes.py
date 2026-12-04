from pathlib import Path

root = Path(__file__).parent

(root / "BackupSettings.cs").write_text(r'''using Microsoft.Win32;

namespace HostsManager;

internal static class BackupSettings
{
    private const string RegistryPath = @"Software\HostsManager";
    private const string ModeName = "BackupRetentionMode";
    private const string CountName = "BackupRetentionCount";

    public static bool KeepAll
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryPath);
            return string.Equals(key?.GetValue(ModeName)?.ToString(), "All", StringComparison.OrdinalIgnoreCase);
        }
    }

    public static int RetentionCount
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryPath);
            return key?.GetValue(CountName) is int count ? Math.Clamp(count, 1, 9999) : 3;
        }
    }

    public static void Save(bool keepAll, int count)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RegistryPath);
        key.SetValue(ModeName, keepAll ? "All" : "Limited", RegistryValueKind.String);
        key.SetValue(CountName, Math.Clamp(count, 1, 9999), RegistryValueKind.DWord);
    }
}
''', encoding="utf-8")

service_path = root / "HostsService.cs"
service = service_path.read_text(encoding="utf-8")
old_retention = '''        var files = Directory.GetFiles(BackupDirectory, "hosts_backup_*.txt")
            .OrderByDescending(File.GetLastWriteTimeUtc).ToList();
        foreach (var old in files.Skip(3)) File.Delete(old);
        return path;
    }
'''
new_retention = '''        ApplyBackupRetention();
        return path;
    }

    public int ApplyBackupRetention()
    {
        if (BackupSettings.KeepAll) return 0;
        var files = Directory.GetFiles(BackupDirectory, "hosts_backup_*.txt")
            .OrderByDescending(File.GetLastWriteTimeUtc).ToList();
        var removed = 0;
        foreach (var old in files.Skip(BackupSettings.RetentionCount))
        {
            File.Delete(old);
            removed++;
        }
        return removed;
    }
'''
if old_retention not in service:
    raise SystemExit("HostsService retention block not found")
service = service.replace(old_retention, new_retention)
old_restore = '''        CreateBackup();
        File.Copy(backup.FullName, HostsPath, true);
'''
new_restore = '''        var backupContent = File.ReadAllBytes(backup.FullName);
        CreateBackup();
        File.WriteAllBytes(HostsPath, backupContent);
'''
if old_restore not in service:
    raise SystemExit("HostsService restore block not found")
service = service.replace(old_restore, new_restore)
service_path.write_text(service, encoding="utf-8")

project_path = root / "HostsManager.Sidebar.csproj"
project = project_path.read_text(encoding="utf-8")
needle = '    <Compile Include="HostsService.cs" />\n'
if 'BackupSettings.cs' not in project:
    if needle not in project:
        raise SystemExit("Project compile item not found")
    project = project.replace(needle, needle + '    <Compile Include="BackupSettings.cs" />\n')
project_path.write_text(project, encoding="utf-8")

form_path = root / "MainFormSidebar.cs"
form = form_path.read_text(encoding="utf-8")
start = form.index("    private void ShowBackupsPage()")
end = form.index("    private void ShowHelpPage()", start)
replacement = r'''    private void ShowBackupsPage()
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

'''
form = form[:start] + replacement + form[end:]
form_path.write_text(form, encoding="utf-8")
