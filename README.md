# ZH Atlas

**Settings → Appearance** offers Gilded cabinet (dark, default) and Paper (light). Pick a preview and click **Apply**. The choice is saved on this PC. Map and export colors are independent of the interface.

**An offline fantasy map editor by ZH Entertainment for Windows 11 x64.** [Français](README.fr.md)

**You may sell your maps**, including commissions, exports and editable .zhatlas projects, under the [commercial map permission](LICENSE.md#additional-permission-for-commercial-maps). ZH Atlas requires no map credit or royalties. Check rights for imported content, especially files embedded in projects. Selling the editor or its source code requires separate permission.

This is a working pre-release, 0.5.12-preview.1. It includes editable maps, terrain masks, paint, stamps, paths, labels, layers, measurement, procedural world generation and local exports. No account, telemetry, advertising, subscription, server or mandatory watermark. See the [feature matrix](docs/FEATURE_MATRIX.md) for scope and gaps.

![ZH Atlas showing the editable Descordia example](docs/editor.png)

## In this preview

Select a road, railway, river or custom path with **V**, then choose **Path appearance** to preview color, width, opacity and pattern scale on the map. **Palette…** next to a color field opens the same spectrum and saved swatches across tools.

To restyle a territory, press **V**, select its fill or border and choose **Fill and border**. See edits on the map, use the spectrum and click **+ Save color** to keep a swatch across maps. To recover a fully transparent shape, select its layer and choose it under **F → Edit an existing shape**. [Paths and regions](docs/VOIES.md#english) explains shared borders and coastal areas.

[Scale and ground controls](docs/WORKSHOP.md#scale-bridges-and-ground-blending) cover rail approaches, contact between buildings and terrain, and woodland edges.

Open either map from Home or pick one of twelve illustrated templates. In the [workspace](docs/WORKSHOP.md#english), press **Ctrl+K** and search for “bridge”, “forest” or “zoom”. Click the layer name below the tool title to switch layers with the stack folded.

See [Layers, biomes and placement](docs/WORKSHOP.md#english) for layer thumbnails and drag ordering, previews of 16 blend modes, connected brush strokes with **Biomes (C)**, custom biome variants and a unified **Territories** tool. Land selection now highlights the underlying stroke. Stamps preview their placement until release. Keep copies before upgrading projects that you still open in older releases.

**Biomes (C)** and **Brush → Ground texture (B)** change the terrain beneath scenery without creating selectable objects. Set edge width and natural blending independently. [Convert earlier paint and biomes](docs/TEXTURE_ORDER.md#english-quick-guide) from its layer. A tile cache refines text, paths and stamps in the visible area when zoomed in.

Draw textured paths on land. With **F**, close a loop or join two points on the shore to form a province. Pick which side to fill. Drag a border with **V** to reshape the linked regions. Three coastal anchors with **G** and Enter select an island. Use **Split territory** to divide an existing province and **Reunite territories** to merge its two parts. Roads and rails automatically bridge vector rivers. With **R → Railway → Island bridges**, click once on each of two islands to build a viaduct. Right-click a stamp on its active layer with **V** or **O** to remove it. [Paths and regions](docs/VOIES.md) covers land checks, material scale and older projects.

Open **[Plugins](docs/PLUGINS.md)** from the home screen or the editor. Browse 67 bundled packs with 982 stamps and 18 textures. Choose **Source → New packs** to find the 40 latest packs. Filter by category, source and state. Install licensed `.zhpack` files or build your own private packs from images.

The viewport renders in the background and reuses the selection frame during a drag. Try [variable path widths](docs/VARIABLE_WIDTH.md), [curved labels](docs/TYPOGRAPHY.md), [stamp composites](docs/COMPOSITES.md), custom brushes, layer masks, [canvas resizing](docs/RESIZE.md) and [dated territories, relations and fog](docs/WORLD.md).

Projects open from v1 and save in v2. Keep a separate v1 copy if you still use the previous application. Asset packs retain their v1 format.

## Run

Extract the entire portable ZIP before opening `ZHAtlas.exe`, or use `ZHAtlas-Setup-win-x64.exe`. The Windows x64 runtime is bundled. Local preview builds are unsigned. French is the default. In **Paramètres**, choose **English** and press **Valider**.

Use **Explore map** to edit an independent example. Choose **New project** for an empty sea or enable world generation. Drag with Land, switch to Ocean to cut lakes, then paint textures and stamp mountains. Select the right layer before editing. **Ctrl+S** keeps an editable project. **Ctrl+P** exports a rendered map.

**Projects are private.** They include custom images, private entities and hidden layers. Share reviewed player exports only. Check your rights before sending image packs or editable maps. See the [user guide](docs/GUIDE.md), [SVG restrictions](docs/SVG.md) and [asset notices](docs/ASSET_LICENSES.md).

## Build on Windows

Install the .NET 10 SDK and use 64-bit PowerShell. Initial dependency restore requires NuGet. Packaging also needs the pinned NSIS archive.

```powershell
./scripts/build.ps1
./scripts/test.ps1
./scripts/run.ps1
./scripts/package.ps1
```

Read [development notes](docs/DEVELOPMENT.md), [architecture](docs/ARCHITECTURE.md), [current progress](docs/STATUS.md), [contribution guidelines](CONTRIBUTING.md) and [security reporting](SECURITY.md).

## Licensing and status

Created by **Zhayphir — ZH Entertainment**. Original code is available under [PolyForm Noncommercial 1.0.0](LICENSE.md). Software redistributors must preserve the required credit and pass on the terms or their URL. [Third-party components](THIRD_PARTY_NOTICES.md) and [artwork](docs/ASSET_LICENSES.md) have separate terms.
