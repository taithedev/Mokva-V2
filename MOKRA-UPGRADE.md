# Mokra V2 upgrade delivery

The existing open production project was modified directly at `C:/Users/taian/Documents/Codex/2026-11-28/https-www-zuzuos-lol-https-www/work/Mokva-Production`. Open `Assets/Mokra/Generated/Main.unity`. The Downloads checkout was not used for this implementation.

## Installed changes

The old desktop housing was replaced with an original chunky CRT monitor, chamfered bezel, tapered rear cabinet, ventilation, separate sculpted keyboard, desk/frame, computer enclosure and cables. Shared materials and combined static housing meshes have lightmap UVs and appropriate collision. The keyboard has 50 working keys, FC-only contacts, individual cooldown, held-contact suppression, animated travel and spatial click audio. Both index-finger triggers compensate for imported bone scale to maintain a 14 mm world radius. Existing scene edits and the user's lighting bake were preserved; this upgrade did not run a bake.

The 4:3 Mokra OS screen uses an original pixel typeface, black background, outlined controls, vertical navigation, selected states, transitions, scrolling, cursor feedback and confirmation overlays. Home, Rooms, Wardrobe, Profile, Party and Settings are connected to the existing services; Staff categories follow server permissions. Physical arrows/Enter and Option keys, PC typing/mouse input and the portable Escape menu are wired. Public-facing text avoids backend implementation names. The font source generator is `Tools/build_terminal_typeface.py` and uses only Python's standard library.

Wardrobe colors now use numerical R/G/B digits 0-9, immediate preview/network updates and debounced persistent saves. Presets, wheels and HEX controls were removed. Existing deployed 0-15 handlers remain supported through negotiated conversion; prepared revision 7 validates RGB9 and migrates legacy colors once with a saved backup. Equipped cosmetics remain intact. Account identifiers, automatic sign-in, actual usernames/account details, balances, progress and the old SDK are preserved.

The official blendshape model, original materials/textures, all 26 blendshapes, facial bindings and genuine PRISM Aylyn package/credits are retained. Remote pose snapshots now use configurable interpolation delay, bounded extrapolation and teleport resets. Local locomotion physics remain separate from remote visuals. Exact RGB9 colors, equipped cosmetics and facial packets are included in late-join network state. Full local-player, remote-avatar and terminal prefabs have assigned references.

Both Photon App IDs remain unchanged, as do `MokraFacility-2`, `us`, Title `183FAE`, currency `CR`, catalog `DLC`, MOTD key and refresh interval. Mokra Data remains in the permitted unverified authentication mode. Optional PlayFab Custom Authentication uses separate Realtime/Voice tokens and refuses anonymous fallback when enabled.

The existing 58 industrial prop variations and shared materials/colliders/UV2 remain. The Assets-wide Editor registry now selects 68 eligible static prefabs, including a testing platform, with configurable maximum entries and exclusion budgets. It exports matching server metadata in `CloudScript/PrefabRegistry.json`; runtime builds do not use UnityEditor APIs.

## Revision 7 prepared for deployment

The full deployment file is [CloudScript/MokraCloudScript.js](CloudScript/MokraCloudScript.js). The supplied original remains byte-for-byte in `MokraCloudScript.v5.reference.js`, SHA256 `561F87CFC5C29B60BEED8D42052A0B5701200605A6A5456025DD891921553883`. No dashboard was accessed and no new backend revision was deployed.

The exact inherited hierarchy is Player < Beta Tester < Moderator < Admin < Developer < Owner. Legacy handlers and the authenticated control service both validate real callers and action permissions. Mutations use durable request receipts, target-name/rank protection and rate limits; client role values grant no authority.

| Capability | Implementation and remaining activation |
| --- | --- |
| Beta tools | Bug/feedback queue, development notes, cosmetic previews, reduced-motion experiment and authorized beta rooms |
| Player inspection | Current lobby search, connection status and reported colors/cosmetics; private IDs only for verified peers |
| Moderation | Temporary/permanent bans, warnings, unban and protected targets; server rank/duration checks |
| Teleport/spectate | Local observation controls and server consent requests; verified shared membership required for teleport commands |
| Admin tools | Report review, activity history, room/private announcements and authorized room management |
| Testing powers | Admin+ flight, bounded speed and temporary platforms; expiring leases in verified private testing rooms |
| Developer tools | Search by name/folder/category, prefab preview, spawn/quantity, move/rotate/scale/duplicate/delete/cleanup, rig/facial/material diagnostics |
| Owner tools | Credit grant/revoke with retained server policy, catalog-validated cosmetic grants/revocations, maintenance/beta policies, MOTD configuration and recent-account dashboard/search |
| Announcements | Durable global/room/player delivery, title/message/color/style/duration/sound and history |
| Parties | Authenticated invite/accept/decline/leave, leadership succession and shared room joining |
| Kick/shutdown/admission | Prepared contracts; require a real authoritative Photon enforcement adapter in addition to verified authentication |

The Node/SQLite service enforces object ownership and budgets: 40 per room, 15 per creator, 15k triangles per object and 180k per room, quantities 1-5 and scale 0.1-3. Scripts/cameras/player systems are excluded from the registry. Shared props are static snapshot objects. Notifications poll authenticated shared storage and deduplicate; warnings use the same delivery path. Preview tools never grant items or rewrite real avatar materials.

## Observed validation

- Windows player scripts compile: 84 assemblies. Android: 85 assemblies. These are compatibility checks, not a complete APK/IL2CPP build or Quest certification.
- All 34 local Legacy/control/service tests pass. Coverage includes 1000 RGB9 combinations, 4096 legacy-color migrations, inherited roles, forgery/rank/name protection, idempotency/rates, scoped delivery, parties, consent, testing leases, object budgets and HTTP/verified admission boundaries. External Legacy APIs are mocked; SQLite transactions are real.
- The installed Legacy SDK correctly round-trips nested action objects, booleans and arrays without SDK replacement.
- Live automatic account sign-in returned Allowed/Owner. A private PUN room and second Realtime late-joining client exchanged poses, exact RGB9, cosmetic snapshots and supported facial packets. Voice joined the corresponding room. Microphone transmission/playback and proximity behavior were not exercised.
- Play Mode recorded no runtime errors, one main camera/listener, 26 preserved blendshapes, zero desktop eye alignment error and approximately 4.8 cm wrist error in the desktop test pose.
- FC filtering, held-input suppression, cooldown, backspace, Enter, injected PC text and Input System Escape open/close passed. Physical VR typing/menu input still needs headset testing.
- Staff, Party and confirmation layouts were rendered in an isolated test with temporary permissions and polling disabled, then restored. No privileged live action or account color write was performed.
- Asset validation checks internal references, testing/indicator wiring, FC relays, audio, registry, model/IK/facial bindings and every original prop's materials/collision/UVs. Final UI captures show headers, navigation and controls with the imported pixel typeface.

Evidence is under `Logs`: `MokraIntegrationVerification.json`, `MokraDataTests.txt`, `MokraReleaseValidation.txt`, `MokraPlayerCompilation.json`, `MokraControlTests.txt`, `MokraPrefabIndex.json`, page captures and `MokraDesktopTerminal.png`.

## External configuration and hardware tests

Follow [CloudScript/SETUP.md](CloudScript/SETUP.md) to deploy revision 7 and the durable HTTPS service. **Merge live staff account arrays and policies before deployment** because the supplied reference contains empty arrays. Keep secrets in server environment variables and Title Internal Data. Approve matching registry IDs/definitions and private testing-room IDs. The service-dependent Party/advanced tools remain unavailable against the current live v5 title; layout tests do not establish live backend operation.

The application owner must configure Custom Authentication for both unchanged Photon apps before selecting PlayFabCustom. Trusted membership/admission hooks are additionally required for testing/consent-based verified actions. Secure kick/shutdown/admission also require an authoritative eviction adapter; there is no Master Client fallback. The current unverified Photon mode cannot prove a peer owns a claimed account name. Cosmetic visual enforcement requires Photon server support too.

Quest controller reach, typing/menu behavior, tracking/IK, locomotion comfort, microphone/proximity/mutes, network interruption/reconnect and device frame/thermal timing remain manual hardware tests. No full device build, new-service deployment or privileged live mutation is claimed. No accounts, inventory, credits, saved colors or progress were reset by these checks.
