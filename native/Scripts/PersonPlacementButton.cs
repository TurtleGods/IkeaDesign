using Godot;

public partial class PersonPlacementButton : Button
{
    public const string DragType="homeform/person-170";

    public override void _Ready()
        => TooltipText="Drag onto clear floor space, or click and then choose a floor location.";

    public override Variant _GetDragData(Vector2 atPosition)
    {
        var preview=new Label { Text="Person · 170 cm",MouseFilter=MouseFilterEnum.Ignore };
        preview.AddThemeColorOverride("font_color",new Color("#1f2925"));
        SetDragPreview(preview);
        return DragType;
    }
}
