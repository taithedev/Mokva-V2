# M.O.S deployment

Use the existing PUN application. No Photon Server SDK or new hosting is needed for these additions.

In PlayFab Game Manager select title **177F54**, then Automation > CloudScript > Revisions. Upload the updated `MokraCloudScript.js` (or `MokraCloudScript.WithOS.js` if using the OS extension). Preserve the role ID arrays from your currently deployed revision before uploading: OwnerMasterIds, DeveloperMasterIds, AdminMasterIds and ModeratorMasterIds must contain actual staff PlayFab IDs. Publish the revision live and test with separate staff and player accounts. Never put a developer secret key in Unity.

The new `MokraStaffReport` function derives the actor from `currentPlayerId`, requires Moderator or higher and applies a fixed **24-hour PlayFab ban** through BanUsers. It rejects self-targets, equal/higher rank targets and empty reasons. The client displays a confirmation before submitting. Ordinary users cannot issue report bans. A PlayFab ban blocks account access; it is not an authoritative Photon disconnect of an already connected modified client.

Friends use authenticated PlayFab Client GetFriendsList/AddFriend/RemoveFriend. Enable these Client APIs in your existing title API access policy if you disabled them. These are personal, one-way friend lists; adding someone does not add you to their list. M.O.S places these controls inside Room > Friends, with exact display-name entry, removal confirmation and Join.

Keep Photon custom authentication using the PlayFab Photon authentication token, with the Photon app configured for PlayFab title 177F54. Friend presence requires matching authenticated PlayFab IDs as Photon user IDs, the same Photon App ID, app version and region. PUN FindFriends runs outside a room: use Leave to find friends before refreshing/joining. Unavailable/offline rooms remain disabled. Preserve the existing Photon App ID; do not create another app.

Currency **CR** and catalog **DLC** are unchanged. The wall player board displays the current room roster, including your local player, and the color properties already synchronized through Photon. The simplified computer and mini menu expose only Room, Color, Settings and backend-authorized Staff. Removed pages are inaccessible; existing wardrobe and animation data is retained.

Run `node --test CloudScript/mos-report.test.cjs` for the mocked server authorization checks. Live publishing and two-account multiplayer testing still require the actual dashboards and connected accounts.

## Paged wall board

Republish the updated CloudScript to enable GetMOSBoard. The board sits to the right of the computer and supports local finger touch, controller trigger rays and mouse clicks. Lobby and Friends each have five rows per page. Friends are read from the authenticated caller’s PlayFab list; player levels come from the server-maintained `Level` statistic (minimum/default 1), never client or Photon values. No XP gain formula is introduced. Keep client statistic writes disabled in the title API policy and update Level from trusted server game logic. Unavailable level data shows `--`.
