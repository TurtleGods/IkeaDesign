# Homeform Studio

Homeform Studio is a native Godot/C# home design editor for Windows and macOS. The Godot project is in [`native`](native/). It renders through the GPU, using Godot's compatibility renderer for broad support, including older Radeon cards and Intel Macs.

## Features available now

- Start from an empty room or load the included B9 floor plan example. The B9 example has editable walls, columns, windows, a balcony sliding door and room notes.
- Enter room width, depth and ceiling height in meters.
- Place additional floor areas and ceiling panels with independent dimensions, elevation, rotation and finish.
- Add dimension controlled door and window openings to the room's back and left walls.
- Change floor, wall and ceiling colors. Show or hide the ceiling while editing.
- Add and move sofas, tables, chairs, beds, kitchen cabinets, sinks, cooktops, refrigerators, shelves and independent wall segments. Door and window wall segments have dimension controlled openings. Edit measurements, position, rotation and finish.
- Add ceiling lights. Edit brightness, range, color and optional shadows. Lighting is a rendering effect, not a physics simulation.
- Import a local product photo. A clear or transparent background produces an extruded outline with front, back and side surfaces that preserves concave shapes; other photos become a textured 3D size proxy. Width and height measure the visible silhouette rather than the image's white margins. Both can be resized.
- Paste a product page URL from IKEA or another site to import its Open Graph or Twitter image, or paste a direct PNG, JPEG or WebP URL. Product pages with structured width, height and depth set the starting object dimensions automatically. Sites that block automated requests or omit image metadata may require a direct image address and manual measurements.
- Import a local `.glb` model with its real 3D geometry.
- Export any selected object as a reusable `.glb` model. Photo objects keep their image texture in the exported model.
- Save a selected object to **My model library** and add it to later projects with one click. Imported GLB models start at their actual geometry dimensions.
- Add a 204 cm sofa model from the catalog.
- Switch between a perspective view and a top down floor plan.
- Place a 170 cm person and walk through the plan using keyboard controls or a floor click. Sliding doors block movement until opened.
- Undo recent edits with the Undo button or Ctrl+Z.
- Save/open `.homeform.json` projects. Imported assets are copied beside the project file in an `_assets` folder so the project can move to another computer.

## Optional local AI reconstruction

The Windows and macOS CI packages include a self-contained copy of the third-party [Modelado CLI](https://github.com/alegauss/modelado). Select a photo object, then choose **Generate full 3D with local AI** in its details. Homeform imports the generated GLB in place, keeping the object's dimensions and position; undo restores the photo proxy. To use a different Modelado build or run from source, choose its executable or `.dll` on the **Import** tab. The regular home editor and photo proxy work without the AI generator or Godot installed.

Modelado's `object` command uses TripoSR and downloads roughly 1.9 GB of model files on first use. Homeform asks before starting it. On Windows, Modelado can use a discrete DirectML GPU; its macOS CLI currently uses the CPU. The RX480 has not been tested here. The integration was developed against [Modelado revision `2c9445c`](https://github.com/alegauss/modelado/commit/2c9445c1027be1fe34244089f4c2719258113950). A single view still cannot prove the true shape of hidden surfaces, so inspect the result before using it for precise work.

## Manually built furniture pack

The [starter model pack](model-packs/starter/README.md) includes a visual approximation of the MICKE white desk, sized from the published 105 × 50 × 75 cm measurements. Download the ZIP from its [GitHub Release](https://github.com/TurtleGods/IkeaDesign/releases/tag/models-starter-v1.0.0), choose **匯入 → 安裝物件套件 ZIP…**, and confirm installation. Models appear under **物件 → 已安裝套件**; click one to place it at its declared dimensions. No manual extraction is needed. Packs are stored in the user data folder, work across Windows and macOS, and retain separate version folders. Existing single-GLB imports and the personal model library still work. The included source definition can be edited and rebuilt with `python tools/build_model_pack.py`. This is independently authored geometry, not an IKEA-provided 3D model.

## Run from source

Install the **Godot 4.7.2 .NET editor** and the **.NET 8 SDK**, then open `native/project.godot` and press F6/F5. On this development machine, a portable Godot editor was downloaded into `.tools/` and can be launched with:

```powershell
.\run.ps1
```

On a Mac, open the same Godot project with the macOS Godot .NET editor. The source targets both Intel and Apple Silicon. Exporting signed or notarized Mac builds requires the usual Apple signing setup.

To compile from the command line:

```powershell
dotnet build native/Homeform.csproj
```

## Packaged builds

The `release` directory may contain local builds; the CI artifacts are the current installable packages. The Windows executable needs `Homeform-Windows.pck`, `data_Homeform_windows_x86_64`, and `ai` beside it; keep those together when copying the app. A CI packaged build does **not** require the Godot editor or a separate .NET install. First use of the AI generator still downloads its model weights after confirmation.

For a downloadable Windows build, open the [Windows package workflow](.github/workflows/windows-package.yml), choose a successful run and download its `Homeform-Windows-x86_64` artifact. The workflow builds, launches and packages the app on a clean Windows runner. After exporting the Windows preset locally into `release`, run `./package-windows.ps1` to rebuild the ZIP without Godot's temporary export files.

The macOS ZIP contains both Intel and Apple Silicon .NET runtime files. The local ZIP in `release` was built on Windows. The [macOS CI workflow](.github/workflows/mac-smoke.yml) independently exports the Universal 2 app on a Mac, runs the editor tests and launches the packaged app on both Intel and Apple Silicon runners. Download its `Homeform-macOS-universal` artifact from a successful run. Mac builds are not signed or notarized, so public distribution still needs Apple signing and notarization.

## Controls

The interface is in Traditional Chinese.

- Left click a piece to select it, then drag it across the floor.
- Right drag in the 3D viewport to orbit.
- Scroll to zoom.
- Choose **新增 → 空白房間** for an empty rectangular room or **新增 → B9 範例平面圖** to reset the sample plan.
- Choose **漫遊** (walk), place a person on the floor, then use WASD or arrow keys. Near a chair, sofa, or bed, press X to sit and X again to stand. Click a reachable floor point to walk there; press Esc to exit.
- Use **復原** or Ctrl+Z to reverse edits, and **儲存** or Ctrl+S to save.
- Use the left panel tabs (**房間**, **物件**, **匯入**) to build the scene, and the right panel for exact measurements and light controls. The status bar shows the latest message and the mouse controls for the current mode.
- Select an object and choose **匯出 GLB** to save a standalone model file for another project or application.
- Choose **存入模型庫** in the details panel, then find the model under **物件 → 我的模型庫**. The library is stored in the app's local user data directory.

The light brightness and range controls change GPU rendering. Shadows are optional and off by default; no lighting physics solver is involved.

The old Electron experiment was removed after choosing Godot as the desktop stack.
