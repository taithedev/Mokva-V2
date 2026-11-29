"use strict";

function mokraError(e) {
    var info = e && e.apiErrorInfo && e.apiErrorInfo.apiError;
    return {
        ok: false,
        error: info && info.error ? info.error : "CloudScriptError",
        errorCode: info && info.errorCode ? info.errorCode : 0
    };
}

handlers.GetMokraInventory = function () {
    if (!currentPlayerId) return { ok: false, error: "NotAuthenticated", errorCode: 0 };
    try {
        var result = server.GetUserInventory({ PlayFabId: currentPlayerId });
        return { ok: true, data: {
            Inventory: result.Inventory || [],
            VirtualCurrency: result.VirtualCurrency || {}
        }};
    } catch (e) {
        return mokraError(e);
    }
};

handlers.GetMokraCatalog = function (args) {
    if (!currentPlayerId) return { ok: false, error: "NotAuthenticated", errorCode: 0 };
    var version = args && args.CatalogVersion;
    if (version != null && (typeof version !== "string" || version.length > 100))
        return { ok: false, error: "InvalidParams", errorCode: 0 };
    try {
        var result = server.GetCatalogItems(version ? { CatalogVersion: version } : {});
        return { ok: true, data: { Catalog: result.Catalog || [] }};
    } catch (e) {
        return mokraError(e);
    }
};

handlers.GetMokraProfile = function () {
    var inventory = handlers.GetMokraInventory();
    return {
        ok: inventory.ok,
        playFabId: currentPlayerId,
        inventory: inventory.ok ? inventory.data.Inventory : null,
        currencies: inventory.ok ? inventory.data.VirtualCurrency : null,
        error: inventory.error || null,
        errorCode: inventory.errorCode || 0
    };
};

handlers.ValidateCosmetic = function (args) {
    if (!args || typeof args.itemId !== "string" || !args.itemId || args.itemId.length > 100)
        return { ok: false, error: "InvalidParams", owned: false };
    var result = handlers.GetMokraInventory();
    if (!result.ok) return result;
    var items = result.data.Inventory;
    for (var i = 0; i < items.length; i++) {
        var item = items[i];
        if (item.ItemId === args.itemId &&
            (!args.catalogVersion || item.CatalogVersion === args.catalogVersion) &&
            (item.RemainingUses == null || item.RemainingUses > 0) &&
            (!item.Expiration || Date.parse(item.Expiration) > Date.now()))
            return { ok: true, owned: true };
    }
    return { ok: true, owned: false };
};

handlers.GetMokraStatus = function () {
    return { ok: true, economy: "Legacy", serverTime: new Date().toISOString() };
};

var OwnerIDs = [];
var ModeratorIDs = [];
var BetaTesterIDs = [];


function reject(code) {
    throw { mokraCode: code };
}

function guarded(action) {
    return function (args) {
        if (!currentPlayerId) return { ok: false, error: "NotAuthenticated" };
        try {
            return { ok: true, data: action(args || {}, currentPlayerId) };
        } catch (e) {
            if (e && e.mokraCode) return { ok: false, error: e.mokraCode };
            return mokraError(e);
        }
    };
}

function parse(value, fallback) {
    return value ? JSON.parse(value) : fallback;
}

function userInternal(id, keys) {
    return server.GetUserInternalData({ PlayFabId: id, Keys: keys }).Data || {};
}

function internalValue(data, key) {
    return data[key] ? data[key].Value : null;
}

function updateInternal(id, key, value) {
    var data = {};
    data[key] = JSON.stringify(value);
    server.UpdateUserInternalData({ PlayFabId: id, Data: data });
}

function configuration() {
    var raw = server.GetTitleInternalData({ Keys: ["MokraPolicy"] }).Data || {};
    var config = parse(raw.MokraPolicy, {});
    config.OwnerIDs = config.OwnerIDs || OwnerIDs;
    config.ModeratorIDs = config.ModeratorIDs || ModeratorIDs;
    config.BetaTesterIDs = config.BetaTesterIDs || BetaTesterIDs;
    config.Currency = config.Currency || "CR";
    config.StandardIssueIDs = config.StandardIssueIDs || [];
    return config;
}

function role(id, config, data) {
    if (config.OwnerIDs.indexOf(id) !== -1) return "owner";
    var override = parse(internalValue(data || userInternal(id, ["MokraModerator"]), "MokraModerator"), null);
    if (override === true || (override === null && config.ModeratorIDs.indexOf(id) !== -1)) return "moderator";
    if (config.BetaTesterIDs.indexOf(id) !== -1) return "beta";
    return "player";
}

function idValue(value) {
    if (typeof value !== "string" || !/^[A-Fa-f0-9]{1,32}$/.test(value)) reject("InvalidPlayerId");
    return value.toUpperCase();
}

function textValue(value, min, max) {
    if (typeof value !== "string" || value.length > max || /[\x00-\x1F\x7F]/.test(value))
        reject("InvalidText");
    value = value.trim();
    if (value.length < min) reject("InvalidText");
    return value;
}

function integer(value, min, max) {
    if (typeof value !== "number" || Math.floor(value) !== value || value < min || value > max)
        reject("InvalidNumber");
    return value;
}

function gateway(config, path, payload) {
    if (typeof config.GatewayUrl !== "string" || !/^https:\/\/[^\s]+$/.test(config.GatewayUrl) ||
        typeof config.GatewayKey !== "string" || config.GatewayKey.length < 32)
        reject("GatewayNotConfigured");
    var result = JSON.parse(http.request(config.GatewayUrl.replace(/\/$/, "") + "/cloud/" + path,
        "post", JSON.stringify(payload), "application/json", { "X-Mokra-Key": config.GatewayKey }, false));
    if (!result || !result.ok) reject(result && result.error || "GatewayUnavailable");
    return result.data;
}

function catalogMember(config, itemId) {
    var catalog = server.GetCatalogItems(config.CatalogVersion ? { CatalogVersion: config.CatalogVersion } : {}).Catalog || [];
    for (var i = 0; i < catalog.length; i++) {
        if (catalog[i].ItemId === itemId) return catalog[i];
    }
    reject("CatalogItemNotFound");
}

function owned(inventory, id, configuredCatalog) {
    return inventory.some(function (item) {
        return item.ItemId === id && (!configuredCatalog || item.CatalogVersion === configuredCatalog) &&
            (item.RemainingUses == null || item.RemainingUses > 0) &&
            (!item.Expiration || Date.parse(item.Expiration) > Date.now());
    });
}

function outfitList(value, items, config) {
    if (!Array.isArray(value) || value.length !== 5) reject("InvalidOutfit");
    return value.map(function (id) {
        if (id === "") return "";
        id = textValue(id, 1, 100);
        if (config.StandardIssueIDs.indexOf(id) !== -1 || owned(items, id, config.CatalogVersion)) return id;
        return "";
    });
}

function mutate(config, actor, action, args, operation) {
    var request = textValue(args.requestId, 32, 32);
    if (!/^[a-f0-9]{32}$/.test(request)) reject("InvalidRequestId");
    gateway(config, "claim", { actor: actor, action: action, request: request, target: args.target ? idValue(args.target) : "", reason: args.reason || "" });
    try {
        var result = operation();
        try {
            gateway(config, "complete", { actor: actor, request: request, state: "applied" });
        } catch (auditError) {
            log.error("Mokra applied action needs audit reconciliation", { request: request });
        }
        return result;
    } catch (e) {
        try {
            gateway(config, "complete", { actor: actor, request: request, state: "needs_review" });
        } catch (auditError) {
            log.error("Mokra action needs audit reconciliation", { request: request });
        }
        throw e;
    }
}

handlers.MokraSession = guarded(function (args, actor) {
    var config = configuration();
    var data = userInternal(actor, ["MokraModerator", "MokraVerified", "MokraSocial"]);
    var access = role(actor, config, data);
    var session = { role: access, verified: parse(internalValue(data, "MokraVerified"), false),
        social: parse(internalValue(data, "MokraSocial"), { muted: [], blocked: [] }),
        gatewayAvailable: false };
    if (config.GatewayUrl && config.GatewayKey) {
        var live = gateway(config, "poll", { actor: actor, role: access, room: textValue(args.room || "", 0, 64) });
        session.gatewayAvailable = true;
        session.live = live;
    }
    return session;
});

handlers.MokraReadOutfit = guarded(function (args, actor) {
    var target = args.target ? idValue(args.target) : actor;
    var data = server.GetUserReadOnlyData({ PlayFabId: target, Keys: ["MokraOutfit"] }).Data || {};
    return { stored: !!data.MokraOutfit, outfit: parse(internalValue(data, "MokraOutfit"), ["", "", "", "", ""]) };
});

handlers.MokraSaveOutfit = guarded(function (args, actor) {
    var config = configuration();
    return mutate(config, actor, "outfit", args, function () {
        var items = server.GetUserInventory({ PlayFabId: actor }).Inventory || [];
        var outfit = outfitList(args.outfit, items, config);
        server.UpdateUserReadOnlyData({ PlayFabId: actor, Data: { MokraOutfit: JSON.stringify(outfit) }, Permission: "Public" });
        return { outfit: outfit };
    });
});

handlers.MokraSafety = guarded(function (args, actor) {
    var target = idValue(args.target);
    if (target === actor) reject("InvalidPlayerId");
    var config = configuration();
    if (args.action === "report") {
        var kind = textValue(args.kind, 3, 24);
        if (["harassment", "cheating", "abuse", "other"].indexOf(kind) === -1) reject("InvalidReportCategory");
        return mutate(config, actor, "report", args, function () {
            return gateway(config, "report", { actor: actor, target: target, kind: kind, reason: textValue(args.reason, 0, 240) });
        });
    }
    if (args.action !== "muted" && args.action !== "blocked") reject("InvalidAction");
    if (typeof args.enabled !== "boolean") reject("InvalidParams");
    return mutate(config, actor, "social", args, function () {
        var data = userInternal(actor, ["MokraSocial"]);
        var state = parse(internalValue(data, "MokraSocial"), { muted: [], blocked: [] });
        var list = state[args.action].filter(function (id) { return id !== target; });
        if (args.enabled) {
            if (list.length >= 64) reject("SafetyListFull");
            list.push(target);
        }
        state[args.action] = list;
        updateInternal(actor, "MokraSocial", state);
        return { social: state };
    });
});

handlers.MokraStaff = guarded(function (args, actor) {
    var config = configuration();
    var access = role(actor, config);
    if (access !== "owner" && access !== "moderator") reject("Forbidden");

    var action = textValue(args.action, 2, 25);
    var owners = ["credits", "grant", "verify", "moderator", "maintenance", "restart", "gameRestriction"];
    if (owners.indexOf(action) !== -1 && access !== "owner") reject("Forbidden");
    var targetRequired = ["profile", "history", "ban", "credits", "grant", "verify", "moderator", "kick", "roomRestriction", "gameRestriction"];
    var target = targetRequired.indexOf(action) !== -1 ? idValue(args.target) : "";
    if (action === "status" || action === "reports" || action === "history") {
        return gateway(config, "staff", { actor: actor, role: access, action: action, target: target });
    }
    if (action === "profile") {
        var account = server.GetUserAccountInfo({ PlayFabId: target }).UserInfo;
        if (!account) reject("PlayerNotFound");
        var user = userInternal(target, ["MokraModerator", "MokraVerified"]);
        return { player: target, name: account.TitleInfo ? account.TitleInfo.DisplayName : "",
            role: role(target, config, user), verified: parse(internalValue(user, "MokraVerified"), false) };
    }

    if (target) {
        if (target === actor) reject("InvalidTarget");
        var targetRole = role(target, config);
        if (targetRole === "owner" || access === "moderator" && targetRole === "moderator")
            reject("ProtectedStaff");
    }

    var reason = textValue(args.reason || "", 3, 140);
    if (action === "ban") {
        var permanent = args.permanent === true;
        if (permanent && access !== "owner") reject("Forbidden");
        var ban = { PlayFabId: target, Reason: reason };
        if (!permanent) ban.DurationInHours = integer(args.hours, 1, access === "moderator" ? 24 : 8760);
        return mutate(config, actor, action, args, function () {
            return server.BanUsers({ Bans: [ban] });
        });
    }
    if (action === "credits") {
        var amount = integer(args.amount, -10000, 10000);
        if (amount === 0) reject("InvalidNumber");
        return mutate(config, actor, action, args, function () {
            var request = { PlayFabId: target, VirtualCurrency: config.Currency, Amount: Math.abs(amount) };
            if (amount > 0) return server.AddUserVirtualCurrency(request);
            var balances = server.GetUserInventory({ PlayFabId: target }).VirtualCurrency || {};
            if ((balances[config.Currency] || 0) < request.Amount) reject("InsufficientCredits");
            return server.SubtractUserVirtualCurrency(request);
        });
    }
    if (action === "grant") {
        var item = textValue(args.itemId, 1, 100);
        return mutate(config, actor, action, args, function () {
            catalogMember(config, item);
            var request = { PlayFabId: target, ItemIds: [item], Annotation: reason };
            if (config.CatalogVersion) request.CatalogVersion = config.CatalogVersion;
            return server.GrantItemsToUser(request);
        });
    }
    if (action === "verify" || action === "moderator") {
        if (typeof args.enabled !== "boolean") reject("InvalidParams");
        return mutate(config, actor, action, args, function () {
            updateInternal(target, action === "verify" ? "MokraVerified" : "MokraModerator", args.enabled);
            return { player: target, enabled: args.enabled };
        });
    }
    if (["kick", "roomRestriction", "gameRestriction", "announce", "maintenance", "restart", "resolve"].indexOf(action) === -1)
        reject("InvalidAction");

    var room = textValue(args.room || "", 0, 64);
    var minutes = action === "kick" ? 1 : 0;
    if (action === "roomRestriction" || action === "gameRestriction" || action === "maintenance")
        minutes = integer(args.minutes, 1, access === "moderator" ? 60 : 10080);
    if ((action === "roomRestriction" || action === "kick") && !room) reject("RoomRequired");
    return mutate(config, actor, action, args, function () {
        return gateway(config, "manage", { actor: actor, role: access, action: action,
            target: target, room: room, minutes: minutes, reason: reason, report: args.report || 0 });
    });
});
