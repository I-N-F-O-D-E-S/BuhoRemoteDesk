using System.Diagnostics;
using BuhoRemoteDesk.Core.Interfaces;
using Microsoft.Win32;

namespace BuhoRemoteDesk.Infrastructure.SystemIntegration;

/// <summary>
/// Gestiona el inicio automático con Windows (HKCU Run) y la instalación local de BuhoRemoteDesk.
/// </summary>
public sealed class WindowsIntegrationService : IWindowsIntegrationService
{
    private const string RunRegistryKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string AppRegistryName = "BuhoRemoteDesk";
    private const string ExeFileName = "BuhoRemoteDesk.App.exe";

    public string InstallDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs",
        "BuhoRemoteDesk");

    public bool IsStartupEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, writable: false);
            return key?.GetValue(AppRegistryName) is string val && !string.IsNullOrWhiteSpace(val);
        }
        catch
        {
            return false;
        }
    }

    public void SetStartupEnabled(bool enabled, string? executablePath = null)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, writable: true)
                        ?? Registry.CurrentUser.CreateSubKey(RunRegistryKey, writable: true);

        if (!enabled)
        {
            key.DeleteValue(AppRegistryName, throwOnMissingValue: false);
            return;
        }

        string targetExe = executablePath
                           ?? (IsInstalled() ? Path.Combine(InstallDirectory, ExeFileName) : GetCurrentExecutablePath());

        key.SetValue(AppRegistryName, $"\"{targetExe}\" --minimized");
    }

    public bool IsInstalled()
    {
        return File.Exists(Path.Combine(InstallDirectory, ExeFileName));
    }

    public string InstallApplication(bool enableStartup)
    {
        string sourceDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string destDir = InstallDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (!string.Equals(sourceDir, destDir, StringComparison.OrdinalIgnoreCase))
        {
            CopyDirectory(sourceDir, destDir);
        }

        string installedExe = Path.Combine(destDir, ExeFileName);
        CreateStartMenuShortcut(installedExe);

        if (enableStartup)
        {
            SetStartupEnabled(true, installedExe);
        }

        return installedExe;
    }

    public void UninstallApplication()
    {
        SetStartupEnabled(false);

        string shortcutPath = GetStartMenuShortcutPath();
        if (File.Exists(shortcutPath))
        {
            File.Delete(shortcutPath);
        }

        string currentDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string destDir = InstallDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (!string.Equals(currentDir, destDir, StringComparison.OrdinalIgnoreCase) && Directory.Exists(destDir))
        {
            Directory.Delete(destDir, recursive: true);
        }
    }

    private static string GetCurrentExecutablePath()
    {
        string? processPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(processPath) && processPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            return processPath;
        }
        return Path.Combine(AppContext.BaseDirectory, ExeFileName);
    }

    private static void CopyDirectory(string sourceDir, string destinationDir)
    {
        Directory.CreateDirectory(destinationDir);
        foreach (string file in Directory.GetFiles(sourceDir))
        {
            string destFile = Path.Combine(destinationDir, Path.GetFileName(file));
            File.Copy(file, destFile, overwrite: true);
        }

        foreach (string subDir in Directory.GetDirectories(sourceDir))
        {
            string destSubDir = Path.Combine(destinationDir, Path.GetFileName(subDir));
            CopyDirectory(subDir, destSubDir);
        }
    }

    private static string GetStartMenuShortcutPath()
    {
        string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        return Path.Combine(programs, "BuhoRemoteDesk.lnk");
    }

    private static void CreateStartMenuShortcut(string targetExe)
    {
        try
        {
            string shortcutPath = GetStartMenuShortcutPath();
            string workDir = Path.GetDirectoryName(targetExe) ?? AppContext.BaseDirectory;
            string script =
                $"$ws = New-Object -ComObject WScript.Shell; " +
                $"$s = $ws.CreateShortcut('{EscapePs(shortcutPath)}'); " +
                $"$s.TargetPath = '{EscapePs(targetExe)}'; " +
                $"$s.WorkingDirectory = '{EscapePs(workDir)}'; " +
                $"$s.Description = 'BuhoRemoteDesk - Control Remoto y Telemetria'; " +
                $"$s.Save()";

            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -WindowStyle Hidden -Command \"{script}\"",
                CreateNoWindow = true,
                UseShellExecute = false
            });
            proc?.WaitForExit(5000);
        }
        catch
        {
            // No bloquear instalación si las políticas impiden crear accesos directos
        }
    }

    private static string EscapePs(string value) => value.Replace("'", "''");
}
