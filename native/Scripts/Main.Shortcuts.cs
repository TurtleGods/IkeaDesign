using Godot;
using System.Linq;

using Homeform;

public partial class Main
{
	// The light item stores Godot light energy; 800 lm (a 60 W bulb) is shown as energy 1.
	private const float LumensPerEnergy = 800f;

	private void RemoveItem(ItemData item)
	{
		if (IsItemLocked(item)) { _status.Text = "物件已鎖定，請先解除鎖定。"; return; }
		BreakUndoMerge();
		_project.Items.Remove(item);
		_selectedId = null;
		RebuildItems();
		ShowObjects();
		ShowInspector();
		MarkDirty();
		_status.Text = $"已移除「{item.Name}」，可按 Ctrl+Z 復原";
	}

	// Use the visible bulb when available; otherwise use the asset's configured emitter.
	private void AddFixtureLight(Node3D root, ItemData item)
	{
		if (!item.EmitsLight) return;
		var data = item.Properties?.Light;
		Light3D light = data?.Kind == "spot"
			? new SpotLight3D { SpotRange = item.LightRange, SpotAngle = data.SpotAngleDegrees, RotationDegrees = new Vector3(-90, 0, 0) }
			: new OmniLight3D { OmniRange = item.LightRange };
		light.Name = "FixtureLight";
		light.Position = data == null ? new Vector3(0, item.Height * .5f, 0)
			: new Vector3(data.PositionRatio[0] * item.Width, data.PositionRatio[1] * item.Height, data.PositionRatio[2] * item.Depth);
		if(ConfigureFixtureEmitter(root,item) is { } emitter) light.Position=emitter;
		light.LightColor = LightTemperature.ColorFor(LightTemperature.Resolve(item));
		light.LightEnergy = item.Brightness; light.ShadowEnabled = item.CastShadows; light.Visible = _roomLightsEnabled && item.LightEnabled;
		ConfigureFixtureShadows(light,item);
		root.AddChild(light);
	}

	private bool HandleDeleteKey(InputEvent input)
	{
		if (input is not InputEventKey key || !key.Pressed || key.Echo || key.CtrlPressed || key.AltPressed) return false;
		if (key.Keycode != Key.Delete && key.PhysicalKeycode != Key.Delete) return false;
		// Delete keeps its normal meaning while typing in a field or working in a dialog.
		if (_walkMode || _fileDialog.Visible || GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) return false;
		var item = _project.Items.FirstOrDefault(i => i.Id == _selectedId);
		if (item == null) return false;
		RemoveItem(item);
		return true;
	}
}
