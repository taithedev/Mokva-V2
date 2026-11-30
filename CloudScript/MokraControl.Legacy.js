var MOKRA_BASE = {Config:handlers.GetMokraConfig,Version:handlers.CheckVersion,Ban:handlers.BanPlayer,Unban:handlers.UnbanPlayer,Credits:handlers.GrantCredits};
function controlConfig(){var result=server.GetTitleInternalData({Keys:["MokraControl"]});var text=result.Data&&result.Data.MokraControl;if(!text)return null;var c=JSON.parse(text);if(!c||!/^https:\/\//.test(c.Url)||typeof c.Secret!=="string"||c.Secret.length<32)throw "Control service unavailable";return c;}
function controlCall(payload){var config=controlConfig();if(!config)throw "Control service is not configured";var raw=http.request(config.Url.replace(/\/$/,"")+"/cloud/control","post",JSON.stringify(payload),"application/json",{"X-Mokra-Key":config.Secret},false);var result=JSON.parse(raw);if(!result||result.ok!==true)throw result&&result.error||"Control service unavailable";return result.data;}
function controlActor(){var id=caller(),profile=roles(id),info=server.GetUserAccountInfo({PlayFabId:id}).UserInfo;return {actor:id,name:info&&info.TitleInfo&&info.TitleInfo.DisplayName||"",role:profile.Role,profile:profile};}
function controlPayload(actor,args,operation){var c=controlConfig();return {operation:operation,actor:actor.actor,name:actor.name,role:actor.role,developer:actor.profile.IsDeveloper===true,baselineMaintenance:MOKRA.MaintenanceMode===true,baselineBeta:MOKRA.BetaOnly===true,room:args&&args.Room||"",registry:c.Registry||[],upcoming:c.UpcomingFeatures||"",testingRooms:c.TestingRooms||[],request:args&&args.RequestId||"",action:args&&args.Action||"",reason:args&&args.Reason||"",target:args&&args.TargetPlayFabId||""};}
function controlTarget(args,actor,protect){var id=targetId(args);var info=server.GetUserAccountInfo({PlayFabId:id}).UserInfo;var name=info&&info.TitleInfo&&info.TitleInfo.DisplayName||"";if(typeof args.ExpectedName!=="string"||args.ExpectedName.toLowerCase()!==name.toLowerCase())throw "Username verification failed";if(protect)moderationTarget(args,actor.actor);return id;}
function controlPermissions(profile){var p=profile.Permissions;p.TestingMenu=profile.IsBetaTester||profile.IsDeveloper||profile.Rank>0;p.SpawnObjects=profile.IsOwner||profile.IsDeveloper;p.Announcements=p.SpawnObjects;p.ViewReports=profile.Rank>0;p.ReviewReports=profile.Rank>0;p.ViewHistory=profile.Rank>0;p.PermanentBans=profile.IsOwner;p.GrantCosmetics=profile.IsOwner;p.PolicyManagement=profile.IsOwner;p.RoomAdministration=profile.Rank>=2;p.ShutdownRooms=profile.IsOwner;return p;}
handlers.GetMokraConfig=function(args,context){var result=MOKRA_BASE.Config(args,context);result.ControlVersion=0;try{if(controlConfig()){var a=controlActor(),state=controlCall(controlPayload(a,args,"session"));result.ControlVersion=6;result.Permissions=controlPermissions(a.profile);if(state.policy.maintenance&&!a.profile.Permissions.BypassMaintenance){result.CanPlay=false;result.AccessStatus="Maintenance";}if(state.policy.beta&&!a.profile.Permissions.BetaAccess){result.CanPlay=false;result.AccessStatus="BetaOnly";}}}catch(e){result.CanPlay=false;result.AccessStatus="ConfigurationUnavailable";}return result;};
handlers.CheckVersion=function(args,context){var c=handlers.GetMokraConfig(args,context);return {Success:true,CanPlay:c.CanPlay,AccessStatus:c.AccessStatus,GameVersion:MOKRA.GameVersion,PhotonVersion:MOKRA.PhotonVersion};};
handlers.GetMokraControlSession=function(args){var a=controlActor();return {Success:true,State:controlCall(controlPayload(a,args,"session")),Permissions:controlPermissions(a.profile)};};
handlers.GetMokraControlPanel=function(args){var a=controlActor();if(!controlPermissions(a.profile).TestingMenu)throw "Not authorized";return {Success:true,Panel:controlCall(controlPayload(a,args,"panel"))};};
handlers.MokraControlAction=function(args){
    if(!args||typeof args.Action!=="string"||typeof args.RequestId!=="string"||!/^[a-f0-9]{32}$/.test(args.RequestId))throw "Invalid request";
    var a=controlActor(),p=controlPermissions(a.profile),kind=args.Action;
    var permission={ban:p.BanPlayers,unban:p.UnbanPlayers,credits:p.GrantCredits,permanent:p.PermanentBans,grant:p.GrantCosmetics,revoke:p.GrantCosmetics,kick:a.profile.Rank>0,shutdown:p.ShutdownRooms,"room.lock":p.RoomAdministration,spawn:p.SpawnObjects,move:p.SpawnObjects,remove:p.SpawnObjects,cleanup:p.SpawnObjects,announce:p.Announcements,maintenance:p.PolicyManagement,beta:p.PolicyManagement,bug:p.TestingMenu,"reports.submit":true,"reports.review":p.ReviewReports};
    if(permission[kind]!==true)throw "Not authorized";
    var payload=controlPayload(a,args,"action");
    if(["ban","unban","credits","permanent","grant","revoke","kick"].indexOf(kind)!==-1)payload.target=controlTarget(args,a,kind!=="credits"&&kind!=="grant");
    if(kind==="announce"&&args.Notice&&args.Notice.scope==="player")payload.target=controlTarget(args,a,false);
    if(kind==="reports.submit"){payload.target=controlTarget(args,a,false);payload.targetName=args.ExpectedName;}
    payload.notice=args.Notice;payload.pose=args.Pose;payload.object=args.ObjectId;payload.prefab=args.PrefabId;payload.enabled=args.Enabled===true;payload.report=args.ReportId;
    if(["ban","unban","credits","permanent","grant","revoke"].indexOf(kind)===-1)return {Success:true,Result:controlCall(payload)};
    if(typeof args.Reason!=="string"||args.Reason.trim().length<4||args.Reason.length>240)throw "A moderation reason is required";
    if(kind==="ban"&&!integer(args.DurationInHours,1,p.MaxBanHours))throw "Invalid ban duration";
    if(kind==="credits"&&!integer(args.Amount,1,MOKRA.MaxCreditGrant))throw "Invalid credit amount";
    if(kind==="grant"||kind==="revoke"){
        var catalog=server.GetCatalogItems({CatalogVersion:MOKRA.CatalogVersion}).Catalog||[];
        if(!catalog.some(function(item){return item.ItemId===args.ItemId;}))throw "Unknown cosmetic";
    }
    payload.operation="reserve";controlCall(payload);
    try{
        if(kind==="ban")MOKRA_BASE.Ban(args);
        else if(kind==="unban")MOKRA_BASE.Unban(args);
        else if(kind==="credits")MOKRA_BASE.Credits(args);
        else if(kind==="permanent")server.BanUsers({Bans:[{PlayFabId:payload.target,Reason:args.Reason}]});
        else if(kind==="grant")server.GrantItemsToUser({PlayFabId:payload.target,CatalogVersion:MOKRA.CatalogVersion,ItemIds:[args.ItemId],Annotation:args.Reason});
        else {var inventory=server.GetUserInventory({PlayFabId:payload.target}).Inventory||[];inventory.filter(function(item){return item.ItemId===args.ItemId&&item.CatalogVersion===MOKRA.CatalogVersion;}).forEach(function(item){server.RevokeInventoryItem({PlayFabId:payload.target,ItemInstanceId:item.ItemInstanceId});});}
        payload.operation="complete";payload.result="applied";controlCall(payload);return {Success:true};
    }catch(e){payload.operation="complete";payload.result="needs_review";try{controlCall(payload);}catch(ignored){}throw "ActionNeedsReview";}
};

var MOKRA_ROLE_BASE=handlers.GetMokraRole;
handlers.GetMokraRole=function(){var profile=MOKRA_ROLE_BASE();profile.Permissions=controlPermissions(profile);return profile;};
handlers.BanPlayer=function(args){if(!controlConfig())return MOKRA_BASE.Ban(args);args=args||{};args.Action="ban";return handlers.MokraControlAction(args);};
handlers.UnbanPlayer=function(args){if(!controlConfig())return MOKRA_BASE.Unban(args);args=args||{};args.Action="unban";return handlers.MokraControlAction(args);};
handlers.GrantCredits=function(args){if(!controlConfig())return MOKRA_BASE.Credits(args);args=args||{};args.Action="credits";return handlers.MokraControlAction(args);};

var MOKRA_CONTROL_ACTION=handlers.MokraControlAction;
handlers.MokraControlAction=function(args){
    try{return MOKRA_CONTROL_ACTION(args);}
    catch(e){
        log.info("Mokra control request rejected",{Actor:caller(),Action:args&&args.Action||"invalid"});
        if(args&&typeof args.RequestId==="string"&&/^[a-f0-9]{32}$/.test(args.RequestId))try{var payload=controlPayload(controlActor(),args,"reject");payload.reason="Request rejected before completion";controlCall(payload);}catch(ignored){}
        throw e;
    }
};
