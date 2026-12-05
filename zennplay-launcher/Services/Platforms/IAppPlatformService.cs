using Avalonia.Platform.Storage;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using zennplay_launcher.Models;
using zennplay_launcher.Services.Platforms;

namespace zennplay_launcher.Services;

public interface IAppPlatformService
{
    // Filter file picker sesuai format OS
    IReadOnlyList<FilePickerFileType> GetExecutableFileFilters();

    // Validasi apakah target bisa dieksekusi di OS ini
    bool IsExecutable(string targetPath);

    // Resolusi metadata: Title, Executable/Target Path akhir (setelah dereference shortcut), dan Base Directory
    (string Title, string ResolvedTargetPath, string Directory) ResolveAppMetadata(string targetPath);

    // Deteksi root game directory untuk keperluan kalkulasi size & scanning
    string DetectRootAppDirectory(string resolvedTargetPath, string defaultDir);

    // Scan app terinstall
    List<ScannedAppModel> ScanInstalledApps();

    // Logika menjalankan game / program di OS bersangkutan
    Task<int?> LaunchAppAsync(string targetPath, string workingDir, string arguments, Guid appId);
    IAppProcessTracker CreateTracker(Guid appId, int rootPid);
}