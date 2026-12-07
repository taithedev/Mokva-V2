/* Append to the live Mokra Legacy CloudScript bundle to enable networked moderator vents. */
handlers.GetMokraVentAccess = function (args) {
    caller();
    var id = args && args.TargetPlayFabId;
    if (typeof id !== "string" || !/^[A-Fa-f0-9]{1,32}$/.test(id))
        throw "Invalid PlayFab ID";
    return { Success: true, PlayFabId: id, Rank: roles(id.toUpperCase()).Rank };
};
