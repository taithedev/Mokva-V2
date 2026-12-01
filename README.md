# MokraV2

Unity 2022.3 LTS VR horror game prototype (2022.3.62f1). Uses OpenXR packages and standard Unity physics.

## Current Main integration

Latest: [compact instant terminal and authorized mod-menu repair](MOKRA-COMPACT-MODS.md).

The latest terminal changes are documented in [TMP and application upgrade](MOKRA-OS-APPLICATIONS.md), including the 54-key keyboard, data-driven applications and remaining server activation requirements.

Open `Assets/Mokra/Generated/Main.unity`. The official blend-shape player is attached to the installed PRISM Aylyn rig; Escape opens Mokra OS. Both Photon App IDs are preserved. The current deployed Legacy script remains authoritative; local revision 7 and the authenticated control service are prepared for manual deployment. See [upgrade delivery and validation](MOKRA-UPGRADE.md). See [service setup and current external requirements](CloudScript/SETUP.md) and [Mokra OS](Assets/Mokra/Mokra%20OS/README.md). Historical update notes below describe earlier map versions and do not supersede this setup.

## Play the facility

The current Main scene has the saved industrial CRT spawn terminal and portable Mokra OS menu. The historical TestMap sections below describe earlier layouts. Press Esc for the desktop overlay or the OpenXR menu button for the VR panel. See the [multiplayer setup](CloudScript/SETUP.md) for the PlayFab, Photon and gateway release steps.

Open the existing TestMap scene in Unity 2022.3.62f1 and press Play. Mokra OS is directly in front of spawn. Use the terminal for rooms, wardrobe, profiles and comfort settings. The Intake Junction is south of the spawn hall near (0, 0, -34). Follow the west tunnel to the maintenance climb. The east tunnel opens from the sluice lever. In VR, bring a controller to the lever and press primary. On desktop, press T near it. Use WASD and Space to move and jump, and hold right mouse or use arrow keys to look around.

The scene, terminal prefabs, wardrobe items, and Intake & Relay wing ship checked in. The Android target uses ARM64 IL2CPP, Vulkan, OpenXR and the Mokra Quest quality preset. The Windows target has OpenXR profiles for Touch and Valve Index.

See [Mokra OS](Assets/Mokra/Mokra%20OS/README.md) for PlayFab and Photon setup, and [project structure](PROJECT-STRUCTURE.md) for asset locations and the Unity validation command. Local exploration, standard-issue cosmetics and settings work offline. Live rooms require a Photon Realtime app and PUN 2. Premium cosmetic ownership and profile operations use the existing Mokra PlayFab title and its legacy inventory.

## Reuse the wardrobe in another map

Drag the **Mokra Wardrobe** prefab from `Assets/Mokra/Mokra Wardrobe/Prefabs` into the map with its root at floor height. Point its front toward the player. The prefab opens on Wardrobe, uses an existing scene loadout and account when available, and otherwise creates one shared loadout for all copies of the prefab. A scene camera tagged MainCamera is enough for desktop input. A Mokra player rig enables VR interaction.

Assign wearable models in the prefab’s catalog asset and use matching PlayFab item IDs. Configure the title, catalog and currency in MokraData. Existing guest accounts use their saved installation ID. If PlayFab returns error 22000 on a fresh installation, configure a PlayFab-supported account creation flow for that title. See [PlayFab anonymous authentication](https://learn.microsoft.com/en-us/gaming/playfab/identity/player-identity/platform-specific-authentication/anonymous-login).

## Earlier project updates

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

## Core systems V6
Regenerate TestMap after pulling main. Explore is now the default mode. On VR use the right thumbstick horizontally for 30-degree snap turns; comfort and haptic settings are configurable on MokraComfort and persisted through its Configure method. At the spawn access counter, use the controller primary button near amber (scrap), blue (survival), or green (explore) mode buttons. Five invisible supply zones recharge the flashlight and record recovery points; falling below or outside the map returns the player to the most recent checkpoint. Gorilla movement now uses a body capsule sweep, bounded velocity samples, validated XR tracking poses and reset-safe teleportation. No AI or avatar is instantiated by the generator. Desktop controls remain WASD, Space, E, F, G, H and 1–4. Unity compilation, lighting baking and headset profiling have not been run; validate these before shipping.

## Landmark map V7
The generator adds a double-height north turbine atrium with two stair routes, elevated catwalks and a crossbridge, a west processing plant, east repair workshop, textured metal tread and glazed masonry, additional scrap locations, lane markings and region-specific point lighting. Existing gameplay locations and player physics remain unchanged. Pull main and run Mokra > Generate Test Map, then Mokra > Lighting > Bake Current Map. The checked-in TestMap scene is not regenerated by this commit; Unity compilation, navigation, lighting and headset performance still require local testing.

## Annex map V8
The facility grows to 192 x 216 meters (50% more floor area). Two new wings contain twelve individually furnished rooms, including two double-height halls with stairs and catwalks. New coolant, reservoir and relay equipment uses cylindrical geometry, and the annexes include four recovery checkpoints, expanded light probes, linked front and rear passages, and additional scrap spawns. Existing modes, stations, player physics and the V7 landmarks are retained. Pull main, run Mokra > Generate Test Map, then Mokra > Lighting > Bake Current Map. This is a generator update: the checked-in scene has not been regenerated and Unity compilation, collision testing, light baking and Quest profiling remain outstanding.


## Account and material integration V9
Pull main and open Unity 2022.3.62f1; allow Package Manager to resolve the new JSON and UnityWebRequest dependencies. Run Mokra > Generate Test Map. The generated scene contains a Mokra Account object with the MokraPlayFab component. Set Title Id in its Inspector, or create Assets/Resources/MokraPlayFabConfig.txt containing only the Title ID (used as the fallback on every generated map). Do not include any PlayFab secret key. Leave the Title ID empty for offline development.

The component implements HTTPS guest login, account display name, legacy inventory and MB currency reads, MOTD, rename, ban state and retry/reconnection. Use onChanged/onStatus events to connect UI; call Connect, Refresh or Rename from UI actions. Guest identity is a random per-install identifier in PlayerPrefs, for development only: clearing app data loses access and local storage is not a secure credential vault. Production needs verified platform authentication and server-side authorization for multiplayer, purchases and rewards. Photon integration, cloud progress writes, account UI wiring, and the supplied legacy script's Meta username flow are not implemented by this component. Enable the relevant Client API permissions and configure the legacy catalog, currency MB and MOTD in PlayFab Game Manager. Local round credits remain separate from cloud currency.

Texture revision 6 generates metallic/smoothness maps alongside albedo and normal maps for all 17 environment materials. Collectible models have additional gear teeth, mineral housing and metal fittings. The real player FBX, shaders and locomotion remain unchanged. Regenerate the map and bake lighting locally; Unity compilation, live PlayFab requests, visual quality and Quest performance have not been tested in this environment.

## Operations and runtime V10
Pull main and regenerate TestMap using Mokra > Generate Test Map. An enclosed operations terminal near spawn (-10, 0, -5.8) displays mode, timer, score, local credits, level, PlayFab account state, cloud balance and MOTD. In VR, bring a tracked hand near the blue or green button and press primary; desktop players can press R (refresh) or J (claim) within reach. Local daily rewards and cloud currency remain separate. Text is attached to the terminal, not floating around the map. The service room now has modeled ventilation grilles, brackets and cable trays.

Runtime changes include a reusable active-scrap registry for round cleanup, no scrap population during survival, duplicate round-end guards, tracked controller pose validation, tracking-gated station controls, dynamic realtime light budgets, and serialized PlayFab request handling. The existing avatar and locomotion implementation are preserved; player tracking validation is updated in MokraPlayer. The account system still requires a Title ID and production platform authentication. Unity compilation, generated-scene geometry, terminal layout, baked lighting, live PlayFab login and VR performance require local validation. Photon multiplayer is not included in V10.

## V11 — Shader library and reusable systems
64 original Built-in Render Pipeline shader source assets are organized in Assets/Mokra/Shaders/Library: Environment, Industrial, Organic, Stylized, Lighting, Hologram, Particles and Transparent. There are 32 Standard surface shaders and 32 unlit effects. Run Mokra > Shaders > Generate Materials to create one starter material per shader, and Mokra > Shaders > Audit Library to report imported shader errors. Assign materials to meshes manually; existing map/player materials are preserved. These are not Gilla assets, and are not intended for URP/HDRP.

Assets/Mokra/Scripts/Modules contains eight optional components for material pulse, texture scroll, adaptive light budgets, distant decorative renderer culling, ambient audio zones, proximity actions, cosmetic ownership display and door motion. Set references in Inspector. These are prefab building blocks, not automatically connected to the current scene; the adaptive light component is opt-in and only use distance culling on decorative objects. Audio clips are not included. Cosmetic visibility is presentation only, not authoritative security. Unity compilation, shader variant checks, Quest profiling and live multiplayer remain unverified.

## V13 — Surface and bitmap font libraries
Added 540 procedural Texture2D sources in Assets/Mokra/Textures/SurfaceLibrary (180 matching albedo, normal and metallic/smoothness sets), and 12 bitmap display styles in Assets/Mokra/Art/Fonts. Import with Unity 2022.3, then use Mokra > Textures > Generate Surface Materials or export selected PNGs. Bitmap fonts target legacy TextMesh, not TMP/TTF. No existing materials, scene or player assets are replaced. Unity importer compilation, visual checks and Quest memory profiling remain required.

## V14 — VR contact locomotion
The existing MIT GorillaLocomotion integration is upgraded, not replaced with a competing player controller. Changes include corrected head sweep displacement, capped hand/head correction, capsule slide along walls, time-based launch momentum, floor-origin OpenXR setup, tracking-loss/recenter/focus recovery, adjustable arm reach and palm radius, and grabbing using contact followers. The real player model is unchanged. Hand movement works by pushing solid level geometry; use both hands for climbing, release to carry momentum. Thumbstick snap turning and desktop fallback remain. Generate TestMap, enable OpenXR on Android/PC, select appropriate controller profiles, and check floor calibration. For avatar IK use MokraPlayer.LeftContact and RightContact as the visual hand targets. Headset compilation, tracking, collision and performance testing are still required; this is not a verified Quest build.
