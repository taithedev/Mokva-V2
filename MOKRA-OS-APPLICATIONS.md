# Mokra OS applications and TMP upgrade

The existing production project and Main scene are updated directly. The original deep CRT cabinet, ventilation, fasteners, desk, materials, lighting, Aylyn locomotion, player and Photon/Legacy login integrations are preserved. The keyboard now has 54 configured mechanical keys and shared retro TMP typography. Extra keys implement Escape, Tab, Shift and Caps Lock; Space, Enter, Backspace, arrows and Option 1/2/3 retain their functions. Press depth, contact inset, cooldown, release speed and haptics are Inspector settings. Three original short mono mechanical click variations are assigned per key. Normal PC text input remains independent.

Mokra OS panels and notices use TextMeshProUGUI; physical key legends use TextMeshPro with a shared SDF font/material and LiberationSans fallback. Runtime UI pooling remains in place. The Editor installer upgrades saved scene and full/terminal prefabs, without replacing the model or rebuilding lighting. The screen is aligned with the existing physical cabinet while preserving that cabinet's world pose. Future physical-terminal rebuilds invoke the TMP upgrade too.

The terminal has a timed boot display, reduced-motion option, input cursors, selected states, white outlines, green/orange status, confirmations and transitions. Display preferences save screen brightness, terminal sound volume, reduced motion and interface accent. The portable menu remains available through Escape and existing supported controller input.

## Applications

Applications is available from the main navigation. News and events read published title data; event countdowns use published UTC timestamps. Friends reads the real account friend list, supports name search and account-scoped favorite friends. Rankings requests real leaderboard entries for the selected statistic. Statistics reads actual account statistics. Achievements compares published definitions against those server values; the UI grants no items or rewards. Missing data is displayed honestly. History stores up to 12 visited room IDs per account on the device, favorite rooms and paged joining through the existing room flow. Recent Players retains up to 20 observed peer names, which are not treated as verified identities. The personal notice inbox is retained on the device per account. Support connects to existing player safety/report and server-supported bug/feedback actions.

New authenticated friend-request/accept/decline/privacy and daily-reward client actions are capability-gated through GetMokraOSApplications. They remain disabled until the matching Legacy extension and service are deployed. Daily rewards do not use client timers, client amounts or writable client balances. The durable server reservation prevents two grants on the same UTC day; ambiguous external grants require review and cannot be automatically repeated.

## Deployment without replacing working Revision 6

The actual live Revision 6 source has not been supplied. The previous inspection confirmed its role hierarchy is correct and its advanced control handlers differ from the local historical reference. Do not replace that deployed script blindly.

`CloudScript/MokraOS.Legacy.extension.js` is an additive extension defining only GetMokraOSApplications and MokraOSApplicationAction. Append it to the complete current live source, preserving its staff account arrays, policies and all original handlers. Set MOKRA_OS.DailyCredits on the server only when intentionally enabling daily CR awards; default 0 keeps them disabled. Allowed range is 1-1000. The extension uses the real authenticated currentPlayerId, verifies target names server-side and calls Legacy server AddFriend/AddUserVirtualCurrency. No secret belongs in Unity.

Deploy `CloudScript/os-applications.mjs` alongside the updated gateway and existing control/social/staff-world modules on the durable Node 24 SQLite host. The authenticated `/cloud/os` route shares the existing server-only cloud key. Title Internal Data MokraControl must contain the HTTPS Url and Secret. Keep the service single-writer, persistent and backed up as described in CloudScript/SETUP.md. Do not expose its key to a client. Existing database tables are preserved; new application tables are additive.

`CloudScript/MokraCloudScript.WithOS.js` is a complete prepared local revision-7-plus-applications bundle. It is an alternative coordinated deployment, not a verified copy of the currently deployed revision 6. Merge the live staff arrays/configuration before considering it. The additive extension is the route that preserves a newer unknown live revision. No server upload or dashboard access was performed.

Published title data formats:

- MokraChangelog: plain text with newline-separated updates.
- MokraEvents: JSON array of objects with title and startsUtc (ISO 8601 UTC).
- MokraAchievements: JSON array with title, statistic and integer threshold. Statistics must be authored by a trusted gameplay backend.
- Leaderboards: configure the real Legacy statistic and enter its name in Rankings. There are no manufactured rows or scores.

## Verification and remaining limits

The backend suite includes real SQLite tests and isolated Legacy handler tests for daily duplicate prevention, server-only reward amounts, friend consent, wrong-recipient rejection, forged names and privacy. External Legacy mutations are mocked. Live read-only account friends, statistics and title-data requests succeeded and returned empty account data; no fake records were added. Existing PUN/Voice synchronization and the original 26 blendshapes are preserved.

Windows player script compilation passed with 84 assemblies and Android with 85. Prefab validation passed for all 54 TMP keys, internal references, original model/facial bindings and all 58 original prop variations. Play Mode recorded no runtime errors and passed Caps Lock/Shift, FC filtering/cooldown, PC typing, Escape, two-client synchronization and Voice room joining. All 38 backend tests pass. Detailed results are recorded under Logs. These are not a complete APK build or headset performance certification. Quest reach/typing, TMP readability, controller haptics, proximity audio, reconnect interruptions and frame/thermal profiling remain hardware checks. No lighting bake was run.

Friend online status and joining are prepared through the installed Photon FindFriends API only for verified PlayFab network identities, with bounded query frequency, stale-result expiry and actual returned room IDs. They remain unavailable in the current permitted unverified authentication mode; the UI does not guess status from display names. Existing parties and advanced moderation still require their corresponding service deployment. All live Revision 6 action handlers cannot be matched without its complete source. Authoritative gameplay statistic ingestion, event/achievement definitions and live reward/social deployment are external requirements. The current profile reads PlaytimeSeconds when the server records it and otherwise says not recorded; it does not invent lifetime playtime, scores or achievements. Full friend-presence/invite behavior has not been live-tested with verified network authentication. The requested full commercial feature set is therefore not claimed complete.
