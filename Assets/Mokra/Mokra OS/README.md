# Mokra OS

The operations terminal is immediately in front of the TestMap spawn. Home opens Rooms, Wardrobe, Profile, and Settings. Profile shows PlayFab inventory totals and currency, lets signed-in players rename themselves, and can claim existing local daily rewards. Settings save controller selection, snap turning, and haptics per device.

In VR, point a tracked controller at the screen and pull the trigger, or touch a button with the controller tip. The physical keys below the display go Home or Back. On desktop, left click the screen. Hold right mouse or use the arrow keys to look around.

## Online rooms

Install Photon PUN 2 in the Unity project and set the Photon Realtime App ID in PhotonServerSettings or on **Mokra Facility Systems → Mokra Rooms**. The bridge uses the PUN scripting define supplied by the SDK. Players using the same Photon App ID, region, and game version can quick-join public exploration or share a private room code. The host can close or reopen the room. Existing round gameplay remains local. Avatar poses and equipped cosmetics are replicated separately.

The project uses the existing Mokra PlayFab title `FFB12` from `Assets/Mokra/Resources/MokraPlayFabConfig.txt`. To use a separate development title, override the public title ID on **Mokra Account**. PlayFab inventory and display name are read through the existing guest login. Keep the title secret key outside Unity.
