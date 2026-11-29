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
    public sealed partial class MokraPlayFab : MonoBehaviour {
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
        public string Status { get; private set; } = "Offline";
        public string PlayFabId { get; private set; }
        public string DisplayName { get; private set; }
        public string Motd { get; private set; }
        public int Balance { get; private set; }
        public bool BalanceAvailable { get; private set; }
        readonly Dictionary<string, int> balances = new Dictionary<string, int>(StringComparer.Ordinal);
        public string FormatBalance(string code) {
            code = (code ?? "").Trim().ToUpperInvariant();
            return InventoryAvailable && balances.TryGetValue(code, out var amount) ? amount.ToString("N0") + " " + code : code + " unavailable";
        }
        public bool IsReady => hasSnapshot && State == AccountState.Ready;
        readonly HashSet<string> items = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, JObject> records = new Dictionary<string, JObject>(StringComparer.Ordinal);
        public JObject CosmeticRecord(string id) => IsReady && InventoryAvailable && id != null && records.TryGetValue(id, out var record) ? (JObject)record.DeepClone() : null;
        string ticket, activeTitle;
        readonly Dictionary<string, JObject> catalog = new Dictionary<string, JObject>(StringComparer.Ordinal);
        public bool CatalogAvailable { get; private set; }
        public string CatalogStatus { get; private set; } = "Not loaded";
        public string BalanceStatus { get; private set; } = "Not loaded";
        public JObject CatalogItem(string id) => CatalogAvailable && id != null && catalog.TryGetValue(id, out var item) ? (JObject)item.DeepClone() : null;
        Coroutine worker;
        float renameAfter, refreshAfter;
        bool busy, hasSnapshot;
        public bool IsRefreshing => busy;
        public bool Owns(string itemId) => IsReady && InventoryAvailable && itemId != null && items.Contains(itemId);
        public string[] OwnedItems() {
            if (!IsReady || !InventoryAvailable) return Array.Empty<string>();
            var copy = new string[items.Count]; items.CopyTo(copy); Array.Sort(copy, StringComparer.Ordinal); return copy;
        }
        void OnEnable() {
            if (loginOnStart) Connect();
            else if (State != AccountState.Banned) Set(AccountState.Offline, "Offline");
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
                var login = new JObject { ["TitleId"] = activeTitle, ["CustomId"] = id, ["CreateAccount"] = false };
                yield return Request("LoginWithCustomID", login, false, x => response=x);
                if (response.Error == "AccountNotFound" || response.ErrorCode == 1001) {
                    login["CreateAccount"] = true;
                    yield return Request("LoginWithCustomID", login, false, x => response=x);
                }
                if (response.Ok) {
                    ticket = (string)response.Data["SessionTicket"];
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
                if (account.Ok) yield return EconomyRequest("GetUserInventory", "GetMokraInventory", new JObject(), x => inventory=x);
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
                InventoryAvailable = inventory != null && inventory.Ok && inventory.Data["Inventory"] is JArray;
                InventoryStatus = InventoryAvailable ? "Legacy inventory connected" : "Unavailable";
                BalanceAvailable = false;
                Balance = 0;
                balances.Clear();
                BalanceStatus = "Inventory unavailable";
                if (InventoryAvailable) {
                foreach (var token in inventory.Data["Inventory"] as JArray ?? new JArray()) {
                    if (!(token is JObject item)) continue;
                    var itemId = (string)item["ItemId"];
                    if (string.IsNullOrEmpty(itemId) || (!string.IsNullOrWhiteSpace(catalogVersion) && (string)item["CatalogVersion"] != catalogVersion.Trim())) continue;
                    if ((int?)item["RemainingUses"] <= 0) continue;
                    if (DateTimeOffset.TryParse((string)item["Expiration"], out var expiry) && expiry <= DateTimeOffset.UtcNow) continue;
                    items.Add(itemId);
                    if (!records.ContainsKey(itemId)) records.Add(itemId, (JObject)item.DeepClone());
                }
                var code = (currencyCode ?? "").Trim().ToUpperInvariant();
                if (inventory.Data["VirtualCurrency"] is JObject currencies) {
                    foreach (var pair in currencies.Properties())
                        if (pair.Value.Type == JTokenType.Integer && int.TryParse(pair.Value.ToString(), out int value)) balances[pair.Name] = value;
                }
                var amount = inventory.Data["VirtualCurrency"]?[code];
                BalanceAvailable = amount != null && amount.Type == JTokenType.Integer;
                Balance = BalanceAvailable ? (int)amount : 0;
                BalanceStatus = BalanceAvailable ? "Connected" : "Currency " + code + " not returned by PlayFab";
                }
                if (!InventoryAvailable && inventory != null) InventoryStatus = inventory.Ok ? "Invalid inventory response" : inventory.Label;
                Reply catalogReply = null;
                var catalogRequest = new JObject();
                if (!string.IsNullOrWhiteSpace(catalogVersion)) catalogRequest["CatalogVersion"] = catalogVersion.Trim();
                yield return EconomyRequest("GetCatalogItems", "GetMokraCatalog", catalogRequest, x => catalogReply=x);
                if (Banned(catalogReply)) break;
                if (catalogReply.SessionExpired) { Clear(); Set(AccountState.Retrying, "Session expired; reconnecting"); yield return new WaitForSecondsRealtime(2); worker=null; busy=false; Connect(); yield break; }
                catalog.Clear();
                CatalogAvailable = catalogReply.Ok && catalogReply.Data["Catalog"] is JArray;
                CatalogStatus = CatalogAvailable ? "Legacy catalog connected" : catalogReply.Label;
                if (CatalogAvailable) {
                    foreach (var token in (JArray)catalogReply.Data["Catalog"]) {
                        if (!(token is JObject item)) continue;
                        var id = (string)item["ItemId"];
                        if (!string.IsNullOrEmpty(id)) catalog[id] = (JObject)item.DeepClone();
                    }
                }
                yield return Request("GetTitleData", new JObject { ["Keys"] = new JArray(motdKey) }, true, x => title=x);
                if (Banned(title)) break;
                if (title.SessionExpired) { Clear(); Set(AccountState.Retrying, "Session expired; reconnecting"); yield return new WaitForSecondsRealtime(2); worker=null; busy=false; Connect(); yield break; }
                if (title.Ok) Motd = (string)title.Data["Data"]?[motdKey] ?? "";
                hasSnapshot=true;busy=false;
                Set(AccountState.Ready, InventoryAvailable ? "Connected" : "Connected - legacy inventory unavailable");
                yield return new WaitForSecondsRealtime(inventory != null && inventory.Transient ? 30 : Mathf.Max(30,refreshSeconds));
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
            if (result.SessionExpired) {
                Clear(); Set(AccountState.Retrying, "Session expired; reconnecting");
                yield return new WaitForSecondsRealtime(2);
                worker=null; busy=false; Connect(); yield break;
            }
            if (result.Ok) DisplayName = (string)result.Data["DisplayName"] ?? name;
            else { worker=null; busy=false; Set(AccountState.Ready, result.Label); yield break; }
            yield return RefreshAndPoll();
        }
        bool Banned(Reply reply) {
            if (reply == null || reply.Error != "AccountBanned") return false;
            Clear(); Set(AccountState.Banned, "Account banned"); return true;
        }
        void Clear() { hasSnapshot=false; ticket=null; InventoryAvailable=false; InventoryStatus="Not loaded"; CatalogAvailable=false; CatalogStatus="Not loaded"; BalanceStatus="Not loaded"; catalog.Clear(); PlayFabId=null; DisplayName=null; Motd=null; Balance=0; BalanceAvailable=false; balances.Clear(); items.Clear(); records.Clear(); }
        void Set(AccountState state, string message) { State=state; Status=message; onStatus.Invoke(message); onChanged.Invoke(); }
        sealed class Reply {
            public JObject Data;
            public string Error;
            public long Code;
            public int ErrorCode;
            public bool Network;
            public bool Ok => Data != null && string.IsNullOrEmpty(Error);
            public bool Transient => Network || Code==408 || Code==429 || Code>=500;
            public bool SessionExpired => Code==401 || Error=="InvalidSessionTicket" || Error=="SessionTicketExpired" || Error=="NotAuthenticated" || Error=="InvalidSessionTicketForUser";
            public string Label => (Error == "PlayerCreationDisabled" || ErrorCode == 22000) ?
                "New guest accounts require PlayFab server sign-in setup (22000)." : (Error == "ProductDisabledForTitle" || ErrorCode == 1609) ? "Legacy API unavailable (1609): check title Evaluation Mode" : Error == "InvalidTitleId" || Error == "TitleNotFound" ? "Check MokraData PlayFab Title ID" : Network ? "PlayFab network unavailable" : Code == 429 ? "PlayFab rate limited; retrying" : string.IsNullOrEmpty(Error) ? "PlayFab request failed (" + Code + ")" : Error;
        }
        IEnumerator EconomyRequest(string operation, string handler, JObject payload, Action<Reply> complete) {
            Reply direct = null;
            yield return Request(operation, payload, true, x => direct=x);
            if (direct.Ok || direct.SessionExpired || direct.Error == "AccountBanned" ||
                direct.Transient) {
                complete(direct); yield break;
            }
            if (MokraData.Current.useCloudScript) {
                Reply cloud = null;
                yield return Request("ExecuteCloudScript", new JObject {
                    ["FunctionName"] = handler, ["FunctionParameter"] = payload,
                    ["RevisionSelection"] = "Live", ["GeneratePlayStreamEvent"] = false
                }, true, x => cloud=x);
                if (cloud.Ok && cloud.Data["FunctionResult"] is JObject body && (cloud.Data["Error"] == null || cloud.Data["Error"].Type == JTokenType.Null)) {
                    if ((bool?)body["ok"] == true && body["data"] is JObject result) {
                        complete(new Reply { Data = result }); yield break;
                    }
                    if ((bool?)body["ok"] == false) {
                        complete(new Reply { Error = (string)body["error"] ?? "CloudScript economy error", ErrorCode = (int?)body["errorCode"] ?? 0 });
                        yield break;
                    }
                }
                if (cloud.SessionExpired || cloud.Error == "AccountBanned") { complete(cloud); yield break; }
            }
            complete(direct);
        }
        IEnumerator Request(string operation, JObject payload, bool auth, Action<Reply> complete) {
            var result = new Reply();
            using (var request = new UnityWebRequest("https://" + activeTitle + ".playfabapi.com/Client/" + operation, "POST")) {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload.ToString(Formatting.None)));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                if (auth) request.SetRequestHeader("X-Authorization", ticket);
                request.timeout = 20;
                yield return request.SendWebRequest();
                result.Code=request.responseCode;
                result.Network=request.result==UnityWebRequest.Result.ConnectionError;
                try {
                    var envelope=JObject.Parse(request.downloadHandler.text);
                    result.Error=(string)envelope["error"];
                    result.ErrorCode=(int?)envelope["errorCode"] ?? 0;
                    if (request.result==UnityWebRequest.Result.Success) result.Data=envelope["data"] as JObject;
                    if (result.Data == null && string.IsNullOrEmpty(result.Error)) result.Error = "Empty PlayFab response";
                } catch (JsonException) { result.Error="Invalid server response"; }
            }
            complete(result);
        }
    }
}
