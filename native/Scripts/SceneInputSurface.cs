using Godot;
using System;

// Keep editor gestures and drops in the main GUI viewport above the 3D subviewport.
public partial class SceneInputSurface : Control
{
    public Func<Vector2,bool>? CanPlacePerson { get; set; }
    public Action<Vector2>? PlacePerson { get; set; }

    public override bool _CanDropData(Vector2 atPosition,Variant data)
        => data.VariantType==Variant.Type.String && data.AsString()==PersonPlacementButton.DragType
            && CanPlacePerson?.Invoke(atPosition)==true;

    public override void _DropData(Vector2 atPosition,Variant data)
    {
        if(_CanDropData(atPosition,data)) PlacePerson?.Invoke(atPosition);
    }
}
