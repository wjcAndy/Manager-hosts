using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace HostsManager;

public sealed record HostEntry(int LineNumber, string OriginalLine, string Ip, string Domain);
public sealed record HostPair(string Ip, string Domain);

public sealed class HostsService
{
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex TokenSeparator = new(@"[\s,;]+", RegexOptions.Compiled);
    private static readonly Regex UrlScheme = new(@"^[a-z][a-z0-9+.-]*://", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public string HostsPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");
    public string DataDirectory { get; }
    public string TemplatePath => Path.Combine(AppContext.BaseDirectory, "hosts.txt");
    public string BackupDirectory => Path.Combine(DataDirectory, "hosts_backups");

    public HostsService()
    {
        // Keep the backups beside the executable so a portable copy remains self-contained.
        DataDirectory = AppContext.BaseDirectory;
        Directory.CreateDirectory(BackupDirectory);
    }

    public List<HostEntry> ReadEntries()
    {
        var result = new List<HostEntry>();
        if (!File.Exists(HostsPath)) return result;

        var lines = File.ReadAllLines(HostsPath, Encoding.UTF8);
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var text = line.Trim();
            if (text.Length == 0 || text.StartsWith('#')) continue;
            var comment = text.IndexOf('#');
            if (comment >= 0) text = text[..comment].Trim();
            var parts = Whitespace.Split(text);
            if (parts.Length < 2) continue;
            if (!IPAddress.TryParse(parts[0], out var ip) || ip.AddressFamily != AddressFamily.InterNetwork) continue;
            result.Add(new HostEntry(i + 1, line, ip.ToString(), parts[1]));
        }
        return result;
    }

    public List<string> ReadAllLines() => File.Exists(HostsPath)
        ? File.ReadAllLines(HostsPath, Encoding.UTF8).ToList()
        : new List<string>();

    public List<HostPair> ReadTemplateEntries()
    {
        if (!File.Exists(TemplatePath))
            throw new FileNotFoundException("未找到程序目录下的 hosts.txt。", TemplatePath);

        var result = new List<HostPair>();
        foreach (var line in File.ReadAllLines(TemplatePath, Encoding.UTF8))
        {
            if (TryParsePair(line, out var pair)) result.Add(pair);
        }
        return result;
    }

    public static List<HostPair> ParseManualInput(string input)
    {
        var result = new List<HostPair>();
        foreach (var part in input.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (TryParsePair(part, out var pair)) result.Add(pair);
        return result;
    }

    public string CreateBackup()
    {
        Directory.CreateDirectory(BackupDirectory);
        var path = Path.Combine(BackupDirectory, $"hosts_backup_{DateTime.Now:yyyyMMdd_HHmmssfff}.txt");
        File.Copy(HostsPath, path, true);
        ApplyBackupRetention();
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

    public IReadOnlyList<FileInfo> GetBackups() => Directory.Exists(BackupDirectory)
        ? new DirectoryInfo(BackupDirectory).GetFiles("hosts_backup_*.txt")
            .OrderByDescending(f => f.LastWriteTimeUtc).ToList()
        : Array.Empty<FileInfo>();

    public int AddEntries(IEnumerable<HostPair> pairs)
    {
        var lines = ReadAllLines();
        var existing = ReadEntries().Select(e => $"{e.Ip}|{e.Domain}").ToHashSet(StringComparer.OrdinalIgnoreCase);
        var additions = pairs.Where(p => existing.Add($"{p.Ip}|{p.Domain}")).ToList();
        if (additions.Count == 0) return 0;
        CreateBackup();
        lines.AddRange(additions.Select(p => $"{p.Ip}\t{p.Domain}"));
        WriteLines(lines);
        return additions.Count;
    }

    public int DeleteLines(IEnumerable<int> lineNumbers)
    {
        var wanted = lineNumbers.ToHashSet();
        var lines = ReadAllLines();
        var indexes = wanted.Where(n => n >= 1 && n <= lines.Count).Select(n => n - 1).OrderByDescending(n => n).ToList();
        if (indexes.Count == 0) return 0;
        CreateBackup();
        foreach (var index in indexes) lines.RemoveAt(index);
        WriteLines(lines);
        return indexes.Count;
    }

    public int DeleteByIp(string ip) => DeleteLines(ReadEntries().Where(e => e.Ip.Equals(ip.Trim(), StringComparison.OrdinalIgnoreCase)).Select(e => e.LineNumber));
    public int DeleteByDomain(string text) => DeleteLines(ReadEntries().Where(e => e.Domain.Contains(text.Trim(), StringComparison.OrdinalIgnoreCase)).Select(e => e.LineNumber));

    public int Clean()
    {
        var lines = ReadAllLines();
        var cleaned = lines.Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Trim()).ToList();
        if (cleaned.SequenceEqual(lines)) return 0;
        CreateBackup();
        WriteLines(cleaned);
        return lines.Count - cleaned.Count;
    }

    public void Restore(FileInfo backup)
    {
        if (!backup.Exists) throw new FileNotFoundException("备份文件不存在。", backup.FullName);
        var backupContent = File.ReadAllBytes(backup.FullName);
        CreateBackup();
        File.WriteAllBytes(HostsPath, backupContent);
    }

    private void WriteLines(IEnumerable<string> lines) => File.WriteAllLines(HostsPath, lines, new UTF8Encoding(false));

    public static bool TryParsePair(string line, out HostPair pair)
    {
        pair = new HostPair("", "");
        var text = line.Trim();
        if (text.Length == 0 || text.StartsWith('#')) return false;
        // 以 # 开头的 token 视为行尾注释；URL 中的 #fragment 由 NormalizeToken 处理。
        var tokens = TokenSeparator.Split(text);
        var comment = Array.FindIndex(tokens, token => token.StartsWith('#'));
        var parts = comment >= 0 ? tokens[..comment] : tokens;
        if (parts.Length != 2) return false;

        var first = NormalizeToken(parts[0]); var second = NormalizeToken(parts[1]);
        if (first is null || second is null) return false;

        string ipText, domain;
        if (IPAddress.TryParse(first, out var firstIp) && firstIp.AddressFamily == AddressFamily.InterNetwork)
        {
            ipText = firstIp.ToString(); domain = second;
        }
        else if (IPAddress.TryParse(second, out var secondIp) && secondIp.AddressFamily == AddressFamily.InterNetwork)
        {
            ipText = secondIp.ToString(); domain = first;
        }
        else return false;
        if (!IsValidDomain(domain)) return false;
        pair = new HostPair(ipText, domain);
        return true;
    }

    /// <summary>
    /// 把单个 token 规范化为纯 IPv4 或纯域名：去掉 URL 协议、用户信息、端口、路径、查询串和尾随点。
    /// 例如 http://app.example.com/ → app.example.com，app.example.com:3000 → app.example.com。
    /// </summary>
    public static string? NormalizeToken(string token)
    {
        var value = token.Trim().Trim('"', '\'');
        if (value.Length == 0) return null;
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeFtp))
        {
            value = uri.Host;
        }
        else
        {
            var scheme = UrlScheme.Match(value);
            if (scheme.Success) value = value[scheme.Length..];
            var end = value.IndexOfAny(new[] { '/', '\\', '?', '#' });
            if (end >= 0) value = value[..end];
            var at = value.LastIndexOf('@');
            if (at >= 0) value = value[(at + 1)..];
            var colon = value.LastIndexOf(':');
            if (colon > 0 && value[(colon + 1)..].All(char.IsDigit)) value = value[..colon];
        }
        value = value.Trim().Trim('.').Trim();
        return value.Length == 0 ? null : value;
    }

    private static bool IsValidDomain(string value)
    {
        if (value.Length is < 1 or > 253) return false;
        return value.Split('.').All(label => label.Length is > 0 and <= 63
            && char.IsLetterOrDigit(label[0]) && char.IsLetterOrDigit(label[^1])
            && label.All(ch => char.IsLetterOrDigit(ch) || ch == '-'));
    }
}






