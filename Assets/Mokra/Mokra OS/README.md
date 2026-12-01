# Mokra OS

Open the existing `Assets/Mokra/Generated/Main.unity`. The saved spawn terminal is an original chunky CRT, separate 54-key physical keyboard, desk, enclosure and cable run. It uses shared materials, combined static housing meshes, lightmap UVs, FC contacts and the existing live services. The full `Mokra Local Player.prefab` and `Mokra Spawn Screen.prefab` have assigned internal references.

Home, Rooms, Wardrobe, Profile, Party and Settings use the black screen, original retro TMP font, vertical navigation, white outlines, selected states and green/orange status text. Staff categories follow authenticated server permissions. Input includes cursor feedback, scrolling, transitions and mutation confirmations. Escape, Shift, Caps Lock and Tab have dedicated physical keys. Canvas text uses TextMeshProUGUI and key lettering uses TextMeshPro with a shared SDF atlas. The portable menu remains available through Escape or supported VR controller menu input.

Colors are three numerical R/G/B digits from 0-9, with no presets, wheels or HEX input. Option 1/2/3 selects the channel; a digit applies immediately, updates the live preview and network color, and queues a debounced persistent save. Enter cycles channels. The portable menu supplies a numeric keypad. The client negotiates the existing 0-15 server contract until revision 7 is deployed; the revision safely migrates saved colors with a backup. Equipped cosmetics and the returning account identifier are preserved.

All 54 physical keys accept FC-tagged fingertip contact with individual cooldown, held-contact suppression, travel animation and spatial click audio. Both local index fingers have 14 mm world-space triggers, compensating for imported bone scale. PC supports direct typing and mouse interaction; arrows/Enter navigate controls. Physical text entry uses the separate keyboard; portable text entry retains its own onscreen keyboard.

Party and advanced staff actions require the revision 7 service. Higher ranks inherit lower features through Player, Beta Tester, Moderator, Admin, Developer and Owner. Testing powers additionally require a verified private testing room and expiring server lease. Teleports require verified shared membership and explicit recipient consent. Kick/shutdown/admission controls require a real authoritative Photon adapter and remain unavailable before it exists. Local preview diagnostics never grant items or modify the real avatar's assets.

**Mokra > Player > Install Control Upgrade** rebuilds the terminal, full prefab and approved equipment registry. Avoid rerunning it merely to refresh scripts after hand-editing the terminal or baking the scene. Script changes and the typeface do not require a terminal rebuild or lighting bake.

See [Legacy deployment](../../../CloudScript/SETUP.md) and [delivery report](../../../MOKRA-UPGRADE.md) for server rollout, authentication and test boundaries. No dashboard access or lighting bake was performed.

See [current TMP and application upgrade](../../../MOKRA-OS-APPLICATIONS.md) for application capabilities, the additive Legacy extension, reward/social deployment and verification boundaries.
