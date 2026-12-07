MOKRA WINTER TOOLS V5.3
Unity 2022.3 / Unity 6 target

INSTALL
1. Back up your project/scene. Remove old copies of ChristmasLightBuilder.cs, SnowPainter.cs, ChristmasLightStrand.cs, ChristmasLightManager.cs, and ChristmasLightPhotonSync.cs from V4 or earlier. Check Assets/Editor and Assets/Scripts/MokraWinter. Do not delete unrelated files.
2. Move this entire MokraWinterTools folder into Assets. Keep its .meta files. Future releases can replace just this folder; keep the manager script GUID stable.
3. Open Tools > Mokra > Christmas Light Builder or SnowPainter.
Generated meshes/materials are saved separately in Assets/MokraGenerated/WinterV5. Keep that folder when replacing the tools, and keep its asset .meta files. Old V4 generated assets are not migrated. Old scene components may become missing scripts; rebuild old lights with V5 or keep the old scene in a backup. Old snow meshes can still render but are not editable as V5 collections.

LIGHTS
Drag one FBX, prefab or scene model into Bulb model (or select it and press Use selected model). Click Start Building, then click two anchors. No collection or glass material selection is required. A mesh object is created automatically and subsequent segments append to it. Material names and emission keywords are used to guess the bulb material; a single material model is colored entirely. For incorrect guesses, use the optional color material override in Advanced. Missing materials receive a generated emissive material. Source mesh data is read in Edit Mode, without requiring the source object to be marked static. MeshFilter geometry is copied; skinned scene meshes can be baked to static geometry, while skinned assets use the shared rest mesh. Prefab scripts and non-mesh effects are not copied. The pivot should be at the socket. Generated objects are marked Batching Static and Contribute GI by default with animation disabled; animated output retains Contribute GI but disables static batching. Lightmap UV generation failures do not block creation.
Choose Wall / roof for straight strands or Hanging for sag. Auto hang / wall tilt uses the hit surface normal, tips bulbs down and away from vertical walls, and points them outward on horizontal surfaces. Choose the prefab tip axis if your model is not down (-Y). Adjust clearance for socket sizes, Extra rotation XYZ for custom rotation, or local bulb offset in Advanced. Q/E adjust Z rotation, R resets, Esc ends chain then stops tool. Alt orbits.
By default one collection per active scene is reused. New separate collection under Advanced makes another. Build on each wall separately when going around corners. Cable paths do not automatically conform to curved obstacles. Ctrl+Z undoes a build. Each segment is limited to 500 bulbs.
The animation manager is optional. Enable Animate lights (optional) before building, or attach ChristmasLightManager to a V5 collection later. In Play Mode set pattern, speed, brightness and other controls in the Inspector. To control additional collections, add their MeshRenderers to Additional Collections and disable/remove their own managers. Animation uses 8 phase groups rather than one renderer per bulb. At most 24 emissive material variants per source/palette/settings, plus wire and other materials. Different palettes/materials can increase the number of slots. All local animations use a shared clock inside each manager; no networking. Compatible emissive shader required. With animation off, an existing manager is disabled but retained; emissive GI is not automatically baked. Bloom is a separate camera/post-processing setting.

SNOW
Open SnowPainter and click Start Painting. Paint on colliders with the left mouse button. Shift erases, Q/E rotate, brackets resize and Esc stops. Use Ctrl+Z to undo a completed stroke. Snow follows the painted collider and the tool skips existing generated snow when finding surfaces.

Each scene uses one Snow object with one mesh asset under Assets/MokraGenerated/WinterV5/Snow. The tool reuses the existing V5.3 snow object and mesh asset when you paint on that scene. Changing the material affects the entire mesh. Overlapping strokes can intersect.

Each stroke updates the visible mesh on mouse release. The mesh asset saves after a short pause in painting. Stop Painting or save the scene to update the optional MeshCollider. Save the scene to keep a newly created Snow object. The eraser applies on mouse release. To bake snow into the lightmap, stop painting and choose Generate lightmap UVs under Advanced. Run it again after adding snow.

Advanced settings include brush geometry, slope, UV tiling, rendering, layers, tags, an optional parent, and custom scripts. Scripts and template components are attached when the Snow object is created. For later changes, edit its components in the Inspector. Use a solid non-convex collider for precise collision on large static snow meshes. A convex trigger approximates the painted shape.

Keep the generated asset folder and its .meta files when updating the tool. Older mesh revisions may still be referenced by other saved scenes or prefabs.

VALIDATION
The winter tools use standard Unity APIs and have no third-party package or Photon dependencies.
