using Godot;

public partial class PersonPlacementButton : Button
{
    public const string DragType="homeform/person-170";

    public override void _Ready()
        => TooltipText="拖曳到空的地板上，或先點一下再選擇地板位置。";

    public override Variant _GetDragData(Vector2 atPosition)
    {
        var preview=new Label { Text="人物 · 170 cm",MouseFilter=MouseFilterEnum.Ignore };
        preview.AddThemeColorOverride("font_color",new Color("#1f2925"));
        SetDragPreview(preview);
        return DragType;
    }
}
