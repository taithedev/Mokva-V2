var MOKRA_BASE = {Config:handlers.GetMokraConfig,Version:handlers.CheckVersion,Ban:handlers.BanPlayer,Unban:handlers.UnbanPlayer,Credits:handlers.GrantCredits};
function controlConfig(){var result=server.GetTitleInternalData({Keys:["MokraControl"]});var text=result.Data&&result.Data.MokraControl;if(!text)return null;var c=JSON.parse(text);if(!c||!/^https:\/\//.test(c.Url)||typeof c.Secret!=="string"||c.Secret.length<32)throw "Control service unavailable";return c;}
function controlCall(payload){var config=controlConfig();if(!config)throw "Control service is not configured";var raw=http.request(config.Url.replace(/\/$/,"")+"/cloud/control","post",JSON.stringify(payload),"application/json",{"X-Mokra-Key":config.Secret},false);var result=JSON.parse(raw);if(!result||result.ok!==true)throw result&&result.error||"Control service unavailable";return result.data;}
function controlActor(){var id=caller(),profile=roles(id),info=server.GetUserAccountInfo({PlayFabId:id}).UserInfo;return {actor:id,name:info&&info.TitleInfo&&info.TitleInfo.DisplayName||"",role:profile.Role,profile:profile};}
function controlPayload(actor,args,operation){var c=controlConfig();return {operation:operation,actor:actor.actor,name:actor.name,role:actor.role,developer:actor.profile.IsDeveloper===true,baselineMaintenance:MOKRA.MaintenanceMode===true,baselineBeta:MOKRA.BetaOnly===true,room:args&&args.Room||"",registry:(c.PrefabDefinitions||[]).filter(function(d){return (c.Registry||[]).indexOf(d.id)!==-1&&integer(d.triangles,1,15000);}).map(function(d){return d.id;}),upcoming:c.UpcomingFeatures||"",testingRooms:c.TestingRooms||[],request:args&&args.RequestId||"",action:args&&args.Action||"",reason:args&&args.Reason||"",target:args&&args.TargetPlayFabId||""};}
function controlTarget(args,actor,protect){var id=targetId(args);var info=server.GetUserAccountInfo({PlayFabId:id}).UserInfo;var name=info&&info.TitleInfo&&info.TitleInfo.DisplayName||"";if(typeof args.ExpectedName!=="string"||args.ExpectedName.toLowerCase()!==name.toLowerCase())throw "Username verification failed";if(protect)moderationTarget(args,actor.actor);return id;}
function controlPermissions(profile){
    var p=profile.Permissions,r=profile.Rank;
    p.TestingMenu=r>=1;p.TestCosmetics=r>=1;p.SpawnObjects=r>=4;p.Announcements=r>=3;p.GlobalAnnouncements=r>=4;p.ViewReports=r>=2;p.ReviewReports=r>=3;p.ViewHistory=r>=3;p.PlayerInspect=r>=2;p.WarnPlayers=r>=2;p.Spectate=r>=2;p.TeleportSelf=r>=2;p.TestingPowers=r>=3;p.RoomCleanup=r>=3;p.PermanentBans=r>=5;p.GrantCosmetics=r>=5;p.PolicyManagement=r>=5;p.RoomAdministration=r>=3;p.ShutdownRooms=r>=5;p.AdvancedConfiguration=r>=5;p.RevokeCredits=r>=5&&MOKRA.EnableCreditGrants;return p;
}

handlers.GetMokraConfig=function(args,context){var result=MOKRA_BASE.Config(args,context);result.ControlVersion=0;try{if(controlConfig()){var a=controlActor(),state=controlCall(controlPayload(a,args,"session"));result.ControlVersion=7;result.Permissions=controlPermissions(a.profile);if(state.policy.maintenance&&!a.profile.Permissions.BypassMaintenance){result.CanPlay=false;result.AccessStatus="Maintenance";}if(state.policy.beta&&!a.profile.Permissions.BetaAccess){result.CanPlay=false;result.AccessStatus="BetaOnly";}}}catch(e){result.CanPlay=false;result.AccessStatus="ConfigurationUnavailable";}return result;};
handlers.CheckVersion=function(args,context){var c=handlers.GetMokraConfig(args,context);return {Success:true,CanPlay:c.CanPlay,AccessStatus:c.AccessStatus,GameVersion:MOKRA.GameVersion,PhotonVersion:MOKRA.PhotonVersion};};
handlers.GetMokraControlSession=function(args){var a=controlActor();return {Success:true,State:controlCall(controlPayload(a,args,"session")),Permissions:controlPermissions(a.profile)};};
handlers.GetMokraControlPanel=function(args){var a=controlActor();if(!controlPermissions(a.profile).TestingMenu)throw "Not authorized";return {Success:true,Panel:controlCall(controlPayload(a,args,"panel"))};};
handlers.MokraControlAction=function(args){
    if(!args||typeof args.Action!=="string"||typeof args.RequestId!=="string"||!/^[a-f0-9]{32}$/.test(args.RequestId))throw "Invalid request";
    var a=controlActor(),p=controlPermissions(a.profile),kind=args.Action;
    var permission={ban:p.BanPlayers,unban:p.UnbanPlayers,credits:p.GrantCredits,permanent:p.PermanentBans,grant:p.GrantCosmetics,revoke:p.GrantCosmetics,kick:a.profile.Rank>=2,shutdown:p.ShutdownRooms,"room.lock":p.RoomAdministration,spawn:p.SpawnObjects,move:p.SpawnObjects,remove:p.SpawnObjects,cleanup:p.RoomCleanup,announce:p.Announcements,maintenance:p.PolicyManagement,beta:p.PolicyManagement,bug:p.TestingMenu,"reports.submit":true,"reports.review":p.ReviewReports,warn:p.WarnPlayers,feedback:p.TestingMenu,"test.grant":p.TestingPowers,"teleport.request":p.TeleportSelf,"teleport.reply":true,"party.invite":true,"party.accept":true,"party.decline":true,"party.leave":true,"party.room":true,"credits.revoke":p.RevokeCredits,config:p.AdvancedConfiguration,duplicate:p.SpawnObjects,scale:p.SpawnObjects,platform:p.TestingPowers,punch:p.TestingPowers,"test.teleport":p.TestingPowers};
    if(permission[kind]!==true)throw "Not authorized";
    var payload=controlPayload(a,args,"action");
    if(["ban","unban","credits","permanent","grant","revoke","kick","warn","teleport.request","party.invite","credits.revoke","punch"].indexOf(kind)!==-1)payload.target=controlTarget(args,a,kind!=="credits"&&kind!=="grant"&&kind!=="party.invite"&&kind!=="teleport.request"&&kind!=="punch");
    if(kind==="announce"&&args.Notice&&args.Notice.scope==="player")payload.target=controlTarget(args,a,false);
    if(kind==="reports.submit"){payload.target=controlTarget(args,a,false);payload.targetName=args.ExpectedName;}
    if(kind==="announce"&&(!args.Notice||args.Notice.scope==="global"&&!p.GlobalAnnouncements))throw "Not authorized";
    payload.quantity=args.Quantity;payload.scale=args.Scale;payload.invite=args.InviteId;payload.accepted=args.Accepted===true;payload.code=args.RoomCode;payload.mode=args.Mode;payload.speed=args.Speed;payload.flight=args.Flight===true;payload.punchConsent=args.PunchConsent===true;payload.consent=args.ConsentId;payload.revision=7;var definitions=controlConfig().PrefabDefinitions||[];payload.definition=definitions.filter(function(d){return kind==="platform"?d.testingOnly===true:d.id===args.PrefabId;})[0]||null;if(kind==="platform"&&payload.definition)payload.prefab=payload.definition.id;
    payload.notice=args.Notice;payload.pose=args.Pose;payload.object=args.ObjectId;payload.prefab=kind==="platform"&&payload.definition?payload.definition.id:args.PrefabId;payload.enabled=args.Enabled===true;payload.report=args.ReportId;
    if(["ban","unban","credits","credits.revoke","permanent","grant","revoke","config"].indexOf(kind)===-1)return {Success:true,Result:controlCall(payload)};
    if(typeof args.Reason!=="string"||args.Reason.trim().length<4||args.Reason.length>240)throw "A moderation reason is required";
    if(kind==="ban"&&!integer(args.DurationInHours,1,p.MaxBanHours))throw "Invalid ban duration";
    if((kind==="credits"||kind==="credits.revoke")&&!integer(args.Amount,1,MOKRA.MaxCreditGrant))throw "Invalid credit amount";
    if(kind==="grant"||kind==="revoke"){
        var catalog=server.GetCatalogItems({CatalogVersion:MOKRA.CatalogVersion}).Catalog||[];
        if(!catalog.some(function(item){return item.ItemId===args.ItemId;}))throw "Unknown cosmetic";
    }
    if(kind==="config"&&(args.Setting!=="MOTD"||typeof args.Value!=="string"||args.Value.trim().length<1||args.Value.length>400))throw "Invalid configuration";
    payload.operation="reserve";controlCall(payload);
    try{
        if(kind==="ban")MOKRA_BASE.Ban(args);
        else if(kind==="unban")MOKRA_BASE.Unban(args);
        else if(kind==="credits")MOKRA_BASE.Credits(args);
        else if(kind==="credits.revoke"){var balance=server.GetUserInventory({PlayFabId:payload.target}).VirtualCurrency||{};if((balance[MOKRA.CreditsCurrency]||0)<args.Amount)throw "Insufficient credits";server.SubtractUserVirtualCurrency({PlayFabId:payload.target,VirtualCurrency:MOKRA.CreditsCurrency,Amount:args.Amount});}
        else if(kind==="config")server.SetTitleData({Key:MOKRA.MotdKey,Value:args.Value});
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

var MOKRA_CONFIG_7=handlers.GetMokraConfig;
handlers.GetMokraConfig=function(args,context){var result=MOKRA_CONFIG_7(args,context);result.ColorMax=9;result.ColorVersion=2;result.StaffHierarchy=2;return result;};
function rgb9(value){return value&&integer(value.R,0,9)&&integer(value.G,0,9)&&integer(value.B,0,9);}
function saveColor9(id,color){server.UpdateUserReadOnlyData({PlayFabId:id,Data:{MokraPlayerColor:JSON.stringify({R:color.R,G:color.G,B:color.B,ColorVersion:2}),MokraPlayerColorVersion:"2"},Permission:"Private"});}
handlers.GetPlayerColor=function(){
    var id=caller(),data=server.GetUserReadOnlyData({PlayFabId:id,Keys:["MokraPlayerColor","MokraPlayerColorVersion","MokraPlayerColorV1Backup"]}).Data||{},stored=data.MokraPlayerColor&&data.MokraPlayerColor.Value,color=MOKRA.DefaultColor,migrated=false;
    if(stored){var parsed;try{parsed=JSON.parse(stored);}catch(e){throw "Stored color requires support review";}
        var v2=parsed.ColorVersion===2;
        if(v2){if(!rgb9(parsed))throw "Stored color is invalid";color={R:parsed.R,G:parsed.G,B:parsed.B};}
        else{if(!integer(parsed.R,0,15)||!integer(parsed.G,0,15)||!integer(parsed.B,0,15))throw "Stored color requires support review";
            color={R:Math.round(parsed.R*9/15),G:Math.round(parsed.G*9/15),B:Math.round(parsed.B*9/15)};
            var backup={};if(!data.MokraPlayerColorV1Backup)backup.MokraPlayerColorV1Backup=stored;
            if(Object.keys(backup).length)server.UpdateUserReadOnlyData({PlayFabId:id,Data:backup,Permission:"Private"});saveColor9(id,color);migrated=true;
        }
    }
    return {Success:true,Color:color,ColorMax:9,ColorVersion:2,Migrated:migrated};
};
handlers.SavePlayerColor=function(args){if(!MOKRA.EnablePlayerColors)throw "Player colors disabled";if(!rgb9(args))throw "Color digits must be integers from 0 to 9";var color={R:args.R,G:args.G,B:args.B};saveColor9(caller(),color);return {Success:true,Color:color,ColorMax:9,ColorVersion:2};};
handlers.ResetPlayerColor=function(){if(!MOKRA.EnablePlayerColors)throw "Player colors disabled";saveColor9(caller(),MOKRA.DefaultColor);return {Success:true,Color:MOKRA.DefaultColor,ColorMax:9,ColorVersion:2};};
