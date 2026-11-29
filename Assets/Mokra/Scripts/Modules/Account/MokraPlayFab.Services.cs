using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Mokra {
    public sealed partial class MokraPlayFab {
        internal void Cloud(string function, JObject args, Action<JObject,string> done) {
            if (!isActiveAndEnabled || !IsReady || string.IsNullOrEmpty(ticket)) { done(null, "Sign in to PlayFab"); return; }
            StartCoroutine(ServiceRequest("ExecuteCloudScript", new JObject {
                ["FunctionName"] = function, ["FunctionParameter"] = args, ["RevisionSelection"] = "Live",
                ["GeneratePlayStreamEvent"] = false
            }, (data, error) => {
                if (data == null) { done(null, error); return; }
                if (data["Error"] is JObject || !(data["FunctionResult"] is JObject body)) { done(null, "CloudScript revision unavailable"); return; }
                if ((bool?)body["ok"] != true) { done(null, (string)body["error"] ?? "Cloud request denied"); return; }
                done(body["data"] as JObject ?? new JObject(), null);
            }));
        }

        internal void PhotonToken(string app, Action<string,string> done) {
            if (!isActiveAndEnabled || !IsReady || string.IsNullOrEmpty(ticket)) { done(null, "Sign in to PlayFab"); return; }
            StartCoroutine(ServiceRequest("GetPhotonAuthenticationToken", new JObject { ["PhotonApplicationId"] = app }, (data, error) => {
                string token = (string)data?["PhotonCustomAuthenticationToken"];
                done(string.IsNullOrEmpty(token) ? null : token, error ?? (string.IsNullOrEmpty(token) ? "Photon authentication is unavailable" : null));
            }));
        }

        IEnumerator ServiceRequest(string operation, JObject args, Action<JObject,string> done) {
            string session = ticket;
            Reply reply = null;
            yield return Request(operation, args, true, response => reply = response);
            if (session != ticket) { done(null, "Account session changed"); yield break; }
            if (!reply.Ok) { done(null, reply.Label); yield break; }
            done(reply.Data, null);
        }
    }
}
