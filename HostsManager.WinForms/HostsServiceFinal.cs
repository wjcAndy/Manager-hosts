using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace HostsManager;

public sealed record HostEntryFinal(int LineNumber, string OriginalLine, string Ip, string Domain);
public sealed record HostPairFinal(string Ip, string Domain);

public sealed class HostsServiceFinal
{
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex TokenSeparator = new(@"[\s,;]+", RegexOptions.Compiled);
    private static readonly Regex UrlScheme = new(@"^[a-z][a-z0-9+.-]*://", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    public string HostsPath { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");
    public string DataDirectory { get; } = AppContext.BaseDirectory;
    public string BackupDirectory => Path.Combine(DataDirectory, "hosts_backups");

    public HostsServiceFinal() => Directory.CreateDirectory(BackupDirectory);

    public List<HostEntryFinal> ReadEntries()
    {
        var result = new List<HostEntryFinal>();
        if (!File.Exists(HostsPath)) return result;
        var lines = File.ReadAllLines(HostsPath, Encoding.UTF8);
        for (var i = 0; i < lines.Length; i++)
        {
            var text = lines[i].Trim();
            if (text.Length == 0 || text.StartsWith('#')) continue;
            var comment = text.IndexOf('#'); if (comment >= 0) text = text[..comment].Trim();
            var parts = Whitespace.Split(text); if (parts.Length < 2) continue;
            if (!IPAddress.TryParse(parts[0], out var ip) || ip.AddressFamily != AddressFamily.InterNetwork) continue;
            result.Add(new HostEntryFinal(i + 1, lines[i], ip.ToString(), parts[1]));
        }
        return result;
    }

    public List<HostPairFinal> ParseInput(string text)
    {
        var result = new List<HostPairFinal>();
        foreach (var line in text.Replace("\r", "").Split('\n'))
            if (TryParsePair(line, out var pair)) result.Add(pair);
        return result;
    }

    public static bool TryParsePair(string line, out HostPairFinal pair)
    {
        pair = new HostPairFinal("", "");
        var text = line.Trim(); if (text.Length == 0 || text.StartsWith('#')) return false;
        // 以 # 开头的 token 视为行尾注释；URL 中的 #fragment 由 NormalizeToken 处理。
        var tokens = TokenSeparator.Split(text);
        var comment = Array.FindIndex(tokens, token => token.StartsWith('#'));
        var parts = comment >= 0 ? tokens[..comment] : tokens;
        if (parts.Length != 2) return false;
        var first = NormalizeToken(parts[0]); var second = NormalizeToken(parts[1]);
        if (first is null || second is null) return false;
        string ip; string domain;
        if (IsIpv4(first)) { ip = IPAddress.Parse(first).ToString(); domain = second; }
        else if (IsIpv4(second)) { ip = IPAddress.Parse(second).ToString(); domain = first; }
        else return false;
        if (!IsDomain(domain)) return false;
        pair = new HostPairFinal(ip, domain); return true;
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

    public static bool IsIpv4(string value) => IPAddress.TryParse(value, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork && ip.GetAddressBytes()[3] != 255;

    private static bool IsDomain(string value)
    {
        if (value.Length < 1 || value.Length > 253 || !value.Any(char.IsLetter) || value.StartsWith('.') || value.EndsWith('.') || value.Contains("..")) return false;
        return value.Split('.').All(label => label.Length is > 0 and <= 63 && char.IsLetterOrDigit(label[0]) && char.IsLetterOrDigit(label[^1]) && label.All(ch => char.IsLetterOrDigit(ch) || ch == '-'));
    }

    public string CreateBackup()
    {
        if (!File.Exists(HostsPath)) throw new FileNotFoundException("系统 Hosts 文件不存在。", HostsPath);
        Directory.CreateDirectory(BackupDirectory);
        var path = Path.Combine(BackupDirectory, $"hosts_backup_{DateTime.Now:yyyyMMdd_HHmmssfff}.txt");
        File.Copy(HostsPath, path, true); ApplyRetention(); return path;
    }

    public int ApplyRetention()
    {
        if (BackupSettings.KeepAll) return 0;
        var files = Directory.GetFiles(BackupDirectory, "hosts_backup_*.txt").OrderByDescending(File.GetLastWriteTimeUtc).ToList();
        var removed = 0; foreach (var file in files.Skip(BackupSettings.RetentionCount)) { File.Delete(file); removed++; } return removed;
    }

    public IReadOnlyList<FileInfo> GetBackups() => new DirectoryInfo(BackupDirectory).GetFiles("hosts_backup_*.txt").OrderByDescending(file => file.LastWriteTimeUtc).ToList();

    public int Add(IEnumerable<HostPairFinal> pairs)
    {
        var lines = File.Exists(HostsPath) ? File.ReadAllLines(HostsPath, Encoding.UTF8).ToList() : new List<string>();
        var existing = ReadEntries().Select(entry => $"{entry.Ip}|{entry.Domain}").ToHashSet(StringComparer.OrdinalIgnoreCase);
        var additions = pairs.Where(pair => existing.Add($"{pair.Ip}|{pair.Domain}")).ToList(); if (additions.Count == 0) return 0;
        CreateBackup(); lines.AddRange(additions.Select(pair => $"{pair.Ip}\t{pair.Domain}")); Write(lines); return additions.Count;
    }

    public int DeleteLines(IEnumerable<int> numbers)
    {
        var lines = File.ReadAllLines(HostsPath, Encoding.UTF8).ToList();
        var indexes = numbers.Distinct().Where(number => number > 0 && number <= lines.Count).Select(number => number - 1).OrderByDescending(index => index).ToList(); if (indexes.Count == 0) return 0;
        CreateBackup(); foreach (var index in indexes) lines.RemoveAt(index); Write(lines); return indexes.Count;
    }

    public int DeleteByIp(string ip) => DeleteLines(ReadEntries().Where(entry => entry.Ip.Equals(ip.Trim(), StringComparison.OrdinalIgnoreCase)).Select(entry => entry.LineNumber));
    public int DeleteByDomain(string value) => DeleteLines(ReadEntries().Where(entry => entry.Domain.Contains(value.Trim(), StringComparison.OrdinalIgnoreCase)).Select(entry => entry.LineNumber));

    public int Clean()
    {
        var lines = File.ReadAllLines(HostsPath, Encoding.UTF8).ToList(); var cleaned = lines.Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Trim()).ToList(); if (cleaned.SequenceEqual(lines)) return 0;
        CreateBackup(); Write(cleaned); return lines.Count - cleaned.Count;
    }

    public void Restore(FileInfo backup)
    {
        var bytes = File.ReadAllBytes(backup.FullName); CreateBackup(); File.WriteAllBytes(HostsPath, bytes);
    }

    private void Write(IEnumerable<string> lines) => File.WriteAllLines(HostsPath, lines, new UTF8Encoding(false));
}

