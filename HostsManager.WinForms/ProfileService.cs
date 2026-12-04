using System.Diagnostics;

namespace HostsManager;

public sealed record HostsProfile(string Name, string FullPath, long Length, DateTime LastWriteTime);

public sealed class ProfileService
{
    public string ProfilesDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "hosts_profiles");
    public string HostsPath { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");
    private readonly HostsServiceFinal hosts;

    public ProfileService(HostsServiceFinal hosts)
    {
        this.hosts = hosts;
        Directory.CreateDirectory(ProfilesDirectory);
    }

    public IReadOnlyList<HostsProfile> GetProfiles() => new DirectoryInfo(ProfilesDirectory)
        .GetFiles("*.hosts")
        .OrderBy(file => file.Name, StringComparer.OrdinalIgnoreCase)
        .Select(file => new HostsProfile(Path.GetFileNameWithoutExtension(file.Name), file.FullName, file.Length, file.LastWriteTime))
        .ToList();

    public HostsProfile SaveCurrent(string name)
    {
        if (!File.Exists(HostsPath)) throw new FileNotFoundException("系统 Hosts 文件不存在。", HostsPath);
        var profile = GetProfilePath(name);
        File.Copy(HostsPath, profile, true);
        return ToProfile(profile);
    }

    public HostsProfile Import(string sourcePath, string name)
    {
        if (!File.Exists(sourcePath)) throw new FileNotFoundException("选择的 Hosts 文件不存在。", sourcePath);
        var profile = GetProfilePath(name);
        File.Copy(sourcePath, profile, true);
        return ToProfile(profile);
    }

    public void Activate(HostsProfile profile)
    {
        if (!File.Exists(profile.FullPath)) throw new FileNotFoundException("配置文件不存在。", profile.FullPath);
        var bytes = File.ReadAllBytes(profile.FullPath);
        hosts.CreateBackup();
        File.WriteAllBytes(HostsPath, bytes);
    }

    public void Export(HostsProfile profile, string destination) => File.Copy(profile.FullPath, destination, true);
    public void Delete(HostsProfile profile) => File.Delete(profile.FullPath);
    public void Open(HostsProfile profile) => Process.Start(new ProcessStartInfo("notepad.exe", $"\"{profile.FullPath}\"") { UseShellExecute = true });

    private string GetProfilePath(string name)
    {
        var cleaned = string.Join("_", name.Trim().Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
        if (string.IsNullOrWhiteSpace(cleaned) || cleaned is "." or "..") throw new ArgumentException("配置名称不能为空，且不能只使用点号。", nameof(name));
        return Path.Combine(ProfilesDirectory, cleaned + ".hosts");
    }

    private static HostsProfile ToProfile(string path)
    {
        var file = new FileInfo(path);
        return new HostsProfile(Path.GetFileNameWithoutExtension(file.Name), file.FullName, file.Length, file.LastWriteTime);
    }
}
