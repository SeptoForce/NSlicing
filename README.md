# N-Slicing for uGUI

Resize complex UI artwork while preserving borders and internal ornaments. Any rectangular grid is supported within the mesh budget, including 3×3, 5×5, and grids with different column and row counts.

## Quick start

1. Open **Window > UI > N-Slicing**.
2. Choose **Browse sprite** to list that sprite's definitions under **Sprite variants**, or select a definition directly. Click **New** to save a definition for the browsed sprite. A newly opened empty editor also uses the sprite selected in the Project window. You can also use **Assets > Create > UI > N-Slice Definition**.
3. Use a 3×3 or 5×5 preset, import the sprite's existing borders, or enter **Columns** and **Rows**, then click **Apply grid**. Apply resets changed axes to cuts spaced as evenly as whole pixels allow and alternating Fixed / Stretch modes; unchanged axes retain their cuts and modes. Dimensions must be positive, total at most 16000 cells, and fit at least one source pixel per band. The default preview budget is 4096 quads.
4. Set **Outer borders** with **Left / Right / Top / Bottom** thicknesses in source pixels, measured inward from each sprite edge. These move the first/last cuts and stop at neighboring cuts. Expand **All cut positions** for every internal boundary. Each X cut has editable **Left / Right** distances, and each Y cut has editable **Bottom / Top** distances. Both values describe the same cut and stay synchronized, so mirrored cuts can use the same distance from opposing edges. Focusing or dragging either field highlights its exact line in yellow. An axis with no cuts has disabled border fields; an axis with one cut shares that line between its two opposing borders.
5. Click a region to edit its column and row modes or split/merge bands. Cyan outlines the entire affected column; pink outlines the row; white outlines the selected cell. Rows count from the bottom. Matching text describes each axis's effect.
6. Choose **Fixed**, **Stretch**, or **Tile** independently for its column and row. Columns control horizontal behavior, and rows control vertical behavior.
7. Adjust the preview width and height. Drag their numeric labels, or the border/cut-position labels, to scrub values with continuous visual updates. Use **Save** to persist the definition. Undo and redo are supported.
8. Keep the object's standard **Image**, then add **UI > N-Slicing** through Add Component. Image is added automatically if missing. Assign the definition to N-Slicing and set Image's **Source Image**, or click **Use definition sprite** in N-Slicing. Resize the existing RectTransform. Existing Button Target Graphic and script references continue to use the same Image.

Image keeps its sprite, tint, material, raycast, and native-size settings. N-Slicing supplies the band geometry. Disable or remove N-Slicing to return to ordinary Image rendering. A missing or invalid definition leaves the ordinary Image mesh unchanged. Put N-Slicing above other mesh modifiers such as Shadow and Outline so those effects run after slicing.

Double-click a definition to reopen the editor. Definitions can be shared by many images, and editing a definition updates its active consumers. Click **Duplicate** to save an independent variation with the same sprite, cuts, and modes. New and Duplicate choose unique asset paths to preserve existing assets. The variant dropdown displays full asset paths to distinguish similarly named definitions.

**Browse sprite** changes the editor selection. **Definition sprite** changes the artwork used to author and preview the definition. Each standard Image keeps its own Source Image; N-Slicing applies the definition's normalized cuts to that Image's current sprite, including sprite-swap overrides. Use artwork with the same band arrangement when sharing a definition. The variant list is cached between selections and cut edits, and refreshed when the browsed sprite or project assets change. Asset discovery never runs in the drawing callbacks. The picker, grid controls, and highlights are editor-only.

The border fields and cut lists edit the same boundaries and stay synchronized. On a 200-pixel-wide sprite, **Right = 20** places the last vertical line at **X = 180**. Border thickness describes the source region; that band's Fixed / Stretch / Tile mode still determines its resizing behavior. The lists virtualize their rows so large grids do not create one control per cut.

All source-pixel controls use integers. Cut edits, line dragging, new grids, presets, splits, and imported borders snap to whole-pixel boundaries. Cuts preserve at least one source pixel on each side; splitting is disabled when no whole-pixel cut can fit. Opposite-edge values derive from the same rounded position so their sum matches the sprite dimension. Existing definitions are not rewritten when opened; pre-existing fractional cuts display rounded distances and snap when edited. Normalized asset coordinates, UVs, Canvas geometry, pixels-per-unit values, and scale multipliers remain floats.

**Tools > N-Slicing > Create Sample** creates a new folder containing original test-pattern artwork, stretch/tile definitions, and a sample scene using standard Images with N-Slicing modifiers. It preserves the existing open scenes and does not enter Play Mode. Repeated runs create unique folders.

## Slicing behavior

Behavior is defined per column and per row. This keeps neighboring regions connected and avoids incompatible per-cell geometry. A fixed column and fixed row preserve their intersection on both axes. A tiled column and stretched row repeat horizontally while stretching vertically. A tiled column and tiled row repeat in both directions.

Fixed bands keep their source-pixel size, adjusted by the sprite's pixels per unit, the Canvas reference pixels per unit, and the Image's pixels-per-unit multiplier. Flexible bands share the remaining space in proportion to their original lengths. Equal source lengths give equal flexible widths or heights.

When the element is smaller than its fixed minimum, flexible bands collapse and fixed bands shrink together. If an entire axis is fixed, that axis scales as a whole to fit the RectTransform. Layout minimums report the sum of fixed bands, including the Image's pixels-per-unit multiplier. Preferred dimensions use native sprite size and the Image's base pixels-per-unit scale, matching standard Image native sizing. LayoutElement can override these as usual.

Tile size follows source-pixel size. The last repeat is clipped, rather than stretched to fit. Tiling works with Clamp textures and rectangular sprite atlases; it does not require a separate material or Repeat texture mode.

## Runtime and performance

- One standard Image, one N-Slicing modifier, one CanvasRenderer, and one final mesh per element. Image generates its ordinary mesh before N-Slicing replaces that geometry. Ordinary uGUI batching still depends on texture, material, masks, and hierarchy order.
- No Update loop, per-tile GameObjects, custom shader, or package-specific material.
- Mesh rebuilds use uGUI's normal dirty events. Buffer growth allocates when capacity increases; repeated builds within warmed capacity reuse managed buffers.
- Adjacent vertices share storage where position and UV agree. A regular 5×5 stretched grid uses 36 vertices and 50 triangles. Tile seams split UVs where necessary.
- The component defaults to a 4096-quad budget and allows up to 16000 quads, keeping its mesh below uGUI's 65000-vertex limit.
- If tiling would exceed the budget, the builder increases tile size uniformly until it fits. The inspector and preview report this adjustment. Raise the budget or use larger source tiles if the adjustment is undesirable.
- If the base grid itself exceeds an element's budget, the element generates no geometry and its inspector explains why. Increase Quad Limit or remove cuts.

The original 26 focused mesh-builder tests passed in the Unity 6000.6.5f1 Editor on an Apple M2 Pro. These results predate the modifier component and do not validate its lifecycle or integration. Each benchmark used a 100×100 source, a 537×281 destination, 32 warmup builds, and 1000 measured calls to NSliceMeshBuilder.Build into a reusable VertexHelper:

- 5×5 stretch: 25 quads, 36 vertices, 10.930 ms total, averaging **0.010930 ms per rebuild**, with **0 managed bytes allocated** across the measured loop.
- 5×5 tile: 273 generated quads, 960 vertices, 182.541 ms total, averaging **0.182541 ms per rebuild**, with **0 managed bytes allocated** across the measured loop.

These are single-run Editor CPU mesh-generation measurements. They exclude Canvas layout/rebuilding, mesh upload, GPU rendering, first-use buffer allocation, and target-device performance. A static element runs no package Update loop; uGUI still draws its mesh and may dirty it when UI state changes.

See [the verification record](Documentation~/verification.md) and [raw benchmark results](Documentation~/benchmark-results.json) from the original development project. Profile a populated Canvas on the target hardware before setting a whole-interface performance budget.

## Compatibility and scope

Runtime dependency: uGUI only. The package has its own runtime, Editor, and test assemblies, with no P26, Odin, DOTween, or UIEffect dependency. The authoring tools use UI Toolkit; the runtime component uses uGUI.

N-Slicing requires a standard Image and keeps its material, tint, masking, RectMask2D, CanvasGroup, raycast target, and Selectable integration. The Image supplies its current sprite, including Override Sprite; the definition supplies normalized cuts and band modes. Image Type, Fill Amount, Preserve Aspect, and Use Sprite Mesh do not control the replacement geometry. Use Simple Image Type to avoid generating unused sliced or tiled geometry first.

Sprite atlases must disable **Tight Packing** and **Allow Rotation**. Rectangular atlas trimming is accounted for. Regular unpacked sprites and sprite-sheet subrects work without enabling texture Read/Write. Use rectangular raycasts with the modifier. Standard Image's alpha hit testing maps its original geometry, so a nonzero `alphaHitTestMinimumThreshold` makes N-Slicing leave ordinary Image rendering in place and display an inspector warning.

Existing **N-Slice Image** components remain supported. They inherit Image and use the definition's sprite directly. Their existing alpha hit testing and sizing behavior is unchanged. Do not add N-Slicing to an N-Slice Image, because it already performs slicing. Existing scenes and prefabs are not automatically converted.

This version covers uGUI only. It does not provide SpriteRenderer slicing, custom layout groups, per-cell materials, or detached region positioning.

Minimum declared Unity version: 6000.0. Development and validation target the project's Unity 6000.6.5f1. Earlier Unity 6 versions require separate compatibility validation.

## Upgrading to 0.2.0

Use `SeptoForce.NSlicing` in C# imports and runtime assembly references, and `SeptoForce.NSlicing.Editor` for Editor assembly references. Unity asset GUIDs are unchanged, and type migration metadata records the previous identities. Existing definitions and components retain their script references.

## API

```csharp
using SeptoForce.NSlicing;

var horizontal = new SliceAxis(
    new SliceBand(0.15f, SliceMode.Fixed),
    new SliceBand(0.4f, SliceMode.Tile),
    new SliceBand(0.6f, SliceMode.Fixed),
    new SliceBand(0.85f, SliceMode.Tile),
    new SliceBand(1, SliceMode.Fixed));

definition.Configure(sprite, horizontal, horizontal);
image.sprite = sprite;
var slicing = image.gameObject.AddComponent<NSliceModifier>();
slicing.Definition = definition;
slicing.QuadLimit = 4096;
```

Band ends are normalized source coordinates. They must strictly increase, and the last must equal 1. Axis instances are immutable. Configure and SetAxis validate input before replacing existing settings. Runtime changes affect every consumer of that definition; instantiate a definition first if only one image should change.

NSliceMeshBuilder is also usable directly with a reusable VertexHelper. An overload accepts a separate source Sprite so the same definition can be applied to different artwork without modifying the shared asset. It exposes generated quad/vertex counts, effective tile scale, and whether the base grid exceeds the requested budget.

## Reuse in another project

This repository is a Unity Package Manager package. In Unity, open Package Manager, choose **Install package from disk**, and select this repository's `package.json`. Keep all `.meta` files and assembly names intact.

For local development, keep this checkout beside P26 at `../NSlicing`. P26 links `Packages/com.septoforce.nslicing` to `../../NSlicing` with a relative directory symlink. Unity continues to see it as an embedded package; its manifest and lockfile do not need changes. Edit the package in this repository so every linked project uses the same source. Move both sibling folders together, or reinstall the package from its new location if the checkout moves.

Install from Git with Package Manager's **Install package from Git URL** option:

```text
https://github.com/SeptoForce/NSlicing.git#main
```

Develop in this checkout, then commit and push changes to `main`. P26 uses the linked local source immediately. Projects installed from Git keep their installed commit until explicitly updated. To fetch the latest `main`, install again using the same Git URL. Once release tags exist, replace `#main` with a tag to pin a release.

The repository is hosted at [SeptoForce/NSlicing](https://github.com/SeptoForce/NSlicing). No license has been selected.

## Reference

The publicly documented editor workflow of [N-Slicer V3](https://assetstore.unity.com/packages/tools/gui/n-slicer-v3-next-gen-sprite-slicing-beyond-9-slice-359442) was supplied as inspiration. This package is independently implemented and includes none of that product's code or artwork.
