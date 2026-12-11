using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Homeform;

public sealed record StagedApplication(string Stage, string Target, string[] Entries, string Executable, bool Mac);

public static class ApplicationUpdater
{
    public static readonly string[] WindowsEntries = { "Homeform-Windows.exe", "Homeform-Windows.pck", "data_Homeform_windows_x86_64" };

    // Stage beside the installation: fail on a read-only installation before quitting.
    public static StagedApplication Stage(string zip, string executable, bool mac)
    {
        executable = Path.GetFullPath(executable);
        string target = Path.GetDirectoryName(executable)!;
        if (mac)
        {
            var bundle = new DirectoryInfo(target);
            while (!bundle.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
                bundle = bundle.Parent ?? throw new IOException("找不到 macOS 應用程式套件。");
            target = bundle.FullName;
            if (target.Contains("/AppTranslocation/", StringComparison.Ordinal))
                throw new IOException("請先將應用程式移至 Applications 後再更新。");
        }
        else if (Path.GetFileName(executable) != WindowsEntries[0])
            throw new IOException("請從正式匯出的 Homeform-Windows.exe 執行主程式更新。");
        string parent = mac ? Path.GetDirectoryName(target)! : target;
        string staging = Path.Combine(parent, ".homeform-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            using var archive = ZipFile.OpenRead(zip);
            if (archive.Entries.Count > 30000) throw new InvalidDataException("更新檔包含過多檔案。");
            string? bundleName = null;
            long total = 0;
            var paths = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in archive.Entries)
            {
                var parts = entry.FullName.TrimEnd('/').Split('/');
                if (parts.Any(p => string.IsNullOrWhiteSpace(p) || p is "." or ".." || p.EndsWith('.') || p.EndsWith(' ')
                    || p.Any(c => char.IsControl(c) || "\\:<>\"|?*".Contains(c)))
                    || !paths.Add(entry.FullName.TrimEnd('/')) || ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000)
                    throw new InvalidDataException("更新檔包含不安全路徑或連結。");
                if (mac)
                {
                    bundleName ??= parts[0];
                    if (!bundleName.EndsWith(".app", StringComparison.Ordinal) || parts[0] != bundleName)
                        throw new InvalidDataException("更新 ZIP 必須只包含一個 .app。");
                }
                else if (!WindowsEntries.Contains(parts[0], StringComparer.Ordinal))
                    throw new InvalidDataException("更新檔包含非主程式檔案。");
                if ((total += entry.Length) > 3L * 1024 * 1024 * 1024) throw new InvalidDataException("更新解壓縮大小超出限制。");
                string path = Path.Combine(staging, Path.Combine(parts));
                if (entry.FullName.EndsWith('/')) { Directory.CreateDirectory(path); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                entry.ExtractToFile(path);
                if (mac && !OperatingSystem.IsWindows())
                {
                    int mode = (entry.ExternalAttributes >> 16) & 0x1FF;
                    if (mode != 0) File.SetUnixFileMode(path, (UnixFileMode)mode);
                }
            }
            if (mac)
            {
                string bundle = Path.Combine(staging, bundleName ?? "missing");
                string binaryName = Path.GetFileName(executable);
                if (!File.Exists(Path.Combine(bundle, "Contents", "Info.plist"))
                    || !File.Exists(Path.Combine(bundle, "Contents", "MacOS", binaryName)))
                    throw new InvalidDataException("macOS 更新缺少應用程式執行檔。");
                return new(bundle, target, new[] { Path.GetFileName(target) }, executable, true);
            }
            if (!File.Exists(Path.Combine(staging, WindowsEntries[0])) || !File.Exists(Path.Combine(staging, WindowsEntries[1]))
                || !File.Exists(Path.Combine(staging, WindowsEntries[2], "Homeform.dll")))
                throw new InvalidDataException("Windows 更新缺少 EXE、PCK 或 .NET 程式檔。");
            foreach (string name in WindowsEntries)
            {
                string path = Path.Combine(target, name);
                if ((File.Exists(path) || Directory.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("主程式安裝路徑含有連結，請手動更新。");
            }
            return new(staging, target, WindowsEntries, executable, false);
        }
        catch { Directory.Delete(staging, true); throw; }
    }

    public static async Task StartAsync(StagedApplication app, string cache, string? project)
    {
        Directory.CreateDirectory(cache);
        string job = Path.Combine(cache, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(job);
        string ready = Path.Combine(job, "ready"), started = Path.Combine(job, "started");
        string result = Path.Combine(cache, "last-result.txt");
        var info = new ProcessStartInfo { UseShellExecute = false, CreateNoWindow = true };
        if (app.Mac)
        {
            string script = Path.Combine(job, "update.sh");
            File.WriteAllText(script, MacScript, new UTF8Encoding(false));
            info.FileName = "/bin/sh";
            foreach (string arg in new[] { script, Environment.ProcessId.ToString(), app.Stage, app.Target,
                ready, started, result, project ?? "", Path.Combine(job, "updater.log"), app.Executable }) info.ArgumentList.Add(arg);
        }
        else
        {
            string script = Path.Combine(job, "update.ps1"), plan = Path.Combine(job, "plan.json");
            File.WriteAllText(script, WindowsScript, new UTF8Encoding(true));
            File.WriteAllText(plan, JsonSerializer.Serialize(new { ProcessId = Environment.ProcessId, app.Stage, app.Target,
                app.Entries, app.Executable, Ready = ready, Started = started, Result = result, Project = project ?? "" }));
            info.FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
            foreach (string arg in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", script, plan }) info.ArgumentList.Add(arg);
        }
        using var process = Process.Start(info) ?? throw new IOException("無法啟動更新器。");
        for (int i = 0; i < 100; i++)
        {
            if (File.Exists(started)) return;
            if (process.HasExited) throw new IOException("更新器啟動失敗。請確認安裝資料夾的寫入權限。");
            await Task.Delay(50);
        }
        process.Kill();
        throw new IOException("更新器沒有回應，應用程式將保持開啟。");
    }

    // Only the three application-owned entries are moved; user projects are untouched.
    public const string WindowsScript = """
param([string]$Plan)
$ErrorActionPreference = 'Stop'
$p = Get-Content -LiteralPath $Plan -Raw | ConvertFrom-Json
$log = Join-Path ([System.IO.Path]::GetDirectoryName($Plan)) 'updater.log'
$backup = Join-Path $p.Target ('.homeform-backup-' + [guid]::NewGuid().ToString('N'))
$moved = @(); $installed = @(); $child = $null
function Launch-App {
    $arguments = @('--', '--homeform-update-ready', ('"' + $p.Ready + '"'))
    if ($p.Project) { $arguments += @('--homeform-project', ('"' + $p.Project + '"')) }
    Start-Process -FilePath $p.Executable -ArgumentList $arguments -WorkingDirectory $p.Target -WindowStyle Normal -PassThru
}
try {
    Set-Content -LiteralPath $log -Value 'Waiting for application exit.' -Encoding UTF8
    Set-Content -LiteralPath $p.Started -Value 'started'
    $parentProcess = Get-Process -Id $p.ProcessId -ErrorAction SilentlyContinue
    if ($parentProcess -and -not $parentProcess.WaitForExit(60000)) { throw 'Application did not exit; no files were changed.' }
    New-Item -ItemType Directory -Path $backup | Out-Null
    foreach ($name in $p.Entries) {
        $destination = Join-Path $p.Target $name
        if (Test-Path -LiteralPath $destination) {
            Move-Item -LiteralPath $destination -Destination (Join-Path $backup $name)
            $moved += $name
        }
        Move-Item -LiteralPath (Join-Path $p.Stage $name) -Destination $destination
        $installed += $name
    }
    $child = Launch-App
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    while (-not (Test-Path -LiteralPath $p.Ready)) {
        if ($child.HasExited -or [DateTime]::UtcNow -gt $deadline) { throw 'Updated application failed its startup check.' }
        Start-Sleep -Milliseconds 200
    }
    Set-Content -LiteralPath $p.Result -Value ('更新完成；舊版備份：' + $backup) -Encoding UTF8
    Add-Content -LiteralPath $log -Value ('Startup acknowledged. Backup: ' + $backup) -Encoding UTF8
} catch {
    $failure = $_.Exception.Message
    Add-Content -LiteralPath $log -Value $failure -Encoding UTF8
    try {
        if ($child -and -not $child.HasExited) { $child.Kill(); $child.WaitForExit() }
        foreach ($name in $installed) {
            Move-Item -LiteralPath (Join-Path $p.Target $name) -Destination (Join-Path $p.Stage $name)
        }
        foreach ($name in $moved) {
            Move-Item -LiteralPath (Join-Path $backup $name) -Destination (Join-Path $p.Target $name)
        }
        Set-Content -LiteralPath $p.Result -Value ('更新失敗，已保留或還原舊版：' + $failure) -Encoding UTF8
        if ($moved.Count -gt 0) { $null = Launch-App }
    } catch {
        Set-Content -LiteralPath $p.Result -Value ('更新還原失敗，備份位於 ' + $backup + '：' + $_.Exception.Message) -Encoding UTF8
        Start-Process -FilePath notepad.exe -ArgumentList ('"' + $p.Result + '"')
    }
    exit 1
}
""";

    public const string MacScript = """
app_pid=$1; stage=$2; target=$3; ready=$4; started=$5; result=$6; project=$7; executable=$9
exec >"$8" 2>&1
backup="${target}.homeform-backup-$(date +%s)-$$"
moved=0; installed=0; child=''
launch() {
    if [ -n "$project" ]; then
        /usr/bin/nohup "$executable" -- --homeform-update-ready "$ready" --homeform-project "$project" &
    else
        /usr/bin/nohup "$executable" -- --homeform-update-ready "$ready" &
    fi
    child=$!
}
rollback() {
    trap - EXIT
    # Terminate only the child we launched before restoring its bundle.
    if [ "$installed" = 1 ]; then
        if [ -n "$child" ]; then kill "$child" 2>/dev/null || true; wait "$child" 2>/dev/null || true; fi
        mv "$target" "$stage" || { printf '更新還原失敗，備份：%s\n' "$backup" > "$result"; exit 1; }
    fi
    if [ "$moved" = 1 ]; then
        mv "$backup" "$target" || { printf '更新還原失敗，備份：%s\n' "$backup" > "$result"; exit 1; }
    fi
    printf '更新失敗，已保留或還原舊版；詳情見更新器記錄。\n' > "$result"
    if [ "$moved" = 1 ]; then launch; fi
}
set -e
trap rollback EXIT
printf started > "$started"
attempt=0
while kill -0 "$app_pid" 2>/dev/null; do
    attempt=$((attempt + 1)); [ "$attempt" -le 60 ] || exit 1
    sleep 1
done
mv "$target" "$backup"; moved=1
mv "$stage" "$target"; installed=1
chmod +x "$target"/Contents/MacOS/*
launch
attempt=0
while [ ! -f "$ready" ]; do
    kill -0 "$child" 2>/dev/null || exit 1
    attempt=$((attempt + 1)); [ "$attempt" -le 60 ] || exit 1
    sleep 1
done
printf '更新完成；舊版已保留於應用程式旁的 .homeform-backup 套件。\n' > "$result"
trap - EXIT
""";
}
