using System;
using System.IO;

namespace Homeform;

public static class PackLocations
{
    // A macOS application bundle is replaced by updates and must stay unmodified to keep its signature.
    public static bool InsideBundle(string path)
    {
        for (var directory = new DirectoryInfo(Path.GetFullPath(path)).Parent; directory != null; directory = directory.Parent)
            if (directory.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    // Where a file dialog opens: the last folder used, else the open project's folder, else Documents.
    public static string DialogDirectory(string? last, string? projectPath, string documents)
    {
        foreach (var candidate in new[] { last, projectPath == null ? null : Path.GetDirectoryName(Path.GetFullPath(projectPath)) })
            if (!string.IsNullOrEmpty(candidate) && Directory.Exists(candidate) && !InsideBundle(Path.Combine(candidate, "x"))) return candidate;
        return documents;
    }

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
