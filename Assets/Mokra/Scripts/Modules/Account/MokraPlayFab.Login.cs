using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Mokra {
    public sealed partial class MokraPlayFab {
        #region Existing Account Login
        public void SignIn(string identifier,string password){
            if(!isActiveAndEnabled||busy||string.IsNullOrWhiteSpace(identifier)||string.IsNullOrEmpty(password))return;
            StopSession();activeTitle=(titleId??"").Trim();busy=true;
            worker=StartCoroutine(SignInRoutine(identifier.Trim(),password));
        }
        IEnumerator SignInRoutine(string identifier,string password){
            Set(AccountState.Connecting,"Signing in");
            var payload=new JObject{["TitleId"]=activeTitle,["Password"]=password};
            bool email=identifier.Contains("@");payload[email?"Email":"Username"]=identifier;Reply response=null;
            yield return Request(email?"LoginWithEmailAddress":"LoginWithPlayFab",payload,false,result=>response=result);
            payload.RemoveAll();password=null;
            if(!response.Ok){busy=false;worker=null;if(!Banned(response))Set(AccountState.Failed,response.Label);yield break;}
            ticket=(string)response.Data["SessionTicket"];PlayFabId=(string)response.Data["PlayFabId"];
            if(string.IsNullOrEmpty(ticket)||string.IsNullOrEmpty(PlayFabId)){Clear();busy=false;worker=null;Set(AccountState.Failed,"Invalid sign-in response");yield break;}
            yield return RefreshAndPoll();
        }
        void StopSession(){
            if(worker!=null)StopCoroutine(worker);worker=null;busy=false;
            var rooms=GetComponent<MokraRooms>();if(rooms){if(rooms.Busy)rooms.Cancel();if(rooms.InRoom)rooms.Leave();}
            Clear();
        }
        public void SignOut(){StopSession();Set(AccountState.Offline,"Signed out");}
        #endregion
    }
}
