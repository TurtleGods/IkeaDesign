using Godot;
using Homeform;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private string _modelPackRoot = ProjectSettings.GlobalizePath("user://model-packs");
    private bool _packBusy;
    private ConfirmationDialog? _packDialog;
    private string? _pendingPackPath;
    private ModelPackPreview? _pendingPack;

    private async Task PreviewModelPack(string path)
    {
        if (_packBusy) { _status.Text = "模型套件正在處理中，請稍候。"; return; }
        _packBusy = true;
        _status.Text = "正在檢查模型套件…";
        try
        {
            var preview = await Task.Run(() => ModelPackStore.Inspect(path));
            if (!IsInsideTree()) return;
            if (_packDialog == null)
            {
                _packDialog = new ConfirmationDialog { Title = "安裝物件套件", DialogAutowrap = true };
                _packDialog.GetOkButton().Text = "安裝";
                _packDialog.GetCancelButton().Text = "取消";
                _packDialog.Confirmed += () => { _ = InstallPendingModelPack(); };
                _packDialog.Canceled += () => { _pendingPack = null; _pendingPackPath = null; };
                AddChild(_packDialog);
            }
            _pendingPack = preview;
            _pendingPackPath = path;
            _packDialog.DialogText = $"{preview.Manifest.Name}\n版本：{preview.Manifest.Version}\n物件數量：{preview.Manifest.Models.Count}\n\n安裝後可在「物件」分頁的「已安裝套件」中選用。";
            _packDialog.PopupCentered(new Vector2I(440,220));
            _status.Text = "請確認要安裝的物件套件。";
        }
        catch (Exception error) { if (IsInsideTree()) _status.Text = "無法讀取模型套件：" + error.Message; }
        finally { _packBusy = false; }
    }

    private async Task InstallPendingModelPack()
    {
        if (_packBusy || _pendingPack is not { } preview || _pendingPackPath is not { } path) return;
        _packBusy = true;
        _status.Text = "正在安裝模型套件…";
        try
        {
            var root = _modelPackRoot;
            await Task.Run(() => ModelPackStore.Install(path,root,preview.Sha256));
            if (!IsInsideTree()) return;
            ShowObjects();
            _status.Text = $"已安裝「{preview.Manifest.Name}」{preview.Manifest.Version}，共 {preview.Manifest.Models.Count} 個物件。";
        }
        catch (Exception error) { if (IsInsideTree()) _status.Text = "模型套件安裝失敗：" + error.Message; }
        finally { _pendingPack = null; _pendingPackPath = null; _packBusy = false; }
    }

    private void ShowInstalledModelPacks()
    {
        Section(_left,"已安裝套件","整包安裝家具後，點選名稱即可加入房間。");
        _left.AddChild(Wide(Action("安裝物件套件 ZIP…",() => OpenDialog("model-pack"))));
        var packs = ModelPackStore.List(_modelPackRoot).ToArray();
        if (packs.Length == 0) Card(_left).AddChild(Note("尚未安裝套件。請下載 Homeform 模型包 ZIP 後安裝。"));
        foreach (var pack in packs)
        {
            _left.AddChild(Caption($"{pack.Manifest.Name} · {pack.Manifest.Version}"));
            foreach (var model in pack.Manifest.Models)
            {
                var current = model;
                var installed = pack;
                var button = Wide(Action(model.Name,() => ImportPackModel(installed,current),"RowButton","cube"));
                button.Alignment = HorizontalAlignment.Left;
                button.TooltipText = $"{model.Dimensions[0]:0.##} × {model.Dimensions[1]:0.##} × {model.Dimensions[2]:0.##} m（寬 × 高 × 深）";
                _left.AddChild(button);
            }
        }
    }

    private void ImportPackModel(InstalledModelPack pack, ModelPackEntry model)
    {
        try
        {
            ImportAsset(Path.Combine(pack.Directory,model.File),"model");
            var item = _project.Items.Last();
            item.Name = model.Name;
            item.Width = model.Dimensions[0]; item.Height = model.Dimensions[1]; item.Depth = model.Dimensions[2];
            RebuildItems(); ShowObjects(); MarkDirty();
            _status.Text = $"已加入「{model.Name}」。";
        }
        catch (Exception error) { _status.Text = "套件物件匯入失敗：" + error.Message; }
    }
}
