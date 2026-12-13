using Godot;
using Homeform;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private string _modelPackRoot = Path.Combine(PackStorageDirectory, "model-packs");
    private bool _packBusy;
    private ConfirmationDialog? _packDialog;
    private string? _pendingPackPath;
    private ModelPackPreview? _pendingPack;
    private ConfirmationDialog? _packRemoveDialog;
    private InstalledModelPack? _packToRemove;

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
            _packDialog.DialogText = $"{preview.Manifest.Name}\n版本：{preview.Manifest.Version}\n物件數量：{preview.Manifest.Models.Count}\n安裝位置：{_modelPackRoot}\n\n安裝後可在「物件」分頁的家具、燈光等類別選用；相同物件會自動採用最新版。";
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

    private bool UsesModelPack(ItemData item, string id)
    {
        if (string.IsNullOrEmpty(item.AssetPath)) return false;
        string folder = Path.Combine(Path.GetFullPath(_modelPackRoot), id) + Path.DirectorySeparatorChar;
        try { return Path.GetFullPath(item.AssetPath).StartsWith(folder, StringComparison.OrdinalIgnoreCase); }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException) { return false; }
    }

    private void ShowInstalledModelPacks(Container parent)
    {
        var packs = ModelPackStore.List(_modelPackRoot).GroupBy(pack => pack.Manifest.Id, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(pack => pack.Manifest.Version, System.Collections.Generic.Comparer<string>.Create(ModelPackStore.CompareVersions)).First())
            .OrderBy(pack => pack.Manifest.Name, StringComparer.Ordinal).ToArray();
        parent.AddChild(Caption("已安裝的物件套件"));
        if (packs.Length == 0) { parent.AddChild(Note("尚未安裝物件套件。")); return; }
        foreach (var pack in packs)
        {
            var current = pack;
            var row = Row(parent);
            var label = Note($"{pack.Manifest.Name}\n{pack.Manifest.Version} · {pack.Manifest.Models.Count} 個物件");
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill; label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            row.AddChild(label);
            var remove = Action("移除", () => ConfirmRemoveModelPack(current), "GhostButton");
            remove.SetMeta("remove_pack", pack.Manifest.Id); remove.TooltipText = "移除「" + pack.Manifest.Name + "」的所有版本";
            row.AddChild(remove);
        }
    }

    private void ConfirmRemoveModelPack(InstalledModelPack pack)
    {
        if (_packBusy) { _status.Text = "模型套件正在處理中，請稍候。"; return; }
        if (_packRemoveDialog == null)
        {
            _packRemoveDialog = new ConfirmationDialog { Title = "移除物件套件", DialogAutowrap = true };
            _packRemoveDialog.GetOkButton().Text = "移除";
            _packRemoveDialog.GetCancelButton().Text = "取消";
            _packRemoveDialog.Confirmed += RemovePendingModelPack;
            AddChild(_packRemoveDialog);
        }
        _packToRemove = pack;
        int used = _project.Items.Count(item => UsesModelPack(item, pack.Manifest.Id));
        _packRemoveDialog.DialogText = $"要移除「{pack.Manifest.Name}」嗎？\n這會刪除此套件已安裝的所有版本，物件清單不再列出其中的物件。\n"
            + (used > 0 ? $"\n目前專案有 {used} 個物件使用此套件，移除後會顯示為灰色方塊。\n" : "")
            + "\n其他已儲存的專案若使用此套件，也會顯示為灰色方塊。重新安裝同一版本即可恢復。";
        _packRemoveDialog.PopupCentered(new Vector2I(460, 0));
    }

    private void RemovePendingModelPack()
    {
        if (_packToRemove is not { } pack) return;
        _packToRemove = null;
        try
        {
            ModelPackStore.Remove(_modelPackRoot, pack.Manifest.Id);
            RebuildItems();
            if (_leftSection == "import") ShowImport(); else if (_leftSection == "objects") ShowObjects();
            _status.Text = $"已移除「{pack.Manifest.Name}」。";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        { _status.Text = "無法移除套件：" + error.Message; }
    }

    private static string CatalogCategory(ModelPackEntry model)
    {
        // Furniture with a built-in light, such as a lit headboard, stays with its furniture type.
        if (model.Properties?.Type == "lamp" || (model.Properties?.Light != null && model.Properties.Type == "object")) return "燈光";
        return model.Properties?.Type == "cabinet" || model.Properties?.Category == "kitchen" ? "廚房" : "家具";
    }

    private void AddCatalogModelTile(GridContainer grid, CatalogModel entry)
    {
        var model = entry.Model;
        string type = model.Properties?.Type ?? "model";
        string icon = type == "lamp" ? "light" : type == "rug" ? "floor" : KindInfo(type).Icon;
        var tile = Wide(Action(model.Name, () => BeginPackPlacement(entry.Pack, model), "TileButton"));
        tile.Icon = Icon(icon, 22); tile.IconAlignment = HorizontalAlignment.Center;
        tile.VerticalIconAlignment = VerticalAlignment.Top; tile.ClipText = true;
        tile.CustomMinimumSize = new Vector2(0, 62); tile.SizeFlagsVertical = SizeFlags.Fill;
        tile.SetMeta("catalog_model_id", model.Id);
        tile.SetMeta("catalog_version", entry.Pack.Manifest.Version);
        tile.TooltipText = $"{model.Name}\n{model.Dimensions[0]:0.###} × {model.Dimensions[1]:0.###} × {model.Dimensions[2]:0.###} m（寬 × 高 × 深）\n{entry.Pack.Manifest.Name} · {entry.Pack.Manifest.Version}";
        grid.AddChild(tile);
    }

    private void ImportPackModel(InstalledModelPack pack, ModelPackEntry model)
    {
        try
        {
            CommitPlacedItem(PreparePackModel(pack,model));
            _status.Text = $"已加入「{model.Name}」。";
        }
        catch (Exception error) { _status.Text = "套件物件匯入失敗：" + error.Message; }
    }

    private ItemData PreparePackModel(InstalledModelPack pack,ModelPackEntry model)
    {
        var item=PrepareAsset(Path.Combine(pack.Directory,model.File),"model");
        item.Name=model.Name;
        item.Width=model.Dimensions[0]; item.Height=model.Dimensions[1]; item.Depth=model.Dimensions[2];
        if(model.Properties!=null) item.Properties=model.Properties.Copy();
        ApplyFurnitureDefaults(item); PlaceFloorCovering(item); MountHanging(item);
        return item;
    }
}
