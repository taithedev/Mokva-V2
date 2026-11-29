# Mokra Wardrobe

Unity 2022.3 world-space black-and-white wardrobe and Mokra OS terminal.

1. Pull main and let Package Manager install Unity UI (uGUI).
2. Open the intended scene. Choose **Mokra > Wardrobe > Create OS Terminal** to place a terminal facing the Scene view. Alternatively generate a reusable prefab via **Generate Terminal Prefab** and drag it into a scene.
3. Assign the existing MokraPlayFab account, player camera and tracked controller transforms. For VR use explicit tracked hand references; the camera-parent fallback assumes that parent is the XR tracking origin.
4. Populate Cosmetics with exact legacy PlayFab item IDs, category, descriptions, thumbnails and dedicated avatar child GameObjects. Never assign the avatar root or player/terminal root as a cosmetic. Each item ID must be unique. Run Audit Selected Terminal.
5. Set the Title ID in the existing MokraPlayFab component or its Resources configuration. Configure the legacy catalog and grant owned items in PlayFab. No secret key belongs in Unity.
6. In play mode, open Wardrobe, select a category and item, then equip or try on. Preview only uses owned cosmetics; it resets on changing selection/page/app or disabling the terminal. Equip selections save locally per title/account; ownership is checked against PlayFab inventory.
7. Verify desktop and OpenXR controller interactions, actual models, inventory grants/revocations, restart persistence and account changes. The prefabs are checked in and create their UI at runtime; no placeholder cosmetic models are included.

No multiplayer replication or cloud equipment persistence is included. The account's existing legacy PlayFab guest authentication is unchanged. If you had already imported the old script locally, reassign its component after moving it: the old script had no checked-in meta GUID. The map generator is not modified.

## Ready-made prefabs
Drag the desired terminal from this folder's Prefabs directory into the scene. Its +Z axis should point away from the player. The UI is created in Play mode. Assign scene account, camera, hands and cosmetic model references as needed. If Unity previously generated a local MokraWardrobe.cs.meta with a different GUID, use the committed meta and reassign old scene components if needed. Use one wardrobe terminal per avatar; multiple terminals do not share live equipment state.
