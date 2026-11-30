using System;
using System.Collections;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

namespace Mokra {
    public sealed partial class MokraPlayFab {
        #region Legacy CloudScript
        public void Cloud(string function, JObject args, Action<JObject,string> done) {
            if (!isActiveAndEnabled || !IsReady || string.IsNullOrEmpty(ticket)) { done(null,"Sign in to PlayFab"); return; }
            string session=ticket;
            PlayFabSettings.staticSettings.TitleId=activeTitle;
            var context=new PlayFabAuthenticationContext { ClientSessionTicket=session, PlayFabId=PlayFabId };
            var request=new ExecuteCloudScriptRequest {
                FunctionName=function, FunctionParameter=PrepareCloudArguments(args),
                RevisionSelection=CloudScriptRevisionOption.Live, GeneratePlayStreamEvent=false, AuthenticationContext=context
            };
            PlayFabClientAPI.ExecuteCloudScript(request,result=>{
                if(!this || !isActiveAndEnabled || session!=ticket){done(null,"Account session changed");return;}
                if(result.Error!=null){done(null,result.Error.Message??result.Error.Error??"CloudScript execution failed");return;}
                if(!TryCloudResult(result.FunctionResult,out var body,out var error)){done(null,error);return;}
                done(body,null);
            },error=>{
                if(!this || session!=ticket){done(null,"Account session changed");return;}
                if(error.Error==PlayFabErrorCode.AccountBanned){Clear();Set(AccountState.Banned,"Account banned");}
                done(null,error.Error.ToString());
            });
        }
        public static object PrepareCloudArguments(JObject args)=>PluginManager.GetPlugin<ISerializerPlugin>(PluginContract.PlayFab_Serializer).DeserializeObject((args??new JObject()).ToString(Formatting.None));
        public static bool TryCloudResult(object value,out JObject body,out string error){
            body=null;error=null;
            try {
                body=value as JObject ?? (value==null?null:JObject.Parse(JsonConvert.SerializeObject(value)));
                if(body==null || (body["Success"]?.Type!=JTokenType.Boolean || (bool)body["Success"]!=true)){error=(string)(body?["Error"]??body?["Message"])??"Invalid Legacy CloudScript response";body=null;return false;}
                return true;
            } catch(JsonException){error="Invalid Legacy CloudScript response";return false;}
        }
        #endregion
        #region Authenticated Services
        public void ResolvePlayerName(string name,Action<string,string,string> done){
            string expected=(name??"").Trim();if(expected.Length<3||expected.Length>25){done(null,null,"Enter a valid username");return;}
            StartCoroutine(ServiceRequest("GetAccountInfo",new JObject{["TitleDisplayName"]=expected},(data,error)=>{var info=data?["AccountInfo"];string actual=(string)info?["TitleInfo"]?["DisplayName"],id=(string)info?["PlayFabId"];if(error!=null||string.IsNullOrEmpty(id)||!string.Equals(expected,actual,StringComparison.OrdinalIgnoreCase)){done(null,null,"That username could not be verified");return;}done(id,actual,null);}));
        }
        internal void PhotonToken(string app,Action<string,string> done){
            if(!isActiveAndEnabled||!IsReady||string.IsNullOrEmpty(ticket)){done(null,"Sign in to PlayFab");return;}
            StartCoroutine(ServiceRequest("GetPhotonAuthenticationToken",new JObject{["PhotonApplicationId"]=app},(data,error)=>{
                string token=(string)data?["PhotonCustomAuthenticationToken"];
                done(token,error??(string.IsNullOrEmpty(token)?"Photon token unavailable":null));
            }));
        }
        internal void ReadPreferences(Action<JObject,string> done)=>StartCoroutine(ServiceRequest("GetUserData",new JObject{["Keys"]=new JArray("MokraOutfit")},done));
        internal void SavePreferences(string[] ids,Action<JObject,string> done)=>StartCoroutine(ServiceRequest("UpdateUserData",new JObject{["Data"]=new JObject{["MokraOutfit"]=JsonConvert.SerializeObject(ids)},["Permission"]="Public"},done));
        IEnumerator ServiceRequest(string operation,JObject args,Action<JObject,string> done){
            if(!IsReady){done(null,"Sign in to PlayFab");yield break;}
            string session=ticket; Reply reply=null;
            yield return Request(operation,args,true,response=>reply=response);
            if(session!=ticket){done(null,"Account session changed");yield break;}
            if(Banned(reply)){done(null,"Account banned");yield break;}
            done(reply.Ok?reply.Data:null,reply.Ok?null:reply.Label);
        }
        #endregion
    }
}
