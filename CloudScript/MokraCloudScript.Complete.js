
/* Mokra V2 production bundle for title 183FAE (CloudScript contract 8).
 * Based on the supplied revision. Includes the current MainUPDATED moderation
 * rules and preserves the existing monster command handlers.
 */
var MOKRA = {
    GameName: "Mokra V2",
    CloudScriptVersion: 8,
    GameVersion: "2.0.0",
    PhotonVersion: "MokraFacility-2",
    PhotonRegion: "us",
    PlayFabTitleId: "183FAE",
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
    var internalRoles=server.GetTitleInternalData({Keys:["MokraStaffRoles"]}).Data||{};
    if(internalRoles.MokraStaffRoles){
        var r=JSON.parse(internalRoles.MokraStaffRoles);
        if(!r||typeof r!=="object"||Array.isArray(r))throw "Invalid staff roles";
        ["Owner","Developer","Admin","Moderator","BetaTester"].forEach(function(key){
            if(r[key]!=null&&!Array.isArray(r[key]))throw "Invalid staff role array";
        });
        id=id.toUpperCase();
        function match(key){return (r[key]||[]).some(function(v){return typeof v==="string"&&v.toUpperCase()===id;});}
        var rank=match("Owner")?5:match("Developer")?4:match("Admin")?3:match("Moderator")?2:match("BetaTester")?1:0;
        var names=["BetaTester","Moderator","Admin","Developer","Owner"],saved=[];
        names.forEach(function(key){saved.push(MOKRA[key+"MasterIds"]);MOKRA[key+"MasterIds"]=rank>=({BetaTester:1,Moderator:2,Admin:3,Developer:4,Owner:5}[key])?[id]:[];});
        // Continue through the existing permission builder without persisting changes.
        try {return mokraLegacyRoles(id);} finally {names.forEach(function(key,i){MOKRA[key+"MasterIds"]=saved[i];});}
    }
    return mokraLegacyRoles(id);
}
function mokraLegacyRoles(id) {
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

// VR upgrade compatibility: preserve production color and role contracts.
var MokraPreviousHandlers={color:handlers.GetPlayerColor,save:handlers.SavePlayerColor,role:handlers.GetMokraRole};
/*
 * MOKRA CLOUDSCRIPT 2.0 | PlayFab Classic JavaScript (ES5)
 * Preserves Unity handler names, response fields and existing data keys.
 * Publish as Live. Staff roles belong in TITLE INTERNAL DATA.
 * Names and Photon tokens continue using their existing PlayFab APIs.
 */
"use strict";
(function () {
    // ==================== 1. CONFIGURATION ====================
    var CONFIG = {
        version: "2.0.0",
        currency: "CR",
        keys: {
            roles: "MokraStaffRoles",
            color: "MokraPlayerColor",
            progress: "MokraProgressV1",
            pending: "MokraModerationPending",
            removal: "MokraLobbyRemoval"
        },
        confirmationMs: 60000,
        removalMs: 120000,
        maxProgress: 10000000,
        maxGrant: 10000,
        banHours: [1, 6, 24, 72, 168, 720, 8760],
        ranks: { Owner: 5, Developer: 4, Admin: 3, Moderator: 2 }
    };

    // ==================== 2. SHARED HELPERS ====================
    function object(value) {
        return value !== null && typeof value === "object" && !Array.isArray(value);
    }
    function integer(value, min, max) {
        return typeof value === "number" && isFinite(value) &&
            Math.floor(value) === value && value >= min && value <= max;
    }
    function text(value, max) {
        return typeof value === "string" && value.trim().length > 0 &&
            value.length <= max && !/[<>\x00-\x1f\x7f]/.test(value);
    }
    function requirePlayer() {
        if (typeof currentPlayerId !== "string" || !currentPlayerId)
            throw "Authentication required";
        return currentPlayerId;
    }
    function diagnostic(handler, error) {
        // Logging must never change the result of an operation.
        try {
            if (typeof log !== "undefined" && log.error)
                log.error("Mokra: " + handler, { error: error });
        } catch (ignored) {}
    }
    function failure(handler, error) {
        var api = error && error.apiErrorInfo && error.apiErrorInfo.apiError;
        var message = typeof error === "string" ? error :
            api && typeof api.error === "string" ? api.error : "PlayFab operation failed";
        diagnostic(handler, message);
        var result = {
            ok: false, Success: false, error: message,
            errorCode: api && integer(api.errorCode, 0, 2147483647) ? api.errorCode : 0
        };
        if (handler === "ValidateCosmetic") result.owned = false;
        if (handler === "GetMokraProfile") {
            result.playFabId = currentPlayerId || null;
            result.inventory = null;
            result.currencies = null;
        }
        return result;
    }
    function register(name, action) {
        handlers[name] = function (args) {
            try {
                requirePlayer();
                if (args == null) args = {};
                if (!object(args)) throw "InvalidParams";
                return action(args);
            } catch (error) {
                return failure(name, error);
            }
        };
    }
    function parseRecord(data, key) {
        if (!data || !data[key]) return null;
        var value = JSON.parse(data[key].Value);
        if (!object(value)) throw "Stored data needs review: " + key;
        return value;
    }
    function readInternal(id, key) {
        return parseRecord(server.GetUserInternalData({
            PlayFabId: id, Keys: [key]
        }).Data, key);
    }
    function writeInternal(id, key, value) {
        var data = {};
        data[key] = JSON.stringify(value);
        server.UpdateUserInternalData({ PlayFabId: id, Data: data });
    }
    function writePrivate(id, key, value, readOnly) {
        var data = {};
        data[key] = JSON.stringify(value);
        var request = { PlayFabId: id, Data: data, Permission: "Private" };
        if (readOnly) server.UpdateUserReadOnlyData(request);
        else server.UpdateUserData(request);
    }

    // ==================== 3. INVENTORY / CATALOG ====================
    function inventory() {
        var result = server.GetUserInventory({ PlayFabId: requirePlayer() });
        return {
            Inventory: result.Inventory || [],
            VirtualCurrency: result.VirtualCurrency || {}
        };
    }
    register("GetMokraInventory", function () {
        return { ok: true, data: inventory() };
    });
    register("GetMokraCatalog", function (args) {
        var version = args.CatalogVersion;
        if (version != null && (typeof version !== "string" ||
            version.length > 100 || /[\x00-\x1f\x7f]/.test(version)))
            throw "InvalidParams";
        var result = server.GetCatalogItems(version ? { CatalogVersion: version } : {});
        return { ok: true, data: { Catalog: result.Catalog || [] } };
    });
    register("GetMokraProfile", function () {
        var result = inventory();
        return {
            ok: true, playFabId: currentPlayerId,
            inventory: result.Inventory, currencies: result.VirtualCurrency,
            error: null, errorCode: 0
        };
    });
    register("ValidateCosmetic", function (args) {
        if (!text(args.itemId, 100) ||
            (args.catalogVersion != null && args.catalogVersion !== "" && !text(args.catalogVersion, 100)))
            throw "InvalidParams";
        var items = inventory().Inventory;
        for (var i = 0; i < items.length; i++) {
            var item = items[i];
            if (item && item.ItemId === args.itemId &&
                (!args.catalogVersion || item.CatalogVersion === args.catalogVersion) &&
                (item.RemainingUses == null || item.RemainingUses > 0) &&
                (!item.Expiration || Date.parse(item.Expiration) > Date.now()))
                return { ok: true, owned: true };
        }
        return { ok: true, owned: false };
    });
    handlers.GetMokraStatus = function () {
        return { ok: true, version: CONFIG.version, economy: "Legacy",
            serverTime: new Date().toISOString() };
    };

    // ==================== 4. PLAYER COLOR ====================
    function validRGB(value, max) {
        return object(value) && integer(value.R, 0, max) &&
            integer(value.G, 0, max) && integer(value.B, 0, max);
    }
    // Legacy color handlers retain exception behavior for existing Unity callers.
    handlers.GetPlayerColor = function () {
        var id = requirePlayer();
        var data = server.GetUserReadOnlyData({
            PlayFabId: id, Keys: [CONFIG.keys.color]
        }).Data;
        var color;
        try { color = parseRecord(data, CONFIG.keys.color); }
        catch (error) { diagnostic("GetPlayerColor", "Invalid stored color"); }
        if (color && color.Scale === 9 && validRGB(color, 9))
            return { Success: true, Color: { R: color.R, G: color.G, B: color.B } };
        if (color && typeof color.Scale === "undefined" && validRGB(color, 15))
            return { Success: true, Color: {
                R: Math.round(color.R * 9 / 15),
                G: Math.round(color.G * 9 / 15),
                B: Math.round(color.B * 9 / 15)
            } };
        return { Success: true, Color: null };
    };
    handlers.SavePlayerColor = function (args) {
        var id = requirePlayer();
        if (!validRGB(args, 9)) throw "RGB values must be integers from 0 to 9";
        var color = { R: args.R, G: args.G, B: args.B, Scale: 9 };
        writePrivate(id, CONFIG.keys.color, color, true);
        return { Success: true, Color: color };
    };

    // ==================== 5. PRIVATE PROGRESS BACKUP ====================
    // Client-reported cooperative progress: no CR, paid items or ranked stats.
    function validateProgress(value) {
        if (!object(value) || value.version !== 1) throw "Invalid progress version";
        var result = { version: 1 };
        var keys = ["xp", "credits", "roundsWon", "dailyScrap", "dailyWins"];
        for (var i = 0; i < keys.length; i++) {
            var key = keys[i];
            if (!integer(value[key], 0, CONFIG.maxProgress))
                throw "Invalid progress: " + key;
            result[key] = value[key];
        }
        if (typeof value.day !== "string") throw "Invalid progress day";
        if (value.day !== "") {
            if (!/^\d{4}-\d{2}-\d{2}$/.test(value.day)) throw "Invalid progress day";
            var date = new Date(value.day + "T00:00:00.000Z");
            if (!isFinite(date.getTime()) || date.toISOString().slice(0, 10) !== value.day)
                throw "Invalid progress day";
        }
        if (typeof value.scrapClaimed !== "boolean" || typeof value.winsClaimed !== "boolean")
            throw "Invalid quest flags";
        result.day = value.day;
        result.scrapClaimed = value.scrapClaimed;
        result.winsClaimed = value.winsClaimed;
        return result;
    }
    register("GetMokraProgress", function () {
        var data = server.GetUserData({
            PlayFabId: currentPlayerId, Keys: [CONFIG.keys.progress]
        }).Data;
        var save = parseRecord(data, CONFIG.keys.progress);
        return { ok: true, save: save ? validateProgress(save) : null };
    });
    register("SaveMokraProgress", function (args) {
        writePrivate(currentPlayerId, CONFIG.keys.progress, validateProgress(args.save), false);
        return { ok: true };
    });

    // ==================== 6. SERVER-OWNED STAFF ROLES ====================
    function roles() {
        var data = server.GetTitleInternalData({ Keys: [CONFIG.keys.roles] }).Data || {};
        if (!data[CONFIG.keys.roles]) return {};
        var config = JSON.parse(data[CONFIG.keys.roles]);
        if (!object(config)) throw "Staff configuration needs review";
        for (var role in CONFIG.ranks) {
            if (Object.prototype.hasOwnProperty.call(CONFIG.ranks, role) &&
                config[role] != null && (!Array.isArray(config[role]) ||
                config[role].some(function (id) { return typeof id !== "string" || !/^[A-Fa-f0-9]{1,64}$/.test(id); })))
                throw "Staff configuration needs review";
        }
        return config;
    }
    function rankFor(config, id) {
        var rank = 0;
        for (var role in CONFIG.ranks) {
            if (Object.prototype.hasOwnProperty.call(CONFIG.ranks, role) &&
                Array.isArray(config[role]) && config[role].some(function (member) {
                    return member.toUpperCase() === id.toUpperCase();
                }))
                rank = Math.max(rank, CONFIG.ranks[role]);
        }
        return rank;
    }
    function permissions(rank) {
        var maxHours = rank === 5 ? 8760 : rank === 4 ? 720 : rank === 3 ? 168 : rank === 2 ? 24 : 0;
        return {
            authorized: rank >= 2, canGrant: rank === 5,
            maxGrant: rank === 5 ? CONFIG.maxGrant : 0,
            durations: CONFIG.banHours.filter(function (hours) { return hours <= maxHours; })
                .concat(rank === 5 ? [0] : [])
        };
    }
    register("GetMokraRole", function () {
        var rank = rankFor(roles(), currentPlayerId);
        return { ok: true, Success: true,
            Role: rank === 5 ? "Owner" : rank === 4 ? "Developer" : rank === 3 ? "Admin" : rank === 2 ? "Moderator" : "Player",
            Rank: rank, Permissions: {
                StaffMenu: rank >= 2, KickPlayers: rank >= 2, BanPlayers: rank >= 2,
                GrantCredits: rank === 5, PermanentBan: rank === 5,
                MaxBanHours: rank === 5 ? 8760 : rank === 4 ? 720 : rank === 3 ? 168 : rank === 2 ? 24 : 0
            }
        };
    });
    register("GetMokraStaffSnapshot", function () {
        var result = permissions(rankFor(roles(), currentPlayerId));
        result.ok = true;
        result.status = result.authorized ? "Select a player in your current lobby." : "Staff access unavailable";
        return result;
    });

    // ==================== 7. MODERATION / CONFIRMATION ====================
    function validateModeration(args) {
        var config = roles(); // One role read for both caller and target.
        var rank = rankFor(config, currentPlayerId), allowed = permissions(rank);
        if (!allowed.authorized) throw "Permission denied";
        if (["kick", "ban", "credits"].indexOf(args.action) === -1) throw "Invalid action";
        if (typeof args.target !== "string" || !/^[A-Fa-f0-9]{1,64}$/.test(args.target))
            throw "Invalid player ID";
        // Normalize target comparisons to prevent case-based hierarchy bypasses.
        args.target = args.target.toUpperCase();
        if (args.target === currentPlayerId.toUpperCase() && args.action !== "credits")
            throw "Cannot moderate yourself";
        var targetRank = rankFor(config, args.target);
        if (args.target !== currentPlayerId.toUpperCase() && targetRank >= rank)
            throw "Target protected by role hierarchy";
        if (!text(args.reason, 512) || args.reason.trim().length > 140)
            throw "Provide a reason of 1-140 characters";
        if (!text(args.room, 128) || !text(args.version, 128) || !text(args.region, 32) ||
            typeof args.targetSession !== "string" || !/^[a-f0-9]{32}$/.test(args.targetSession) ||
            !integer(args.targetActor, 1, 2147483647)) throw "Invalid lobby context";
        if (args.action === "ban" && allowed.durations.indexOf(args.hours) === -1)
            throw "Ban duration not authorized";
        if (args.action === "credits" && (!allowed.canGrant || !integer(args.amount, 1, allowed.maxGrant)))
            throw "Credits grant not authorized";
    }
    register("PrepareMokraModeration", function (args) {
        validateModeration(args);
        if (typeof args.requestId !== "string" || !/^[a-f0-9]{32}$/.test(args.requestId))
            throw "Invalid request ID";
        var previous = readInternal(currentPlayerId, CONFIG.keys.pending);
        if (previous && (previous.state === "executing" || previous.state === "needs_review"))
            throw "Previous action needs review in PlayFab before another action";
        if (previous && previous.id === args.requestId) throw "Request ID already used";
        var pending = {
            id: args.requestId, action: args.action, target: args.target, reason: args.reason.trim(),
            hours: args.action === "ban" ? args.hours : 0,
            amount: args.action === "credits" ? args.amount : 0,
            room: args.room, version: args.version, region: args.region,
            targetActor: args.targetActor, targetSession: args.targetSession,
            expires: Date.now() + CONFIG.confirmationMs, state: "pending"
        };
        writeInternal(currentPlayerId, CONFIG.keys.pending, pending);
        return { ok: true, nonce: pending.id,
            summary: pending.action.toUpperCase() + " " + pending.target +
                (pending.action === "credits" ? " / " + pending.amount + " CR" :
                pending.action === "ban" ? " / " + (pending.hours ? pending.hours + " hours" : "permanent") : "") +
                "\nReason: " + pending.reason + "\nConfirm within 60 seconds."
        };
    });
    register("ConfirmMokraModeration", function (args) {
        if (typeof args.nonce !== "string" || !/^[a-f0-9]{32}$/.test(args.nonce))
            throw "Invalid confirmation";
        var pending = readInternal(currentPlayerId, CONFIG.keys.pending);
        if (!pending || pending.id !== args.nonce || pending.state !== "pending" ||
            !integer(pending.expires, 1, 9007199254740991) || pending.expires <= Date.now())
            throw "Confirmation expired or already used";
        validateModeration(pending); // Rechecks current permissions and hierarchy.
        pending.state = "executing";
        writeInternal(currentPlayerId, CONFIG.keys.pending, pending);
        // Classic Internal Data has no atomic compare-and-swap. Concurrent calls
        // cannot guarantee exactly-once grants. Never automatically retry a grant.
        try {
            if (pending.action === "credits")
                server.AddUserVirtualCurrency({ PlayFabId: pending.target,
                    VirtualCurrency: CONFIG.currency, Amount: pending.amount });
            if (pending.action === "ban") {
                var ban = { PlayFabId: pending.target, Reason: pending.reason };
                if (pending.hours > 0) ban.DurationInHours = pending.hours;
                server.BanUsers({ Bans: [ban] });
            }
            if (pending.action !== "credits")
                writeInternal(pending.target, CONFIG.keys.removal, {
                    request: pending.id, staff: currentPlayerId, action: pending.action,
                    reason: pending.reason, room: pending.room, version: pending.version,
                    region: pending.region, targetActor: pending.targetActor,
                    targetSession: pending.targetSession, expires: Date.now() + CONFIG.removalMs
                });
            pending.state = "complete";
            writeInternal(currentPlayerId, CONFIG.keys.pending, pending);
        } catch (error) {
            pending.state = "needs_review";
            try { writeInternal(currentPlayerId, CONFIG.keys.pending, pending); }
            catch (storageError) { diagnostic("ModerationReview", "Review marker write failed"); }
            diagnostic("ConfirmMokraModeration", "Mutation outcome needs review");
            throw "Outcome needs review in PlayFab. Do not repeat the action until checked.";
        }
        // An audit failure must not turn an already completed grant into a retry.
        var auditWritten = true;
        try {
            server.WritePlayerEvent({ PlayFabId: currentPlayerId, EventName: "mokra_moderation",
                Body: { RequestId: pending.id, Action: pending.action, Target: pending.target,
                    Reason: pending.reason, Amount: pending.amount, Hours: pending.hours,
                    RoomContext: pending.room } });
        } catch (auditError) {
            auditWritten = false; diagnostic("ModerationAudit", "Action completed; audit event failed");
        }
        return { ok: true, target: pending.target, notify: pending.action !== "credits", auditWritten: auditWritten,
            status: pending.action === "credits" ? "Credits granted." : pending.action === "ban" ?
                "Account ban saved; lobby removal requested." : "Backend-approved lobby removal requested."
        };
    });
    register("GetMokraLobbyRemoval", function () {
        // Caller-scoped only. Context is not server-attested Photon membership;
        // stock PUN removal depends on the recipient honoring this decision.
        var removal = readInternal(currentPlayerId, CONFIG.keys.removal);
        if (!removal || !integer(removal.expires, 1, 9007199254740991) || removal.expires <= Date.now())
            return { ok: true, remove: false };
        return { ok: true, remove: true, decision: removal };
    });
}());


handlers.GetPlayerColor=MokraPreviousHandlers.color;handlers.SavePlayerColor=MokraPreviousHandlers.save;handlers.GetMokraRole=MokraPreviousHandlers.role;

(function(){["GetMokraProgress","SaveMokraProgress","GetMokraInventory","GetMokraCatalog","GetMokraProfile"].forEach(function(name){var fn=handlers[name];handlers[name]=function(args){var value=fn(args);value.Success=value.ok===true;if(!value.Success)value.Error=value.error;return value;};});}());

/* ==================== 11. PRIVATE DEVICE SETTINGS / PROGRESS ====================
   Caller-owned cooperative backups. Never grants paid currency or ranked scores. */
(function(){
 var key="MokraDeviceStateV1";
 var keys=["Mokra.XP","Mokra.LocalCredits","Mokra.RoundsWon","Mokra.DailyScrap","Mokra.DailyWins","Mokra.ScrapClaimed","Mokra.WinsClaimed","Mokra.Volume","Mokra.Haptics","Mokra.SnapEnabled","Mokra.ContactFeedback","Mokra.TurnHand","Mokra.Detail","Mokra.Sensitivity","Mokra.SnapDegrees"];
 function validate(save){
  if(!save||save.version!==1||!save.values||typeof save.values!=="object"||Array.isArray(save.values))throw "Invalid save";
  var result={version:1,values:{},day:save.day};
  keys.forEach(function(k){var n=save.values[k];var max=k==="Mokra.Volume"?100:k==="Mokra.SnapDegrees"?60:k==="Mokra.TurnHand"||k==="Mokra.Haptics"||k==="Mokra.SnapEnabled"||k==="Mokra.ContactFeedback"||k==="Mokra.ScrapClaimed"||k==="Mokra.WinsClaimed"?1:k==="Mokra.Detail"||k==="Mokra.Sensitivity"?2:10000000;
   if(typeof n!=="number"||!isFinite(n)||n<0||n>max||(k!=="Mokra.SnapDegrees"&&Math.floor(n)!==n)||(k==="Mokra.SnapDegrees"&&n<15))throw "Invalid setting: "+k;result.values[k]=n;});
  if(typeof save.day!=="string"||(save.day!==""&&!/^\d{4}-\d{2}-\d{2}$/.test(save.day)))throw "Invalid quest day";
  if(save.day!==""){var d=new Date(save.day+"T00:00:00.000Z");if(!isFinite(d.getTime())||d.toISOString().slice(0,10)!==save.day)throw "Invalid quest day";}
  return result;
 }
 handlers.GetMokraDeviceState=function(){var id=caller(),data=server.GetUserData({PlayFabId:id,Keys:[key]}).Data||{};return {Success:true,save:data[key]?validate(JSON.parse(data[key].Value)):null};};
 handlers.SaveMokraDeviceState=function(args){var id=caller(),save=validate(args&&args.save),data={};data[key]=JSON.stringify(save);server.UpdateUserData({PlayFabId:id,Data:data,Permission:"Private"});return {Success:true};};
}());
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
