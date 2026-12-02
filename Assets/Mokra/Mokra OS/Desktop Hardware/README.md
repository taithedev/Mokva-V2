# Desktop computer

The computer on the desk in `Assets/Mokra/Generated/Main.unity` uses separate solid meshes for the cabinet, raised bezel, black glass, stand, keyboard chassis and 60 keycaps. Materials have no atlas texture. Key legends are separate, fitted TMP geometry.

`MokraMonitorPower` keeps the canvas disabled outside Play mode. The black glass remains visible. During Play mode the existing `MokraWardrobe` controller renders the black UI in the glass opening.

The physical keys support letters, numbers, punctuation, Shift, Caps Lock, Backspace, Enter, Home, Escape, Tab, Space and navigation. They animate down and release, play the existing key sound and use a per-key cooldown. Mouse clicks are also supported. Desktop text entry uses the existing input system.

Six `FC` trigger spheres are attached to the local avatar's Index, Grip and Thumb endpoints. `MokraLocalFinger` checks local avatar ownership and active VR tracking before allowing runtime contact. Remote avatars and arbitrary objects tagged FC cannot type. Screen touch uses these same real fingertips; controller trigger rays remain supported. The spheres are kinematic triggers on Ignore Raycast and do not push locomotion.

The mini menu opens with Escape on desktop or the controller menu button in VR. It shares the black UI and has Room, Color, Wardrobe, Profile, Settings and Party shortcuts. Its screen content and previews are separate from the desk display. Staff remains controlled by the existing backend authorization.

Editor tools: `Mokra > Computer > Rebuild monitor and keyboard` and `Verify geometry and controls`. Rebuild is scoped to the open Main map and supports Undo. The previous compact computer is kept inactive.

Verification writes `Logs/ComputerVerification/Report.json` and images for the powered-off display, rendered UI, keyboard and mini menu. It uses a temporary preview scene and sends no account or moderation requests. A headset is still needed to assess physical reach, haptic feel and tracking under real movement.
