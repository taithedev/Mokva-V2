using System;
using UnityEngine;

namespace Mokra {
    [CreateAssetMenu(menuName = "Mokra/Cosmetic Catalog")]
    public sealed class MokraCosmeticCatalog : ScriptableObject {
        public enum Slot { Hat, Body, Hands, Back, Face }

        [Serializable]
        public sealed class Item {
            [InspectorName("PlayFab Item ID")] public string id;
            [InspectorName("Display Name")] public string label;
            public string description;
            [InspectorName("Category")] public Slot slot;
            public bool standardIssue;
            [InspectorName("Cosmetic Prefab")] public GameObject model;
        }

        public Item[] items = Array.Empty<Item>();

        public Item Find(string id) => string.IsNullOrEmpty(id) ? null : Array.Find(items ?? Array.Empty<Item>(), item => item != null && item.id == id);
    }
}
