# Mokra multiplayer setup

## Gateway

Run `node CloudScript/gateway.mjs` with Node.js 24 and a persistent volume. Run one gateway process per SQLite database and back up the database. The HTTPS reverse proxy must preserve the `X-Mokra-Key` header and forward both `/cloud/*` and `/photon/*`. Verify that `GET /health` returns HTTP 200 before configuring the providers.

| Environment variable | Value |
| --- | --- |
| `MOKRA_DB` | Absolute path to the database on the persistent volume |
| `MOKRA_CLOUD_KEY` | Random secret of at least 32 characters, shared with private PlayFab Title Internal Data |
| `MOKRA_PHOTON_KEY` | A different random secret of at least 32 characters, shared with Photon WebHooks |
| `MOKRA_PHOTON_APP_ID` | The Photon Realtime App ID used by the Unity project |
| `PORT` | Internal HTTP port, defaults to 8080 |

Restrict access to the gateway host and volume. The database holds player identifiers, moderation history and action receipts. Keep secrets in the host or provider secret configuration. When a PlayFab mutation returns a `needs_review` status, check the action receipt and PlayFab history before deciding whether to issue another request.

## PlayFab

1. Use the PlayFab title selected by `Assets/Mokra/Resources/MokraData.asset`. For initial verification, use a staging title and matching Photon apps.
2. Create a Title **Internal** Data key named `MokraPolicy`. Save its value as JSON and fill the role arrays with authenticated PlayFab IDs. Owners are bootstrapped here. An owner can then add or remove runtime moderators through Mokra OS.

   ```json
   {
     "OwnerIDs": [],
     "ModeratorIDs": [],
     "BetaTesterIDs": [],
     "GatewayUrl": "https://gateway.example.com",
     "GatewayKey": "set-to-the-private-MOKRA_CLOUD_KEY",
     "Currency": "CR",
     "CatalogVersion": "DLC",
     "StandardIssueIDs": []
   }
   ```

3. Create the legacy currency and catalog with matching IDs. Set the same catalog and currency in `MokraData.asset`. Each wearable needs a definition with an exact catalog item ID and model in the Mokra Wardrobe catalog. Use `StandardIssueIDs` for real items you want all players to wear without a grant.
4. Upload `MokraCloudScript.js` as a **Legacy CloudScript** revision and make that revision live. Keep client access to `ExecuteCloudScript` and inventory reads. Deny client currency increment/decrement APIs and any direct grant or internal-data write API in the title API policy. Confirm staff sign in with durable accounts they control. The existing install-based guest login still works.
5. Confirm an ordinary authenticated player receives no staff capabilities and that the owner and moderator have different capabilities. Use a test catalog item and disposable test accounts when exercising grants and bans.

[PlayFab Legacy CloudScript](https://learn.microsoft.com/en-us/gaming/playfab/live-service-management/service-gateway/automation/cloudscript/quickstart)

## Photon Realtime and Voice

1. Register both Photon applications with the selected PlayFab title. On each Photon app, set PlayFab Custom Authentication to `https://YOUR_TITLE_ID.playfabapi.com/photon/authenticate` and disallow anonymous authentication. Put the two public Photon App IDs in `MokraData.asset`. The Unity client obtains a separate scoped token for each app.
2. Configure Photon Realtime WebHooks. Use the HTTPS gateway origin as the base URL, set the custom header `X-Mokra-Key` to the Photon secret, and configure the following paths.

   | Photon hook | HTTP path |
   | --- | --- |
   | PathCreate | `/photon/create` |
   | PathBeforeJoin | `/photon/before-join` |
   | PathJoin | `/photon/join` |
   | PathLeave | `/photon/leave` |
   | PathClose | `/photon/close` |

3. Set `AsyncJoin` and `IsPersistent` to false. Configure PathBeforeJoin for admission control. Ask Photon to add PathBeforeJoin if your app only exposes the older hook list. Verify that an active room restriction prevents a player from joining a room. PathJoin records room membership for reports and staff statistics. Keep the Realtime service and client in one configured region if the Photon online count should cover the entire game population. The in-game metric is labeled by Photon region. Staff room counts come from webhook events and can expire when a room has no updates.
4. Verify that reconnecting members get accurate membership state and that eleven clients cannot enter a room. Use two authenticated players to check outfit updates, voice, consent, mute/block, reports and room-code access. Use a private staging room to verify restrictions, announcements and maintenance disconnects.

Photon Cloud processes join restrictions through PathBeforeJoin once that hook is enabled and the game processes kicks on the next authenticated poll. Immediate transport-level eviction of modified clients and server-authoritative gameplay need a Photon server plugin. Moderators can join public rooms and use Observe Room to watch a player from Mokra OS. The spectator feed uses a normal room seat and follows a selected player without moving the headset view.

[PlayFab and Photon integration](https://learn.microsoft.com/en-us/gaming/playfab/features/multiplayer/networking/photon) · [Photon WebHooks](https://doc.photonengine.com/realtime/current/gameplay/web-extensions/webhooks)

## Unity and headset checks

Open `Assets/Mokra/Generated/TestMap.unity` in Unity 2022.3.62f1. The scene and prefab updates are included. Use **Mokra > Facility > Validate Installed Facility** to verify the scene references. Use **Mokra > Facility > Install Production Layout** only when regenerating the production assets.

Press **Esc** in the desktop Game view. On a supported XR controller, use the three-line menu button exposed by OpenXR. Test it on the target Quest and PCVR devices. The OS-reserved system button is controlled by the headset. Use the controller primary action to interact with world-space buttons. Allow the OS microphone permission and enable the microphone in Mokra OS only when testing voice.

The Pressure District uses static lightmap UVs, probes and mixed fixtures. Bake the included static scene using **Mokra > Lighting > Bake Current Map**. Streamed outer sectors use runtime meshes. Check frame timing on Quest with both terminals and remote players visible. Test the original movement, comfort settings, collision, climbing and route recovery before release.

Run the offline service tests with `node CloudScript/check.mjs`.
