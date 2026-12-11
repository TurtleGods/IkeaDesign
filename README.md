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
- Organize placed objects into collapsible room groups, assigned from floor areas or manually in the inspector. Selecting an object in the scene reveals its room; search also matches room names.
- Installed pack models appear in the normal furniture, kitchen and lighting categories. Repeated model IDs display only the latest installed semantic version; historical assets remain available for saved rooms.
- New rugs default to 0.05 m elevation and retain their actual thickness. Thin rugs remain walkable at that elevation.
- Opening older projects restores missing furniture properties from their GLB assets, including rug walkability, while retaining saved positions and dimensions.
- Export any selected object as a reusable `.glb` model. Photo objects keep their image texture in the exported model.
- Save a selected object to **My model library** and add it to later projects with one click. Imported GLB models start at their actual geometry dimensions.
- Switch between a perspective view and a top down floor plan.
- Place a 170 cm person and walk through the plan using keyboard controls or a floor click. Sliding doors block movement until opened.
- Undo recent edits with the Undo button or Ctrl+Z.
- Save/open `.homeform.json` projects. Imported assets are copied beside the project file in an `_assets` folder so the project can move to another computer.

## Optional local AI reconstruction

The Windows and macOS CI packages include a self-contained copy of the third-party [Modelado CLI](https://github.com/alegauss/modelado). Select a photo object, then choose **Generate full 3D with local AI** in its details. Homeform imports the generated GLB in place, keeping the object's dimensions and position; undo restores the photo proxy. To use a different Modelado build or run from source, choose its executable or `.dll` on the **Import** tab. The regular home editor and photo proxy work without the AI generator or Godot installed.

Modelado's `object` command uses TripoSR and downloads roughly 1.9 GB of model files on first use. Homeform asks before starting it. On Windows, Modelado can use a discrete DirectML GPU; its macOS CLI currently uses the CPU. The RX480 has not been tested here. The integration was developed against [Modelado revision `2c9445c`](https://github.com/alegauss/modelado/commit/2c9445c1027be1fe34244089f4c2719258113950). A single view still cannot prove the true shape of hidden surfaces, so inspect the result before using it for precise work.

## Manually built furniture pack

The [starter model pack](model-packs/starter/README.md) includes a visual approximation of the MICKE white desk, sized from the published 105 × 50 × 75 cm measurements. Download the ZIP from its [GitHub Release](https://github.com/TurtleGods/IkeaDesign/releases/tag/models-starter-v1.0.0), choose **匯入 → 安裝物件套件 ZIP…**, and confirm installation. Models appear within **物件 → 家具／燈光** and other relevant categories; each model appears once using its latest installed version. No manual extraction is needed. Packs are stored in the user data folder, work across Windows and macOS, and retain separate version folders. Existing single-GLB imports and the personal model library still work. The included source definition can be edited and rebuilt with `python tools/build_model_pack.py`. This is independently authored geometry, not an IKEA-provided 3D model.

The [lounge furniture pack](model-packs/lounge/README.md) includes a 230 cm charcoal
sofa, a reclining orange corduroy chair, a 240 × 170 cm striped rug (6 mm thick),
and a 182 cm blue floor lamp, plus a 105 cm round table, a bent-plywood dining chair
(44 cm seat / 85 cm overall height) and a 160 cm white TV stand.
Version 1.4.0 also adds a three-drawer chest, a two-door cabinet, black shelving,
a 142 cm desk, a wall shelf, a cognac office chair and a blue/black 60 × 90 cm rug.
Install `model-packs/lounge/Homeform-Lounge-1.4.0.zip` through the same model-pack
importer, or import its standalone GLB. Textures are embedded. Rebuild with
`node tools/build_lounge_pack.mjs`; append `--check` to verify generated files.
It uses the existing pack format and can coexist with the starter pack.
Imported models have editable furniture properties (type, sitting support, seat
height, usable width and seat tilt). The sofa and chair include seating
properties; press X nearby in walk mode to sit or stand. The lamp includes an
offset downward light; enable room lighting to use it. Properties follow model
resizing and are retained in saved rooms, GLB exports and the personal library.

To publish a new lounge pack version, update the version in the builder, catalog
and release notes. Run `node tools/build_lounge_pack.mjs` locally and commit the
source definitions, models, catalog and documentation. Generated ZIPs and checksum
files are ignored by Git. After pushing that commit, push a matching new version
tag (for example, after changing the version to 1.4.1):

```powershell
git tag models-lounge-v1.4.1
git push origin models-lounge-v1.4.1
```

The `Publish lounge furniture pack` workflow builds the ZIP from source on a clean
runner, verifies model/catalog consistency and tag version, and publishes the ZIP
and its SHA-256 checksum as GitHub Release assets. The starter pack uses the same
approach through `models-starter-v*` tags. Users download the Release ZIP, rather
than GitHub's source-code ZIP. Use a new version/tag for each release; existing
installed versions and published releases remain intact. Furniture-pack releases
do not replace the application's latest release.

Model-pack tests construct temporary archives from the tracked models and catalog
instead of requiring historical Release ZIPs in the repository.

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

- Choose an object from the catalog or model library, move its translucent preview into the room, then left-click to place it. Right-click or press Esc to cancel. Existing objects can still be selected and dragged across the floor.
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
