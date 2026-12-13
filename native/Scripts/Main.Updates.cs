using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

public partial class Main
{
    private Window? _updatesWindow;
    private VBoxContainer? _updatesList;
    private Label? _updatesMessage;
    private Button? _checkUpdatesButton;
    private readonly List<Button> _updateActions = new();
    private bool _updateBusy;
    private CancellationTokenSource? _updateCancellation;
    private StagedApplication? _stagedUpdate;
    private ConfirmationDialog? _restartUpdateDialog;
    private string UpdateCache => ProjectSettings.GlobalizePath("user://updates");
    private string UpdatePlatform => OS.GetName() == "macOS" ? "macOS" : "Windows";

    private void InitializeUpdates()
    {
        // The updater's acknowledgement is emitted only after the normal scene has initialized.
        var arguments = OS.GetCmdlineUserArgs();
        string? Argument(string key)
        {
            int index = Array.IndexOf(arguments, key);
            return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
        }
        if (Argument("--homeform-project") is { } project)
        {
            try { LoadProject(project); }
            catch (Exception error) { _status.Text = "已重新啟動，但無法開啟專案：" + error.Message; }
        }
        if (Argument("--homeform-update-ready") is { } marker)
        {
            // Never write an arbitrary command-line path outside our own update jobs.
            string full = Path.GetFullPath(marker);
            if (full.StartsWith(Path.GetFullPath(UpdateCache) + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                && Path.GetFileName(full) == "ready" && Directory.Exists(Path.GetDirectoryName(full)))
                System.IO.File.WriteAllText(full, ReleaseUpdates.CurrentVersion);
        }
        string result = Path.Combine(UpdateCache, "last-result.txt");
        if (System.IO.File.Exists(result))
        {
            try { _status.Text = System.IO.File.ReadAllText(result); System.IO.File.Delete(result); }
            catch (IOException) { }
        }
        // Editor tests and export smoke launches must not make network requests.
        if (!OS.HasFeature("editor") && DisplayServer.GetName() != "headless") _ = CheckForUpdates(false);
    }

    private Dictionary<string,string> InstalledUpdateVersions()
    {
        var installed = new Dictionary<string,string>();
        void Include(string kind, string id, string version)
        {
            string key = kind + ":" + id;
            if (!installed.TryGetValue(key, out var previous) || ModelPackStore.CompareVersions(version, previous) > 0)
                installed[key] = version;
        }
        foreach (var pack in ModelPackStore.List(_modelPackRoot)) Include("models", pack.Manifest.Id, pack.Manifest.Version);
        foreach (var entry in MaterialPackStore.Catalog(MaterialPackDirectory))
        {
            var identity = entry.Key.Split('/')[0].Split('@');
            Include("materials", identity[0], identity[1]);
        }
        var bundled = MaterialPackStore.Parse(Godot.FileAccess.GetFileAsString(StarterMaterials + "/catalog.json"));
        Include("materials", bundled.Id, bundled.Version);
        return installed;
    }

    private void EnsureUpdatesWindow()
    {
        if (_updatesWindow != null) return;
        _updatesWindow = new Window { Title = "Homeform 更新", Size = new Vector2I(680, 500), MinSize = new Vector2I(520, 340), Transient = true };
        AddChild(_updatesWindow);
        _updatesWindow.CloseRequested += () => { _updateCancellation?.Cancel(); _updatesWindow.Hide(); };
        var margin = new MarginContainer(); margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Pad(margin, 20, 16, 20, 16); _updatesWindow.AddChild(margin);
        var column = new VBoxContainer(); column.AddThemeConstantOverride("separation", 12); margin.AddChild(column);
        column.AddChild(new Label { Text = $"目前主程式版本：{ReleaseUpdates.CurrentVersion}" });
        column.AddChild(new Label { Text = $"套件安裝位置：{PackStorageDirectory}", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        _updatesMessage = new Label { Text = "檢查 GitHub Releases…", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        column.AddChild(_updatesMessage);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        column.AddChild(scroll);
        _updatesList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _updatesList.AddThemeConstantOverride("separation", 16); scroll.AddChild(_updatesList);
        var buttons = new HBoxContainer(); column.AddChild(buttons);
        _checkUpdatesButton = Action("重新檢查", () => { _ = CheckForUpdates(true); }); buttons.AddChild(_checkUpdatesButton);
        buttons.AddChild(Action("取消下載／關閉", () => { _updateCancellation?.Cancel(); _updatesWindow.Hide(); }));
    }

    private void UpdateMessage(string message)
    {
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree()) return;
        if (_updatesMessage != null) _updatesMessage.Text = message;
    }
    private void SetUpdateBusy(bool busy)
    {
        _updateBusy = busy;
        if (_checkUpdatesButton != null) _checkUpdatesButton.Disabled = busy;
        foreach (var action in _updateActions) if (GodotObject.IsInstanceValid(action)) action.Disabled = busy || action.HasMeta("update_installed");
    }

    private async Task CheckForUpdates(bool manual)
    {
        EnsureUpdatesWindow();
        if (manual) _updatesWindow!.PopupCentered();
        if (_updateBusy) return;
        SetUpdateBusy(true);
        _updateCancellation?.Dispose(); _updateCancellation = new CancellationTokenSource();
        UpdateMessage("正在檢查 GitHub Releases…");
        try
        {
            using var client = new ReleaseUpdates();
            var updates = await client.CheckAsync(UpdatePlatform, InstalledUpdateVersions(), ReleaseUpdates.CurrentVersion, _updateCancellation.Token);
            if (!GodotObject.IsInstanceValid(this) || !IsInsideTree()) return;
            Clear(_updatesList!); _updateActions.Clear();
            foreach (var update in updates)
            {
                string kind = update.Kind == "app" ? "主程式" : update.Kind == "models" ? "物件套件" : "材質套件";
                _updatesList!.AddChild(new Label { Text = $"{kind} · {update.Name} · {update.Version}", AutowrapMode = TextServer.AutowrapMode.WordSmart });
                if (!string.IsNullOrWhiteSpace(update.Notes))
                    _updatesList.AddChild(new Label { Text = update.Notes.Length > 3000 ? update.Notes[..3000] + "…" : update.Notes,
                        AutowrapMode = TextServer.AutowrapMode.WordSmart });
                var action = Action(update.Kind == "app" ? "下載主程式更新" : "下載並安裝套件", () => { _ = InstallReleaseUpdate(update); });
                action.SetMeta("update_key", update.Kind + ":" + update.Id);
                _updatesList.AddChild(action); _updateActions.Add(action);
            }
            UpdateMessage(updates.Count == 0 ? "主程式與已安裝套件皆為最新版本，沒有其他可安裝套件。" : $"找到 {updates.Count} 項更新或可安裝套件。下載完成後會驗證 SHA-256。");
            if (!manual && updates.Count > 0) _updatesWindow!.PopupCentered();
        }
        catch (OperationCanceledException) { UpdateMessage("檢查已取消或連線逾時，可稍後重試。"); }
        catch (Exception error) { UpdateMessage("無法檢查更新：" + error.Message + "\n仍可正常使用程式。"); }
        finally { if (GodotObject.IsInstanceValid(this) && IsInsideTree()) SetUpdateBusy(false); }
    }

    private async Task InstallReleaseUpdate(ReleaseUpdate update)
    {
        if (_updateBusy || _packBusy) return;
        if (update.Kind == "app" && _stagedUpdate != null) { ShowUpdateRestart(); return; }
        if (update.Kind == "app" && (OS.HasFeature("editor") || DisplayServer.GetName() == "headless"))
        { UpdateMessage("請在匯出的正式應用程式中更新主程式；編輯器可使用套件更新。"); return; }
        SetUpdateBusy(true); _packBusy = true;
        _updateCancellation?.Dispose(); _updateCancellation = new CancellationTokenSource();
        string? zip = null;
        try
        {
            using var client = new ReleaseUpdates();
            UpdateMessage("下載中…");
            var progress = new Progress<double>(percent => UpdateMessage($"下載 {update.Name}：{percent:0}%"));
            zip = await client.DownloadAsync(update, UpdateCache, progress, _updateCancellation.Token);
            _updateCancellation.Token.ThrowIfCancellationRequested();
            UpdateMessage("驗證完成，正在安裝…");
            if (update.Kind == "app")
            {
                string executable = OS.GetExecutablePath(); bool mac = OS.GetName() == "macOS";
                _stagedUpdate = await Task.Run(() => ApplicationUpdater.Stage(zip, executable, mac));
                if (!GodotObject.IsInstanceValid(this) || !IsInsideTree()) return;
                UpdateMessage("主程式更新已準備完成。請儲存專案後重新啟動。");
                foreach (var action in _updateActions.Where(a => a.GetMeta("update_key").AsString() == "app:app")) action.Text = "更新並重新啟動";
                if (!_updateCancellation.IsCancellationRequested) ShowUpdateRestart();
                return;
            }
            string modelRoot = _modelPackRoot, materialRoot = MaterialPackDirectory;
            await Task.Run(() =>
            {
                if (update.Kind == "models")
                {
                    var preview = ModelPackStore.Inspect(zip);
                    if (preview.Manifest.Id != update.Id || preview.Manifest.Version != update.Version)
                        throw new InvalidDataException("模型套件名稱或版本與 Release 不符。");
                    ModelPackStore.Install(zip, modelRoot, preview.Sha256);
                }
                else
                {
                    using (var archive = System.IO.Compression.ZipFile.OpenRead(zip))
                    {
                        var catalog = archive.GetEntry("catalog.json") ?? throw new InvalidDataException("缺少材質清單。");
                        if (catalog.Length > 1024 * 1024) throw new InvalidDataException("材質清單過大。");
                        using var reader = new StreamReader(catalog.Open());
                        var manifest = MaterialPackStore.Parse(reader.ReadToEnd());
                        if (manifest.Id != update.Id || manifest.Version != update.Version)
                            throw new InvalidDataException("材質套件名稱或版本與 Release 不符。");
                    }
                    MaterialPackStore.Install(zip, materialRoot);
                }
            });
            if (!GodotObject.IsInstanceValid(this) || !IsInsideTree()) return;
            _surfaceCatalog = null;
            RebuildRoom(); RebuildItems(); ShowInspector();
            if (_leftSection == "objects") ShowObjects();
            _status.Text = $"已安裝 {update.Name} {update.Version}，舊版資源已保留。";
            UpdateMessage(_status.Text);
            foreach (var action in _updateActions.Where(a => a.GetMeta("update_key").AsString() == update.Kind + ":" + update.Id))
            { action.Text = "已安裝 " + update.Version; action.SetMeta("update_installed", true); }
        }
        catch (OperationCanceledException) { UpdateMessage("下載已取消或逾時，原有版本不受影響。"); }
        catch (Exception error) { UpdateMessage("更新失敗：" + error.Message); }
        finally
        {
            try { if (zip != null && System.IO.File.Exists(zip)) System.IO.File.Delete(zip); }
            catch (IOException error) { GD.PushWarning("無法清除下載暫存：" + error.Message); }
            _packBusy = false;
            if (GodotObject.IsInstanceValid(this) && IsInsideTree()) SetUpdateBusy(false);
        }
    }

    private void ShowUpdateRestart()
    {
        if (_restartUpdateDialog == null)
        {
            _restartUpdateDialog = new ConfirmationDialog { Title = "重新啟動以完成更新", DialogAutowrap = true, DialogHideOnOk = false };
            _restartUpdateDialog.GetOkButton().Text = "更新並重新啟動";
            _restartUpdateDialog.GetCancelButton().Text = "稍後";
            _restartUpdateDialog.AddButton("儲存專案", false, "save");
            _restartUpdateDialog.CustomAction += action => { if (action == "save") SaveProjectWithDialog(); };
            _restartUpdateDialog.Confirmed += () => { _ = RestartForUpdate(); };
            AddChild(_restartUpdateDialog);
        }
        _restartUpdateDialog.DialogText = "主程式更新已下載並驗證。\n"
            + (HasUnsavedChanges() ? "請先儲存專案，再按「更新並重新啟動」。" : "專案沒有未儲存的變更，可以直接按「更新並重新啟動」。")
            + "\n重新啟動後會開啟目前已儲存的專案；舊版程式會保留備份。";
        _restartUpdateDialog.PopupCentered(new Vector2I(480, 230));
    }

    private async Task RestartForUpdate()
    {
        if (_updateBusy || _stagedUpdate == null) return;
        if (HasUnsavedChanges())
        {
            _restartUpdateDialog!.DialogText = "目前專案尚未儲存。\n請按「儲存專案」，完成儲存後再按「更新並重新啟動」。";
            return;
        }
        SetUpdateBusy(true);
        GetTree().Paused = true;
        try
        {
            await ApplicationUpdater.StartAsync(_stagedUpdate, UpdateCache, _projectPath);
            GetTree().Quit();
        }
        catch (Exception error) { GetTree().Paused = false; _restartUpdateDialog!.DialogText = "無法啟動更新器：" + error.Message; SetUpdateBusy(false); }
    }
}
