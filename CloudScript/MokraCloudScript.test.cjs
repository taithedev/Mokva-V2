const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const source = fs.readFileSync('CloudScript/MokraCloudScript.v5.reference.js','utf8');
function setup(){
 const writes=[];
 const c={handlers:{},currentPlayerId:'CALLER',log:{info(){}},server:{
 GetTitleData:()=>({Data:{MOTD:'Facility online'}}),
 GetUserInventory:()=>({VirtualCurrency:{CR:42}}),
 GetUserReadOnlyData:()=>({Data:{}}),UpdateUserReadOnlyData:x=>writes.push(x),
 BanUsers:x=>(writes.push(x),{BanData:x.Bans}),GetUserBans:()=>({BanData:[{Active:true,BanId:'B1'}]}),RevokeBans:x=>writes.push(x),
 AddUserVirtualCurrency:x=>(writes.push(x),{Balance:100+x.Amount})}};
 vm.createContext(c);vm.runInContext(source,c);return {c,writes,h:c.handlers};
}
test('deployed handler contract and versions',()=>{const {h}=setup();assert.equal(Object.keys(h).length,11);const r=h.GetMokraConfig({GameVersion:'2.0.0',PhotonVersion:'MokraFacility-2'});assert.equal(r.Success,true);assert.equal(r.CanPlay,true);assert.equal(r.PlayFabTitleId,'183FAE');assert.equal(h.GetCredits().Balance,42);assert.equal(h.GetMOTD().MOTD,'Facility online');});
test('all 4096 colors persist with integer channels',()=>{const {h,writes}=setup();for(let R=0;R<16;R++)for(let G=0;G<16;G++)for(let B=0;B<16;B++){assert.equal(h.SavePlayerColor({R,G,B}).Success,true);}assert.equal(writes.length,4096);assert.equal(writes[0].Permission,'Private');assert.equal(h.ResetPlayerColor().Color.R,15);});
test('invalid RGB rejected before writes',()=>{const {h,writes}=setup();for(const R of [-1,16,.5,NaN,Infinity,'8'])assert.throws(()=>h.SavePlayerColor({R,G:0,B:0}));assert.equal(writes.length,0);});
test('unprivileged calls cannot ban, unban or grant',()=>{const {h,writes}=setup();for(const handler of ['BanPlayer','UnbanPlayer','GrantCredits'])assert.throws(()=>h[handler]({TargetPlayFabId:'OTHER',Reason:'test',DurationInHours:1,Amount:1}));assert.equal(writes.length,0);});
test('rank protection and moderator duration limits are server enforced',()=>{const {c,h,writes}=setup();c.MOKRA.OwnerMasterIds=['OWNER'];c.MOKRA.AdminMasterIds=['ADMIN'];c.MOKRA.ModeratorMasterIds=['CALLER','MOD2'];c.MOKRA.DeveloperMasterIds=['DEV'];for(const target of ['OWNER','ADMIN','MOD2','DEV','CALLER'])assert.throws(()=>h.BanPlayer({TargetPlayFabId:target,Reason:'test',DurationInHours:1}));assert.throws(()=>h.BanPlayer({TargetPlayFabId:'PLAYER',Reason:'test',DurationInHours:25}));h.BanPlayer({TargetPlayFabId:'PLAYER',Reason:'test',DurationInHours:24});assert.equal(writes.length,1);});
test('owner-only unban and explicitly enabled grants',()=>{const {c,h,writes}=setup();c.MOKRA.OwnerMasterIds=['CALLER'];h.UnbanPlayer({TargetPlayFabId:'PLAYER'});assert.equal(writes.length,1);assert.throws(()=>h.GrantCredits({TargetPlayFabId:'PLAYER',Amount:1}));c.MOKRA.EnableCreditGrants=true;assert.equal(h.GrantCredits({TargetPlayFabId:'PLAYER',Amount:25}).Balance,125);});
test('all six roles and permissions are returned by server',()=>{const {c,h}=setup();for(const [list,role] of [['OwnerMasterIds','Owner'],['AdminMasterIds','Admin'],['ModeratorMasterIds','Moderator'],['DeveloperMasterIds','Developer'],['BetaTesterMasterIds','BetaTester']]){c.MOKRA[list]=['CALLER'];assert.equal(h.GetMokraRole().Role,role);c.MOKRA[list]=[];}assert.equal(h.GetMokraRole().Role,'Player');});
test('maintenance, beta and version gates fail closed',()=>{const {c,h}=setup();const args={GameVersion:'2.0.0',PhotonVersion:'MokraFacility-2'};assert.equal(h.CheckVersion({}).CanPlay,false);c.MOKRA.BetaOnly=true;assert.equal(h.CheckVersion(args).AccessStatus,'BetaOnly');c.MOKRA.BetaTesterMasterIds=['CALLER'];assert.equal(h.CheckVersion(args).CanPlay,true);c.MOKRA.MaintenanceMode=true;assert.equal(h.CheckVersion(args).AccessStatus,'Maintenance');});

