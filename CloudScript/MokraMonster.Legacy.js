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
