# MokraV2

Unity 2022.3 LTS VR horror prototype (2022.3.62f1). Uses OpenXR packages and standard Unity physics.

## Setup
Open the repository root in Unity Hub with Unity 2022.3 LTS. In Project Settings > XR Plug-in Management, enable OpenXR for your target platform and add the controller interaction profile. To generate a prototype scene, select Mokra > Generate Test Map, then press Play. For manual setup, use a scene with a rigidbody/capsule player root, tracked head camera and hand transforms (all children of the player root), and assign references to MokraPlayer. Put walkable geometry on a separate layer from the player and use that layer in handSurfaces.

Create scrap prefabs with a Rigidbody, Collider and ScrapItem. Set values and rarity per prefab. Assign prefabs, spawn points, player and monster to MokraRound. Give MonsterBrain a NavMeshAgent, target player root, eyes and patrol points; bake a NavMesh from the Navigation window. Add an ExtractionZone trigger and assign round. Add SplashZone triggers to water areas.

Desktop test: WASD movement; hold E to grab nearby scrap with the left-hand transform. The temporary round selector is available in the desktop Game view. VR input uses controller grip and tracked poses.

The gameplay implementation is local only: credits use PlayerPrefs, and Become Monster uses an AI runner. Photon PUN/Voice multiplayer, PlayFab persistence, player models, final production scenes and in-world VR interfaces are not integrated yet. No Unity build or headset test has been run. The scripts are a prototype, not a verified full game.

## Light Studio and environment tools
- Mokra > Tools > Light Placer: drag in any Project prefab containing a Light. Start placing, then left-click collider surfaces in Scene view. Esc stops. Local +Y points away from the surface by default; use rotation offset for other prefab axes. A built-in prefab can be generated with one button.
- Automatic layout: select a room/floor object with renderers or colliders, choose spacing and ceiling raycast or fixed-height mode, preview, then place. Undo removes the batch. Ceiling mode requires actual collider undersides; use fixed height for open maps. Layout uses rectangular world bounds, not automatic room segmentation.
- Mokra > Tools > Audit Current Scene checks missing references and realtime shadows. Auto Setup Selected Scrap adds physics components to selected scene objects; Bake NavMesh rebuilds navigation.
- The test map includes dim point lights, subtle lighting variations, a flashlight (F or right secondary button), and a noise trigger. MokraDoor can be added to a trigger object with a separate kinematic panel assigned. Scrap rarity is weighted by value and optional automatic round restart is available.

## Feature expansion
Run Mokra > Tools > Generate Original Textures to create 12 procedural PNG textures and materials (concrete, steel, rust, tiles, hazard stripes, water, gold, crystal, fur, corruption, cave rock, rubber). Test Map automatically calls this generator. Textures are generated locally in Unity; they are not extracted from Gilla.
The test map includes a local seven-stage platform course, access card/reader and door prototype, ore node (press M near it on desktop), XP and daily quest rewards. Avatar color component supports saved color selection but requires a model and UI to wire. Current water course uses contact failure rather than a dedicated aquatic monster. The access gate is a prototype, not a complete vault map. Multiplayer matchmaking, voice, map voting, spectator camera, cosmetics storefront and cloud persistence remain pending.

## Industrial facility update
Regenerate the scene using Mokra > Generate Test Map. The facility has no floating world labels; green illuminated buttons identify the recycler and stash. On desktop, hold E to grab scrap and press G near the station. In VR, bring a hand near the station button and press that controller's primary button. The recycler contributes held scrap to the active round score. The stash holds up to 12 matching scrap items for the current round; use it with an empty hand to eject the oldest item. Stored items are cleared when a new round starts. These are local gameplay prototypes, not persistent or multiplayer services. The revised texture generator caches its version; use Mokra > Tools > Generate Original Textures to force a refresh. Unity compilation and headset tests remain outstanding.

## Clean facility and lighting update
Regenerate TestMap with Mokra > Generate Test Map. The generated scene removes floating labels, the debug HUD, empty display pedestals and the visible capsule. The creature uses the existing Mokra player FBX as a static rigged model; animation is not yet configured. Player physics retains its invisible capsule collider. Desktop round selection is now 1/2/3, daily claim is H, and station use is G. The lighting profile is adapted from the supplied Keos Lightsettings package: Fast uses 1024 lightmaps and 15 texels/m; Quality uses 2048 and 20 texels/m. Both use Progressive CPU, baked indirect lighting, ambient occlusion and light probes, with eight nearby point lights active at runtime. Select Mokra > Lighting > Bake Current Map after generating; Quality is optional. The original package is not required or redistributed. Unity generation, baking, and headset validation are still required.

## Facility expansion V5
The generator now builds a 192 x 144 meter facility with six new zones and connecting routes. The generated scene contains no AI creature, temporary avatar, or floating labels. The original avatar assets and locomotion code are retained for future integration. Scrap, mining, storage, recycling and the survival course remain available. Desktop controls: 1 for scrap, 2 for survival, 3 or 4 for untimed exploration when no creature is assigned. Generate the scene via Mokra > Generate Test Map, then use Mokra > Lighting > Bake Current Map for indirect lighting. This update changes the generator, not the checked-in scene, and has not been compiled or profiled in Unity.
