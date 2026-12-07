using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
#if PHOTON_UNITY_NETWORKING
using Newtonsoft.Json.Linq;
using Photon.Pun;
using Photon.Realtime;
#endif

namespace Mokra {
    [DisallowMultipleComponent]
    [AddComponentMenu("Mokra/World/Moderator Vent")]
    public sealed class MokraModeratorVent : MonoBehaviour {
        enum AccessMode { ModeratorOnly, Networked }
        enum SlideDirection { Up, Down, Left, Right }
        enum StaffRank { Moderator = 2, Admin = 3, Developer = 4, Owner = 5 }
        enum RankMatch { OrHigher, ExactRank }

        [SerializeField, Tooltip("Moderator Only opens locally for the selected staff ranks. Networked opens for everyone in a PlayFab-authenticated Photon room.")]
        AccessMode accessMode;
        [SerializeField] StaffRank requiredRank = StaffRank.Moderator;
        [SerializeField] RankMatch rankMatch = RankMatch.OrHigher;
        [SerializeField, Tooltip("Slide direction relative to the vent's orientation.")] SlideDirection slideDirection;
        [SerializeField, Min(.1f)] float activationRadius = 2.5f;
        [FormerlySerializedAs("slideHeight")]
        [SerializeField, Min(.1f)] float slideDistance = 2.2f;
        [SerializeField, Min(.05f)] float slideSeconds = .55f;
        [SerializeField, Min(0f)] float closeDelay = .35f;

        MokraRooms rooms;
        MokraServices services;
        MokraPlayer player;
        Vector3 closedPosition;
        float progress;
        double openUntil;
        float nextLookup;

        void Awake() => closedPosition = transform.localPosition;

        void OnDisable() {
            transform.localPosition = closedPosition;
            progress = 0f;
            openUntil = 0;
#if PHOTON_UNITY_NETWORKING
            verifiedRoom = null;
            checks.Clear();
#endif
        }

        void FixedUpdate() {
            if ((!rooms || !services || !player) && Time.unscaledTime >= nextLookup) {
                nextLookup = Time.unscaledTime + 1f;
                if (!rooms) rooms = FindObjectOfType<MokraRooms>();
                if (!services) services = rooms && rooms.services ? rooms.services : FindObjectOfType<MokraServices>();
                if (!player) player = rooms && rooms.player ? rooms.player : FindObjectOfType<MokraPlayer>();
            }

            Vector3 center = transform.parent ? transform.parent.TransformPoint(closedPosition) : closedPosition;
            bool nearby = services && services.isActiveAndEnabled && services.CanPlay && services.IsStaff && MatchesRank(services.Rank) &&
                player && player.isActiveAndEnabled && IsNear(player.head, center);
#if PHOTON_UNITY_NETWORKING
            Room room = accessMode == AccessMode.Networked && rooms && rooms.PlayFabNetworkAuthenticated &&
                services && services.Verified && services.CanPlay ? PhotonNetwork.CurrentRoom : null;
            if (verifiedRoom != room) {
                verifiedRoom = room;
                checks.Clear();
                openUntil = 0;
            }
            if (accessMode == AccessMode.Networked && PhotonNetwork.InRoom)
                nearby = room != null && (nearby || HasNearbyRemoteModerator(room, center));
#endif
            double now = Time.timeAsDouble;
            if (nearby) openUntil = now + closeDelay;
            float next = Mathf.MoveTowards(progress, nearby || now < openUntil ? 1f : 0f,
                Time.fixedDeltaTime / Mathf.Max(.05f, slideSeconds));
            if (next == progress) return;
            progress = next;
            Vector3 direction = slideDirection switch {
                SlideDirection.Down => Vector3.down,
                SlideDirection.Left => Vector3.left,
                SlideDirection.Right => Vector3.right,
                _ => Vector3.up
            };
            Vector3 offset = transform.TransformDirection(direction) * (slideDistance * Mathf.SmoothStep(0f, 1f, progress));
            transform.localPosition = closedPosition + (transform.parent ? transform.parent.InverseTransformVector(offset) : offset);
        }

        bool MatchesRank(int rank) => rank <= (int)StaffRank.Owner &&
            (rankMatch == RankMatch.ExactRank ? rank == (int)requiredRank : rank >= (int)requiredRank);

        bool IsNear(Transform head, Vector3 center) =>
            head && (head.position - center).sqrMagnitude <= activationRadius * activationRadius;

#if PHOTON_UNITY_NETWORKING
        sealed class StaffCheck {
            public float RetryAt;
            public float ValidUntil;
            public bool Pending;
            public int Rank;
        }

        Room verifiedRoom;
        readonly Dictionary<string, StaffCheck> checks = new(StringComparer.Ordinal);

        bool HasNearbyRemoteModerator(Room room, Vector3 center) {
            bool nearby = false;
            foreach (var peer in room.Players.Values) {
                if (peer.IsLocal || peer.IsInactive || string.IsNullOrEmpty(peer.UserId) ||
                    peer.UserId.StartsWith("unverified-", StringComparison.Ordinal) ||
                    !rooms.IsPeerNear(peer.ActorNumber, center, activationRadius * activationRadius)) continue;
                nearby |= CheckStaff(room, peer.UserId);
            }
            return nearby;
        }

        bool CheckStaff(Room room, string id) {
            if (!checks.TryGetValue(id, out var check)) {
                check = new StaffCheck();
                checks.Add(id, check);
            }
            float now = Time.unscaledTime;
            if (!check.Pending && now >= check.RetryAt) {
                check.Pending = true;
                services.account.Cloud("GetMokraVentAccess", new JObject { ["TargetPlayFabId"] = id }, (result, error) => {
                    if (!this || !isActiveAndEnabled || room != verifiedRoom) return;
                    check.Pending = false;
                    bool verified = error == null && (string)result?["PlayFabId"] == id &&
                        result["Rank"]?.Type == JTokenType.Integer;
                    check.Rank = verified ? (int)result["Rank"] : 0;
                    check.RetryAt = Time.unscaledTime + (error == null ? 25f : 8f);
                    check.ValidUntil = verified ? Time.unscaledTime + 30f : 0f;
                });
            }
            return now < check.ValidUntil && MatchesRank(check.Rank);
        }
#endif
    }
}
