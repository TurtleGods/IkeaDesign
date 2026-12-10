using Godot;
using System.Linq;

using Homeform;

public partial class Main
{
	// The light item stores Godot light energy; 800 lm (a 60 W bulb) is shown as energy 1.
	private const float LumensPerEnergy = 800f;

	private void RemoveItem(ItemData item)
	{
		BreakUndoMerge();
		_project.Items.Remove(item);
		_selectedId = null;
		RebuildItems();
		ShowObjects();
		ShowInspector();
		MarkDirty();
		_status.Text = $"已移除「{item.Name}」，可按 Ctrl+Z 復原";
	}

	// The light sits at the middle of the fixture so it works for pendants, floor lamps and table lamps alike.
	private void AddFixtureLight(Node3D root, ItemData item)
	{
		if (!item.EmitsLight) return;
		root.AddChild(new OmniLight3D { Name = "FixtureLight", Position = new Vector3(0, item.Height * .5f, 0), LightColor = LightTemperature.ColorFor(LightTemperature.Resolve(item)),
			LightEnergy = item.Brightness, OmniRange = item.LightRange, ShadowEnabled = item.CastShadows, Visible = _roomLightsEnabled });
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
