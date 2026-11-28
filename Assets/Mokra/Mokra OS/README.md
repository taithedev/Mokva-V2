# Mokra OS

An in-game shell shared with Mokra Wardrobe: Home, Wardrobe, Account, Settings. Uses the existing MokraPlayFab client for status, display name, currency, announcements and inventory count; no second authentication or hardcoded balance. Controller preferences are local. No external OS repository was found, so this is a new Unity-native implementation rather than a port.

Drag a prefab from the Prefabs folder into your scene, or install through Mokra > Wardrobe > Create OS Terminal. See the Wardrobe README for setup and validation.

## Ready-made prefabs
Drag the desired terminal from this folder's Prefabs directory into the scene. Its +Z axis should point away from the player. The UI is created in Play mode. Assign scene account, camera, hands and cosmetic model references as needed. If Unity previously generated a local MokraWardrobe.cs.meta with a different GUID, use the committed meta and reassign old scene components if needed. Use one wardrobe terminal per avatar; multiple terminals do not share live equipment state.
