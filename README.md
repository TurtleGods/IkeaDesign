# Homeform Studio

Download the latest application: [Windows ZIP](https://github.com/TurtleGods/IkeaDesign/releases/latest/download/Homeform-Windows.zip)
or [macOS universal ZIP](https://github.com/TurtleGods/IkeaDesign/releases/latest/download/Homeform-macOS.zip).
The [white-wall and continuous porcelain material pack 1.0.0](https://github.com/TurtleGods/IkeaDesign/releases/tag/materials-starter-v1.0.0)
is also available as a separate ZIP for in-app installation (requires Homeform 0.1.3 or newer).

White plaster and continuous, grout-free white porcelain are included. Select a
floor or wall and use **材質** to choose a finish, set its repeat size in metres,
or rotate the texture independently of the object. Additional material ZIPs can
be installed from **匯入 → 安裝材質套件 ZIP…**. See the
[starter material pack](material-packs/starter/README.md) for usage, sources and packaging.

On the configured Windows development machine, run `./build-local.ps1` to export
both desktop ZIPs, or `./build-local.ps1 -Platform Windows` for Windows only.
Outputs and SHA256 files are written to `release/`.

Homeform Studio is a native Godot/C# home design editor for Windows and macOS. The Godot project is in [`native`](native/). It renders through the GPU, using Godot's compatibility renderer for broad support, including older Radeon cards and Intel Macs.

## Features available now

- Start from an empty room or load the included B9 floor plan example. The B9 example is traced from `B09F14建築客變圖.dwg` and has editable walls, four columns, six windows, a balcony sliding door and room notes. Open `B9.homeform.json` to use the updated CAD-based plan. CAD geometry takes priority where dimension labels disagree; elevation settings are retained from the previous plan.
- Enter room width, depth and ceiling height in meters.
- Place additional floor areas and ceiling panels with independent dimensions, elevation, rotation and finish.
- Add dimension controlled door and window openings to the room's back and left walls.
- Change floor, wall and ceiling colors. Show or hide the ceiling while editing.
- Add and move sofas, tables, chairs, beds, kitchen cabinets, sinks, cooktops, refrigerators, shelves and independent wall segments. Door and window wall segments have dimension controlled openings. Edit measurements, position, rotation and finish.
- Add ceiling lights and LED strips. Strips start 5 cm below the room's ceiling. Set length, LEDs per meter, lumens per meter, dimming, color temperature and range. LED count follows length × density; total lumens follow length × lumens/m × dimming. Downward 120-degree light samples follow the length while preserving total output; LED specification count is independent of render samples.
- Use **燈源開關** to rename each fixture's switch and control it independently, including imported light fixtures. The master switch controls all lights. Switch names, individual states, master state and lighting mode are saved with the room and support undo.
- The blue hanging-head floor lamp binds its source to the actual bulb mesh, including when rotated or resized. Its bulb and inner reflector light up with the fixture's switch and color temperature. Selecting a fixture shows its actual source position in the scene; existing saved lamp assets do not need to be replaced.
- Enable **僅燈光照明** in the lighting tab to remove ambient fill and the editor sun. Only active fixtures illuminate surfaces; all lights off leaves a dark interior. Switch back for bright editing. Wall occlusion is mandatory in this mode, including for previously saved lights with shadows disabled. New fixtures cast shadows by default. Opaque walls block direct light while genuine door/window openings remain open; floor-plan opening walls retain full-height shadow geometry. The compatibility viewport uses a 4096-pixel shadow atlas and a 64-light per-object limit. This is direct real-time lighting, without full indirect light bounces or calibrated lighting calculations.
- Import a local `.glb` model with its real 3D geometry. Importing photos, product-page URLs and AI generation are no longer supported. Saved rooms containing unsupported object types cannot be opened.
- Organize placed objects into collapsible room groups, assigned from floor areas or manually in the inspector. Selecting an object in the scene reveals its room; search also matches room names.
- **匯入** lists the installed model packs; **移除** deletes every installed version of a pack after confirmation. Objects that used it stay in saved projects as grey placeholder boxes until the pack is installed again.
- Installed pack models appear in the normal furniture, kitchen and lighting categories. Repeated model IDs display only the latest installed semantic version; historical assets remain available for saved rooms.
- New rugs default to 0.05 m elevation and retain their actual thickness. Thin rugs remain walkable at that elevation.
- Opening older projects restores missing furniture properties from their GLB assets, including rug walkability, while retaining saved positions and dimensions.
- Export any selected object as a reusable `.glb` model.
- Save a selected object to **My model library** and add it to later projects with one click. Imported GLB models start at their actual geometry dimensions.
- Switch between a perspective view and a top down floor plan.
- Place a 170 cm person and walk through the plan using keyboard controls or a floor click. Sliding doors block movement until opened.
- Undo recent edits with the Undo button or Ctrl+Z.
- Save/open `.homeform.json` projects. Imported assets are copied beside the project file in an `_assets` folder so the project can move to another computer.

## Manually built furniture pack

The [Kenney furniture pack](model-packs/kenney/README.md) converts the downloaded
Kenney Furniture Kit 2.0 into 140 Homeform models, including 23 seats. Install
`model-packs/kenney/Homeform-Kenney-1.0.0.zip` through the model-pack importer.
Furniture now appears in collapsible chair, sofa, bed, table, shelf, storage, rug
and accessory groups; lighting and kitchen cabinets retain their existing sections.
The category expansion state survives panel refreshes during the current session.
Models retain Kenney's CC0 license and embedded materials. Dimensions use a common
human scale; estimated seating and lighting settings can be edited in the inspector.
Run `node tools/build_kenney_pack.mjs` to rebuild from `kenney_furniture-kit`, or
append `--check` to verify the generated pack. Run `res://Tests/KenneyFurniture.tscn`
in Godot to check installation, all GLB imports, category assignment and seating.

The [starter model pack](model-packs/starter/README.md) includes a visual approximation of the MICKE white desk, sized from the published 105 × 50 × 75 cm measurements. Download the ZIP from its [GitHub Release](https://github.com/TurtleGods/IkeaDesign/releases/tag/models-starter-v1.0.0), choose **匯入 → 安裝物件套件 ZIP…**, and confirm installation. Models appear within **物件 → 家具／燈光** and other relevant categories; each model appears once using its latest installed version. No manual extraction is needed. Packs are stored beside the application, work across Windows and macOS, and retain separate version folders. Existing single-GLB imports and the personal model library still work. The included source definition can be edited and rebuilt with `python tools/build_model_pack.py`. This is independently authored geometry, not an IKEA-provided 3D model.

### Portable pack storage

Furniture and material packs use `model-packs/` and `material-packs/` beside the
Windows executable, or beside the macOS `.app` (outside the replaceable bundle).
Both manual imports and in-app updates use these directories. The application
directory must be writable; installation errors are reported without falling back
to AppData. In editor runs, packs use `.local-data/` in the repository root to
avoid mixing installed packs with the tracked source packs.

To retain packs installed by older versions, close the app and copy the contents
of `user://model-packs/` and `user://material-packs/` into the matching portable
directories, preserving pack-ID and version subfolders. Alternatively reinstall
them through **檢查更新**. Old AppData files are not moved or deleted automatically.
The personal model library and update cache retain their existing locations.

The [lounge furniture pack](model-packs/lounge/README.md) includes a 230 cm charcoal
sofa, a reclining orange corduroy chair, a 240 × 170 cm striped rug (6 mm thick),
and a 182 cm blue floor lamp, plus a 105 cm round table, a bent-plywood dining chair
(44 cm seat / 85 cm overall height) and a 160 cm white TV stand.
Version 1.4.0 also adds a three-drawer chest, a two-door cabinet, black shelving,
a 142 cm desk, a wall shelf, a cognac office chair and a blue/black 60 × 90 cm rug.
Version 1.5.0 adds six ceiling pendants: a 45 cm paper globe, a 38 cm white
enamelled metal shade, a 38 cm white shade with a chrome neck, a 38 cm pleated
drum, a 28 cm grey-green bell and a 22 cm dark grey shade. Version 1.6.0 adds the B03F07
master bedroom's 152 × 190 cm oak storage bed with bedding and its 230 cm oak
headboard wall panel with a concealed light, and the 268 cm wardrobe on its west wall, plus a 22.8 × 27 × 29.4 cm countertop
espresso machine that rests on tables and cabinets when placed. Objects whose
properties set `rests_on_surfaces` (the inspector's 可放在桌面／櫃面 checkbox) land on the
table, cabinet or shelf top under the pointer during placement, and on the floor elsewhere. Pendants mount at the room's ceiling height; **吊線長度** in the inspector sets
the distance from the ceiling to the lamp, keeping the canopy in place and
stretching only the cord. Models opt in through a `hanging` property and the
`PendantCanopy*` / `PendantCord` mesh names; run `res://Tests/PendantLamps.tscn`
to verify. Older application versions show them as fixed-size floor models.
Version 1.7.0 adds four wall-wash light channels, each a one-metre profile whose length is set
through the item's width: an upward L channel, an upward curved wall profile, and downward and
upward ceiling-corner coves (110.1 × 63.6 mm). Their `light` properties use `line` (samples about
every 20 cm along the width, with lumens per metre), `aim` and `offset_m`, and
`ceiling_offset_m` mounts a new item below the ceiling. The standard renderer has no bounced
light, so the wash is direct light only.

Version 1.8.0 adds three countertop appliances that rest on tables and cabinets: a 46.6 × 39.3 × 29.5 cm
black microwave, a 45.6 × 44 × 33.1 cm black oven and a 22.6 × 17.1 × 27.5 cm white kettle.

Version 1.9.0 lists the espresso machine, microwave, oven and kettle under Kitchen (`"category": "kitchen"`;
older app versions ignore the field and keep them under Furniture).
Install `model-packs/lounge/Homeform-Lounge-1.9.0.zip` through the same model-pack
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
tag (for example, after changing the version to 1.5.1):

```powershell
git tag models-lounge-v1.5.1
git push origin models-lounge-v1.5.1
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

The [wall air-conditioner pack](model-packs/air-conditioning/README.md) contains
matching white indoor units at 840 × 315 × 270 mm (5 坪 label) and
735 × 315 × 270 mm (4 坪 label), based on user-provided measurements.
Install its ZIP through the model-pack importer, or import either GLB.
Set the item's elevation to mount it on a wall; its origin is the bottom center.
Rebuild with Blender using `tools/build_air_conditioner_pack.py`.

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

### Graphics quality

**畫質** in the status bar chooses between **標準** (the Compatibility renderer, the default, which
runs everywhere) and **高畫質** (Forward+, with SDFGI real-time global illumination when walking in
lights-only mode). The renderer
is fixed when the engine starts, so applying a choice restarts the program with the saved project.

Standard quality has no global illumination, so bounced light is approximated: where a lamp's beam
meets a floor, ceiling, room wall, wall segment or ceiling panel, a few soft fill lights tinted by
that surface light the room (`Main.BounceLight.cs`; at most four per lamp, none for a lamp that is
switched off). The fills only cast shadows in **僅燈光照明** mode. In high quality, walk mode with
**僅燈光照明** on removes the fills and enables SDFGI: lights-only is the mode for studying lamps, and
SDFGI only bounces light off surfaces that are drawn, which walk mode provides with its ceiling.
Walking with daylight is lit the same way in both qualities. Ceilings appear in walk mode only, for single rooms and floor plans alike; the former **顯示天花板** option was removed. The 3D and top
views keep the fills in both qualities. SDFGI has not been verified on a discrete graphics card by the project's own tests.

High quality is a confirmed trial. The first restart passes `--rendering-method forward_plus`
once and asks whether the picture is correct, reporting shaders the graphics card failed to
compile. Only **保留高畫質** writes `user://graphics_override.cfg`, which
`application/config/project_settings_override` loads on later launches. Closing the program
without answering, or a crash during the trial, leaves the next launch on the standard renderer.
The choice is never changed automatically while the picture is usable. If a confirmed
high-quality installation later fails to start, launch once with
`--rendering-method gl_compatibility` and choose 標準, or delete `graphics_override.cfg`.

Forward+ is known to render incorrectly on Intel integrated graphics on macOS, where compute
shaders fail to compile through MoltenVK. Lighting is still tuned for the standard
renderer. Automated tests cover the settings logic only; CI has no GPU for Forward+.

### In-app updates (0.1.4 and newer)

Packaged desktop builds check the public `TurtleGods/IkeaDesign` GitHub Releases
feed in the background at startup. Choose **檢查更新** in the status bar to check
again. The update window lists release notes, application updates and new/updated
model and material packs. Downloads start only when selected, show progress and
can be cancelled. Offline use is unaffected. Editor and headless launches skip
the automatic network check; the editor can still check/install data packs manually.

Pack updates use the existing validated ZIP installers and refresh the catalog;
historical versions remain available to saved projects. Application updates stage
the entire Windows payload or macOS `.app` beside the installation. Save the
current project, then choose **更新並重新啟動**. A detached updater waits for exit,
backs up the previous application, installs the staged version and restarts with
the saved project. The new application must acknowledge startup within 60 seconds;
otherwise the updater attempts to restore and reopen the previous version.
User projects and packs are not replaced. Updating requires a writable installation;
on macOS move the app out of the downloaded disk image/translocated location first.
macOS updates retain the existing signing/notarization limitations of these builds.

Release conventions used by the updater:

- Application tags: `vMAJOR.MINOR.PATCH`, with `Homeform-Windows.zip` and/or
  `Homeform-macOS.zip`. Windows ZIPs contain the EXE, PCK and
  `data_Homeform_windows_x86_64`; macOS ZIPs contain a single `.app`.
- Model tags: `models-<slug>-vMAJOR.MINOR.PATCH`; the catalog ID must be
  `homeform-<slug>` (for example `models-lounge-v1.9.0` / `homeform-lounge`).
- Material tags: `materials-<slug>-vMAJOR.MINOR.PATCH`; the same ID convention
  applies, with `materials-starter` mapping to the existing `homeform-surfaces` ID.
- Each pack release has exactly one installable ZIP. Each ZIP needs GitHub's
  SHA-256 asset digest or a `<ZIP name>.sha256` attachment. The existing pack and
  desktop release workflows publish these checksums. Drafts and prereleases are
  ignored; semantic version comparison prevents downgrades across all release pages.
- Before publishing an application version, keep `native/Homeform.csproj`'s
  `Version`, `native/project.godot`'s `config/version` and both macOS version fields
  in `native/export_presets.cfg` equal. Publish tested packages through the existing
  desktop release workflow. Version 0.1.3 and earlier require one manual install
  of 0.1.4 or newer before in-app updates are available.

Update downloads, helper logs and `last-result.txt` live in `user://updates/`.
Previous application backups are retained in `.homeform-backup-*` directories
inside the Windows installation or `*.app.homeform-backup-*` beside the macOS app;
they can be removed manually after verifying an update. Failed or postponed staging
directories use `.homeform-update-*` beside the installation.

Run `dotnet run --project tests/Updates/Updates.csproj` for offline HTTP-fixture and
replacement tests, and run `res://Tests/Updates.tscn` in Godot for the update UI and
unsaved-project guard. Both desktop CI workflows include these checks.

The `release` directory may contain local builds; the CI artifacts are the current installable packages. The Windows executable needs `Homeform-Windows.pck` and `data_Homeform_windows_x86_64` beside it; keep those together when copying the app. A CI packaged build does **not** require the Godot editor or a separate .NET install.

For a downloadable Windows build, open the [Windows package workflow](.github/workflows/windows-package.yml), choose a successful run and download its `Homeform-Windows-x86_64` artifact. The workflow builds, launches and packages the app on a clean Windows runner. After exporting the Windows preset locally into `release`, run `./package-windows.ps1` to rebuild the ZIP without Godot's temporary export files.

The macOS ZIP contains both Intel and Apple Silicon .NET runtime files. The local ZIP in `release` was built on Windows. The [macOS CI workflow](.github/workflows/mac-smoke.yml) independently exports the Universal 2 app on a Mac, runs the editor tests and launches the packaged app on an Apple Silicon runner. Intel CI tests and installed-package validation are disabled; the exported app still includes both architectures. Download its `Homeform-macOS-universal` artifact from a successful run. Mac builds are not signed or notarized, so public distribution still needs Apple signing and notarization.

## Controls

The interface is in Traditional Chinese.

- Use **鎖定結構** at the top left of the scene while arranging furniture. It
  locks floor areas, ceiling panels, walls, columns, doors and windows, including
  the generated room shell. Editing clicks pass through locked structures to
  furniture; movement, resizing and deletion are blocked while collision and
  lighting remain unchanged. Select a structure from the object list to inspect
  its lock or use **鎖定此結構** for an individual lock. Global unlock preserves
  individual locks. Both lock settings are saved with the project; the global
  toggle and individual changes support undo. Older projects default to unlocked.

- Choose an object from the catalog or model library, move its translucent preview into the room, then left-click to place it. Right-click or press Esc to cancel. Existing objects can still be selected and dragged across the floor.
- Right drag in the 3D viewport to orbit.
- Scroll to zoom.
- Select a beam (a resized ceiling panel), column, wall or furniture item to see edge-to-wall clearances in centimeters, including wall thickness. In **距牆淨距**, enter a distance to position it; zero aligns it with the wall face and negative values show overlap. Directions follow the floor plan. Guides also follow placement previews. Measurements use horizontal rectangular footprints; door/window openings and vertical separation are not subtracted.
- Click **回到房間** at the top right of the scene, or focus the scene and press **Home**, to restore the room framing, zoom and angle. This keeps room contents and measurements unchanged.
- Choose **新增 → 空白房間** for an empty rectangular room or **新增 → B9 範例平面圖** to reset the sample plan.
- Choose **漫遊** (walk), place a person on the floor, then use WASD or arrow keys. Near a chair, sofa, or bed, press X to sit and X again to stand. Click a reachable floor point to walk there; press Esc to exit.
- Use **復原** or Ctrl+Z to reverse edits, and **儲存** or Ctrl+S to save.
- Use the left panel tabs (**房間**, **物件**, **匯入**, **燈源開關**) to build the scene, and the right panel for exact measurements and light controls. The status bar shows the latest message and the mouse controls for the current mode.
- Select an object and choose **匯出 GLB** to save a standalone model file for another project or application.
- Choose **存入模型庫** in the details panel, then find the model under **物件 → 我的模型庫**. The library is stored in the app's local user data directory.

The light brightness and range controls change GPU rendering. Shadows are optional and off by default; no lighting physics solver is involved.

The old Electron experiment was removed after choosing Godot as the desktop stack.
