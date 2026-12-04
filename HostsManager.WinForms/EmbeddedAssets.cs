using System.Reflection;

namespace HostsManager;

internal static class EmbeddedAssets
{
    private const string TemplateResource = "HostsManager.Template.hosts.txt";

    public static void Initialize(string dataDirectory)
    {
        var assembly = typeof(EmbeddedAssets).Assembly;
        Directory.CreateDirectory(dataDirectory);
        ExtractIfMissing(assembly, TemplateResource, Path.Combine(dataDirectory, "hosts.txt"));
    }

    private static void ExtractIfMissing(Assembly assembly, string resourceName, string destination)
    {
        if (File.Exists(destination)) return;
        using var source = assembly.GetManifestResourceStream(resourceName) ?? throw new InvalidOperationException($"嵌入资源不存在：{resourceName}");
        using var target = File.Create(destination);
        source.CopyTo(target);
    }
}
