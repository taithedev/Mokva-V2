# Mokra V2 project structure

Unity 2022.3.62f1. Open the repository root in Unity Hub.

## Runtime scripts

- `Assets/Mokra/Scripts/Modules/Player`: movement, avatar, comfort, haptics, recovery.
- `Assets/Mokra/Scripts/Modules/Gameplay`: round logic, inventory, progression, scrap, survival.
- `Assets/Mokra/Scripts/Modules/World`: doors, platforms, supply zones and water triggers.
- `Assets/Mokra/Scripts/Modules/Interaction`: access, stations, ore and mode selection.
- `Assets/Mokra/Scripts/Modules/Rendering`: facility lighting, flashlight and material effects.
- `Assets/Mokra/Scripts/Modules/Audio`: noise events and ambient zones.
- `Assets/Mokra/Scripts/Modules/Account`: account-related modules.
- `Assets/Mokra/Scripts/Modules/Performance`: adaptive lighting and renderer distance controls.
- Three legacy root scripts (MokraPlayFab, MokraTerminal and MokraWardrobe) are retained at their original paths because their `.meta` files are not tracked. Import and commit their existing local `.meta` files before moving them.

## Other assets

- `Assets/Mokra/Art`: models, player art, fonts.
- `Assets/Mokra/Textures`: categorized material and surface libraries.
- `Assets/Mokra/Shaders`: shader library.
- `Assets/Mokra/Editor`: editor tools and map generators.
- `Assets/Mokra/Generated`: generated assets.
- `Assets/Mokra/ThirdParty`: external locomotion code.
- `ArtSource`: source art outside Unity's import folder.

## Maintenance

Move assets through Unity or move their original `.meta` files with them. Never regenerate existing GUIDs. Keep editor-only code under Editor and external dependencies separate. Do not commit Library, Temp, build output or credentials. Keep PlayFab title ID configuration separate from secrets.

## Validation after pulling

Allow Unity to import, check the Console, audit the current scene for missing scripts, then test locomotion, wardrobe, account, lighting and gameplay in desktop and VR. Generate a fresh test map only if needed, after backing up any manual scene changes. The organization commit does not claim a Unity compilation or headset test.
