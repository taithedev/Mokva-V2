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
