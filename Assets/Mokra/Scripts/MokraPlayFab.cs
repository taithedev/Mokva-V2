using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Networking;

namespace Mokra {
    [DisallowMultipleComponent]
    public sealed class MokraPlayFab : MonoBehaviour {
        public enum AccountState { Offline, Connecting, Loading, Ready, Retrying, Banned, Failed }
        public string titleId => MokraData.Current.playFabTitleId;
        public string currencyCode => MokraData.Current.currencyCode;
        public string catalogVersion => MokraData.Current.catalogVersion;
        public string motdKey => MokraData.Current.motdKey;
        public bool loginOnStart => MokraData.Current.loginOnStart;
        public float refreshSeconds => MokraData.Current.refreshSeconds;
        public bool InventoryAvailable { get; private set; }
        public string InventoryStatus { get; private set; } = "Not loaded";
        public UnityEvent onChanged = new UnityEvent();
        public UnityEvent<string> onStatus = new UnityEvent<string>();
        public AccountState State { get; private set; }
        public string Status { get; private set; }
        public string PlayFabId { get; private set; }
        public string DisplayName { get; private set; }
        public string Motd { get; private set; }
        public int Balance { get; private set; }
        public bool BalanceAvailable { get; private set; }
        public bool IsReady => hasSnapshot && State == AccountState.Ready;
        readonly HashSet<string> items = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, JObject> records = new Dictionary<string, JObject>(StringComparer.Ordinal);
        public JObject CosmeticRecord(string id) => IsReady && InventoryAvailable && id != null && records.TryGetValue(id, out var record) ? (JObject)record.DeepClone() : null;
        string ticket, activeTitle, entityToken;
        bool useEconomyV2;
        Coroutine worker;
        float renameAfter, refreshAfter;
        bool busy, hasSnapshot;
        public bool IsRefreshing => busy;
        public bool Owns(string itemId) => IsReady && InventoryAvailable && itemId != null && items.Contains(itemId);
        public string[] OwnedItems() {
            if (!IsReady || !InventoryAvailable) return Array.Empty<string>();
            var copy = new string[items.Count]; items.CopyTo(copy); Array.Sort(copy, StringComparer.Ordinal); return copy;
        }
        void Start() {
            if (loginOnStart) Connect();
        }
        void OnDisable() {
            if (worker != null) StopCoroutine(worker);
            worker = null; busy=false; Clear();
            if (State != AccountState.Banned) Set(AccountState.Offline, "Offline");
        }
        public void Connect() {
            if (!isActiveAndEnabled || worker != null || busy || State == AccountState.Banned) return;
            activeTitle = (titleId ?? "").Trim();
            if (!Regex.IsMatch(activeTitle, "^[A-Za-z0-9]{1,32}$")) { Set(AccountState.Offline, "PlayFab Title ID not configured"); return; }
            Clear(); busy=true; worker = StartCoroutine(Run());
        }
        public void Refresh() {
            if (!isActiveAndEnabled || busy || State == AccountState.Banned || Time.unscaledTime<refreshAfter) return;
            refreshAfter=Time.unscaledTime+5;
            if (worker != null) { StopCoroutine(worker); worker = null; }
            if (string.IsNullOrEmpty(ticket)) Connect();
            else {busy=true;worker = StartCoroutine(RefreshAndPoll());}
        }
        IEnumerator Run() {
            for (int attempt = 0; attempt < 6; attempt++) {
                Set(AccountState.Connecting, "Connecting");
                var key = "Mokra.PlayFab." + activeTitle + ".Guest";
                var id = PlayerPrefs.GetString(key, "");
                if (string.IsNullOrEmpty(id)) { id = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"); PlayerPrefs.SetString(key,id); PlayerPrefs.Save(); }
                Reply response = null;
                yield return Request("LoginWithCustomID", new JObject { ["TitleId"] = activeTitle, ["CustomId"] = id, ["CreateAccount"] = true }, false, x => response=x);
                if (response.Ok) {
                    ticket = (string)response.Data["SessionTicket"];
                    entityToken = (string)response.Data.SelectToken("EntityToken.EntityToken");
                    PlayFabId = (string)response.Data["PlayFabId"];
                    if (string.IsNullOrEmpty(ticket) || string.IsNullOrEmpty(PlayFabId)) { Clear(); Set(AccountState.Failed, "Invalid login response"); break; }
                    yield return RefreshAndPoll(); yield break;
                }
                if (Banned(response)) break;
                if (!response.Transient || attempt == 5) { Set(AccountState.Failed, response.Label); break; }
                Set(AccountState.Retrying, "Connection retry");
                yield return new WaitForSecondsRealtime(Mathf.Min(60, 2 * Mathf.Pow(2, attempt)) + UnityEngine.Random.value);
            }
            worker = null;busy=false;
        }
        IEnumerator RefreshAndPoll() {
            int failures = 0;
            while (!string.IsNullOrEmpty(ticket)) {
                busy=true;
                if(!hasSnapshot)Set(AccountState.Loading, "Refreshing account");
                Reply account = null, inventory = null, title = null;
                yield return Request("GetAccountInfo", new JObject(), true, x => account=x);
                if (account.Ok && !useEconomyV2) {
                    yield return Request("GetUserInventory", new JObject(), true, x => inventory=x);
                    if (inventory.Error == "ProductDisabledForTitle") useEconomyV2 = true;
                }
                if (account.Ok && useEconomyV2) yield return GetV2Inventory(x => inventory=x);
                if (Banned(inventory)) break;
                var failed = !account.Ok ? account : inventory != null && inventory.SessionExpired ? inventory : null;
                if (failed != null) {
                    if (Banned(failed)) break;
                    if (failed.SessionExpired) {
                        Clear(); Set(AccountState.Retrying, "Session expired; reconnecting");
                        yield return new WaitForSecondsRealtime(2);
                        worker = null; busy=false; Connect(); yield break;
                    }
                    if (!failed.Transient || ++failures >= 6) { Clear(); Set(AccountState.Failed, failed.Label); break; }
                    Set(AccountState.Retrying, "Account refresh retry");
                    yield return new WaitForSecondsRealtime(Mathf.Min(60, 2 * Mathf.Pow(2, failures)));
                    continue;
                }
                failures = 0;
                DisplayName = (string)account.Data.SelectToken("AccountInfo.TitleInfo.DisplayName") ?? "";
                items.Clear(); records.Clear();
                InventoryAvailable = inventory != null && inventory.Ok;
                InventoryStatus = InventoryAvailable ? (useEconomyV2 ? "Economy V2" : "Legacy economy") : "Unavailable";
                BalanceAvailable = false;
                Balance = 0;
                if (InventoryAvailable && useEconomyV2) {
                    var currency = MokraData.Current.currencyItemId;
                    long balance = 0;
                    foreach (var token in inventory.Data["Items"] as JArray ?? new JArray()) {
                        if (!(token is JObject item)) continue;
                        var id = (string)item["Id"];
                        var quantity = (int?)item["Amount"] ?? 0;
                        if (string.IsNullOrWhiteSpace(id) || quantity <= 0) continue;
                        if (DateTimeOffset.TryParse((string)item["ExpirationDate"], out var expiry) && expiry <= DateTimeOffset.UtcNow) continue;
                        if (!string.IsNullOrWhiteSpace(currency) && string.Equals(id, currency, StringComparison.OrdinalIgnoreCase)) { balance += quantity; continue; }
                        var wardrobeId = MokraData.Current.WardrobeId(id);
                        items.Add(wardrobeId);
                        if (!records.ContainsKey(wardrobeId)) records.Add(wardrobeId, (JObject)item.DeepClone());
                    }
                    BalanceAvailable = !string.IsNullOrWhiteSpace(currency);
                    Balance = (int)Math.Min(int.MaxValue, balance);
                } else if (InventoryAvailable) {
                foreach (var item in inventory.Data["Inventory"] as JArray ?? new JArray()) {
                    var itemId = (string)item["ItemId"];
                    if (string.IsNullOrEmpty(itemId) || (!string.IsNullOrEmpty(catalogVersion) && (string)item["CatalogVersion"] != catalogVersion)) continue;
                    if ((int?)item["RemainingUses"] <= 0) continue;
                    if (DateTimeOffset.TryParse((string)item["Expiration"], out var expiry) && expiry <= DateTimeOffset.UtcNow) continue;
                    items.Add(itemId);
                    if (!records.ContainsKey(itemId)) records.Add(itemId, (JObject)item.DeepClone());
                }
                var amount = inventory.Data["VirtualCurrency"]?[currencyCode];
                BalanceAvailable = amount != null && amount.Type == JTokenType.Integer;
                Balance = BalanceAvailable ? (int)amount : 0;
                }
                if (!InventoryAvailable && inventory != null) InventoryStatus = inventory.Label;
                yield return Request("GetTitleData", new JObject { ["Keys"] = new JArray(motdKey) }, true, x => title=x);
                if (Banned(title)) break;
                if (title.SessionExpired) { Clear(); Set(AccountState.Retrying, "Session expired; reconnecting"); yield return new WaitForSecondsRealtime(2); worker=null; busy=false; Connect(); yield break; }
                if (title.Ok) Motd = (string)title.Data["Data"]?[motdKey] ?? "";
                hasSnapshot=true;busy=false;
                Set(AccountState.Ready, InventoryAvailable ? "Connected" : "Connected - inventory unavailable");
                yield return new WaitForSecondsRealtime(Mathf.Max(30,refreshSeconds));
            }
            worker = null;busy=false;
        }
        public void Rename(string name) {
            name = (name ?? "").Trim();
            if (!IsReady || busy || Time.unscaledTime < renameAfter || !Regex.IsMatch(name, @"^[\p{L}\p{N} _.\-]{3,25}$")) return;
            renameAfter = Time.unscaledTime + 5;
            if (worker != null) StopCoroutine(worker);
            busy=true; worker = StartCoroutine(RenameThenRefresh(name));
        }
        IEnumerator RenameThenRefresh(string name) {
            Reply result = null;
            yield return Request("UpdateUserTitleDisplayName", new JObject { ["DisplayName"] = name }, true, x => result=x);
            if (Banned(result)) { worker=null; busy=false; yield break; }
            if (result.Ok) DisplayName = (string)result.Data["DisplayName"] ?? name;
            else Set(AccountState.Ready, result.Label);
            yield return RefreshAndPoll();
        }
        IEnumerator GetV2Inventory(Action<Reply> complete) {
            if (string.IsNullOrEmpty(entityToken)) {
                Reply token = null;
                yield return Request("GetEntityToken", new JObject(), true, x => token=x, "Authentication");
                if (!token.Ok) { complete(token); yield break; }
                entityToken = (string)token.Data["EntityToken"];
                if (string.IsNullOrEmpty(entityToken)) { complete(new Reply { Error = "Missing entity token" }); yield break; }
            }
            var all = new JArray();
            var seen = new HashSet<string>();
            string cursor = null;
            do {
                var payload = new JObject { ["Count"] = 50, ["CollectionId"] = string.IsNullOrWhiteSpace(MokraData.Current.inventoryCollection) ? "default" : MokraData.Current.inventoryCollection };
                if (!string.IsNullOrEmpty(cursor)) payload["ContinuationToken"] = cursor;
                Reply page = null;
                yield return Request("GetInventoryItems", payload, true, x => page=x, "Inventory", true);
                if (!page.Ok) { complete(page); yield break; }
                foreach (var item in page.Data["Items"] as JArray ?? new JArray()) all.Add(item.DeepClone());
                cursor = (string)page.Data["ContinuationToken"];
                if (!string.IsNullOrEmpty(cursor) && !seen.Add(cursor)) { complete(new Reply { Error = "Repeated inventory page" }); yield break; }
            } while (!string.IsNullOrEmpty(cursor));
            complete(new Reply { Data = new JObject { ["Items"] = all } });
        }
        bool Banned(Reply reply) {
            if (reply == null || reply.Error != "AccountBanned") return false;
            Clear(); Set(AccountState.Banned, "Account banned"); return true;
        }
        void Clear() { hasSnapshot=false; ticket=null; entityToken=null; InventoryAvailable=false; InventoryStatus="Not loaded"; PlayFabId=null; DisplayName=null; Motd=null; Balance=0; BalanceAvailable=false; items.Clear(); records.Clear(); }
        void Set(AccountState state, string message) { State=state; Status=message; onStatus.Invoke(message); onChanged.Invoke(); }
        sealed class Reply {
            public JObject Data;
            public string Error;
            public long Code;
            public bool Network;
            public bool Ok => Data != null && string.IsNullOrEmpty(Error);
            public bool Transient => Network || Code==408 || Code==429 || Code>=500;
            public bool SessionExpired => Code==401 || Error=="InvalidSessionTicket" || Error=="SessionTicketExpired" || Error=="NotAuthenticated" || Error=="InvalidSessionTicketForUser" || Error=="EntityTokenExpired" || Error=="InvalidEntityToken" || Error=="EntityTokenInvalid";
            public string Label => Error == "ProductDisabledForTitle" ? "Economy disabled for this PlayFab title" : string.IsNullOrEmpty(Error) ? "PlayFab request failed" : Error;
        }
        IEnumerator Request(string operation, JObject payload, bool auth, Action<Reply> complete, string service = "Client", bool entity = false) {
            var result = new Reply();
            using (var request = new UnityWebRequest("https://" + activeTitle + ".playfabapi.com/" + service + "/" + operation, "POST")) {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload.ToString(Formatting.None)));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                if (entity) request.SetRequestHeader("X-EntityToken", entityToken);
                else if (auth) request.SetRequestHeader("X-Authorization", ticket);
                request.timeout = 20;
                yield return request.SendWebRequest();
                result.Code=request.responseCode;
                result.Network=request.result==UnityWebRequest.Result.ConnectionError;
                try {
                    var envelope=JObject.Parse(request.downloadHandler.text);
                    result.Error=(string)envelope["error"];
                    if (request.result==UnityWebRequest.Result.Success) result.Data=envelope["data"] as JObject;
                } catch (JsonException) { result.Error="Invalid server response"; }
            }
            complete(result);
        }
    }
}
