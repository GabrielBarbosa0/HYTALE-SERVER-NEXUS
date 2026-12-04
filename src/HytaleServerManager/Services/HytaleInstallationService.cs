using HytaleServerManager.Models;

namespace HytaleServerManager.Services;

public sealed class HytaleInstallationService
{
    private static readonly string[] KnownParentFolders = ["Games", "Jogos", "Program Files", "Program Files (x86)"];

    public HytaleInstallation? FindInstallation(string? preferredPath = null)
    {
        var candidates = new List<string>();
        AddCandidate(candidates, preferredPath);
        AddCandidate(candidates, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Hytale"));
        AddCandidate(candidates, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Hytale"));

        foreach (var drive in GetReadyDrives())
        {
            AddCandidate(candidates, Path.Combine(drive.RootDirectory.FullName, "Hytale"));
            foreach (var parentName in KnownParentFolders)
            {
                var parent = Path.Combine(drive.RootDirectory.FullName, parentName);
                AddCandidate(candidates, parent);
                AddCandidate(candidates, Path.Combine(parent, "Hytale"));
                foreach (var child in GetHytaleDirectories(parent)) AddCandidate(candidates, child);
            }
        }

        foreach (var candidate in candidates)
        {
            var installation = Resolve(candidate);
            if (installation is not null) return installation;
        }

        return null;
    }

    public HytaleInstallation? Resolve(string? selectedPath)
    {
        if (string.IsNullOrWhiteSpace(selectedPath)) return null;

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(selectedPath.Trim().Trim('"'));
        }
        catch
        {
            return null;
        }

        var candidates = new List<string>();
        AddCandidate(candidates, fullPath);
        AddCandidate(candidates, Path.Combine(fullPath, "Hytale"));

        var current = Directory.Exists(fullPath)
            ? new DirectoryInfo(fullPath)
            : File.Exists(fullPath)
                ? new FileInfo(fullPath).Directory
                : null;
        for (var level = 0; current is not null && level < 8; level++, current = current.Parent)
            AddCandidate(candidates, current.FullName);

        foreach (var root in candidates)
        {
            var javaPath = Path.Combine(root, "install", "release", "package", "jre", "latest", "bin", "java.exe");
            var serverJarPath = Path.Combine(root, "install", "release", "package", "game", "latest", "Server", "HytaleServer.jar");
            var assetsPath = Path.Combine(root, "install", "release", "package", "game", "latest", "Assets.zip");
            if (!File.Exists(javaPath) || !File.Exists(serverJarPath) || !File.Exists(assetsPath)) continue;

            return new HytaleInstallation(root, javaPath, serverJarPath, assetsPath, GetUserDataRoot(root));
        }

        return null;
    }

    public static void Apply(AppSettings settings, HytaleInstallation installation)
    {
        settings.HytaleInstallationPath = installation.RootPath;
        settings.JavaPath = installation.JavaPath;
        settings.ServerJarPath = installation.ServerJarPath;
        settings.AssetsPath = installation.AssetsPath;

        if (installation.UserDataRoot is null) return;
        settings.SavesRootPath = Path.Combine(installation.UserDataRoot, "Saves");
        settings.ModsPath = Path.Combine(installation.UserDataRoot, "Mods");
        settings.PrefabCachePath = Path.Combine(installation.UserDataRoot, "PrefabCache");
        settings.EarlyPluginsPath = Path.Combine(installation.UserDataRoot, "EarlyPlugins");
    }

    private static string? GetUserDataRoot(string root)
    {
        var userData = Path.Combine(root, "UserData");
        if (Directory.Exists(userData)) return userData;

        var currentData = Path.Combine(root, "data", "pre-release");
        return Directory.Exists(currentData) ? currentData : null;
    }

    private static IEnumerable<DriveInfo> GetReadyDrives()
    {
        try
        {
            return DriveInfo.GetDrives()
                .Where(drive => drive.IsReady && drive.DriveType is DriveType.Fixed or DriveType.Removable)
                .ToArray();
        }
        catch
        {
            return [];
        }
    }

    private static IEnumerable<string> GetHytaleDirectories(string parent)
    {
        try
        {
            if (!Directory.Exists(parent)) return [];
            return Directory.EnumerateDirectories(parent)
                .Where(path => Path.GetFileName(path).Contains("Hytale", StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }
        catch
        {
            return [];
        }
    }

    private static void AddCandidate(List<string> candidates, string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        if (!candidates.Contains(path, StringComparer.OrdinalIgnoreCase)) candidates.Add(path);
    }
}

public sealed record HytaleInstallation(
    string RootPath,
    string JavaPath,
    string ServerJarPath,
    string AssetsPath,
    string? UserDataRoot);
