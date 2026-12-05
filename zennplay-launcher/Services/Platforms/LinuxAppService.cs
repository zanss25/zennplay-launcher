using Avalonia.Platform.Storage;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using zennplay_launcher.Models;

namespace zennplay_launcher.Services.Platforms;

[System.Runtime.Versioning.SupportedOSPlatform("linux")]
public class LinuxAppService : IAppPlatformService
{
    private static readonly HashSet<string> SubfolderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "binaries", "x86_64", "x86", "release", "shipping"
    };

    public IReadOnlyList<FilePickerFileType> GetExecutableFileFilters() =>
        new List<FilePickerFileType>
        {
            new("Linux Applications (*.AppImage, *.sh, *.desktop, Binaries)")
            {
                Patterns = new[] { "*.AppImage", "*.sh", "*.desktop", "*.bin" }
            },
            FilePickerFileTypes.All
        };

    public bool IsExecutable(string targetPath)
    {
        if (string.IsNullOrWhiteSpace(targetPath) || !File.Exists(targetPath))
            return false;

        string ext = Path.GetExtension(targetPath).ToLowerInvariant();
        if (ext is ".appimage" or ".sh" or ".desktop" or ".bin")
            return true;

        var mode = File.GetUnixFileMode(targetPath);
        return mode.HasFlag(UnixFileMode.UserExecute) ||
               mode.HasFlag(UnixFileMode.GroupExecute) ||
               mode.HasFlag(UnixFileMode.OtherExecute);
    }

    public (string Title, string ResolvedTargetPath, string Directory) ResolveAppMetadata(string targetPath)
    {
        string finalPath = targetPath;
        string workingDir = string.Empty;
        string title = Path.GetFileNameWithoutExtension(targetPath);

        if (Path.GetExtension(targetPath).Equals(".desktop", StringComparison.OrdinalIgnoreCase))
        {
            var desktopInfo = ParseDesktopFile(targetPath);
            if (!string.IsNullOrWhiteSpace(desktopInfo.ExecPath))
                finalPath = desktopInfo.ExecPath;
            if (!string.IsNullOrWhiteSpace(desktopInfo.WorkingDirectory))
                workingDir = desktopInfo.WorkingDirectory;
            if (!string.IsNullOrWhiteSpace(desktopInfo.Name))
                title = desktopInfo.Name;
        }

        if (string.IsNullOrWhiteSpace(workingDir))
        {
            workingDir = Path.GetDirectoryName(finalPath) ?? string.Empty;
        }

        return (title, finalPath, workingDir);
    }

    public string DetectRootAppDirectory(string resolvedTargetPath, string defaultDir)
    {
        if (string.IsNullOrWhiteSpace(resolvedTargetPath))
            return defaultDir;

        string? dirName = Path.GetDirectoryName(resolvedTargetPath);

        string targetPath = !string.IsNullOrWhiteSpace(dirName) 
            ? dirName 
            : (!string.IsNullOrWhiteSpace(defaultDir) ? defaultDir : string.Empty);

        if (string.IsNullOrWhiteSpace(targetPath))
            return defaultDir;

        try
        {
            var currentDirInfo = new DirectoryInfo(targetPath);

            while (currentDirInfo != null && currentDirInfo.Parent != null)
            {
                if (SubfolderNames.Contains(currentDirInfo.Name))
                {
                    currentDirInfo = currentDirInfo.Parent;
                }
                else
                {
                    break;
                }
            }

            return currentDirInfo?.FullName ?? defaultDir;
        }
        catch
        {
            return defaultDir;
        }
    }

    public List<ScannedAppModel> ScanInstalledApps()
    {
        var scanner = new LinuxAppScanner();
        return scanner.GetInstalledApps();
    }

    public Task<int?> LaunchAppAsync(string targetPath, string workingDir, string arguments, Guid appId)
    {
        var psi = new ProcessStartInfo
        {
            FileName = targetPath,
            WorkingDirectory = workingDir,
            Arguments = arguments,
            UseShellExecute = false // wajib agar Environment dipakai
        };

        if (appId != Guid.Empty)
            psi.Environment["ZENN_APP_ID"] = appId.ToString();

        using var p = Process.Start(psi);
        return Task.FromResult<int?>(p?.Id);
    }

    public IAppProcessTracker CreateTracker(Guid appId, int rootPid) => new LinuxProcessTracker(appId, rootPid);

    private static (string Name, string ExecPath, string WorkingDirectory) ParseDesktopFile(string path)
    {
        string name = string.Empty;
        string exec = string.Empty;
        string workingDir = string.Empty;

        try
        {
            foreach (var line in File.ReadLines(path))
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("Name=", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(name))
                {
                    name = trimmed[5..];
                }
                else if (trimmed.StartsWith("Exec=", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(exec))
                {
                    string rawExec = trimmed[5..];
                    // Bersihkan argument spesifikasi freedesktop (seperti %u, %f, %F)
                    exec = rawExec.Split('%')[0].Trim().Trim('"');
                }
                else if (trimmed.StartsWith("Path=", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(workingDir))
                {
                    workingDir = trimmed[5..].Trim().Trim('"');
                }
            }
        }
        catch { }

        return (name, exec, workingDir);
    }
}