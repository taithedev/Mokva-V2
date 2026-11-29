# Mokra Wardrobe

The wardrobe ships empty. Open Mokra > Wardrobe > Configure Cosmetics, add an entry, set its unique ID to the exact PlayFab DLC item ID, choose a slot, fill in its label and description, and assign a model prefab. Leave Standard Issue unchecked for owned PlayFab items; enable it only for deliberately free offline items. Prefabs should contain visual models without physics colliders. Save the asset. The existing wardrobe and avatar prefabs reference this same asset; scene regeneration preserves the entries.

Equipping saves a device-local selection per account. Ownership comes from PlayFab inventory, not from local credits. Photon remote outfit properties are presentation only and are not server-authoritative.

MokraData holds the catalog name and the CR currency code. CloudScript/MokraCloudScript.js is the optional read-only diagnostic and economy bridge. Deploy it in PlayFab Live Ops > Cloud Script before enabling Use Cloud Script in MokraData. It cannot enable Legacy Economy on a restricted title.
