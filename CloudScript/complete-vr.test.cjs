const test=require('node:test'),assert=require('node:assert/strict'),vm=require('node:vm'),fs=require('node:fs');
const code=fs.readFileSync('CloudScript/MokraCloudScript.Complete.js','utf8');
function setup(){const data={},writes=[];const c={handlers:{},currentPlayerId:'AA',log:{info(){},error(){}},server:{
 GetTitleInternalData:()=>({Data:{MokraStaffRoles:JSON.stringify({Owner:['AA'],Moderator:['BB']})}}),
 GetTitleData:()=>({Data:{MOTD:'Welcome'}}),
 GetUserReadOnlyData:()=>({Data:{}}),UpdateUserReadOnlyData:x=>writes.push(x),
 GetUserData:()=>({Data:Object.fromEntries(Object.entries(data).map(([k,v])=>[k,{Value:v}]))}),
 UpdateUserData:x=>{assert.equal(x.PlayFabId,'AA');assert.equal(x.Permission,'Private');Object.assign(data,x.Data);writes.push(x);},
 GetUserInventory:()=>({Inventory:[],VirtualCurrency:{CR:5}}),
 BanUsers:request=>{writes.push(request);return {BanData:request.Bans};}
}};vm.createContext(c);vm.runInContext(code,c);return {c,h:c.handlers,data,writes};}
test('complete revision advertises the requested title and retains production color/role contracts',()=>{const {h}=setup();let config=h.GetMokraConfig({GameVersion:'2.0.0',PhotonVersion:'MokraFacility-2'});assert.equal(config.PlayFabTitleId,'183FAE');assert.equal(config.CloudScriptVersion,8);assert.equal(config.ColorMax,9);assert.equal(config.ControlVersion,0);assert.equal(h.GetMokraRole().Role,'Owner');assert.equal(h.GetPlayerColor().Success,true);assert.equal(h.SavePlayerColor({R:2,G:4,B:9}).Success,true);});
test('title internal roles grant Moderator without granting Owner permissions',()=>{const {h,c}=setup();c.currentPlayerId='BB';let p=h.GetMokraRole();assert.equal(p.Role,'Moderator');assert.equal(p.Permissions.GrantCredits,false);assert.equal(p.Permissions.BanPlayers,true);});
function save(){let keys=['Mokra.XP','Mokra.LocalCredits','Mokra.RoundsWon','Mokra.DailyScrap','Mokra.DailyWins','Mokra.ScrapClaimed','Mokra.WinsClaimed','Mokra.Volume','Mokra.Haptics','Mokra.SnapEnabled','Mokra.ContactFeedback','Mokra.TurnHand','Mokra.Detail','Mokra.Sensitivity'];return {version:1,day:'2026-12-02',values:{...Object.fromEntries(keys.map(k=>[k,0])),'Mokra.SnapDegrees':30}};}
test('complete revision saves only whitelisted private progress/settings and returns SDK Success',()=>{let {h,data}=setup(),s=save();s.values.Secret='should not persist';assert.equal(h.SaveMokraDeviceState({save:s,PlayFabId:'BB'}).Success,true);let result=h.GetMokraDeviceState();assert.equal(result.Success,true);assert.equal(result.save.values.Secret,undefined);assert.equal(result.save.values['Mokra.SnapDegrees'],30);assert.equal(JSON.parse(data.MokraDeviceStateV1).version,1);});
test('device save rejects nonfinite, invalid flags, invalid dates and excessive values before writing',()=>{let {h,writes}=setup();for(let [key,value] of [['Mokra.XP',Infinity],['Mokra.XP',-1],['Mokra.Haptics',2],['Mokra.Volume',101],['Mokra.SnapDegrees',0]]){let s=save();s.values[key]=value;assert.throws(()=>h.SaveMokraDeviceState({save:s}));}let s=save();s.day='2026-02-30';assert.throws(()=>h.SaveMokraDeviceState({save:s}));assert.equal(writes.length,0);});
test('new inventory and progress handlers meet the production SDK response contract',()=>{let {h}=setup();assert.equal(h.GetMokraInventory().Success,true);assert.equal(h.GetMokraProgress().Success,true);assert.equal(h.SaveMokraProgress({save:{version:1,xp:2,credits:3,roundsWon:0,dailyScrap:0,dailyWins:0,day:'2026-12-02',scrapClaimed:false,winsClaimed:false}}).Success,true);});
test('unauthenticated device backup cannot read or write player state',()=>{let {h,c,writes}=setup();c.currentPlayerId=null;assert.throws(()=>h.GetMokraDeviceState());assert.throws(()=>h.SaveMokraDeviceState({save:save()}));assert.equal(writes.length,0);});


test('production staff reports keep seven-day moderation after the revision 8 merge',()=>{
 const {h,c,writes}=setup();
 const request={TargetPlayFabId:'CC',Reason:'Lobby harassment',DurationInHours:24};
 c.currentPlayerId='CC';
 assert.throws(()=>h.MokraStaffReport({...request,TargetPlayFabId:'BB'}));
 c.currentPlayerId='BB';
 assert.equal(h.MokraStaffReport(request).Success,true);
 assert.equal(writes[0].Bans[0].DurationInHours,168);
 assert.equal(h.GetMokraRole().Permissions.MaxBanHours,720);
});
