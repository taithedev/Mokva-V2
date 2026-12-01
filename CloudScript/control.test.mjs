import test from 'node:test';
import assert from 'node:assert/strict';
import {DatabaseSync} from 'node:sqlite';
import {randomUUID} from 'node:crypto';
import {createControl} from './control.mjs';
const request=()=>randomUUID().replaceAll('-','');
function setup(){
 const db=new DatabaseSync(':memory:');
 db.exec('CREATE TABLE restrictions(actor TEXT,room TEXT,expires INTEGER,reason TEXT);CREATE TABLE members(actor TEXT,room TEXT,stamp INTEGER);');
 return {db,control:createControl(db)};
}
const args=(role='Owner',extra={})=>({actor:'A1',name:'TestOwner',role,room:'test-room',operation:'action',request:request(),reason:'Test reason',...extra});
const pose=[0,0,0,0,0,0,1];
const notice={scope:'global',title:'Test',message:'Facility test',style:'information',color:'#FFFFFF',duration:10,sound:false};
test('all roles reject unauthorized mutations and persist denied audit',async()=>{
 const {db,control}=setup();
 for(const role of ['Player','BetaTester','Developer','Moderator','Admin'])await assert.rejects(control(args(role,{action:'maintenance',enabled:true})),/Forbidden/);
 assert.equal(db.prepare("SELECT count(*) n FROM control_audit WHERE result='denied'").get().n,5);
 assert.equal(db.prepare('SELECT count(*) n FROM control_policy').get().n,0);
});
test('announcements reach global, room and account scopes with expiry',async()=>{
 const {control}=setup(),now=1000000;
 for(const scope of ['global','room','player'])await control(args('Developer',{action:'announce',target:'B2',notice:{...notice,scope}}),now);
 const session=(actor,room,time=now)=>control(args('Player',{operation:'session',actor,name:'TestPlayer',room}),time);
 assert.equal((await session('B2','test-room')).notices.length,3);
 assert.equal((await session('C3','elsewhere')).notices.length,1);
 assert.equal((await session('B2','test-room',now+15001)).notices.length,0);
});
test('spawn registry, pose, object ownership, late join snapshots and cleanup',async()=>{
 const {db,control}=setup(),now=1000000;
 const spawn=args('Developer',{action:'spawn',prefab:'approved',registry:['approved'],pose});
 await assert.rejects(control({...spawn,prefab:'unknown'}),/UnregisteredPrefab/);
 await assert.rejects(control({...spawn,request:request(),pose:[0,0,0,1,1,1,1]}),/InvalidPose/);
 await control({...spawn,request:request()},now);
 const object=db.prepare('SELECT * FROM world_objects').get();
 const session=await control(args('Player',{operation:'session'}),now+1);assert.equal(session.objects.length,1);
 await assert.rejects(control(args('Developer',{actor:'B2',action:'remove',object:object.id})),/ObjectOwnership/);
 await control(args('Developer',{action:'move',object:object.id,pose:[1,2,3,0,0,0,1]}),now+2);
 assert.deepEqual(JSON.parse(db.prepare('SELECT pose FROM world_objects').get().pose),[1,2,3,0,0,0,1]);
 await control(args('Owner',{actor:'C3',action:'cleanup'}),now+3);assert.equal(db.prepare('SELECT count(*) n FROM world_objects').get().n,0);
});
test('duplicates do not repeat mutations and limits include invalid attempts',async()=>{
 const {db,control}=setup(),now=1000000;const a=args('Developer',{action:'announce',notice});await control(a,now);await assert.rejects(control(a,now),/AlreadySubmitted/);
 assert.equal(db.prepare('SELECT count(*) n FROM announcements').get().n,1);
 for(let i=0;i<11;i++)await control(args('Developer',{action:'announce',notice}),now);
 await assert.rejects(control(args('Developer',{action:'announce',notice}),now),/RateLimited/);
 const other=args('Player',{actor:'B2',action:'maintenance'});
 for(let i=0;i<24;i++)await assert.rejects(control({...other,request:request()},now),/Forbidden/);
 await assert.rejects(control({...other,request:request()},now),/RateLimited/);
});
test('object per-actor and per-room limits persist across requests',async()=>{
 const {control}=setup();let now=1000000;
 for(let i=0;i<15;i++){await control(args('Developer',{action:'spawn',prefab:'p',registry:['p'],pose,definition:{triangles:1000}}),now);now+=60001;}
 await assert.rejects(control(args('Developer',{action:'spawn',prefab:'p',registry:['p'],pose,definition:{triangles:1000}}),now),/ObjectLimit/);
 for(const actor of ['B2','C3'])for(let i=0;i<(actor==='B2'?15:10);i++){await control(args('Developer',{actor,action:'spawn',prefab:'p',registry:['p'],pose,definition:{triangles:1000}}),now);now+=60001;}
 await assert.rejects(control(args('Owner',{actor:'D4',action:'spawn',prefab:'p',registry:['p'],pose,definition:{triangles:1000}}),now),/ObjectLimit/);
});
test('secure kick and shutdown fail closed without an authoritative endpoint',async()=>{
 const {control}=setup();const old=process.env.MOKRA_VERIFIED_MEMBERSHIP;delete process.env.MOKRA_VERIFIED_MEMBERSHIP;
 try{for(const action of ['kick','shutdown','room.lock'])await assert.rejects(control(args('Owner',{action,target:'B2'})),/SecureRoomControlsUnavailable/);}finally{if(old===undefined)delete process.env.MOKRA_VERIFIED_MEMBERSHIP;else process.env.MOKRA_VERIFIED_MEMBERSHIP=old;}
});
test('reports, staff list, readable audit, policies and durable receipts',async()=>{
 const {db,control}=setup();await control(args('Owner',{operation:'session'}));
 await control(args('Owner',{action:'maintenance',enabled:true}));
 await control(args('BetaTester',{actor:'B2',action:'bug',reason:'A reproducible test bug'}));
 await control(args('Player',{actor:'C3',action:'reports.submit',target:'D4',targetName:'ReportedPlayer',reason:'Reported displayed username: harassment'}));
 const panel=await control(args('Moderator',{operation:'panel'}));assert.equal(panel.reports.length,2);assert.equal(panel.staff[0].name,'TestOwner');assert.ok(panel.history.length>0);
 await assert.rejects(control(args('BetaTester',{actor:'B2',action:'reports.review',report:panel.reports[0].id})),/Forbidden/);
 await control(args('Admin',{action:'reports.review',report:panel.reports[0].id}));
 const a=args('Owner',{operation:'reserve',action:'credits'});await control(a);await control({...a,operation:'complete',result:'needs_review'});
 assert.equal(db.prepare('SELECT result FROM control_audit WHERE request=?').get(a.request).result,'needs_review');
 assert.equal((await control(args('Player',{operation:'session'}))).policy.maintenance,1);
});
