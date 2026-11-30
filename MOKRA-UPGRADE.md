# Mokra V2 upgrade delivery

The open production project was updated directly at `C:/Users/taian/Documents/Codex/2026-11-28/https-www-zuzuos-lol-https-www/work/Mokva-Production`. Open `Assets/Mokra/Generated/Main.unity`. The Downloads checkout was not used for implementation.

## Installed and saved

The spawn station is now a separate industrial desktop monitor, physical keyboard, computer enclosure, desk and cable run. It has combined static housing meshes, shared instanced materials, collision, lightmap UVs and one small unshadowed task light. The monitor depth was corrected after full-scene rendering exposed housing occlusion. No lighting bake was run.

All 43 physical keys have FC-only contact relays, individual cooldown, duplicate-contact suppression, animated travel and click audio. Both local index fingers have 14 mm world-space triggers; the 100x imported bone scale is compensated. PC typing, screen interaction and portable Escape controls are preserved. Notification audio is a separate small mono asset.

The black-and-white interface uses outlined buttons, selected states and transitions. Home, Servers, Wardrobe, Profile and Settings remain available; Staff is filtered by actual server permissions. Wardrobe contains RGB 0-15 sliders, presets, Apply/Reset/Revert and the official model preview. Reset/revert preview behavior was repaired. Public messages hide service implementation details while private diagnostics remain available. Account details and names continue to come from the existing authenticated account.

The original model, materials/textures, Aylyn package and credits, all 26 blendshapes, facial bindings, current login method, persistent account identifier, Legacy SDK, map and existing baked lighting are preserved. Both Photon App IDs, `MokraFacility-2`, region `us`, title `183FAE`, currency `CR` and catalog `DLC` remain unchanged. Authentication stays `PermittedUnverified`; `PlayFabCustom` never falls back after activation. Confirmed account revocation/sign-out clears active room participation. The installed SDK now serializes nested control arguments through its native serializer without replacing the SDK or its plugin.

The full local-player, terminal and remote-visual prefabs are saved with assigned references. The existing 58 industrial prop variations, shared atlas materials, colliders and UV2 remain available. A Resources registry and `CloudScript/PrefabRegistry.json` register eligible static equipment for server-synchronized spawning.

## Revision 6 tools prepared for deployment

The client negotiates `ControlVersion` from the server. Advanced tools stay hidden against the current v5 deployment. The complete Legacy revision is `CloudScript/MokraCloudScript.js`; the supplied original is preserved byte-for-byte in `MokraCloudScript.v5.reference.js` (SHA256 `561F87CFC5C29B60BEED8D42052A0B5701200605A6A5456025DD891921553883`). No server revision was deployed and no dashboard was accessed.

| Capability | Implementation and authorization |
| --- | --- |
| Player management and staff directory | Recent signed-in usernames and roles, with exact authenticated account lookup for targets |
| Temporary/permanent bans | Existing Legacy ban API, rank/duration protections; permanent bans Owner-only |
| Unban | Owner-only Legacy ban revocation |
| Kick | Requires verified membership plus a real authoritative Photon adapter; unavailable without it |
| Credits | Owner-only, existing server grant flag and amount limit retained |
| Cosmetics | Owner-only catalog-validated Legacy grants/revocations with durable audit receipts |
| Staff logs | Durable named activity records and review state |
| Global/local/target announcements | Authenticated shared storage, style/color/title/message/duration/sound, preview and history |
| Maintenance/tester policy | Owner-controlled persisted policies, existing bypass permissions retained |
| Shutdown/admission controls | Owner shutdown and Admin admission controls require the authoritative adapter |
| Equipment tools | Developer/Owner search, category browse, preview, spawn, move, rotate, remove and cleanup |
| Administrative overview | Permission-filtered player, staff, report, history and policy views |
| Beta testing | Bug reports, configured upcoming features and authorized testing rooms when securely supported |
| Private developer tools | Frame/ping diagnostics and local cosmetic/26-shape facial previews; no item grants or loadout changes |

Privileged calls are authorized again in Legacy CloudScript using the real caller, not a client role. Targets are verified again against the current username and protected staff rank. The authenticated service enforces request deduplication, durable audit reservations, limits and object ownership. Static objects are synchronized through room snapshots, with 40 per room and 15 per creator; arbitrary scripts and prefab paths are not accepted. Announcements have a minimum 15-second delivery window, bounded display duration and seven-day history. Reports require human review and never automatically punish a named account.

## Observed validation

- Windows player script compilation: 84 assemblies; Android: 85. These are script compatibility checks, not a built APK or headset performance certification.
- 25 local Legacy/service tests pass, covering all 4096 colors, six roles, spoofed permissions, rank/name protection, duplicate/rate limits, scoped delivery, snapshots, ownership, limits, HTTP authentication and verified admission policies. External Legacy APIs are mocked in contract tests; SQLite transactions are real.
- The installed Unity Legacy SDK preserves nested announcement objects, booleans and pose arrays in an actual serializer round trip.
- Live automatic account sign-in returned Allowed and Owner. The game joined a private Photon room; a second Realtime client joined late and exchanged poses. Voice joined the corresponding room. Microphone transmission/playback was not exercised.
- Play Mode recorded no errors, one main camera and one audio listener, 26 preserved blendshapes, aligned eyes and wrist errors about 4.8 cm in the desktop test pose.
- FC contact filtering, held-input suppression, cooldown, backspace, Enter and injected PC text passed. Injected Input System Escape events opened and closed the portable menu. This does not replace headset typing/menu-button testing.
- Nine advanced staff layouts were rendered in an isolated UI test with polling disabled and test permissions restored immediately. No privileged live request was executed. The new service has not been live-tested or deployed.
- Prefab references, finger colliders, keyboard relays, audio, registry, official skeleton/facial bindings, prop colliders, materials and UVs pass the asset audit. Current account color was read without writing account data.

Evidence is saved under `Logs`, including `MokraIntegrationVerification.json`, `MokraDataTests.txt`, `MokraReleaseValidation.txt`, `MokraPlayerCompilation.json`, `MokraControlTests.txt`, UI captures and `MokraDesktopTerminal.png`.

## External work and hardware verification

Follow [CloudScript/SETUP.md](CloudScript/SETUP.md) to deploy the complete revision and durable HTTPS Node/SQLite service. **Merge the currently deployed staff ID arrays and policies before deployment**; the supplied reference contains empty arrays. Keep all server secrets in service environment variables and Title Internal Data.

The application owner still needs to configure Custom Authentication for both existing apps. Secure kicks, shutdown, admission enforcement and protected testing rooms additionally need an authoritative Photon adapter; Custom Authentication alone does not supply those operations. The UI does not offer a Master Client fallback. The current unverified Photon mode cannot prove a peer owns a claimed account name. Existing peer colors/cosmetics are synchronized visual claims; modified-client cosmetic enforcement needs authoritative server support.

Quest tracking, keyboard reach, controller menu behavior, locomotion feel, real microphone/proximity/mute behavior, interrupted-network reconnects and on-device frame/thermal timing remain hardware tests. The environment is ready for the owner's chosen lighting bake; existing lightmaps were not regenerated. No accounts, inventory, credits, saved color or progress were reset by this upgrade.
