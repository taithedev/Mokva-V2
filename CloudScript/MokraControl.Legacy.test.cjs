const test=require('node:test');
const assert=require('node:assert/strict');
const vm=require('node:vm');
const fs=require('node:fs');
const {randomUUID}=require('node:crypto');
const source=fs.readFileSync('CloudScript/MokraCloudScript.v6.reference.js','utf8');
const guid=()=>randomUUID().replaceAll('-','');
function setup(configured=true){
 const writes=[],calls=[],receipts=new Set();
 const c={handlers:{},currentPlayerId:'A1',log:{info(){}},server:{
 GetTitleData:()=>({Data:{MOTD:'Facility online'}}),GetTitleInternalData:()=>({Data:configured?{MokraControl:JSON.stringify({Url:'https://control.example',Secret:'x'.repeat(32),Registry:['approved']})}:{}}),
 GetUserAccountInfo:({PlayFabId})=>({UserInfo:{TitleInfo:{DisplayName:PlayFabId==='B2'?'TargetUser':'OwnerUser'}}}),
 GetUserInventory:()=>({VirtualCurrency:{CR:42},Inventory:[{ItemId:'hat',ItemInstanceId:'I1',CatalogVersion:'DLC'}]}),
 GetCatalogItems:()=>({Catalog:[{ItemId:'hat'}]}),GrantItemsToUser:x=>writes.push(x),RevokeInventoryItem:x=>writes.push(x),
 GetUserReadOnlyData:()=>({Data:{}}),UpdateUserReadOnlyData:x=>writes.push(x),
 BanUsers:x=>(writes.push(x),{BanData:x.Bans}),GetUserBans:()=>({BanData:[{Active:true,BanId:'B1'}]}),RevokeBans:x=>writes.push(x),
 AddUserVirtualCurrency:x=>(writes.push(x),{Balance:100+x.Amount})},http:{request:(url,method,body,type,headers,log)=>{
 assert.equal(url,'https://control.example/cloud/control');assert.equal(headers['X-Mokra-Key'],'x'.repeat(32));assert.equal(log,false);
 const a=JSON.parse(body);calls.push(a);
 if(a.operation==='reserve'){if(receipts.has(a.request))return JSON.stringify({ok:false,error:'AlreadySubmitted'});receipts.add(a.request);}
 return JSON.stringify({ok:true,data:{policy:{maintenance:0,beta:0}}});
 }}};
 vm.createContext(c);vm.runInContext(source,c);return {c,h:c.handlers,writes,calls};
}
const action=(Action,extra={})=>({Action,RequestId:guid(),TargetPlayFabId:'B2',ExpectedName:'TargetUser',Reason:'Test reason',...extra});
test('revision 6 preserves eleven legacy handlers and adds three negotiated handlers',()=>{
 const {h,c}=setup();assert.equal(Object.keys(h).length,14);assert.equal(c.MOKRA.CloudScriptVersion,6);
 const config=h.GetMokraConfig({GameVersion:'2.0.0',PhotonVersion:'MokraFacility-2'});assert.equal(config.ControlVersion,6);assert.equal(config.CanPlay,true);
});
test('missing service configuration preserves deployed revision 5 behavior',()=>{
 const {h,c,writes}=setup(false);c.MOKRA.OwnerMasterIds=['A1'];assert.equal(h.GetMokraConfig({GameVersion:'2.0.0',PhotonVersion:'MokraFacility-2'}).ControlVersion,0);h.UnbanPlayer({TargetPlayFabId:'B2'});assert.equal(writes.length,1);
});
test('client role spoofing cannot authorize any privileged operation',()=>{
 const {h,writes}=setup();for(const Action of ['ban','unban','credits','permanent','grant','revoke','kick','shutdown','spawn','move','remove','announce','maintenance','beta','room.lock'])assert.throws(()=>h.MokraControlAction(action(Action,{Role:'Owner',Permissions:{OwnerMenu:true}})));assert.equal(writes.length,0);
});
test('username, rank, nonce and reason checks occur before server mutation',()=>{
 const {h,c,writes}=setup();c.MOKRA.ModeratorMasterIds=['A1'];c.MOKRA.OwnerMasterIds=['B2'];
 assert.throws(()=>h.MokraControlAction(action('ban',{ExpectedName:'Impersonated',DurationInHours:1})));
 assert.throws(()=>h.MokraControlAction(action('ban',{DurationInHours:1})));
 c.MOKRA.OwnerMasterIds=[];assert.throws(()=>h.MokraControlAction(action('ban',{DurationInHours:25})));
 assert.throws(()=>h.MokraControlAction(action('ban',{RequestId:'bad',DurationInHours:1})));
 assert.throws(()=>h.MokraControlAction(action('ban',{Reason:'',DurationInHours:1})));
 assert.equal(writes.length,0);h.MokraControlAction(action('ban',{DurationInHours:24}));assert.equal(writes.length,1);
});
test('credit grants require server flag and durable request reservation',()=>{
 const {h,c,writes,calls}=setup();c.MOKRA.OwnerMasterIds=['A1'];const a=action('credits',{Amount:12});assert.throws(()=>h.MokraControlAction(a));c.MOKRA.EnableCreditGrants=true;h.MokraControlAction(a);assert.throws(()=>h.MokraControlAction(a));assert.equal(writes.length,1);assert.equal(calls.find(x=>x.operation==='complete').result,'applied');
});
test('permanent bans and cosmetics use existing legacy server APIs and catalog',()=>{
 const {h,c,writes}=setup();c.MOKRA.OwnerMasterIds=['A1'];h.MokraControlAction(action('permanent'));assert.equal(writes[0].Bans[0].DurationInHours,undefined);
 assert.throws(()=>h.MokraControlAction(action('grant',{ItemId:'unknown'})));
 h.MokraControlAction(action('grant',{ItemId:'hat'}));h.MokraControlAction(action('revoke',{ItemId:'hat'}));assert.equal(writes[1].CatalogVersion,'DLC');assert.equal(writes[2].ItemInstanceId,'I1');
});
test('registry and actor identity come from server configuration, never arguments',()=>{
 const {h,c,calls}=setup();c.MOKRA.DeveloperMasterIds=['A1'];h.MokraControlAction(action('spawn',{actor:'B2',role:'Owner',registry:['forged'],PrefabId:'approved',Pose:[0,0,0,0,0,0,1]}));const a=calls.at(-1);assert.equal(a.actor,'A1');assert.equal(a.role,'Developer');assert.deepEqual(a.registry,['approved']);
});
