
var MOKRA = {
    GameName: "Mokra V2",
    CloudScriptVersion: 5,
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
