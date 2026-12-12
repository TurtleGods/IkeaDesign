using System;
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
		var position = data == null ? new Vector3(0, item.Height * .5f, 0)
			: new Vector3(data.PositionRatio[0] * item.Width, data.PositionRatio[1] * item.Height, data.PositionRatio[2] * item.Depth);
		if(ConfigureFixtureEmitter(root,item) is { } emitter) position=emitter;
		if (data?.Offset is { } offset) position += new Vector3(offset[0], offset[1], offset[2]);
		// One renderer sample about every 20 cm stands in for a continuous strip.
		int count = data?.Line == true ? Math.Clamp((int)Math.Ceiling(item.Width / .2f), 1, 32) : 1;
		if (data?.Line == true)
			foreach (var mesh in root.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
				mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
		for (int index = 0; index < count; index++)
		{
			Light3D light;
			if (data?.Kind == "spot")
			{
				var spot = new SpotLight3D { SpotRange = item.LightRange, SpotAngle = data.SpotAngleDegrees, RotationDegrees = new Vector3(-90, 0, 0) };
				if (data.Aim is { } aim)
				{
					var direction = new Vector3(aim[0], aim[1], aim[2]).Normalized();
					spot.Basis = Basis.LookingAt(direction, Math.Abs(direction.Y) > .99f ? Vector3.Back : Vector3.Up);
				}
				light = spot;
			}
			else light = new OmniLight3D { OmniRange = item.LightRange };
			light.Name = index == 0 ? "FixtureLight" : "FixtureLight" + index;
			light.Position = count == 1 ? position : new Vector3(item.Width * ((index + .5f) / count - .5f), position.Y, position.Z);
			light.LightColor = LightTemperature.ColorFor(LightTemperature.Resolve(item));
			light.LightEnergy = data?.Line == true ? item.Brightness * item.Width / count : item.Brightness;
			light.ShadowEnabled = item.CastShadows; light.Visible = _roomLightsEnabled && item.LightEnabled;
			ConfigureFixtureShadows(light,item);
			root.AddChild(light);
		}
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
