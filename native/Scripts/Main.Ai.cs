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
        if (!File.Exists(path)) throw new IOException("The selected Modelado CLI was not found.");
        _aiCliPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(AiCliSettingPath)!);
        File.WriteAllText(AiCliSettingPath, _aiCliPath);
        ShowImport();
        _status.Text = "Local AI generator selected";
    }

    private void ConfirmAiGeneration(string itemId)
    {
        if (_aiGenerating) { _status.Text = "A 3D model is already being generated."; return; }
        if (_aiCliPath == null || !File.Exists(_aiCliPath))
        { _status.Text = "Choose the Modelado CLI on the Import tab first."; ShowImport(); return; }
        var item = _project.Items.FirstOrDefault(candidate => candidate.Id == itemId && candidate.Kind == "photo");
        if (item == null || !File.Exists(item.AssetPath)) { _status.Text = "The selected photo is unavailable."; return; }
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
        _status.Text = "Generating 3D model locally… first use may take several minutes.";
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
                    throw new IOException("Local AI generator failed: " + ShortAiError(work.Result?.Error));
                if (!File.Exists(work.ModelPath) || new FileInfo(work.ModelPath).Length == 0)
                    throw new IOException("Local AI generator did not create a GLB model.");
                if (!ReferenceEquals(_project, work.Project))
                    throw new IOException("The project changed before generation finished.");
                var item = _project.Items.FirstOrDefault(candidate => candidate.Id == work.ItemId && candidate.Kind == "photo" && candidate.AssetPath == work.PhotoPath);
                if (item == null) throw new IOException("The source photo changed before generation finished.");
                var document = new GltfDocument();
                var state = new GltfState();
                if (document.AppendFromFile(work.ModelPath, state) != Error.Ok)
                    throw new IOException("The generated GLB could not be read.");
                var scene = document.GenerateScene(state) as Node3D;
                if (scene == null) throw new IOException("The generated GLB has no 3D scene.");
                try
                {
                    var size = Bounds(scene).Size;
                    if (!size.IsFinite() || size.LengthSquared() < .0001f)
                        throw new IOException("The generated GLB has no usable geometry.");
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
                _status.Text = "AI 3D model created. Size and placement were preserved.";
            }
            catch (Exception ex)
            {
                try { if (File.Exists(work.ModelPath)) File.Delete(work.ModelPath); }
                catch (IOException) { }
                _status.Text = "AI model failed: " + ex.Message;
                GD.PushError(ex.ToString());
            }
        }
    }

    private static string ShortAiError(string? error)
    {
        var message = error?.Trim();
        if (string.IsNullOrEmpty(message)) return "see the generator's output.";
        var line = message.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim() ?? message;
        return line.Length <= 180 ? line : line[..180];
    }

    public override void _Process(double delta)
    {
        ProcessAiResults();
        RefreshStatusTone();
    }

}
