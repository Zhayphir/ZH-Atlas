# Editing a map

**Settings → Appearance** offers Gilded cabinet (dark, default) and Paper (light). Pick a preview and click **Apply**. The choice is saved on this PC. Map and export colors are independent of the interface.

[Adjust bridge approaches, building bases and biome edges](WORKSHOP.md#scale-bridges-and-ground-blending). Older objects retain their previous appearance until edited.

**You may sell your maps**, including commissions, exports and editable .zhatlas projects, under the [commercial map permission](../LICENSE.md#additional-permission-for-commercial-maps). ZH Atlas requires no map credit or royalties. Check rights for imported content, especially files embedded in projects. Selling the editor or its source code requires separate permission.

The app starts in French. Open **Paramètres**, choose **English**, then **Valider**. Extract the full portable folder before starting. No development tools are required.

[Workspace guide](WORKSHOP.md#english) · **Ctrl+K** opens command search. **Tool** and **Layers** toggle each panel. Use the layer name under the tool title to change the active layer.

1. Choose **New project**. Pick a size or set width, aspect ratio and height. Enable generation for a seeded world, or start with a blank canvas. Select **Descordia** or **Auriane** at Home to open an editable copy.
2. Drag with Land (M) and cut lakes with Ocean (X). For a closed shape click vertices and press Enter. Bucket fills connected areas. Use **Brush (B) → [Ground texture](TEXTURE_ORDER.md#english-quick-guide)** for land or water. Set the width with **Soft edge** and the irregularity with **Natural blend**. Use **Apply to painted ground** to update earlier soft paint strokes. The eraser removes this material from the active layer without disturbing scenery. Select the layer with legacy paint and choose **Apply paint to ground** to convert it. **Ctrl+Z** undoes conversion. Choose **Object on layer** for deliberate overlays.
3. Add a layer using the plus sign on the right. Choose Stamps (O), pick artwork and click to place. Enable scatter to drag a forest. Ctrl-click additional variants in the library. Sort by Y for overlapping trees.
4. Use R for roads, I for rivers, F for linked borders and regions, L for custom paths and G for the island and polygon mode of Territories. Click vertices and press Enter or double-click to finish. Backspace removes the last point and Esc cancels.
5. Use T for text. Click to type a label. Double-click existing text in Select (V) to edit it. Selection targets the active layer. Ctrl adds to selection. Drag nodes to edit a path, double-click a segment to add a node and Alt-click to remove one.
6. **Map → Map settings** configures land, ocean, grid, scale and grading. Measure (U) reports open length and enclosed area. **World** opens dated records. Use N to link a record to a position.

To remove a stamp, activate its layer, use **Select (V)** or **Stamps (O)**, right-click the artwork, check its name and choose **Delete this stamp**. This affects only that stamp. Use **V** and **Delete** for a selection. Unlock the stamp and layer first. **Ctrl+Z** restores deleted objects.

For an island railway, choose **R → Railway → Island bridges**, set layer clipping to **Everywhere** and use a solid line. Click dry land on each of two separate islands. The second click completes the track and bridge. To divide a province use **V → Split territory** and join two points on the highlighted outline. See [Paths and regions](VOIES.md#english).

Open **Biomes (C)** and brush on land. Consecutive nearby marks of the same definition join beneath all objects. Shift-click to resume painting. Ground erasure affects both brush paint and biomes on this layer. Use a separate layer to erase just the biomes. Save a copy before choosing **Apply biomes to ground**. Create or edit a biome in this project, or make a variant. Select land with **V** to see the stroke before moving it. Drag a stamp and release to place. Drag layer rows and hover over blend choices to preview the effect. See [Layers, biomes and placement](WORKSHOP.md#english).

## Navigation

**Sharpen details when zooming** is enabled by default. At higher magnification a new pass refines visible tiles once motion settles. Turn it off in Settings to use only the overview.

Wheel zooms at the pointer. Middle drag or Space + drag pans. Ctrl+0 fits and Ctrl+1 restores 100%. Tab hides panels. F11 enters fullscreen. F1 opens help. Shift + wheel or W/S adjusts size. Ctrl + wheel rotates. H/J reflect objects. Ctrl+C/X/V/D copy, cut, paste and duplicate. Ctrl+G groups, Ctrl+Shift+G ungroups. Ctrl+Z/Y undo and redo. Click the canvas to release keyboard focus from a text field.

## Files

**Plugins** is available from Home and the editor. Choose **Source → New packs** for the latest 640 stamps. Pick a category, source or state, then toggle individual packs using **On** and **Off**. **Enable all** and **Disable all** apply to all matches across pages. To install assets for use across projects, choose **Install .zhpack files** or **Create from images**. Open Plugins from the editor and click a thumbnail to use it. Choosing a private image embeds a copy in your current project. Disabling or uninstalling a pack preserves placed items. Keep redistribution rights in mind.

Use Ctrl+S to save or Ctrl+Shift+S for a new file. Ctrl+O opens a project or its .bak copy. Recovery and preferences are local under `%LOCALAPPDATA%\ZH Entertainment\ZH Atlas`. After an interruption select a recovery date on the dashboard and save a new copy. The recovery interval defaults to three minutes.

Import PNG, JPEG, WebP, restricted static SVG or .zhpack files via Stamps or drag and drop. Custom images are embedded. Asset details store author, license, collection, tags, favorite and default width. Search the library, or select a private image for repeated brush painting. Pack export contains the checked images and metadata. Filters keep previously checked images. Check redistribution rights first.

Ctrl+P exports the map, active layer, selection or visible region. Choose PNG for high resolution. Other formats include JPEG, WebP, PDF, TIFF and hybrid SVG. ZIP options split the image into PNG tiles or render individual layers over shared terrain. The terrain raster has an approximately 8.4 megapixel ceiling. Text and paths are redrawn at export scale.

## Advanced editing

**Restyle a road, railway, river or custom path** with **V → Path appearance…**. For an invisible path choose its layer, then **Edit a path** under **R** for roads and railways, **I** for rivers or **L** for custom paths. Preview color, width, opacity and pattern scale on textured paths. Toggle **Live preview** to compare. Press **Esc** to cancel, or **Apply** to commit a single undo step.

To use a road color on a label, save the swatch first, then select **Text → Palette…**. Click the swatch and apply. The same picker is available for solid paint, lights, grid lines, properties and dated territories.

**Restyle a province** with **Fill and border** immediately after drawing or after selecting the area or stroke with **V**. Adjust fill, opacity and color separately from the stroke width, opacity and color. Switch between **Territory** and **Border**. The map updates as you drag. Pan by dragging the map, zoom with the mouse wheel and uncheck **Live preview** to compare. Editing a shared line affects every side that uses it. Click **Apply** to commit all adjustments together. **Ctrl+Z** undoes them in one step. For a fully transparent area, activate its layer and use **F → Edit an existing shape**. Settings under **New shape** affect the next drawing.

**Save a color** by moving the hue strip and choosing saturation and brightness in the rectangle. Click **+ Save color** under **My palette**. Click a saved swatch to apply it, then the trash icon to remove it from the palette. The palette is local to this PC and shared across maps. Cancelling a map edit leaves saved swatches intact.

Start near the shore with F and finish by clicking in the sea to form a territory. Try a railway or cobblestone road with R. Select one path with V to change **Path style**. Drag a border with V to update linked fills. With G, place three points near the same coast and press Enter for an island. Include an inland vertex for a partial shore. Road and rail bridges follow vector river crossings. See [Paths and regions](VOIES.md) for the ten styles, downstream width and coastline clipping.

- Use **Scale and offset** to align pattern tiles independently of diameter. Shift + click in Brush lists source materials before erasers, masks and effects. Alt + click samples the displayed color. **My brushes** stores named presets in the current project. Pen pressure varies freehand diameter.
- Use **Objects** to find covered items. Use **Folder** and the folder filter to organize, hide or lock layers together. **Hide mask** (D) and **Reveal mask** (A) paint opacity. Inversion, clipping and tone controls affect layer objects. Terrain is shared.
- Enable Bézier handles on a selected path. Move purple tangents, double-click to split a span, Alt + click to remove nodes. Use [width profiles](VARIABLE_WIDTH.md) on solid paths. Pick a stamp, reselect a path and use **Repeat stamp** to create a separate group. See [typography](TYPOGRAPHY.md), [composites](COMPOSITES.md) and [resizing](RESIZE.md).
- Use the history clock for named snapshots. A sibling `.versions` directory stores complete project copies. Opening a snapshot starts a new document. Rename or move the directory separately when moving its parent project. Saving an old project upgrades it from v1 to v2. Use Save As to keep the original.
- Open **Auriane · 4 kingdoms** on the dashboard for a political demo. Optional thermal erosion alters generated relief before sea level is applied. N opens world tools. Create a generated map with kingdom records and switch to Politics. Assign a selected region to a dated territory or fog of war. See [world history](WORLD.md).

**Player preview does not restrict access to the original file.** Flag secrets explicitly. Never give a player the editable project, its thumbnail, a private pack or recovery files. Share a reviewed, flattened player PNG. A layer archive can uncover content behind other visible layers.\n

The installed edition checks GitHub Releases on startup, downloads signed updates automatically and installs them silently on normal exit. Close all windows before reopening. Portable ZIPs require manual updates. Older builds need one manual upgrade.
