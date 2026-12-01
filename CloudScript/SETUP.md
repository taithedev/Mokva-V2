# Legacy control revision 7 deployment

The Unity upgrade is installed in the existing production project. The live title continues using its deployed Legacy CloudScript and the currently permitted Photon authentication mode. No dashboard was accessed and no server revision was uploaded. Keep both Photon App IDs unchanged.

## Deploy the complete Legacy revision

`MokraCloudScript.js` is the complete revision 7 deployment file. It already includes `MokraControl.Legacy.js`; do not deploy the extension alone. The original supplied revision 5 is preserved byte-for-byte in `MokraCloudScript.v5.reference.js`. Revision 6 source snapshots are retained separately for regression tests.

**Before uploading, merge the currently deployed staff account ID arrays, policies, credit-grant flag and any newer live configuration into the `MOKRA` object.** The supplied reference arrays are empty. Deploying those empty arrays would remove staff access. Preserve existing accounts, item IDs, catalog, currency and saved installation identifiers. `EnableCreditGrants` remains disabled by default; changing that server policy is an explicit release decision.

Preserved settings: Title `183FAE`, currency `CR`, Legacy catalog `DLC`, MOTD key `MOTD`, game version `2.0.0`, refresh 60 seconds, Photon app version `MokraFacility-2`, region `us`. All 11 original handlers remain. The three additional handlers are `GetMokraControlSession`, `GetMokraControlPanel` and `MokraControlAction`. Calls use the existing SDK's `PlayFabClientAPI.ExecuteCloudScript`; there is no Azure Functions or Economy V2 migration.

With no `MokraControl` internal configuration, revision 7 advertises ControlVersion 0: ordinary login, colors, existing Legacy handlers and original moderation remain available, while the new service-dependent features stay unavailable. Configured control-service failure denies admission rather than bypassing its policies. Test availability and rollback before activating the service.

## RGB9 migration and rank inheritance

Revision 7 accepts integer R/G/B values from 0 through 9. `GetMokraConfig` advertises ColorMax 9 and ColorVersion 2 independently of the optional control service. On the first valid legacy color read, the server rounds each channel using `round(channel * 9 / 15)`, stores the original in `MokraPlayerColorV1Backup` once, and saves a color object carrying ColorVersion 2. Subsequent reads preserve that RGB9 value without migrating again. Malformed or out-of-range saved values fail without overwriting the original. Restore a backup only through a reviewed server-side recovery procedure.

Release this Unity client with the new handlers. Until deployment, it negotiates the existing ColorMax 15 contract and converts RGB9 input to the legacy representation; it does not erase saved data. Old clients that submit 10-15 will be rejected after the new handler deployment. Use the existing version/admission policy to coordinate client rollout.

The exact server hierarchy is Player < Beta Tester < Moderator < Admin < Developer < Owner. Every higher rank inherits lower-rank permissions. The server derives the role from the real caller and deployed account arrays. Client role fields never authorize mutations. Owner-only operations include permanent bans, unbans, credit grant/revoke, cosmetic grant/revoke, global policies, room shutdown and configuration. Developer inherits Admin and can publish global announcements and manage approved equipment; Admin can publish room/private notices. Moderator has player inspection, reports, temporary bans, warnings, spectating and consent-based visits. Experimental movement requires Admin or above and an independently verified testing room.

## Host the durable control service

Use Node 24 with its built-in SQLite module; no npm dependencies are required. Run `node CloudScript/check.mjs` first. Deploy `gateway.mjs`, `control.mjs`, `social.mjs`, `staff-world.mjs` and `os-applications.mjs` together behind HTTPS. Use a durable SQLite file, backups and a single writer instance. The default listener is loopback; terminate TLS at a reverse proxy. Do not use an ephemeral database filesystem or independent replicas with separate databases.

Set these service environment variables:

- `MOKRA_DB`: absolute persistent SQLite path, writable only by the service account.
- `MOKRA_CLOUD_KEY`: random server-to-server secret of at least 32 characters.
- `MOKRA_PHOTON_KEY`: a different random secret of at least 32 characters.
- `MOKRA_PHOTON_APP_ID`: the unchanged Realtime App ID from Mokra Data.
- `PORT` (default 8080) and `HOST` (default 127.0.0.1).

Start with `node CloudScript/gateway.mjs`. `/health` is read-only. POST `/cloud/control` requires `X-Mokra-Key: MOKRA_CLOUD_KEY` and is called only by Legacy CloudScript. It trusts identities and roles supplied by that authenticated server, never direct Unity requests. Keep request bodies and authorization headers out of proxy logs. Configure monitoring, backups and process supervision before release.

In PlayFab **Title Internal Data**, create `MokraControl` JSON with:

- `Url`: the HTTPS service origin.
- `Secret`: the cloud key.
- `Registry`: approved prefab GUID strings.
- `PrefabDefinitions`: matching objects containing `id`, `triangles` and `testingOnly`.
- `UpcomingFeatures`: development announcement text.
- `TestingRooms`: exact authorized private Photon room names.

Use `CloudScript/PrefabRegistry.json` as the source for Registry IDs and PrefabDefinitions. The Editor currently indexes 68 eligible prefabs throughout Assets, including the temporary testing platform. The Inspector registry maximum is configurable, currently 256. Prefabs containing runtime systems, unsupported renderers/materials, missing colliders or excessive hierarchy/render/triangle budgets are excluded. Keep approved IDs and metadata consistent across server and released clients; no matching definition means no advertised spawn. Registry changes require a coordinated client release.

Never put these secrets in public Title Data, Mokra Data, a Unity asset or a client build. Legacy server permissions must support GetTitleInternalData, GetUserAccountInfo, the existing Legacy data/inventory/currency/ban APIs, GetCatalogItems, GrantItemsToUser, RevokeInventoryItem, SubtractUserVirtualCurrency and SetTitleData. The extension uses Legacy `http.request`.

## Delivered actions and constraints

Each mutation uses a new 32-character lowercase GUID RequestId. Targeted moderation requires TargetPlayFabId and ExpectedName. The client resolves an exact username using authenticated GetAccountInfo; the Legacy handler re-reads that account and protects equal/higher staff. Non-unique names fail lookup. Amount and DurationInHours retain their existing argument names. The server reserves a durable audit receipt before external Legacy mutations. Ambiguous failures become `needs_review` and are not automatically retried: inspect the receipt and real account before submitting another request.

The service limits mutations to 12 per actor per minute and invalid/denied attempts to 24. Reports and feedback enter review queues and never automatically punish accounts. The Owner directory represents recently signed-in accounts; exact account lookup also works, but this is not a full export of every account in the title. Unverified Photon peers' claimed usernames, colors and cosmetics remain visual claims. An exact account lookup alone does not prove the peer owns that identity.

Announcements support global, room and account delivery, custom title/message, RGB9 color input, style, sound and 3-120 second display durations. The server stores a validated color, limits title/message to 60/400 characters, retains seven days of history, and keeps a minimum 15-second delivery window. Active clients poll every five seconds and deduplicate notices per session. Expired notices are not replayed to offline clients. Warnings and private messages use this authenticated delivery path.

Parties use authenticated invitation acceptance/decline, leader succession, leave and room sharing; invitations expire after five minutes and a party is capped at ten members. Party room sharing does not confer staff testing-room access. Players can accept/decline teleport requests from Profile. Requests require verified shared membership and expire after 60 seconds; the resulting command expires after 15 seconds and is applied once after floor/collision checks.

Experimental flight and 1-2x speed use renewable 30-second server leases, require Admin+, verified membership and an explicitly configured **private** testing room, and restore normal Aylyn settings on expiry/revocation. Temporary platforms use the registered testing-only definition. A public room cannot enable these powers merely by matching a configured name. Headset collision/comfort testing is still required.

Equipment is static server-synchronized visual/collision geometry, not arbitrary network scripts or owned rigidbody simulation. The server validates finite transforms, scale 0.1-3, quantities 1-5, maximum 15,000 triangles per object, 180,000 per room, 40 objects per room and 15 per creator. Developer+ can edit/duplicate/delete their own objects; Owner can manage all. Admin cleanup is limited to authorized verified testing rooms. Stale objects expire after 24 hours, and authoritative room closure clears them. The local browser supports name/folder/category search and previews. Local rig/facial/material/shader diagnostics affect only preview objects.

Owner configuration deliberately whitelists the existing MOTD string (1-400 characters), alongside separate maintenance/beta policies; it does not expose arbitrary title keys or secrets. The credit grant/revoke policy and configured amount limits remain enforced on the server.

## Activate verified Photon authentication later

Keep Mokra Data in `PermittedUnverified` until the application owner configures PlayFab Custom Authentication for **both unchanged Realtime and Voice applications**. Provider URL: `https://183FAE.playfabapi.com/photon/authenticate`. Configure token issuance for both IDs, reject anonymous clients and reject provider failures. Then select `PlayFabCustom` in Mokra Data. Realtime and Voice request separate PlayFab tokens; neither silently falls back to anonymous. Repeat multi-client and voice tests after activation.

Custom Authentication alone does not provide secure kicking, shutdown or protected testing admission. Those require authoritative room enforcement. Leave `MOKRA_VERIFIED_MEMBERSHIP` unset until a trusted Photon plugin/service sends authenticated room lifecycle events and enforces admission decisions. `/photon/create`, `/photon/join`, `/photon/leave`, `/photon/close` and `/photon/before-join` require the distinct Photon key in `X-Mokra-Key`. The adapter supplies AppId, Region, GameId, verified PlayFab UserId and CreateOptions, including correct room visibility. It must perform checks before admission and honor nonzero ResultCode, including resumed joins. Verify hosting/plugin support with the application owner; notification-only webhooks cannot force eviction.

Set `MOKRA_EVICTION_URL` (HTTPS) and `MOKRA_EVICTION_KEY` only after implementing the real authoritative eviction adapter. Its POST contract uses Bearer authentication and `{action,room,target,request,reason,enabled}`. It must deduplicate IDs, validate the app/region, and actually enforce `kick`, `shutdown` and `room.lock` (`enabled=true` closes admission). Return success only after authoritative acceptance. Until this exists the UI hides these controls and APIs refuse attempts. There is no Master Client kick fallback.

Verified admission checks recent signed-in profiles, maintenance/beta policies and authorized testing-room access. Test regular-player rejection, rank inheritance, reconnect, region, private-room visibility, lease expiry and room closure before enabling the flag. Peer cosmetic enforcement also requires corresponding Photon server support; server-side item grants do not stop a modified client from claiming a visual loadout.

## Verification boundaries

`node CloudScript/check.mjs` passes 34 local contract/service tests, including all 1000 RGB9 values, all 4096 legacy colors and safe migration, inherited permissions, spoofed roles, name/rank protections, idempotency/rates, HTTP authentication, scoped announcements, parties, consent, testing leases, verified admission and world-object budgets. SQLite operations are real; external Legacy APIs are mocked.

Unity validation checks prefab references, FC contacts, audio, 26 original blendshapes, rig binding, registry, materials, colliders and UVs. Player script compilation passes Windows and Android; these are not an APK build or headset certification. Play Mode verified the existing account read/login, two-client private PUN late joining, poses, RGB9/cosmetic/facial packets and Voice room joining. No privileged live mutations or account color writes were performed. Revision 7 staff layouts were rendered with temporary isolated test permissions and polling disabled, then restored.

This service and revision 7 have not been deployed to the live title. Hardware tests remain for Quest typing/reach, menu buttons, tracking, locomotion, microphone/proximity/mutes, interrupted-network reconnect and frame/thermal performance. No lighting bake was run by this upgrade.

## Additive OS applications

See [TMP and applications deployment](../MOKRA-OS-APPLICATIONS.md) for the additional `/cloud/os` route and `MokraOS.Legacy.extension.js`. Append that extension to the actual current revision 6 source to preserve newer live handlers. The complete prepared `MokraCloudScript.WithOS.js` bundle uses the local revision 7 base and requires merging live staff arrays/policies; it is not a copy of the unknown live revision 6. The expanded local test suite now has 38 tests. Daily rewards stay disabled until an intentional server-side amount is configured.
