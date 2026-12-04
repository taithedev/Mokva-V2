# Become the Monster lobby

`Assets/Mokra/Maps/BecomeThemonster.unity` is **the lobby only**. It is not a voting option or a gameplay arena. The previous auto-created Facility/lobby copy has been removed from the voting catalog. The lobby remains 6 × 6 metres, with the main game's computer and desk and no added point/task lights.

The local player is copied directly from **Assets/Mokra/Maps/MainUPDATED.unity → Rig/AYLYN**, including its original controller, tracking, model and settings. The visible model is aligned with its tracked head before the existing IK runs, so it follows movement and teleports. The original MainUPDATED scene is unchanged.

## Pick the arrival point for each map

Keep your real map geometry and its arrival objects in the loaded scene. The system does not copy, move, resize or generate the map.

1. Put an empty GameObject on a safe floor **inside your actual map**, outside the lobby. Rotate it to face the direction players should look when arriving.
2. Select that object and open **Mokra → Become the Monster → Choose Map Teleport Point**.
3. Set the permanent **Map ID**, the title for its voting card, and **Player Teleport Point**.
4. Optionally assign a separate **Monster point**. If empty, the monster arrives at the same point; runners have the normal hiding countdown to move away.
5. Press **Save Map Destination**, then save the scene.

Alternatively, select **Mokra Become the Monster** in the Hierarchy. Its **Map Destinations** array has one entry per voting card. Drag your chosen object into **Player Teleport Point** for each entry. The **Map ID** must match that card in **Map Catalog.asset**. Optional **Extra Runner Points** let runners spread across several starts.

The initial four entries are placeholders awaiting your chosen points. They are unavailable for voting until configured. No arbitrary arrival positions have been assigned on your behalf. Rename the cards and assign thumbnails in the map catalog.

A winning vote teleports participating players to that map's assigned world position and rotation. It does not instantiate another copy of the lobby or alter the destination geometry. Eliminated players, late joiners and players between rounds stay in or return to the lobby. Points inside the lobby cannot be selected as gameplay destinations.

All clients need the same geometry, map IDs and destination configuration in their build. These are points in loaded scenes, not automatic loading of separate scene assets. If a map is authored in a separate scene, make sure that scene is loaded before its points are used.

## Queue and rounds

The left-wall **Join Become the Monster** board and computer Quick Join use the dedicated **BecomeMonster** queue, up to 10 players. Voting starts with at least two players and one configured destination. Defaults remain a 25-second vote, 10-second head start, 120-second round and 8-second results.

The staff board requires verified staff authorization and a verified Photon identity. The prepared `CloudScript/MokraMonster.Legacy.js` extension still needs publishing to the existing live PlayFab title for the new staff commands; the existing live roles/configuration must be preserved. Normal matchmaking and rounds do not depend on those new staff endpoints.

## Checks and backups

**Mokra → Become the Monster → Validate Current Lobby** checks the installed scene. The Play Mode verification exercises actual controller movement, chosen-point position/rotation, independent destinations, monster start, return to lobby, rejection of the lobby as a map, untouched destination transforms, visual/head alignment and live authenticated Photon matchmaking.

Reports are in `Logs/BecomeMonster/`. The scene before replacing the player is preserved as `BecomeThemonster-before-MainUPDATED-player.unity`. MainUPDATED is loaded read-only for copying and is not saved by the installer.
