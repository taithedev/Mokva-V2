
var MOKRA = {
    GameName: "Mokra V2",
    CloudScriptVersion: 6,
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

    AdminMaxBanHours: 168,
    ModeratorMaxBanHours: 24,
    OwnerMaxBanHours: 8760,

    EnablePlayerColors: true,
    DefaultColor: { R: 15, G: 15, B: 15 }
};

function hasId(ids, id) {
    return typeof id === "string" &&
        id.length > 0 &&
        ids.indexOf(id) !== -1;
}

function roles(id) {
    var owner = hasId(MOKRA.OwnerMasterIds, id);
    var admin = hasId(MOKRA.AdminMasterIds, id);
    var moderator = hasId(MOKRA.ModeratorMasterIds, id);
    var developer = hasId(MOKRA.DeveloperMasterIds, id);
    var beta = hasId(MOKRA.BetaTesterMasterIds, id);

    var rank = owner ? 3 : admin ? 2 : moderator ? 1 : 0;

    return {
        Role: owner ? "Owner" :
            admin ? "Admin" :
            moderator ? "Moderator" :
            developer ? "Developer" :
            beta ? "BetaTester" : "Player",

        Rank: rank,
        IsOwner: owner,
        IsAdmin: admin,
        IsModerator: moderator,
        IsDeveloper: developer,
        IsBetaTester: beta,

        Permissions: {
            OwnerMenu: owner,
            AdminMenu: rank >= 2,
            ModeratorMenu: rank >= 1,
            DeveloperMenu: owner || developer,
            BetaAccess: rank > 0 || developer || beta,
            BypassMaintenance: owner || admin || developer,
            BanPlayers: rank >= 1,
            UnbanPlayers: owner,
            GrantCredits: owner && MOKRA.EnableCreditGrants,
            MaxBanHours: owner ? MOKRA.OwnerMaxBanHours :
                admin ? MOKRA.AdminMaxBanHours :
                moderator ? MOKRA.ModeratorMaxBanHours : 0
        }
    };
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
