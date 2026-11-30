# Mokra V2 project structure

Open the project in Unity 2022.3.62f1. The active production scene is `Assets/Mokra/Generated/Main.unity`. The earlier TestMap remains available.

| Location | Contents |
| --- | --- |
| `Assets/Mokra/Mokra OS` | Terminal screens, world-space UI, and Home, Profile, and Settings prefabs |
| `Assets/Mokra/Mokra Wardrobe` | Shared loadout, display rig, equipment catalog, wardrobe station, and ten cosmetic prefabs |
| `Assets/Mokra/Maps` | The Intake & Relay wing prefab |
| `Assets/Mokra/Prefabs` | Network avatar prefab using the original Mokra FBX |
| `Assets/Mokra/Environment/Props` | 58 atlas-based industrial prefabs, meshes, sources and materials |
| `Assets/Mokra/Materials` and `Assets/Mokra/Textures` | Shared materials and tiled environment textures |
| `Assets/Mokra/Scripts/Modules` | Locomotion, room transport, world interaction, account, and gameplay functions |
| `Assets/Mokra/Settings` | XR loader settings for PCVR and Android |
| `Assets/Mokra/Editor` | Scene builders and facility validation |

The facility scene and prefabs are checked in. Use **Mokra → Facility → Validate Installed Facility** with TestMap open to audit scene and prefab wiring. Use **Install Facility Upgrade** to rebuild the integrated station and wing set. It preserves the local gameplay objects in TestMap. Save custom changes to the generated station or wing prefabs somewhere else before rebuilding them.
