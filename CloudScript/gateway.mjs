import { createServer } from 'node:http';
import { createControl } from './control.mjs';
import {createOSApplications} from './os-applications.mjs';
import { timingSafeEqual } from 'node:crypto';
import { DatabaseSync } from 'node:sqlite';

const { MOKRA_CLOUD_KEY, MOKRA_PHOTON_KEY, MOKRA_PHOTON_APP_ID, MOKRA_DB, PORT = '8080', HOST = '127.0.0.1' } = process.env;
if (!MOKRA_DB || !MOKRA_PHOTON_APP_ID || !MOKRA_CLOUD_KEY || MOKRA_CLOUD_KEY.length < 32 ||
    !MOKRA_PHOTON_KEY || MOKRA_PHOTON_KEY.length < 32 || MOKRA_CLOUD_KEY === MOKRA_PHOTON_KEY) {
    throw new Error('Configure the database path, Photon App ID and two distinct gateway secrets.');
}

const db = new DatabaseSync(MOKRA_DB);
db.exec(`
PRAGMA journal_mode=WAL;
PRAGMA busy_timeout=5000;
CREATE TABLE IF NOT EXISTS actions(
    actor TEXT NOT NULL, request TEXT NOT NULL, action TEXT NOT NULL, target TEXT NOT NULL,
    reason TEXT NOT NULL, stamp INTEGER NOT NULL, state TEXT NOT NULL, lock_key TEXT,
    PRIMARY KEY(actor, request)
);
CREATE INDEX IF NOT EXISTS actions_actor_time ON actions(actor, stamp);
CREATE INDEX IF NOT EXISTS actions_target ON actions(target, stamp);
CREATE UNIQUE INDEX IF NOT EXISTS actions_lock ON actions(lock_key) WHERE state='reserved';
CREATE TABLE IF NOT EXISTS rooms(id TEXT PRIMARY KEY, region TEXT, stamp INTEGER, visible INTEGER);
CREATE TABLE IF NOT EXISTS members(room TEXT, actor TEXT, stamp INTEGER, PRIMARY KEY(room,actor));
CREATE TABLE IF NOT EXISTS presence(actor TEXT PRIMARY KEY, role TEXT, stamp INTEGER);
CREATE TABLE IF NOT EXISTS restrictions(actor TEXT, room TEXT, expires INTEGER, reason TEXT, PRIMARY KEY(actor,room));
CREATE TABLE IF NOT EXISTS reports(
    id INTEGER PRIMARY KEY, actor TEXT, target TEXT, room TEXT, category TEXT,
    reason TEXT, stamp INTEGER, resolved_by TEXT
);
CREATE TABLE IF NOT EXISTS notices(id INTEGER PRIMARY KEY, room TEXT, message TEXT, stamp INTEGER);
CREATE TABLE IF NOT EXISTS maintenance(id INTEGER PRIMARY KEY CHECK(id=1), expires INTEGER, message TEXT, revision INTEGER);
`);

const control=createControl(db);const osApplications=createOSApplications(db);

const AUTH = /^[A-F0-9]{1,32}$/;
const staff = role => role === 'owner' || role === 'moderator';
const recent = 110_000;
const minute = 60_000;
const read = (sql, ...args) => db.prepare(sql).get(...args);
const all = (sql, ...args) => db.prepare(sql).all(...args);
const write = (sql, ...args) => db.prepare(sql).run(...args);
const deny = error => { throw Object.assign(new Error(error), { publicCode: error }); };
const validId = value => typeof value === 'string' && AUTH.test(value);
const suitable = (v, max) => typeof v === 'string' && v.length <= max && !/[\x00-\x1f\x7f]/.test(v);
const member = (actor, now) => read('SELECT room FROM members WHERE actor=? AND stamp>? ORDER BY stamp DESC LIMIT 1', actor, now - recent)?.room || '';

function exactSecret(actual, expected) {
    if (typeof actual !== 'string' || actual.length !== expected.length) return false;
    const given = Buffer.from(actual);
    const known = Buffer.from(expected);
    return given.length === known.length && timingSafeEqual(given, known);
}

function transaction(operation) {
    db.exec('BEGIN IMMEDIATE');
    try {
        const result = operation();
        db.exec('COMMIT');
        return result;
    } catch (error) {
        db.exec('ROLLBACK');
        throw error;
    }
}

const limits = { outfit: 12, social: 12, report: 3, credits: 12, grant: 12, ban: 10, kick: 18,
    roomRestriction: 10, gameRestriction: 6, verify: 12, moderator: 8, announce: 5, maintenance: 3, restart: 2, resolve: 20 };

function claim(a, now) {
    if (!Object.hasOwn(limits, a.action) || !/^[a-f0-9]{32}$/.test(a.request) ||
        (a.target !== '' && !validId(a.target))) deny('InvalidRequest');
    return transaction(() => {
        if (read('SELECT 1 FROM actions WHERE actor=? AND request=?', a.actor, a.request)) deny('DuplicateRequest');
        const total = read('SELECT COUNT(*) quantity FROM actions WHERE actor=? AND stamp>?', a.actor, now - minute).quantity;
        const same = read('SELECT COUNT(*) quantity FROM actions WHERE actor=? AND action=? AND stamp>?', a.actor, a.action, now - minute).quantity;
        if (same >= limits[a.action] || total >= 30) deny('RateLimited');
        let lock = null;
        if (a.action === 'credits') lock = 'credits:' + a.target;
        if (a.action === 'social' || a.action === 'outfit') lock = a.action + ':' + a.actor;
        if (a.action === 'maintenance' || a.action === 'restart') lock = 'maintenance';
        if (lock && read('SELECT 1 FROM actions WHERE lock_key=? AND state=?', lock, 'reserved')) deny('ActionInProgress');
        write('INSERT INTO actions VALUES(?,?,?,?,?,?,?,?)', a.actor, a.request, a.action, a.target,
            suitable(a.reason, 240) ? a.reason : '', now, 'reserved', lock);
        return {};
    });
}

function access(actor, room, now) {
    const maintenance = read('SELECT expires,message,revision FROM maintenance WHERE id=1');
    const restriction = read('SELECT expires,reason FROM restrictions WHERE actor=? AND (room=? OR room=?) AND expires>? ORDER BY expires DESC LIMIT 1',
        actor, room, '', now);
    return { restriction, maintenance };
}

function poll(a, now) {
    if (!['player','beta','moderator','owner'].includes(a.role)) deny('InvalidRole');
    write('INSERT OR REPLACE INTO presence VALUES(?,?,?)', a.actor, a.role, now);
    const stored = read('SELECT room FROM members WHERE actor=? ORDER BY stamp DESC LIMIT 1', a.actor);
    const room = stored?.room || '';
    if (room && a.room === room) write('UPDATE members SET stamp=? WHERE room=? AND actor=?', now, room, a.actor);
    const { restriction, maintenance } = access(a.actor, room, now);
    const announcements = all('SELECT id,message,stamp FROM notices WHERE (room=? OR room=?) AND stamp>? ORDER BY id DESC LIMIT 5',
        room, '', now - 10 * minute);
    return { restriction, maintenance, announcements };
}

function adminRead(a, now) {
    if (!staff(a.role)) deny('Forbidden');
    if (a.action === 'reports') return { reports: all(
        'SELECT id,target,room,category,reason,stamp FROM reports WHERE resolved_by IS NULL ORDER BY id DESC LIMIT 20') };
    if (a.action === 'history') return { history: all(
        'SELECT action,actor,reason,state,stamp FROM actions WHERE target=? ORDER BY stamp DESC LIMIT 20', a.target) };
    if (a.action !== 'status') deny('InvalidAction');
    const rooms = all(`SELECT rooms.id,rooms.region,count(members.actor) AS players FROM rooms
        JOIN members ON members.room=rooms.id AND members.stamp>? WHERE rooms.visible=1 OR ?='owner' GROUP BY rooms.id ORDER BY players DESC LIMIT 25`, now - recent,a.role);
    const users = a.role === 'owner' ? all(`SELECT presence.actor,presence.role,members.room FROM presence
        JOIN members ON members.actor=presence.actor WHERE presence.stamp>? AND members.stamp>?
        AND presence.role IN ('moderator','beta') ORDER BY presence.role LIMIT 25`, now - recent, now - recent) : [];
    const players = read('SELECT COUNT(DISTINCT actor) AS count FROM members WHERE stamp>?', now - recent).count;
    return { rooms, users, players };
}

function manage(a, now) {
    if (!staff(a.role) || (['gameRestriction','maintenance','restart'].includes(a.action) && a.role !== 'owner'))
        deny('Forbidden');
    if (!suitable(a.room, 64) || !suitable(a.reason, 140)) deny('InvalidFields');
    if (a.action === 'kick' || a.action === 'roomRestriction' || a.action === 'gameRestriction') {
        if (!validId(a.target) || !Number.isInteger(a.minutes) || a.minutes < 1 ||
            a.minutes > (a.role === 'owner' ? 10080 : 60)) deny('InvalidRestriction');
        if (a.action !== 'gameRestriction' && (!a.room || !read('SELECT 1 FROM rooms WHERE id=?', a.room))) deny('RoomNotFound');
        if (a.role === 'moderator' && member(a.actor, now) !== a.room) deny('JoinRoomFirst');
        if (a.action === 'kick' && member(a.target, now) !== a.room) deny('PlayerNotInRoom');
        const room = a.action === 'gameRestriction' ? '' : a.room;
        write('INSERT OR REPLACE INTO restrictions VALUES(?,?,?,?)', a.target, room, now + a.minutes * minute, a.reason);
        return { expires: now + a.minutes * minute };
    }
    if (a.action === 'announce') {
        if (a.role === 'moderator' && (!a.room || member(a.actor, now) !== a.room)) deny('JoinRoomFirst');
        if (a.room && !read('SELECT 1 FROM rooms WHERE id=?', a.room)) deny('RoomNotFound');
        write('INSERT INTO notices(room,message,stamp) VALUES(?,?,?)', a.room, a.reason, now);
        return {};
    }
    if (a.action === 'maintenance' || a.action === 'restart') {
        if (!Number.isInteger(a.minutes) || a.minutes < 0 || a.minutes > 10080) deny('InvalidRestriction');
        const expires = now + (a.action === 'restart' ? 1 : a.minutes) * minute;
        write('INSERT OR REPLACE INTO maintenance VALUES(1,?,?,?)', expires, a.reason, now);
        write('INSERT INTO notices(room,message,stamp) VALUES(?,?,?)', '', a.reason, now);
        return { expires };
    }
    if (a.action === 'resolve' && Number.isInteger(a.report) && a.report > 0) {
        if (!write('UPDATE reports SET resolved_by=? WHERE id=? AND resolved_by IS NULL', a.actor, a.report).changes)
            deny('ReportNotOpen');
        return {};
    }
    deny('InvalidAction');
}

function cloud(path, a, now) {
    if (!validId(a.actor)) deny('InvalidActor');
    if (path === 'os') return osApplications(a,now);
    if (path === 'control') return control(a,now);
    if (path === 'claim') return claim(a, now);
    if (path === 'complete') {
        if (!['applied','needs_review'].includes(a.state) || !/^[a-f0-9]{32}$/.test(a.request)) deny('InvalidRequest');
        write('UPDATE actions SET state=? WHERE actor=? AND request=? AND state=?', a.state, a.actor, a.request, 'reserved');
        return {};
    }
    if (path === 'poll') return poll(a, now);
    if (path === 'staff') return adminRead(a, now);
    if (path === 'manage') return transaction(() => manage(a, now));
    if (path === 'report') {
        if (!validId(a.target) || !suitable(a.reason, 240) || !['harassment','cheating','abuse','other'].includes(a.kind)) deny('InvalidReport');
        const room = member(a.actor, now);
        if (!room || member(a.target, now) !== room || a.actor === a.target) deny('PlayersMustShareRoom');
        const change = write('INSERT INTO reports(actor,target,room,category,reason,stamp) VALUES(?,?,?,?,?,?)',
            a.actor, a.target, room, a.kind, a.reason, now);
        return { id: Number(change.lastInsertRowid) };
    }
    deny('UnknownRoute');
}

function photon(path, a, now) {
    const { GameId: room, UserId: actor, AppId, Region } = a;
    if (typeof AppId !== 'string' || AppId.toLowerCase() !== MOKRA_PHOTON_APP_ID.toLowerCase() || !suitable(room, 64) || !room || !suitable(Region, 25))
        deny('InvalidPhotonEvent');
    if (path === 'close') {
        transaction(() => {
            write('DELETE FROM members WHERE room=?', room);
            write('DELETE FROM rooms WHERE id=?', room);
            write('DELETE FROM world_objects WHERE room=?', room);
        });
        return {};
    }
    if (!validId(actor)) deny('UnauthenticatedPhotonUser');
    if (path === 'leave') {
        write('DELETE FROM members WHERE room=? AND actor=?', room, actor);
        return {};
    }
    if (!['before-join','join','create'].includes(path)) deny('UnknownRoute');
    const profile=read('SELECT role,stamp FROM profiles WHERE id=?',actor);
    const policy=read('SELECT maintenance,beta FROM control_policy WHERE id=1');
    if(process.env.MOKRA_VERIFIED_MEMBERSHIP==='true'){
        if(!profile||profile.stamp<now-120000)deny('VerifiedProfileRequired');
        const bypass=['Owner','Admin','Developer'].includes(profile.role),beta=profile.role!=='Player';
        const testing=read('SELECT * FROM control_settings WHERE id=1');
        if((policy?.maintenance||testing?.baseline_maintenance)&&!bypass||(policy?.beta||testing?.baseline_beta)&&!beta)deny('AccessRestricted');
        if(testing&&JSON.parse(testing.testing_rooms).includes(room)&&!beta)deny('TestingAccessRequired');
    }
    const { maintenance, restriction } = access(actor, room, now);
    if (maintenance?.expires > now || restriction) deny(restriction ? 'RoomAccessRestricted' : 'Maintenance');
    if (path === 'before-join') {
        if (!read('SELECT 1 FROM rooms WHERE id=? AND region=?', room, Region)) deny('UnregisteredRoom');
        return {};
    }
    if (path === 'create' && Number(a.CreateOptions?.MaxPlayers) !== 10) deny('RoomMustLimitPlayers');
    return transaction(() => {
        if (path === 'join' && !read('SELECT 1 FROM rooms WHERE id=?', room)) deny('UnregisteredRoom');
        const others = read('SELECT count(*) AS count FROM members WHERE room=? AND actor<>? AND stamp>?', room, actor, now - recent).count;
        if (others >= 10) deny('RoomFull');
        if (path === 'create') write('INSERT OR REPLACE INTO rooms VALUES(?,?,?,?)', room, Region, now, a.CreateOptions.IsVisible !== false && a.CreateOptions.CustomRoomProperties?.private === false ? 1 : 0);
        write('INSERT OR REPLACE INTO members VALUES(?,?,?)', room, actor, now);
        return {};
    });
}

function respond(res, status, body) {
    res.writeHead(status, { 'Content-Type': 'application/json', 'Cache-Control': 'no-store' });
    res.end(JSON.stringify(body));
}

async function body(req) {
    let size = 0;
    const chunks = [];
    for await (const chunk of req) {
        size += chunk.length;
        if (size > 24_576) deny('RequestTooLarge');
        chunks.push(chunk);
    }
    const value = JSON.parse(Buffer.concat(chunks).toString('utf8'));
    if (!value || typeof value !== 'object' || Array.isArray(value)) deny('InvalidPayload');
    return value;
}

export async function handle(req, res, diagnostic = null) {
    const [, family, path, extra] = (req.url || '').split('/');
    if (req.method === 'GET' && family === 'health' && !path) return respond(res, 200, { ok: true });
    if (req.method !== 'POST' || extra || !path || !['cloud','photon'].includes(family))
        return respond(res, 404, { ok: false });
    const incoming = req.headers['x-mokra-key'];
    if (!exactSecret(incoming, family === 'cloud' ? MOKRA_CLOUD_KEY : MOKRA_PHOTON_KEY))
        return respond(res, 401, { ok: false, ResultCode: 1 });
    try {
        const args = await body(req);
        const data = await (family === 'cloud' ? cloud : photon)(path, args, Date.now());
        respond(res, 200, family === 'cloud' ? { ok: true, data } : { ResultCode: 0 });
    } catch (err) {
        const error = err.publicCode || 'GatewayFailure';
        if (!err.publicCode) { if(diagnostic)diagnostic(err);else process.stderr.write('Gateway request failed at ' + family + '/' + path + '\n'); }
        respond(res, 200, family === 'cloud' ? { ok: false, error } : { ResultCode: 1, Message: error });
    }
}

const server = createServer(handle);
server.requestTimeout = 8000;
server.headersTimeout = 6000;
if (import.meta.main) server.listen(Number(PORT),HOST);
