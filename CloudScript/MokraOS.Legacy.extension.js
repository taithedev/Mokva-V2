var MOKRA_OS={Currency:"CR",DailyCredits:0};
function mokraOSCall(payload){var data=server.GetTitleInternalData({Keys:["MokraControl"]}).Data||{};if(!data.MokraControl)throw "Online applications unavailable";var config=JSON.parse(data.MokraControl);if(!/^https:\/\//.test(config.Url)||typeof config.Secret!=="string"||config.Secret.length<32)throw "Online applications unavailable";var result=JSON.parse(http.request(config.Url.replace(/\/$/,"")+"/cloud/os","post",JSON.stringify(payload),"application/json",{"X-Mokra-Key":config.Secret},false));if(!result||result.ok!==true)throw result&&result.error||"Online applications unavailable";return result.data;}
function mokraOSActor(){if(typeof currentPlayerId!=="string"||!/^[A-F0-9]{1,32}$/.test(currentPlayerId))throw "Sign in required";return currentPlayerId;}
handlers.GetMokraOSApplications=function(){return {Success:true,Version:1,DailyEnabled:MOKRA_OS.DailyCredits>0,State:mokraOSCall({actor:mokraOSActor(),operation:"session"})};};
handlers.MokraOSApplicationAction=function(args){
 var actor=mokraOSActor();if(!args||!/^[a-f0-9]{32}$/.test(args.RequestId))throw "Invalid request";
 var payload={actor:actor,request:args.RequestId,operation:args.Action};
 if(args.Action==="daily"){
  payload.operation="daily.reserve";payload.amount=MOKRA_OS.DailyCredits;mokraOSCall(payload);
  try{server.AddUserVirtualCurrency({PlayFabId:actor,VirtualCurrency:MOKRA_OS.Currency,Amount:MOKRA_OS.DailyCredits});payload.operation="daily.complete";payload.state="applied";mokraOSCall(payload);return {Success:true};}
  catch(error){payload.operation="daily.complete";payload.state="needs_review";try{mokraOSCall(payload);}catch(ignored){}throw "Reward requires review. Do not retry.";}
 }
 if(args.Action==="friend.request"||args.Action==="block"){
  if(typeof args.TargetPlayFabId!=="string"||!/^[A-F0-9]{1,32}$/.test(args.TargetPlayFabId))throw "Invalid target";var target=server.GetUserAccountInfo({PlayFabId:args.TargetPlayFabId}).UserInfo;var name=target&&target.TitleInfo&&target.TitleInfo.DisplayName;if(typeof args.ExpectedName!=="string"||!name||name.toLowerCase()!==args.ExpectedName.toLowerCase())throw "Username changed";payload.target=args.TargetPlayFabId;var info=server.GetUserAccountInfo({PlayFabId:actor}).UserInfo;payload.name=info&&info.TitleInfo&&info.TitleInfo.DisplayName||"Player";
 }else if(args.Action==="friend.reply"){payload.invite=args.InviteId;payload.accept=args.Accept===true;}
 else if(args.Action==="privacy"){payload.enabled=args.Enabled===true;}
 else throw "Unknown action";
 var result=mokraOSCall(payload);if(result.friend){try{server.AddFriend({PlayFabId:actor,FriendPlayFabId:result.friend});server.AddFriend({PlayFabId:result.friend,FriendPlayFabId:actor});}catch(error){throw "Friend acceptance needs review";}}
 return {Success:true};
};
