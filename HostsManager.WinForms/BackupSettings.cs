using Microsoft.Win32;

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
