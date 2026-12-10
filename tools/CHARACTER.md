# Blender character build

The project uses the Blender 4.2 installation and MPFB/MakeHuman assets in `.tools/character/`. Run this from the repository root in PowerShell:

```powershell
& tools/build_character.ps1 -Preview
```

The script creates editable `character.blend` and `character-sit.blend` files in `.tools/character/out-detail/`, exports GLBs, and copies the GLBs into `native/Assets/`. The `-Preview` switch also renders front, side, and back images into `.tools/character/preview-stand-detail/` and `preview-sit-detail/`. Reimport `native/` in Godot after rebuilding.

The figure is 1.70 m tall, with a dark suit, shirt and tie, medium length dark hair, and a painted beard. It uses MakeHuman CC0 source assets. The exported poses are static meshes; the standing and seated versions are separate objects. Facial resemblance and fabric/hair geometry are still approximate and can be refined in the saved Blender files. `.tools/` is ignored by Git, so copy the `.blend` files to a tracked location before sharing editable sources.

`refine_character_face.py` applies the same eye, brow, nose, mouth, cheek and chin proportions to both poses. Distances are in metres and use the eye position as their local origin. Eyebrow cards are projected back onto the sculpted forehead. To inspect a saved model with identical orthographic cameras in textured and clay modes:

```powershell
& .tools/character/blender-4.2.23-windows-x64/blender.exe -b --python tools/preview_character.py -- C:/Harvey/Pigeon/Ikea/.tools/character/out-detail/character.blend C:/Harvey/Pigeon/Ikea/.tools/character/face-refined
```
