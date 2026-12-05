
var MOKRA = {
    GameName: "Mokra V2",
    CloudScriptVersion: 7,
    GameVersion: "2.0.0",
    PhotonVersion: "MokraFacility-2",
    PhotonRegion: "us",
    PlayFabTitleId: "177F54",
    RefreshSeconds: 60,
    CatalogVersion: "DLC",
    MotdKey: "MOTD",

    MaintenanceMode: false,
    BetaOnly: false,
    Announcement: "Welcome to Mokra V2!",

    OwnerMasterIds: [],
    AdminMasterIds: [],
    ModeratorMasterIds: [],
    BetaTesterMasterIds: [],
    DeveloperMasterIds: [],

    CreditsCurrency: "CR",
    EnableCreditGrants: false,
    MaxCreditGrant: 10000,

    AdminMaxBanHours: 720,
    ModeratorMaxBanHours: 720,
    OwnerMaxBanHours: 8760,

    EnablePlayerColors: true,
    DefaultColor: { R: 9, G: 9, B: 9 }
};

function hasId(ids, id) {
    return typeof id === "string" &&
        id.length > 0 &&
        ids.indexOf(id) !== -1;
}

function roles(id) {
    var rank=hasId(MOKRA.OwnerMasterIds,id)?5:hasId(MOKRA.DeveloperMasterIds,id)?4:hasId(MOKRA.AdminMasterIds,id)?3:hasId(MOKRA.ModeratorMasterIds,id)?2:hasId(MOKRA.BetaTesterMasterIds,id)?1:0;
    return {Role:["Player","BetaTester","Moderator","Admin","Developer","Owner"][rank],Rank:rank,IsOwner:rank>=5,IsDeveloper:rank>=4,IsAdmin:rank>=3,IsModerator:rank>=2,IsBetaTester:rank>=1,
        Permissions:{OwnerMenu:rank>=5,DeveloperMenu:rank>=4,AdminMenu:rank>=3,ModeratorMenu:rank>=2,TestingMenu:rank>=1,BetaAccess:rank>=1,BypassMaintenance:rank>=3,BanPlayers:rank>=2,UnbanPlayers:rank>=5,GrantCredits:rank>=5&&MOKRA.EnableCreditGrants,MaxBanHours:rank>=5?MOKRA.OwnerMaxBanHours:rank>=3?MOKRA.AdminMaxBanHours:rank>=2?MOKRA.ModeratorMaxBanHours:0}};
}

function caller() {
    if (typeof currentPlayerId !== "string" || !currentPlayerId)
        throw "Authentication required";

    return currentPlayerId;
}

function integer(value, min, max) {
    return typeof value === "number" &&
        isFinite(value) &&
        Math.floor(value) === value &&
        value >= min &&
        value <= max;
}

function targetId(args) {
    var id = args && args.TargetPlayFabId;

    if (typeof id !== "string" ||
        !/^[A-Za-z0-9]{1,64}$/.test(id))
        throw "Invalid target PlayFab ID";

    return id;
}

function moderationTarget(args, actor) {
    var id = targetId(args);
    var actorProfile = roles(actor);
    var targetProfile = roles(id);

    if (id === actor ||
        targetProfile.Rank >= actorProfile.Rank ||
        (targetProfile.IsDeveloper && !actorProfile.IsOwner))
        throw "Target is protected";

    return id;
}

function access(profile, args) {
    if (MOKRA.MaintenanceMode &&
        !profile.Permissions.BypassMaintenance)
        return "Maintenance";

    if (MOKRA.BetaOnly &&
        !profile.Permissions.BetaAccess)
        return "BetaOnly";

    if (!args ||
        args.GameVersion !== MOKRA.GameVersion ||
        args.PhotonVersion !== MOKRA.PhotonVersion)
        return "VersionMismatch";

    return "Allowed";
}

function getMotd() {
    var result = server.GetTitleData({
        Keys: [MOKRA.MotdKey]
    });

    var value = result &&
        result.Data &&
        result.Data[MOKRA.MotdKey];

    return typeof value === "string" && value.length
        ? value
        : MOKRA.Announcement;
}

function playerColor(id) {
    var result = server.GetUserReadOnlyData({
        PlayFabId: id,
        Keys: ["MokraPlayerColor"]
    });

    var entry = result.Data &&
        result.Data.MokraPlayerColor;

    if (entry) {
        try {
            var color = JSON.parse(entry.Value);

            if (color &&
                integer(color.R, 0, 15) &&
                integer(color.G, 0, 15) &&
                integer(color.B, 0, 15))
                return color;
        } catch (e) { }
    }

    return MOKRA.DefaultColor;
}

handlers.GetMokraConfig = function(args, context) {
    var id = caller();
    var profile = roles(id);
    var status = access(profile, args);

    return {
        Success: true,
        PlayFabId: id,

        GameName: MOKRA.GameName,
        CloudScriptVersion: MOKRA.CloudScriptVersion,
        PlayFabTitleId: MOKRA.PlayFabTitleId,
        RefreshSeconds: MOKRA.RefreshSeconds,

        GameVersion: MOKRA.GameVersion,
        PhotonVersion: MOKRA.PhotonVersion,
        PhotonRegion: MOKRA.PhotonRegion,
        CatalogVersion: MOKRA.CatalogVersion,
        MotdKey: MOKRA.MotdKey,

        MaintenanceMode: MOKRA.MaintenanceMode,
        BetaOnly: MOKRA.BetaOnly,
        Announcement: MOKRA.Announcement,
        MOTD: getMotd(),

        CanPlay: status === "Allowed",
        AccessStatus: status,

        Role: profile.Role,
        IsOwner: profile.IsOwner,
        IsAdmin: profile.IsAdmin,
        IsModerator: profile.IsModerator,
        IsDeveloper: profile.IsDeveloper,
        IsBetaTester: profile.IsBetaTester,

        Permissions: profile.Permissions,
        CreditsCurrency: MOKRA.CreditsCurrency,
        EnablePlayerColors: MOKRA.EnablePlayerColors
    };
};

handlers.GetPlayerColor = function(args, context) {
    return {
        Success: true,
        Color: playerColor(caller())
    };
};

handlers.SavePlayerColor = function(args, context) {
    var id = caller();

    if (!MOKRA.EnablePlayerColors)
        throw "Player colors disabled";

    if (!args ||
        !integer(args.R, 0, 15) ||
        !integer(args.G, 0, 15) ||
        !integer(args.B, 0, 15))
        throw "RGB values must be integers from 0 to 15";

    var color = {
        R: args.R,
        G: args.G,
        B: args.B
    };

    server.UpdateUserReadOnlyData({
        PlayFabId: id,
        Data: {
            MokraPlayerColor: JSON.stringify(color)
        },
        Permission: "Private"
    });

    return {
        Success: true,
        Color: color
    };
};

handlers.ResetPlayerColor = function(args, context) {
    var id = caller();

    if (!MOKRA.EnablePlayerColors)
        throw "Player colors disabled";

    server.UpdateUserReadOnlyData({
        PlayFabId: id,
        KeysToRemove: ["MokraPlayerColor"]
    });

    return {
        Success: true,
        Color: MOKRA.DefaultColor
    };
};

handlers.BanPlayer = function(args, context) {
    var actor = caller();
    var permission = roles(actor).Permissions;

    if (!permission.BanPlayers)
        throw "Permission denied";

    var target = moderationTarget(args, actor);

    var reason = typeof args.Reason === "string"
        ? args.Reason.replace(/^\s+|\s+$/g, "")
        : "";

    if (!reason || reason.length > 140)
        throw "Provide a reason of 1 to 140 characters";

    if (!integer(
        args.DurationInHours,
        1,
        permission.MaxBanHours))
        throw "Invalid ban duration";

    var result = server.BanUsers({
        Bans: [{
            PlayFabId: target,
            Reason: reason,
            DurationInHours: args.DurationInHours
        }]
    });

    log.info("Mokra ban", {
        Actor: actor,
        Target: target,
        Hours: args.DurationInHours
    });

    return {
        Success: true,
        Bans: result.BanData
    };
};

handlers.UnbanPlayer = function(args, context) {
    var actor = caller();

    if (!roles(actor).Permissions.UnbanPlayers)
        throw "Permission denied";

    var target = moderationTarget(args, actor);

    var bans = server.GetUserBans({
        PlayFabId: target
    }).BanData || [];

    var ids = [];

    for (var i = 0; i < bans.length; i++) {
        if (bans[i].Active && bans[i].BanId)
            ids.push(bans[i].BanId);
    }

    if (ids.length > 0) {
        server.RevokeBans({
            BanIds: ids
        });
    }

    log.info("Mokra unban", {
        Actor: actor,
        Target: target,
        Revoked: ids.length
    });

    return {
        Success: true,
        Revoked: ids.length
    };
};

handlers.GetCredits = function(args, context) {
    var inventory = server.GetUserInventory({
        PlayFabId: caller()
    });

    var balances = inventory.VirtualCurrency || {};

    return {
        Success: true,
        Currency: MOKRA.CreditsCurrency,
        Balance: balances[MOKRA.CreditsCurrency] || 0
    };
};

handlers.GrantCredits = function(args, context) {
    var actor = caller();

    if (!roles(actor).Permissions.GrantCredits)
        throw "Permission denied or credit grants disabled";

    var target = targetId(args);

    if (!integer(args.Amount, 1, MOKRA.MaxCreditGrant))
        throw "Invalid credit amount";

    var result = server.AddUserVirtualCurrency({
        PlayFabId: target,
        VirtualCurrency: MOKRA.CreditsCurrency,
        Amount: args.Amount
    });

    log.info("Mokra credits granted", {
        Actor: actor,
        Target: target,
        Amount: args.Amount
    });

    return {
        Success: true,
        Currency: MOKRA.CreditsCurrency,
        Balance: result.Balance
    };
};

handlers.GetMokraRole = function(args, context) {
    var id = caller();
    var profile = roles(id);

    profile.Success = true;
    profile.PlayFabId = id;

    return profile;
};

handlers.GetMOTD = function(args, context) {
    caller();

    return {
        Success: true,
        MOTD: getMotd()
    };
};

handlers.CheckVersion = function(args, context) {
    var status = access(roles(caller()), args);

    return {
        Success: true,
        CanPlay: status === "Allowed",
        AccessStatus: status,
        GameVersion: MOKRA.GameVersion,
        PhotonVersion: MOKRA.PhotonVersion
    };
};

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

// M.O.S staff report: fixed temporary ban, server role and rank checks, no gateway.
handlers.MokraStaffReport = function(args) {
 args=args||{};var actor=caller();if(roles(actor).Rank<2)throw 'Permission denied';
 var target=moderationTarget(args,actor);
 if(typeof args.Reason!=='string'||!args.Reason.trim()||args.Reason.trim().length>140)throw 'A report reason is required';
 return MOKRA_BASE.Ban({TargetPlayFabId:target,Reason:'Staff report: '+args.Reason.trim().slice(0,125),DurationInHours:168});
};

// Read-only board data. Levels are server statistics, never Photon properties.
handlers.GetMOSBoard=function(args){
 var actor=caller();args=args||{};var offset=integer(args.Offset,0,10000)?args.Offset:0;var source=[];
 if(args.Page==='Friends'){source=(server.GetFriendsList({PlayFabId:actor}).Friends||[]).map(function(f){return {id:f.FriendPlayFabId,name:f.TitleDisplayName};});}
 else if(args.Page==='Lobby'){
  if(!Array.isArray(args.Players)||args.Players.length>10)throw 'Invalid lobby roster';
  args.Players.forEach(function(id){if(typeof id!=='string'||!/^[A-Za-z0-9]{1,64}$/.test(id))throw 'Invalid player ID';if(!source.some(function(p){return p.id===id;}))source.push({id:id});});
 }else throw 'Invalid board page';
 return {Success:true,Total:source.length,Players:source.slice(offset,offset+5).map(function(p){
  var info=p.name?null:server.GetUserAccountInfo({PlayFabId:p.id}).UserInfo;
  var stats=server.GetPlayerStatistics({PlayFabId:p.id,StatisticNames:['Level']}).Statistics||[];
  var level=stats.filter(function(s){return s.StatisticName==='Level';})[0];
  var color=playerColor(p.id);var raw=server.GetUserReadOnlyData({PlayFabId:p.id,Keys:['MokraPlayerColorVersion']});
  var version=raw.Data&&raw.Data.MokraPlayerColorVersion;var factor=version&&version.Value==='2'?1:0.6;
  function digit(v){return Math.max(0,Math.min(9,Math.round(v*factor)));}
  return {Id:p.id,Name:p.name||info&&info.TitleInfo&&info.TitleInfo.DisplayName||'Player',Level:level&&integer(level.Value,1,1000000)?level.Value:1,RGB:(digit(color.R)<<8)|(digit(color.G)<<4)|digit(color.B)};
 })};
};
/* MOKRA_MONSTER_EXTENSION_V1: append after the existing Legacy game handlers. */
(function () {
    var key = "MokraMonsterCommandV1";
    function integer(value, min, max) { return typeof value === "number" && isFinite(value) && Math.floor(value) === value && value >= min && value <= max; }
    function text(value, max) { return typeof value === "string" && value.length > 0 && value.length <= max && !/[<>\x00-\x1f]/.test(value); }
    function context(args) {
        if (!args || !text(args.room, 128) || !text(args.region, 32) || !text(args.version, 128) || typeof args.session !== "string" || !/^[a-f0-9]{32}$/.test(args.session)) throw "Invalid server context";
    }
    function read(id) { var data = server.GetUserInternalData({ PlayFabId: id, Keys: [key] }).Data || {}; return data[key] ? JSON.parse(data[key].Value) : null; }
    function register(name, action) { handlers[name] = function (args) { try { caller(); return action(args || {}); } catch (error) { return { Success: false, ok: false, Error: typeof error === "string" ? error : "Server controls unavailable" }; } }; }
    register("SetMokraMonsterCommand", function (args) {
        var id = caller();
        if (roles(id).Rank < 2) throw "Permission denied";
        context(args);
        if (["configure", "vote", "start", "pause", "resume", "end"].indexOf(args.action) === -1 || typeof args.requestId !== "string" || !/^[a-f0-9]{32}$/.test(args.requestId)) throw "Invalid server command";
        var command = { staff: id, action: args.action, requestId: args.requestId, room: args.room, region: args.region, version: args.version, session: args.session, created: Date.now(), expires: Date.now() + 30000 };
        if (args.action === "configure") {
            if (!integer(args.roundSeconds, 30, 900) || !integer(args.voteSeconds, 5, 120) || !integer(args.hideSeconds, 0, 60) || !integer(args.minimumPlayers, 2, 10) || typeof args.map !== "string" || !/^[A-Za-z0-9_-]{0,48}$/.test(args.map) || typeof args.monster !== "string" || !/^[a-fA-F0-9]{0,64}$/.test(args.monster)) throw "Invalid round settings";
            command.roundSeconds = args.roundSeconds; command.voteSeconds = args.voteSeconds; command.hideSeconds = args.hideSeconds; command.minimumPlayers = args.minimumPlayers; command.map = args.map; command.monster = args.monster;
        }
        var previous = read(id); if (previous && previous.requestId === args.requestId) throw "Request already submitted";
        var data = {}; data[key] = JSON.stringify(command); server.UpdateUserInternalData({ PlayFabId: id, Data: data });
        return { Success: true, ok: true, requestId: command.requestId };
    });
    register("GetMokraMonsterCommands", function (args) {
        context(args);
        if (!Array.isArray(args.players) || args.players.length > 10 || args.players.some(function (id) { return typeof id !== "string" || !/^[A-Fa-f0-9]{1,64}$/.test(id); })) throw "Invalid server roster";
        var seen = {}, result = [];
        args.players.forEach(function (id) {
            if (seen[id] || roles(id).Rank < 2) return; seen[id] = true;
            var command = read(id);
            if (command && command.staff === id && command.room === args.room && command.region === args.region && command.version === args.version && command.session === args.session && integer(command.expires, 1, 9007199254740991) && command.expires > Date.now()) result.push(command);
        });
        result.sort(function (a, b) { return a.created - b.created; });
        return { Success: true, ok: true, commands: result };
    });
}());
