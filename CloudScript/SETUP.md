# Legacy control revision 6 deployment

The live game keeps its existing authentication mode and deployed Legacy CloudScript until you deploy this revision. No dashboard was accessed. Unity contains no server secret. Do not change the two Photon App IDs to values shown in an old screenshot.

## Complete revision and preserved data

`MokraCloudScript.js` is the complete revision 6 file for manual Legacy CloudScript deployment. `MokraControl.Legacy.js` is its extension source; it is already included in the complete file. `MokraCloudScript.v5.reference.js` preserves the supplied revision 5 exactly. Do not deploy the extension alone.

Before deployment, merge the **currently deployed** Owner/Admin/Moderator/Developer/BetaTester account ID arrays, credit-grant policy, existing title policies and any newer live configuration into the `MOKRA` object. The supplied reference arrays are empty. Uploading those empty arrays would remove staff access. Keep the existing account IDs, catalog and currency; this revision does not migrate accounts or inventory.

Preserved settings: Title `183FAE`, currency `CR`, Legacy catalog `DLC`, MOTD `MOTD`, game version `2.0.0`, refresh 60 seconds, Photon app version `MokraFacility-2`, region `us`. Existing 11 handlers remain. New handlers are `GetMokraControlSession`, `GetMokraControlPanel`, and `MokraControlAction`.

If server internal data `MokraControl` is absent, config advertises ControlVersion 0 and the original v5 moderation handlers remain compatible. The client hides undeployed advanced tools. If configured control service fails, game admission fails closed; it does not advertise working advanced tools.

## Host the authenticated control service

Use Node 24 with its built-in SQLite module; no npm dependencies are required. Run `node CloudScript/check.mjs` first. Host `gateway.mjs` and `control.mjs` together behind HTTPS. Give the service a durable SQLite file, backups and a single writer instance. The default bind address is loopback; terminate TLS in a reverse proxy. Never host this SQLite file in a temporary deployment filesystem or run independent replicas with separate databases.

Set environment variables:

- `MOKRA_DB`: absolute persistent SQLite path, writable only by the service account.
- `MOKRA_CLOUD_KEY`: a random server-to-server secret of at least 32 characters.
- `MOKRA_PHOTON_KEY`: a separate random secret of at least 32 characters, never equal to the cloud key.
- `MOKRA_PHOTON_APP_ID`: the unchanged Realtime ID from Mokra Data.
- `PORT` (default 8080), `HOST` (default 127.0.0.1).

Start with `node CloudScript/gateway.mjs`. `/health` is read-only. POST `/cloud/control` requires `X-Mokra-Key: MOKRA_CLOUD_KEY`. This endpoint must only be called by Legacy CloudScript. It trusts the caller identity and role supplied by that server, never Unity. Keep request bodies and authorization headers out of proxy logs. Configure monitoring, backups and normal service process supervision before production use.

In PlayFab **Title Internal Data**, create `MokraControl` as JSON with `Url` (the HTTPS service origin), `Secret` (the cloud key), `Registry` (array of approved prefab GUID strings), `UpcomingFeatures` (text), and `TestingRooms` (array of exact authorized Photon room names). Do not put this in public Title Data or Mokra Data. `PrefabRegistry.json`, exported by **Mokra > Player > Install Control Upgrade**, lists the 58 approved static prop prefabs. Copy only its `id` values into `Registry`. Keep the IDs identical in every released Unity build. Registry updates require a matching client release.

Legacy server API access must permit GetTitleInternalData, GetUserAccountInfo, the existing Legacy data/inventory/currency/ban APIs, GetCatalogItems, GrantItemsToUser, and RevokeInventoryItem. The extension uses Legacy `http.request`, not Azure Functions or Economy V2.

## Actions and safety rules

Actions require a fresh 32-character lowercase GUID `RequestId`. Targeted actions require `TargetPlayFabId` and `ExpectedName`. The Unity client resolves the exact display name using authenticated GetAccountInfo; the Legacy handler reads the account again, checks the name, and applies rank protection. Non-unique display names fail lookup instead of selecting an arbitrary player. No client role field grants authority.

Existing BanPlayer/UnbanPlayer/GrantCredits accept these additional fields when revision 6 control is configured. Duration and amount remain `DurationInHours` and `Amount`. All new client requests use MokraControlAction. The server validates catalog item IDs, credit policy, ban limits and staff protections before changing Legacy data. The server records a durable reservation first; ambiguous external API failures become `needs_review` and are not automatically retried. Inspect the receipt and actual account before resubmitting a failed grant or ban with a new request ID.

The service caps mutations at 12 per minute per actor and invalid/denied attempts at 24. Announcement titles/messages are limited to 60/400 characters, duration 3–120 seconds, five style values and a validated hex color. Global, room and account scopes share authenticated storage; active clients poll every five seconds and use a delivery window of at least 15 seconds so a short display duration cannot expire between polls. Each notice is displayed once per active client session. Seven days of announcement history are retained. Offline clients do not replay expired notices.

Spawned objects use static, registered visual/collision prefabs, authoritative room snapshots, a 40-object room cap, 15-object creator cap, validated finite transforms, ownership checks and a 24-hour stale-object cleanup. Developers can edit/remove their own objects and clear their own props; Owners can manage all. Room closure webhooks also clear room objects. These are server-synchronized static objects; arbitrary scripts, physics ownership and arbitrary client prefab paths are not accepted.

Reports and bug reports enter a server-side review queue. Reports never automatically punish an account. A username lookup confirms the account exists; in the current unverified Photon mode it does **not** prove the peer claiming that display name owns that account. Moderators must review session evidence before acting. Staff directory shows staff seen by this service in the last day, not an invented complete account directory. Server-player views reflect recent signed-in sessions and claimed rooms until verified room hooks are active.

## Tomorrow: verified Photon integration

Keep Mokra Data authentication set to `PermittedUnverified` until the owner configures PlayFab Custom Authentication for **both unchanged Realtime and Voice apps**. Provider URL: `https://183FAE.playfabapi.com/photon/authenticate`. Configure token issuance for both IDs, reject anonymous clients and reject provider failures. Then select `PlayFabCustom` in Mokra Data. Both clients request their own PlayFab tokens; the game never falls back to anonymous after this mode is enabled. Repeat multi-client and voice tests after activation.

Custom Authentication alone does not provide secure kicking, shutdown or protected testing rooms. Those controls require authoritative room enforcement. Keep `MOKRA_VERIFIED_MEMBERSHIP` unset until a trusted Photon plugin/service sends authenticated room lifecycle events and enforces failed admission. `/photon/create`, `/photon/join`, `/photon/leave`, `/photon/close`, and `/photon/before-join` require the distinct Photon secret in `X-Mokra-Key`. The adapter must supply AppId, Region, GameId, verified PlayFab UserId and CreateOptions. It must call before-join/create checks before admission and honor nonzero ResultCode. Check the installed Photon hosting/plugin capabilities with the application owner; ordinary notification-only webhooks cannot force an eviction.

Configure `MOKRA_EVICTION_URL` (HTTPS) and `MOKRA_EVICTION_KEY` only after implementing the authoritative eviction adapter. Its POST contract uses Bearer authentication and `{action,room,target,request,reason,enabled}`. It must deduplicate request IDs, validate the registered app/region, and actually enforce `kick`, `shutdown`, and `room.lock` (`enabled=true` closes admission). Return a successful HTTP response only after the authoritative operation is accepted. The service checks verified recent membership before a kick. Until this exists, the UI hides these actions and refuses API attempts; there is no Master Client kick fallback.

Verified room admission checks the server's recent signed-in profile, maintenance/tester policy, and configured testing-room access. Ensure profiles refresh before connecting, hooks include resumed joins and leave events, and the Photon provider uses exactly the same PlayFab identity as the Legacy caller. Test owner/admin bypass, regular-player rejection, reconnect, region and private-room behavior before enabling the flag.

## Verification boundaries

`node CloudScript/check.mjs` runs 25 local contract/service tests, including all 4096 colors from the original handlers. SQLite tests exercise real transactions and snapshots; external Legacy server APIs are mocked. Unity release validation checks prefabs, FC contacts, audio references, 26 blendshapes, registry, materials and UVs. Windows/Android script compilation reports are in Logs.

Existing peer colors/cosmetics remain synchronized visual claims; server-side grants/revocations do not prevent a modified client from claiming a visual selection. Authoritative cosmetic enforcement requires corresponding Photon server support.

The advanced control service has not been deployed or exercised against the live title. UI rendering tests inject temporary test permissions with polling disabled and restore them immediately; they perform no privileged live requests. Existing PlayFab/PUN/Voice integration is verified separately in Play Mode. Quest controller typing, tracking, locomotion feel, microphone consent, proximity audio, thermal/frame timing, and multi-headset reconnect still need hardware testing. No map lighting was rebaked.
