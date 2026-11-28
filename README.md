# MokraV2

Unity 2022.3 LTS VR horror prototype (2022.3.62f1). Uses OpenXR packages and standard Unity physics.

## Setup
Open the repository root in Unity Hub with Unity 2022.3 LTS. In Project Settings > XR Plug-in Management, enable OpenXR for your target platform and add the controller interaction profile. To generate a prototype scene, select Mokra > Generate Test Map, then press Play. For manual setup, use a scene with a rigidbody/capsule player root, tracked head camera and hand transforms (all children of the player root), and assign references to MokraPlayer. Put walkable geometry on a separate layer from the player and use that layer in handSurfaces.

Create scrap prefabs with a Rigidbody, Collider and ScrapItem. Set values and rarity per prefab. Assign prefabs, spawn points, player and monster to MokraRound. Give MonsterBrain a NavMeshAgent, target player root, eyes and patrol points; bake a NavMesh from the Navigation window. Add an ExtractionZone trigger and assign round. Add SplashZone triggers to water areas.

Desktop test: WASD movement; hold E to grab nearby scrap with the left-hand transform. The temporary round selector is available in the desktop Game view. VR input uses controller grip and tracked poses.

The gameplay implementation is local only: credits use PlayerPrefs, and Become Monster uses an AI runner. Photon PUN/Voice multiplayer, PlayFab persistence, player models, final production scenes and in-world VR interfaces are not integrated yet. No Unity build or headset test has been run. The scripts are a prototype, not a verified full game.
