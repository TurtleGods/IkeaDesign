using System;
using System.IO;

namespace Homeform;

public static class PackLocations
{
    // Keep user-installed packs outside the macOS bundle, which app updates replace.
    public static string Root(string executable, bool mac, string? editorProject = null)
    {
        if (editorProject != null) return Path.Combine(Path.GetFullPath(editorProject), ".local-data");
        var directory = new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(executable))!);
        if (mac)
        {
            while (!directory.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
                directory = directory.Parent ?? throw new IOException("找不到應用程式套件位置。");
            directory = directory.Parent ?? throw new IOException("找不到應用程式所在資料夾。");
        }
        return directory.FullName;
    }
}
