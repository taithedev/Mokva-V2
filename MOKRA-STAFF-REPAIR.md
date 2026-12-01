# Staff compatibility repair

The existing production project was repaired without rebuilding the CRT, keyboard, player model, locomotion, prefabs or lighting.

## Live evidence

Read-only ExecuteCloudScript calls selected the Live revision. GetMokraConfig reports CloudScriptVersion 6, Owner Rank 5, and all inherited IsAdmin/IsModerator/IsDeveloper/IsBetaTester flags true. GetMokraRole agrees. The deployed hierarchy is already correct for this account; no account needs to be added to lower rank arrays.

The live contract uses PermanentBan, ManageCosmetics, ModerateWarnings, BetaMenu and ManageGameSettings. These differ from the prepared local extension's PermanentBans, GrantCosmetics, WarnPlayers, TestingMenu and PolicyManagement. The client now maps those server boolean names, honors explicit denials, recognizes StaffMenu and displays a canonical rank. It never infers privileged action authorization from a client rank. Actual mutations still go through authenticated Legacy handlers.

Staff now presents Beta Tester, Moderation, Administration, Development and Owner category selectors, filtered by server permissions, including when no separate control-service version is advertised. Known original ban/unban/credit grant requests use BanPlayer/UnbanPlayer/GrantCredits directly in this case. Exact account lookup, review/confirmation, service response success/errors and FC keyboard input are retained. Other actions report that matching online staff support is unavailable instead of silently returning or claiming success. No handler names or argument schemas were invented for the newer deployment.

GetMokraControlSession and GetMokraControlPanel both returned `No function named ... was found to execute`. The live config has no ControlVersion. The local revision-6 reference is therefore not the deployed revision-6 source. It was preserved unchanged and must not be treated as authoritative for the live action contract. No dashboard access or deployment occurred.

## Validation

Windows script compilation passed (84 assemblies), Android passed (85). New Unity data assertions check deployed permission aliases and preserve explicit denials/missing permissions even with an OwnerMenu flag. All 34 existing backend contract/service tests pass. Play Mode recorded no runtime errors and verified FC contact/cooldown/typing, Escape menu, two-client PUN poses/colors/cosmetics/facials, Voice room joining, 26 blendshapes and a single main camera/listener. Staff UI layouts were rendered with isolated temporary permissions and then restored. No bans, warnings, credit changes, item mutations, policy changes or other privileged live actions were executed.

Evidence: Logs/MokraStaffContract-GetMokraConfig.json, Logs/MokraStaffContract-GetMokraRole.json, Logs/MokraStaffContract-GetMokraControlSession.json, Logs/MokraStaffContract-GetMokraControlPanel.json, Logs/MokraIntegrationVerification.json, Logs/MokraDataTests.txt and Logs/MokraPlayerCompilation.json.

## Required to finish the full action set

Provide the complete currently deployed revision-6 source or its local path. It is needed to match report/warning/credit-revoke/cosmetic/announcement/settings/log handlers and arguments. SDK client calls cannot download server source. Do not replace the live source with the older local reference. The existing prepared revision-7 service remains an alternative coordinated deployment, documented in CloudScript/SETUP.md, with live staff arrays/policies merged first.

Secure kicks, verified peer IDs, authoritative room admission and protected testing powers additionally require configured verified Photon identity/membership/enforcement. Current authentication and both App IDs remain unchanged; no anonymous fallback was introduced. Real multiplayer moderation and headset tests remain external validation. No claim is made that all Staff actions are live-functional yet.
