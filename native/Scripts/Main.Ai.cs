using Godot;
using Homeform;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

public partial class Main
{
    private sealed record AiWorkResult(HomeProject Project, string ItemId, string PhotoPath, string ModelPath, AiGenerationResult? Result, string? Error);
    private readonly ConcurrentQueue<AiWorkResult> _aiResults = new();
    private string? _aiCliPath;
    private string? _pendingAiItemId;
    private bool _aiGenerating;
    private CancellationTokenSource? _aiCancellation;
    private ConfirmationDialog _aiConfirmation = null!;

    private static string AiCliSettingPath => ProjectSettings.GlobalizePath("user://modelado-cli-path.txt");

    private void LoadAiCliPath()
    {
        if (File.Exists(AiCliSettingPath))
        {
            var path = File.ReadAllText(AiCliSettingPath).Trim();
            if (File.Exists(path)) _aiCliPath = path;
        }
        _aiCliPath ??= BundledAiCliPath();
    }

    private static string? BundledAiCliPath()
    {
        var executable = OS.GetExecutablePath();
        var directory = Path.GetDirectoryName(executable);
        if (directory == null) return null;
        string candidate;
        if (OperatingSystem.IsWindows())
        {
            candidate = Path.Combine(directory, "ai", "modelado-cli.exe");
        }
        else if (OperatingSystem.IsMacOS())
        {
            var architecture = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "osx-arm64" : "osx-x64";
            candidate = Path.GetFullPath(Path.Combine(directory, "..", "Resources", "ai", architecture, "modelado-cli"));
        }
        else return null;
        return File.Exists(candidate) ? candidate : null;
    }

    private void ChooseAiCli(string path)
    {
        if (!File.Exists(path)) throw new IOException("找不到選取的 Modelado CLI。");
        _aiCliPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(AiCliSettingPath)!);
        File.WriteAllText(AiCliSettingPath, _aiCliPath);
        ShowImport();
        _status.Text = "已選擇本機 AI 產生器";
    }

    private void ConfirmAiGeneration(string itemId)
    {
        if (_aiGenerating) { _status.Text = "已有 3D 模型正在產生。"; return; }
        if (_aiCliPath == null || !File.Exists(_aiCliPath))
        { _status.Text = "請先在「匯入」分頁選擇 Modelado CLI。"; ShowImport(); return; }
        var item = _project.Items.FirstOrDefault(candidate => candidate.Id == itemId && candidate.Kind == "photo");
        if (item == null || !File.Exists(item.AssetPath)) { _status.Text = "無法使用選取的照片。"; return; }
        _pendingAiItemId = itemId;
        _aiConfirmation.PopupCentered(new Vector2I(460, 150));
    }

    private void StartAiGeneration()
    {
        var id = _pendingAiItemId;
        _pendingAiItemId = null;
        var item = _project.Items.FirstOrDefault(candidate => candidate.Id == id && candidate.Kind == "photo");
        if (_aiGenerating || item == null || _aiCliPath == null) return;
        var folder = ProjectSettings.GlobalizePath("user://imports");
        Directory.CreateDirectory(folder);
        var output = Path.Combine(folder, "ai-" + Guid.NewGuid().ToString("N") + ".glb");
        var cli = _aiCliPath;
        var photo = item.AssetPath;
        var project = _project;
        _aiCancellation = new CancellationTokenSource();
        var cancellation = _aiCancellation.Token;
        _aiGenerating = true;
        _status.Text = "正在本機產生 3D 模型…第一次使用可能需要幾分鐘。";
        _ = Task.Run(async () =>
        {
            try
            {
                var result = await LocalAiGenerator.GenerateAsync(cli, photo, output, cancellation).ConfigureAwait(false);
                _aiResults.Enqueue(new AiWorkResult(project, item.Id, photo, output, result, null));
            }
            catch (Exception ex) { _aiResults.Enqueue(new AiWorkResult(project, item.Id, photo, output, null, ex.Message)); }
        });
    }

    private void ProcessAiResults()
    {
        while (_aiResults.TryDequeue(out var work))
        {
            _aiGenerating = false;
            _aiCancellation?.Dispose();
            _aiCancellation = null;
            try
            {
                if (work.Error != null) throw new IOException(work.Error);
                if (work.Result is not { ExitCode: 0 })
                    throw new IOException("本機 AI 產生器失敗：" + ShortAiError(work.Result?.Error));
                if (!File.Exists(work.ModelPath) || new FileInfo(work.ModelPath).Length == 0)
                    throw new IOException("本機 AI 產生器沒有產生 GLB 模型。");
                if (!ReferenceEquals(_project, work.Project))
                    throw new IOException("產生完成前專案已變更。");
                var item = _project.Items.FirstOrDefault(candidate => candidate.Id == work.ItemId && candidate.Kind == "photo" && candidate.AssetPath == work.PhotoPath);
                if (item == null) throw new IOException("產生完成前來源照片已變更。");
                var document = new GltfDocument();
                var state = new GltfState();
                if (document.AppendFromFile(work.ModelPath, state) != Error.Ok)
                    throw new IOException("無法讀取產生的 GLB。");
                var scene = document.GenerateScene(state) as Node3D;
                if (scene == null) throw new IOException("產生的 GLB 沒有 3D 場景。");
                try
                {
                    var size = Bounds(scene).Size;
                    if (!size.IsFinite() || size.LengthSquared() < .0001f)
                        throw new IOException("產生的 GLB 沒有可用的幾何。");
                }
                finally { scene.Free(); }
                RunHistoryEdit("ai-model:" + item.Id, () =>
                {
                    item.Kind = "model";
                    item.AssetPath = work.ModelPath;
                    RebuildItems();
                    ShowObjects();
                    MarkDirty();
                });
                _status.Text = "AI 3D 模型已建立，尺寸與位置保持不變。";
            }
            catch (Exception ex)
            {
                try { if (File.Exists(work.ModelPath)) File.Delete(work.ModelPath); }
                catch (IOException) { }
                _status.Text = "AI 模型產生失敗：" + ex.Message;
                GD.PushError(ex.ToString());
            }
        }
    }

    private static string ShortAiError(string? error)
    {
        var message = error?.Trim();
        if (string.IsNullOrEmpty(message)) return "請查看產生器的輸出。";
        var line = message.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim() ?? message;
        return line.Length <= 180 ? line : line[..180];
    }

    public override void _Process(double delta)
    {
        ProcessAiResults();
        RefreshStatusTone();
    }

}
