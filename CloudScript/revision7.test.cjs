const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm');
const source=fs.readFileSync('CloudScript/MokraCloudScript.js','utf8');
function setup(){const data={},writes=[];const c={currentPlayerId:'A1',handlers:{},log:{info(){}},server:{GetTitleData:()=>({Data:{MOTD:'Online'}}),GetTitleInternalData:()=>({Data:{}}),GetUserReadOnlyData:()=>({Data:Object.fromEntries(Object.entries(data).map(([k,v])=>[k,{Value:v}]))}),UpdateUserReadOnlyData:r=>{Object.assign(data,r.Data);writes.push(r);},GetUserInventory:()=>({VirtualCurrency:{CR:50}})}};vm.createContext(c);vm.runInContext(source,c);return {c,h:c.handlers,data,writes};}
test('revision 7 rank hierarchy inherits every lower-rank permission',()=>{
 const {c,h}=setup();c.MOKRA.EnableCreditGrants=true;const lists=['BetaTesterMasterIds','ModeratorMasterIds','AdminMasterIds','DeveloperMasterIds','OwnerMasterIds'];let previous={};
 lists.forEach((list,index)=>{for(const key of lists)c.MOKRA[key]=[];c.MOKRA[list]=['A1'];const role=h.GetMokraRole();assert.equal(role.Rank,index+1);for(const [key,value]of Object.entries(previous))if(value===true)assert.equal(role.Permissions[key],true,list+' must inherit '+key);previous=role.Permissions;});
 for(const key of ['TestingMenu','ModeratorMenu','AdminMenu','DeveloperMenu','OwnerMenu','SpawnObjects','GrantCredits','RevokeCredits','GlobalAnnouncements','TestingPowers','TestCosmetics'])assert.equal(previous[key],true,key);
});
test('RGB9 validates all 1000 codes and rejects invalid digits before mutation',()=>{
 const {h,writes}=setup();for(let R=0;R<=9;R++)for(let G=0;G<=9;G++)for(let B=0;B<=9;B++){const r=h.SavePlayerColor({R,G,B,ColorVersion:2});assert.equal(r.ColorMax,9);assert.equal(r.Color.B,B);}
 const count=writes.length;for(const R of [-1,10,15,.5,NaN,Infinity,'9'])assert.throws(()=>h.SavePlayerColor({R,G:0,B:0,ColorVersion:2}));assert.equal(writes.length,count);
});
test('RGB15 migration scales all 4096 colors, backs up once and never migrates twice',()=>{
 const {h,data,writes}=setup();for(let R=0;R<16;R++)for(let G=0;G<16;G++)for(let B=0;B<16;B++){
  for(const key of Object.keys(data))delete data[key];const original=JSON.stringify({R,G,B});data.MokraPlayerColor=original;
  const first=h.GetPlayerColor();assert.equal(first.Color.R,Math.round(R*9/15));assert.equal(first.Color.G,Math.round(G*9/15));assert.equal(first.Color.B,Math.round(B*9/15));assert.equal(data.MokraPlayerColorV1Backup,original);
  const count=writes.length;const second=h.GetPlayerColor();assert.equal(second.Migrated,false);assert.equal(writes.length,count);assert.deepEqual(JSON.parse(JSON.stringify(second.Color)),JSON.parse(JSON.stringify(first.Color)));
 }
});
test('malformed saved color fails without overwriting player data',()=>{
 const {h,data,writes}=setup();for(const raw of ['invalid',JSON.stringify({R:50,G:0,B:0}),JSON.stringify({R:10,G:0,B:0,ColorVersion:2})]){data.MokraPlayerColor=raw;assert.throws(()=>h.GetPlayerColor());assert.equal(data.MokraPlayerColor,raw);}assert.equal(writes.length,0);
});

test('revision 7 privileged mutations reject forged roles, enforce credit policy and whitelist config',()=>{
 const {c,h,writes}=setup();const cloud=[];c.server.GetTitleInternalData=()=>({Data:{MokraControl:JSON.stringify({Url:'https://example.invalid',Secret:'synthetic-test-key-32-characters-only',Registry:[],PrefabDefinitions:[]})}});c.server.GetUserAccountInfo=({PlayFabId})=>({UserInfo:{TitleInfo:{DisplayName:PlayFabId==='B2'?'Target':'Actor'}}});c.server.SubtractUserVirtualCurrency=r=>writes.push(r);c.server.SetTitleData=r=>writes.push(r);c.http={request:(u,m,body)=>{cloud.push(JSON.parse(body));return JSON.stringify({ok:true,data:{}});}};
 const action=(Action,extra={})=>({Action,RequestId:require('node:crypto').randomUUID().replaceAll('-',''),TargetPlayFabId:'B2',ExpectedName:'Target',Reason:'Authorized test reason',Amount:10,...extra});
 for(const Action of ['credits.revoke','config','permanent','spawn','test.grant'])assert.throws(()=>h.MokraControlAction(action(Action,{Role:'Owner'})));
 c.MOKRA.OwnerMasterIds=['A1'];assert.throws(()=>h.MokraControlAction(action('credits.revoke')));c.MOKRA.EnableCreditGrants=true;h.MokraControlAction(action('credits.revoke'));assert.equal(writes[0].VirtualCurrency,'CR');assert.equal(writes[0].Amount,10);
 assert.throws(()=>h.MokraControlAction(action('config',{Setting:'DeveloperSecretKey',Value:'x'})));h.MokraControlAction(action('config',{Setting:'MOTD',Value:'Facility notice'}));assert.equal(writes[1].Key,'MOTD');assert.equal(writes[1].Value,'Facility notice');assert.equal(cloud.filter(x=>x.operation==='reserve').length,2);
});

test('platform requests retain the approved server-selected prefab and forward explicit punch consent',()=>{
 const {c,h}=setup();const sent=[];c.MOKRA.OwnerMasterIds=['A1'];c.server.GetUserAccountInfo=()=>({UserInfo:{TitleInfo:{DisplayName:'Actor'}}});c.server.GetTitleInternalData=()=>({Data:{MokraControl:JSON.stringify({Url:'https://service.invalid',Secret:'s'.repeat(32),Registry:['platform'],PrefabDefinitions:[{id:'platform',testingOnly:true,triangles:12}]})}});c.http={request:(u,m,body)=>{sent.push(JSON.parse(body));return JSON.stringify({ok:true,data:{}})}};
 h.MokraControlAction({Action:'platform',RequestId:'a'.repeat(32),Room:'test',Pose:[0,0,0,0,0,0,1]});assert.equal(sent.at(-1).prefab,'platform');h.MokraControlAction({Action:'test.grant',RequestId:'b'.repeat(32),Room:'test',Flight:false,Speed:1,PunchConsent:true});assert.equal(sent.at(-1).punchConsent,true);
});
