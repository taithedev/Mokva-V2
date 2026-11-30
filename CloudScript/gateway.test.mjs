import test from 'node:test';
import assert from 'node:assert/strict';
import {Readable} from 'node:stream';
import {randomBytes,randomUUID} from 'node:crypto';
const cloudKey=randomBytes(32).toString('hex'),photonKey=randomBytes(32).toString('hex');
process.env.MOKRA_DB=':memory:';process.env.MOKRA_PHOTON_APP_ID='test-app';process.env.MOKRA_CLOUD_KEY=cloudKey;process.env.MOKRA_PHOTON_KEY=photonKey;
const {handle}=await import('./gateway.mjs');
async function call(path,payload,key=cloudKey){
 const req=Readable.from([Buffer.from(JSON.stringify(payload))]);req.method='POST';req.url=path;req.headers={'x-mokra-key':key};
 let status,body;await handle(req,{writeHead:(s)=>status=s,end:b=>body=JSON.parse(b)},error=>{throw error;});return {status,body};
}
const id=()=>randomUUID().replaceAll('-','');
const owner={actor:'AA01',name:'OwnerTest',role:'Owner',room:'verified-test-room'};
test('HTTP boundary rejects missing, incorrect and cross-family secrets',async()=>{
 for(const key of [undefined,'wrong',photonKey]){const result=await call('/cloud/control',{...owner,operation:'session'},key===undefined?'':key);assert.equal(result.status,401);assert.equal(result.body.ok,false);}
 assert.equal((await call('/photon/create',{},cloudKey)).status,401);
});
test('authenticated server snapshots preserve scoped objects through late join and closure',async()=>{
 const a={...owner,operation:'action',request:id(),action:'spawn',prefab:'approved',registry:['approved'],pose:[1,0,2,0,0,0,1]};
 assert.equal((await call('/cloud/control',a)).body.ok,true);
 let snapshot=await call('/cloud/control',{...owner,actor:'BB02',role:'Player',operation:'session'});assert.equal(snapshot.body.data.objects.length,1);
 assert.equal((await call('/photon/close',{AppId:'test-app',Region:'us',GameId:owner.room},photonKey)).body.ResultCode,0);
 snapshot=await call('/cloud/control',{...owner,actor:'BB02',role:'Player',operation:'session'});assert.equal(snapshot.body.data.objects.length,0);
});
test('verified admission enforces server policies and protects configured testing rooms',async()=>{
 const old=process.env.MOKRA_VERIFIED_MEMBERSHIP;process.env.MOKRA_VERIFIED_MEMBERSHIP='true';
 try{
  await call('/cloud/control',{...owner,operation:'session',testingRooms:['testing-only']});
  await call('/cloud/control',{...owner,actor:'BB02',name:'PlayerTest',role:'Player',operation:'session',testingRooms:['testing-only']});
  const event={AppId:'test-app',Region:'us',GameId:'testing-only',UserId:'BB02',CreateOptions:{MaxPlayers:10,IsVisible:false}};
  assert.equal((await call('/photon/create',event,photonKey)).body.Message,'TestingAccessRequired');
  assert.equal((await call('/photon/create',{...event,UserId:'AA01'},photonKey)).body.ResultCode,0);
  await call('/cloud/control',{...owner,operation:'action',request:id(),action:'maintenance',reason:'Test maintenance',enabled:true});
  assert.equal((await call('/photon/create',{...event,GameId:'normal-room'},photonKey)).body.Message,'AccessRestricted');
  assert.equal((await call('/photon/create',{...event,GameId:'normal-room',UserId:'AA01'},photonKey)).body.ResultCode,0);
  assert.equal((await call('/photon/create',{...event,UserId:'CC03'},photonKey)).body.Message,'VerifiedProfileRequired');
  assert.equal((await call('/photon/create',{...event,AppId:'wrong-app'},photonKey)).body.Message,'InvalidPhotonEvent');
 }finally{if(old===undefined)delete process.env.MOKRA_VERIFIED_MEMBERSHIP;else process.env.MOKRA_VERIFIED_MEMBERSHIP=old;}
});
