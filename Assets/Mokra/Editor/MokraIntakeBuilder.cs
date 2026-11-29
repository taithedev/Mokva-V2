using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static Mokra.MokraWorkshopAssets;

namespace Mokra {
    internal static class MokraIntakeBuilder {
        internal const string PrefabPath = Maps + "/Intake & Relay.prefab";
        internal static readonly Vector3 Origin = new Vector3(0,0,-34);

        internal static GameObject Build() {
            var facility = new GameObject("Intake & Relay");
            var concrete = Material("Intake Concrete", new Color(.41f,.46f,.49f), "Concrete", .14f);
            var tread = Material("Intake Tread", new Color(.54f,.56f,.58f), "TreadPlate", .28f);
            var deck = Material("Relay Porcelain Deck", new Color(.72f,.77f,.81f), smoothness: .17f);
            deck.mainTexture = MokraIntakeTexture.Deck();
            EditorUtility.SetDirty(deck);
            var steel = Material("Intake Frame", new Color(.37f,.41f,.44f), "Steel", .24f);
            var tile = Material("Inspection Tile", new Color(.57f,.63f,.62f), "GlazedBrick", .29f);
            var amber = Material("Sluice Amber", new Color(.87f,.39f,.13f), emission: 2f);
            var mint = Material("Sluice Clear", new Color(.32f,.83f,.65f), emission: 2.5f);
            var porcelain = Material("Intake White", new Color(.73f,.81f,.84f), emission: 1.3f);
            var warning = Material("Intake Warning Stripe", Color.white, "HazardStripe", .18f);
            var rubber = Material("Climb Grip Rubber", new Color(.48f,.43f,.33f), "Rubber", .12f);
            var intake = Child(facility.transform, "Intake Junction", Vector3.zero);
            var climb = Child(facility.transform, "Maintenance Climb", new Vector3(-11,0,0));
            var relay = Child(facility.transform, "Relay Inspection", new Vector3(11,0,0));
            var signals = new List<Renderer>();

            GameObject Box(Transform root, string name, Vector3 position, Vector3 size, Material mat,
                bool solid = true, float roll = 0, bool dynamic = false) {
                var part = Part(root, name, position, size, mat, solid, rotation: Quaternion.Euler(0, 0, roll));
                if (solid || size.x * size.y * size.z > .3f) MokraSurfaceMesh.Apply(part, size, 2f);
                if (!dynamic) GameObjectUtility.SetStaticEditorFlags(part, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
                return part;
            }

            void Light(Transform root, string name, Vector3 position, Color tint, float range, float intensity) {
                var lamp = Child(root, name, position).gameObject.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.range = range;
                lamp.intensity = intensity;
                lamp.color = tint;
                lamp.lightmapBakeType = LightmapBakeType.Mixed;
                lamp.shadows = LightShadows.None;
            }

            void Tunnel(Transform root, float from, float to, float z, Material inner) {
                float center = (from + to) * .5f;
                float run = to - from;
                Box(root, "Tunnel steel deck", new Vector3(center,.045f,z), new Vector3(run,.09f,2.9f), tread);
                Box(root, "Tunnel crown", new Vector3(center,2.91f,z), new Vector3(run,.17f,3.2f), concrete);
                for (int side = -1; side <= 1; side += 2) {
                    Box(root, "Tunnel lining", new Vector3(center,1.25f,z+side*1.7f), new Vector3(run,2.5f,.22f), inner);
                    Box(root, "Chamfered roof rib", new Vector3(center,2.62f,z+side*1.58f), new Vector3(run,.46f,.34f),
                        steel, false).transform.localRotation = Quaternion.Euler(side*37,0,0);
                    Box(root, "Conduit route light", new Vector3(center,.46f,z+side*1.55f), new Vector3(run,.035f,.038f),
                        porcelain, false);
                }
                for (float x = from + .55f; x < to; x += 2.4f) {
                    Box(root, "Crown splice", new Vector3(x,2.79f,z), new Vector3(.15f,.17f,3.35f), steel, false);
                    for (int side = -1; side <= 1; side += 2)
                        Box(root, "Tunnel mullion", new Vector3(x,1.4f,z+side*1.59f), new Vector3(.17f,2.8f,.12f), steel, false);
                }
            }

            void Room(Transform room, Material wall, bool opensWest, bool opensEast) {
                Box(room, "Sill plate", new Vector3(0,.035f,0), new Vector3(9,.07f,11), wall == tile ? deck : tread);
                for (int side = -1; side <= 1; side += 2) {
                    Box(room, "Inspection wall", new Vector3(0,1.9f,side*5.6f), new Vector3(9.3f,3.8f,.25f), wall);
                    bool opening = side < 0 ? opensWest : opensEast;
                    for (int end = -1; end <= 1; end += 2)
                        Box(room, "Side wall", new Vector3(side*4.62f,1.9f,end*3.62f), new Vector3(.25f,3.8f,4f), wall);
                    if (!opening) Box(room, "Solid bay wall", new Vector3(side*4.62f,1.9f,0), new Vector3(.25f,3.8f,3.3f), wall);
                    Box(room, "Lintel rail", new Vector3(side*4.62f,3.33f,0), new Vector3(.3f,.87f,3.35f), steel);
                    for (int x = -3; x <= 3; x += 3)
                        Box(room, "Footing guard", new Vector3(x,.23f,side*5.44f), new Vector3(2.97f,.43f,.10f), steel, false);
                }
                for (int z = -4; z <= 4; z += 4) {
                    Box(room, "Ceiling rail", new Vector3(0,3.7f,z), new Vector3(9,.16f,.27f), steel, false);
                    Box(room, "Ceiling light bar", new Vector3(0,3.60f,z), new Vector3(3,.06f,.13f), porcelain, false);
                }
            }

            void Placard(Transform parent, string title, Vector3 position, float yaw) {
                var plate = Child(parent, title + " placard", position, Quaternion.Euler(0,yaw,0));
                Part(plate, "Enamel sign plate", Vector3.zero, new Vector3(2.62f,.42f,.05f), steel);
                var text = Child(plate, "Printed face", new Vector3(0,0,-.029f)).gameObject.AddComponent<TextMesh>();
                text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                text.GetComponent<Renderer>().sharedMaterial = text.font.material;
                text.text = title;
                text.richText = false;
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.fontStyle = FontStyle.Bold;
                text.fontSize = 64;
                text.characterSize = .022f;
                text.color = Color.white;
            }

            Room(climb, concrete, false, true);
            Room(relay, tile, true, false);
            Tunnel(facility.transform, -6.42f, -3.30f, 0, concrete);
            Tunnel(facility.transform, 3.30f, 6.42f, 0, tile);
            for (int side = -1; side <= 1; side += 2) {
                for (int z = -6; z <= 6; z += 12)
                    Box(intake, "Intake wall", new Vector3(side*3.55f,1.9f,z*.60f), new Vector3(.27f,3.8f,4.0f), concrete);
                Box(intake, "Route marker", new Vector3(side*1.6f,.014f,0), new Vector3(.22f,.028f,14), warning, false);
                Box(intake, "Threshold pier", new Vector3(side*2.08f,1.42f,-6.2f), new Vector3(.46f,2.84f,.56f), steel);
                Box(intake, "Threshold bevel", new Vector3(side*1.87f,2.67f,-6.2f), new Vector3(.38f,1.16f,.58f),
                    steel, false, side * 38);
            }
            Box(intake, "Threshold lintel", new Vector3(0,3.2f,-6.2f), new Vector3(4.62f,.45f,.58f), steel);
            Box(intake, "Intake overhead pipe", new Vector3(0,3.62f,0), new Vector3(.42f,.16f,12.5f), steel, false);
            Box(intake, "Locator strip north", new Vector3(0,2.98f,-6.52f), new Vector3(3.1f,.045f,.038f), porcelain, false);
            Box(intake, "Locator strip south", new Vector3(0,3.25f,6.02f), new Vector3(3.3f,.045f,.038f), porcelain, false);
            Light(intake, "Intake overhead pool", new Vector3(0,3.5f,1.8f), new Color(.93f,.84f,.68f), 8f, 2.1f);
            Light(intake, "Entry wash", new Vector3(0,3.55f,-6.15f), new Color(.84f,.79f,.69f), 6f, 2.0f);
            Light(climb, "Mechanical bay wash", new Vector3(0,3.35f,.8f), new Color(.99f,.69f,.43f), 7.5f, 2.3f);
            Light(relay, "Inspection bench wash", new Vector3(0,3.45f,-.8f), new Color(.58f,.83f,.93f), 7.5f, 2.4f);
            var workLight = Child(relay, "Inspection spot", new Vector3(1.1f,3.48f,2.95f), Quaternion.Euler(81,0,0)).gameObject.AddComponent<Light>();
            workLight.type = LightType.Spot;
            workLight.range = 5.5f;
            workLight.spotAngle = 58f;
            workLight.intensity = 1.35f;
            workLight.color = new Color(.77f,.87f,.94f);
            workLight.shadows = LightShadows.Hard;
            workLight.shadowResolution = UnityEngine.Rendering.LightShadowResolution.Low;
            workLight.lightmapBakeType = LightmapBakeType.Mixed;
            Placard(intake, "INTAKE JUNCTION", new Vector3(0,3.2f,-6.54f), 0);
            Placard(intake, "RELAY / ACCESS", new Vector3(0,3.26f,6.17f), 180);
            Placard(climb, "MAINTENANCE", new Vector3(-4.46f,2.95f,0), 90);
            Placard(relay, "RELAY INSPECTION", new Vector3(4.47f,3.15f,0), -90);

            Box(climb, "Service catwalk", new Vector3(-1.35f,2.17f,3.95f), new Vector3(6.1f,.17f,3f), tread);
            Box(climb, "Catwalk rail", new Vector3(-1.2f,2.68f,2.46f), new Vector3(5.8f,.13f,.15f), steel);
            for (int i = 0; i < 5; i++) {
                Box(climb, "Rail post", new Vector3(-3.95f+i*1.38f,2.44f,2.46f), new Vector3(.11f,.57f,.11f), steel);
                Box(climb, "Tread rung", new Vector3(-3.65f,.36f+i*.42f,1.47f), new Vector3(1.25f,.13f,.24f), rubber);
            }
            for (int side = -1; side <= 1; side += 2)
                Box(climb, "Ladder stringer", new Vector3(-3.65f+side*.72f,1.11f,1.56f), new Vector3(.16f,2.26f,.28f), steel);
            for (int i = 0; i < 7; i++)
                Box(climb, "Climb traverse hold", new Vector3(-4.3f,.72f+i%3*.40f,-3.9f+i*.82f),
                    new Vector3(.30f,.14f,.56f), i%2 == 0 ? rubber : steel);
            for (int i = 0; i < 3; i++) {
                var pump = Part(climb, "Settling drum", new Vector3(1.7f,.98f,-4.15f+i*1.3f),
                    new Vector3(1.18f,.9f,1.18f), steel, true, PrimitiveType.Cylinder);
                Box(climb, "Drum footing", pump.transform.localPosition - Vector3.up*.90f, new Vector3(1.35f,.18f,1.35f), tread);
                Part(climb, "Pressure gauge", pump.transform.localPosition + new Vector3(0,.48f,.64f),
                    new Vector3(.26f,.07f,.26f), porcelain, shape: PrimitiveType.Cylinder, rotation: Quaternion.Euler(90,0,0));
            }
            Child(climb, "Catwalk Scrap Cache", new Vector3(-1.6f,2.55f,4.25f));

            for (int i = 0; i < 3; i++) {
                float z = -3.7f+i*2.8f;
                Box(relay, "Rack housing", new Vector3(3.55f,1.25f,z), new Vector3(1.25f,2.5f,1.83f), steel);
                Box(relay, "Rack face", new Vector3(2.9f,1.3f,z), new Vector3(.10f,1.97f,1.55f), tread, false);
                for (int bar = 0; bar < 7; bar++)
                    Box(relay, "Rack tray", new Vector3(2.82f,.55f+bar*.24f,z), new Vector3(.10f,.13f,1.42f), steel, false);
                Box(relay, "Rack status", new Vector3(2.74f,2.03f,z), new Vector3(.06f,.04f,1.25f), mint, false);
            }
            Box(relay, "Inspection bench", new Vector3(-.65f,.91f,3.9f), new Vector3(3.8f,.18f,1.15f), tread);
            for (int side = -1; side <= 1; side += 2)
                Box(relay, "Bench support", new Vector3(-.65f+side*1.65f,.42f,3.9f), new Vector3(.36f,.84f,.92f), steel);
            Child(relay, "Relay Scrap Cache", new Vector3(-.7f,1.17f,3.9f));

            var controller = Child(intake, "Sluice Interlock", new Vector3(3.24f,0,0)).gameObject.AddComponent<MokraSluiceControl>();
            var panel = Box(controller.transform, "Sliding sluice panel", new Vector3(0,1.36f,0), new Vector3(.19f,2.72f,3.14f),
                tread, dynamic: true);
            panel.AddComponent<Rigidbody>().isKinematic = true;
            controller.gate = panel.transform;
            Box(controller.transform, "Lever enclosure", new Vector3(-.53f,1.08f,-2.0f), new Vector3(.30f,.42f,.43f), steel);
            var lever = Box(controller.transform, "Mechanical release lever", new Vector3(-.75f,1.11f,-2.0f),
                new Vector3(.18f,.32f,.095f), warning, false, 10, true);
            controller.handle = lever.transform;
            for (int side = -1; side <= 1; side += 2)
                signals.Add(Box(controller.transform, "Interlock lamp", new Vector3(-.135f,2.95f,side*.70f),
                    new Vector3(.10f,.066f,.86f), amber, false, dynamic: true).GetComponent<Renderer>());
            controller.statusLamps = signals.ToArray();
            controller.closedSignal = amber;
            controller.openSignal = mint;
            return Store(facility, PrefabPath);
        }
    }
}
