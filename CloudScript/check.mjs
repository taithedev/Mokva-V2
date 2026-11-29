import assert from 'node:assert/strict';
import { Readable } from 'node:stream';
import { randomBytes } from 'node:crypto';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';

const cloudKey = randomBytes(24).toString('hex');
const photonKey = randomBytes(24).toString('hex');
const app = '10000000-0000-0000-0000-000000000001';
Object.assign(process.env, { MOKRA_DB: ':memory:', PORT: '0', MOKRA_CLOUD_KEY: cloudKey,
    MOKRA_PHOTON_KEY: photonKey, MOKRA_PHOTON_APP_ID: app });
const { handle } = await import('./gateway.mjs');
const post = (path, value, key = cloudKey) => new Promise(resolve => {
    const req = Object.assign(Readable.from([Buffer.from(JSON.stringify(value))]),{
        url:path, method:'POST',headers:{'x-mokra-key':key}
    });
    let status;
    handle(req,{ writeHead:code => { status=code; }, end:payload => resolve([status,JSON.parse(payload)]) });
});
const photon = (path, player, room = 'mokra-123', extra = {}) => post('/photon/' + path, {
    AppId: app, Region: 'us', GameId: room, UserId: player, ...extra
}, photonKey);
const old = { actor: 'AA', action: 'credits', request: 'a'.repeat(32), target: 'BB' };
{
    assert.equal((await post('/cloud/claim', old, 'wrong'))[0], 401);
    assert.equal((await post('/cloud/claim', old))[1].ok, true);
    assert.equal((await post('/cloud/claim', old))[1].error, 'DuplicateRequest');
    assert.equal((await post('/cloud/claim', { ...old, actor:'AB', request:'b'.repeat(32) }))[1].error, 'ActionInProgress');
    assert.equal((await post('/cloud/complete',{actor:'AA',request:old.request,state:'applied'}))[1].ok,true);
    for (let i = 0; i < 3; ++i)
        assert.equal((await post('/cloud/claim',{actor:'C1',request:String(i).repeat(32),action:'report',target:'BB'}))[1].ok,true);
    assert.equal((await post('/cloud/claim',{actor:'C1',request:'f'.repeat(32),action:'report',target:'BB'}))[1].error,'RateLimited');
    assert.equal((await photon('create','AA','mokra-123',{CreateOptions:{MaxPlayers:11}}))[1].ResultCode, 1);
    assert.equal((await photon('create','AA','mokra-123',{CreateOptions:{MaxPlayers:10,IsVisible:true,CustomRoomProperties:{private:false}}}))[1].ResultCode, 0);
    assert.equal((await photon('before-join','BB','unregistered'))[1].Message,'UnregisteredRoom');
    assert.equal((await photon('before-join','BB'))[1].ResultCode,0);
    assert.equal((await photon('join','BB'))[1].ResultCode,0);
    assert.equal((await post('/cloud/report',{actor:'BB',target:'CC',kind:'abuse',reason:'Example'}))[1].error,'PlayersMustShareRoom');
    assert.equal((await post('/cloud/report',{actor:'BB',target:'AA',kind:'abuse',reason:'Example'}))[1].ok,true);
    assert.equal((await post('/cloud/manage',{actor:'AA',role:'moderator',action:'maintenance',room:'',minutes:1,reason:'Server updates'}))[1].error,'Forbidden');
    assert.equal((await post('/cloud/manage',{actor:'AA',role:'moderator',action:'kick',target:'BB',room:'mokra-123',minutes:1,reason:'Session violation'}))[1].ok,true);
    assert.equal((await photon('before-join','BB'))[1].Message,'RoomAccessRestricted');
    await photon('close',null);
    assert.equal((await post('/cloud/staff',{actor:'AA',role:'owner',action:'status'}))[1].data.players,0);

    const calls = [];
    const context = vm.createContext({
        currentPlayerId:'BB', handlers:{},
        log:{error() {}},
        server:{
            GetTitleInternalData:()=>({Data:{MokraPolicy:JSON.stringify({OwnerIDs:['AA'],ModeratorIDs:['CC'],BetaTesterIDs:['EE'],
                GatewayUrl:'https://management.test',GatewayKey:cloudKey})}}),
            GetUserInternalData:()=>({Data:{}}),
            GetUserInventory:()=>({Inventory:[{ItemId:'owned-hat'}],VirtualCurrency:{CR:15}}),
            UpdateUserReadOnlyData:params=>calls.push(params),
            AddUserVirtualCurrency:params=>calls.push(params),
            GrantItemsToUser:params=>calls.push(params),
            GetCatalogItems:()=>({Catalog:[{ItemId:'owned-hat'}]})
        },
        http:{ request:()=>JSON.stringify({ok:true,data:{}}) }
    });
    vm.runInContext(await readFile(new URL('./MokraCloudScript.js',import.meta.url),'utf8'),context);
    const run = (action, target='DD', params={}) => context.handlers.MokraStaff({
        action,target,reason:'Test request',requestId:'a'.repeat(32),...params
    });
    assert.equal(run('credits','DD',{amount:2,role:'owner'}).error,'Forbidden');
    context.currentPlayerId='CC';
    assert.equal(run('credits','DD',{amount:2}).error,'Forbidden');
    assert.equal(run('ban','DD',{permanent:true}).error,'Forbidden');
    assert.equal(run('ban','AA',{hours:2}).error,'ProtectedStaff');
    const saved = context.handlers.MokraSaveOutfit({requestId:'b'.repeat(32),outfit:['owned-hat','fake','','','']});
    assert.equal(saved.ok,true);
    assert.deepEqual(JSON.parse(calls.at(-1).Data.MokraOutfit),['owned-hat','','','','']);
    context.currentPlayerId='AA';
    assert.equal(run('grant','DD',{itemId:'missing'}).error,'CatalogItemNotFound');
    assert.equal(run('credits','DD',{amount:2}).ok,true);
    assert.equal(calls.at(-1).VirtualCurrency,'CR');
    assert.equal(calls.at(-1).PlayFabId,'DD');
    console.log('Mokra gateway and CloudScript tests passed');
}
