# Current-scene VR upgrade

Updated the open production checkout and Assets/Mokra/Generated/Main.unity. Existing map edits, rig, model, terminal, wall board and lighting were preserved.

Configuration: Title 183FAE; PUN a6463ef1-d690-4f23-bc8d-c5fa7880481b; Voice 737d4939-a12e-40e1-ae69-52906518f861. PlayFabCustom remains enabled with no anonymous fallback.

The active AYLYN player has hit audio/haptics, collision-checked player grip anchors and a private progress/settings backup component. Remote avatars expose analytic head/torso/hand grab points only while fresh. Tracking/focus loss, teleportation, release, stale poses and disconnect release grips. The wall board and terminal require local fingers in VR; trigger rays and headset mouse fallback are disabled. Physical screen strokes use swept finger detection. UI presses animate and flash; the wall board includes local/host labels and measured client latency. Name updates republish to Photon.

The deployment bundle for title 183FAE is **CloudScript/MokraCloudScript.Complete.js**. Use it for the production update and preserve the title's existing staff allowlists and gateway configuration when preparing the Live revision. Staff reports apply seven days, and custom temporary bans support up to 30 days for moderators and admins. This is the complete revision 8, including the production OS/control/board handlers plus compatible inventory/progress handlers and GetMokraDeviceState/SaveMokraDeviceState. Keep the existing catalog, currency and color records. Private cooperative progress cannot award PlayFab CR or ranked statistics.

Set Title Internal Data MokraStaffRoles to real title-specific PlayFab IDs, for example {"Owner":["YOUR_ID"],"Developer":[],"Admin":[],"Moderator":["FRIEND_ID"]}. Existing legacy arrays remain the fallback if this key is absent. Do not use Photon ActorNumbers or account names.

The current Live GetMokraConfig reports ConfigurationUnavailable. Both Realtime and Voice custom-auth probes connected and matched PlayFab identity. The optional configured MokraControl service/admission configuration must be reviewed in PlayFab; no failed policy checks are bypassed. No authenticated dashboard is connected here, and the new CloudScript has not been published. New backup endpoints remain unavailable until deployment.

Validation: 52 backend tests passed, including complete-revision contract, title/roles, private settings, invalid values, date checks and caller scoping. Windows/Android player script compilation reports are in Logs/MokraPlayerCompilation.json. Scene installation audit is Logs/MokraVRSceneUpgrade.json; live auth results are Logs/MokraCustomAuthProbe.json. Headset hit feel, vibration and two-person grip acceptance still require real devices. Backups of modified source files are in Logs/VRUpgradeBackup.


Final current-scene desktop integration verification completed with errors=[]; FC keyboard/cooldown, PC text entry, menu input and UI captures passed. Joining was not performed because the Live configuration remains unavailable. Authentication was verified separately for both Photon applications.
