# Mokra environment model pack

Finished industrial prefabs now reuse these sources under `Assets/Mokra/Environment/Props`; see that folder for collider, atlas and lightmap setup. The source inventory below is retained for authoring reference.

40 original static low-poly meshes organized into five categories. OBJ and MTL assets are directly importable into Blender and Unity. Units are meters, source orientation Z-up, front is -Y. Import in Blender via File > Import > Wavefront (.obj), set forward -Y and up Z if needed; save as .blend for native editing. Unity model orientation and scale should be checked per prefab. Each mesh has named part groups, face normals, planar UVs in meter scale and shared material colors. No external textures or copied game assets. These are mesh sources, not finished textured production prefabs; colliders, lightmaps, LODs and final PBR textures need Unity setup. Models were generated and checked for finite face normals; Blender/Unity rendering and headset performance have not been verified. Existing scene and player rig are untouched.

| Group | Model | Vertices | Faces | Triangles |
|---|---|---:|---:|---:|
| Architecture | BulkheadDoor | 224 | 182 | 420 |
| Architecture | WallVent | 448 | 364 | 840 |
| Architecture | SupportColumn | 256 | 194 | 460 |
| Architecture | CatwalkSection | 656 | 478 | 1220 |
| Architecture | StairFlight | 496 | 348 | 920 |
| Architecture | FloorGrate | 576 | 468 | 1080 |
| Architecture | WindowFrame | 224 | 182 | 420 |
| Architecture | WallPanel | 160 | 130 | 300 |
| Machinery | Turbine | 792 | 564 | 1488 |
| Machinery | Generator | 824 | 664 | 1544 |
| Machinery | Pump | 512 | 450 | 988 |
| Machinery | CoolantTank | 512 | 410 | 988 |
| Machinery | ElectricalCabinet | 512 | 416 | 960 |
| Machinery | ControlDesk | 376 | 278 | 700 |
| Machinery | Recycler | 576 | 468 | 1080 |
| Machinery | RelayRack | 992 | 806 | 1860 |
| Props | SupplyCrate | 384 | 312 | 720 |
| Props | ShippingCase | 280 | 222 | 524 |
| Props | OilDrum | 220 | 122 | 416 |
| Props | StorageLocker | 384 | 312 | 720 |
| Props | Workbench | 256 | 208 | 480 |
| Props | StorageShelf | 384 | 312 | 720 |
| Props | Pallet | 576 | 426 | 1020 |
| Props | ToolCart | 352 | 264 | 656 |
| Utilities | StraightPipe | 176 | 176 | 352 |
| Utilities | ElbowPipe | 416 | 416 | 832 |
| Utilities | TeePipe | 376 | 366 | 748 |
| Utilities | ValveAssembly | 400 | 340 | 776 |
| Utilities | CeilingLight | 192 | 156 | 360 |
| Utilities | BeaconLight | 192 | 110 | 356 |
| Utilities | CableTray | 456 | 354 | 852 |
| Utilities | JunctionBox | 128 | 98 | 236 |
| Collectibles | Gear | 224 | 176 | 400 |
| Collectibles | Battery | 96 | 72 | 176 |
| Collectibles | CircuitBoard | 544 | 436 | 1016 |
| Collectibles | DataCartridge | 256 | 208 | 480 |
| Collectibles | CoolantCanister | 128 | 74 | 236 |
| Collectibles | MineralSample | 56 | 36 | 96 |
| Collectibles | Bearing | 272 | 224 | 512 |
| Collectibles | AccessCard | 96 | 78 | 180 |
