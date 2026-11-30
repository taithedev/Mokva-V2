# Mokra industrial props

58 prefabs cover 29 designed meshes in Facility and Oxide finishes: wooden/metal crates, barrels, shelves, storage cases, lockers, pallets, industrial machinery, pipes and junctions, valves, lighting fixtures, vents/ducts, cable bundles and wall conduits. Existing original project meshes were reused; duct and cable sources were added. No copied game assets or random scattering is used.

All prefabs share one URP Lit material and two 256px atlases. Meshes retain normals, have atlas UVs and generated lightmap UVs. Static batching, GI contribution and occludee flags are assigned. Shelves use compound colliders; simple storage props use simple colliders; curved utility pieces use static mesh colliders. No runtime generator or per-prop material instances are required.

Eight selected prefabs are saved under **Mokra Industrial Dressing** in Main, beside room edges. Placement rejects collider intersections, unsupported floors and positions close to the spawn origin. Route clearance is checked conservatively by placement rules and should also be tested in VR. Props currently await the owner's lighting bake and may appear dark in baked-only rooms until then.

**Mokra > Environment > Build Industrial Prop Collection** recreates assets from the original project sources and Sources here. It preserves existing dressing. The release validation checks UVs, materials and colliders; its rendered contact sheet is `Logs/MokraIndustrialGallery.png` at the project root.
