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

    private static string CatalogCategory(ModelPackEntry model)
    {
        // Furniture with a built-in light, such as a lit headboard, stays with its furniture type.
        if (model.Properties?.Type == "lamp" || (model.Properties?.Light != null && model.Properties.Type == "object")) return "燈光";
        return model.Properties?.Type == "cabinet" ? "廚房" : "家具";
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
