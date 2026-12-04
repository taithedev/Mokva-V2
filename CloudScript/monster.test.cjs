const test=require('node:test'), assert=require('node:assert/strict'), fs=require('node:fs'), vm=require('node:vm');
function setup(){
 const saved={}, ranks={AA:5,BB:2,CC:0};
 const context={handlers:{},currentPlayerId:'AA',server:{
  GetUserInternalData:({PlayFabId,Keys})=>({Data:saved[PlayFabId]?{[Keys[0]]:{Value:saved[PlayFabId]}}:{}}),
  UpdateUserInternalData:({PlayFabId,Data})=>saved[PlayFabId]=Object.values(Data)[0]
 }};
 context.caller=()=>context.currentPlayerId;context.roles=id=>({Rank:ranks[id]||0});
 vm.createContext(context);vm.runInContext(fs.readFileSync(__dirname+'/MokraMonster.Legacy.js','utf8'),context);
 const lobby={room:'mokra-MONSTER',region:'us',version:'MokraFacility-2',session:'a'.repeat(32)};
 let count=0;
 return {context,ranks,saved,send:(extra={})=>context.handlers.SetMokraMonsterCommand({...lobby,action:'configure',requestId:(++count).toString(16).padStart(32,'0'),roundSeconds:120,voteSeconds:25,hideSeconds:10,minimumPlayers:10,map:'facility',monster:'CC',...extra}),poll:(extra={})=>context.handlers.GetMokraMonsterCommands({...lobby,players:['AA','BB','CC'],...extra})};
}
test('regular players cannot submit monster server commands using forged roles',()=>{const s=setup();s.context.currentPlayerId='CC';assert.equal(s.send({Rank:5,authorized:true}).Success,false);assert.equal(Object.keys(s.saved).length,0);});
test('ten-player production settings return both required Legacy and monster success fields',()=>{const s=setup();const r=s.send();assert.equal(r.Success,true);assert.equal(r.ok,true);s.context.currentPlayerId='CC';assert.equal(s.poll().commands.length,1);});
test('pending commands are scoped to room, region, version and controller session',()=>{const s=setup();s.send();for(const change of [{room:'different'},{region:'eu'},{version:'other'},{session:'b'.repeat(32)}])assert.equal(s.poll(change).commands.length,0);});
test('revoked staff and expired commands are ignored',()=>{const s=setup();s.send();s.ranks.AA=0;assert.equal(s.poll().commands.length,0);s.ranks.AA=5;const old=JSON.parse(s.saved.AA);old.expires=1;s.saved.AA=JSON.stringify(old);assert.equal(s.poll().commands.length,0);});
test('invalid settings, duplicate request IDs and oversized rosters fail closed',()=>{const s=setup();for(const change of [{roundSeconds:901},{minimumPlayers:11},{hideSeconds:-1},{map:'<bad>'},{action:'currency'}])assert.equal(s.send(change).Success,false);const requestId='b'.repeat(32);assert.equal(s.send({requestId}).ok,true);assert.equal(s.send({requestId}).Success,false);assert.equal(s.poll({players:Array(11).fill('AA')}).Success,false);});
