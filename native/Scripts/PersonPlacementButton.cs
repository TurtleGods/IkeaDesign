using Godot;

public partial class PersonPlacementButton : Button
{
    public const string DragType="homeform/person-170";

    public override void _Ready()
        => TooltipText="Drag onto clear floor space, or click and then choose a floor location.";

    public override Variant _GetDragData(Vector2 atPosition)
    {
        SetDragPreview(new Label { Text="Person · 170 cm",MouseFilter=MouseFilterEnum.Ignore });
        return DragType;
    }
}
