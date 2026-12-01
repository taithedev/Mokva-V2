import test from 'node:test';
import assert from 'node:assert/strict';
import {DatabaseSync} from 'node:sqlite';
import {randomUUID} from 'node:crypto';
import {createControl} from './control.mjs';
const req=()=>randomUUID().replaceAll('-','');
function setup(){const db=new DatabaseSync(':memory:');db.exec(`CREATE TABLE restrictions(actor TEXT,room TEXT,expires INTEGER,reason TEXT);CREATE TABLE members(actor TEXT,room TEXT,stamp INTEGER);CREATE TABLE rooms(id TEXT,visible INTEGER);INSERT INTO rooms VALUES('testing-room',0);`);return {db,control:createControl(db)};}
const a=(role='Owner',extra={})=>({actor:'A1',name:'TestName',role,room:'testing-room',testingRooms:['testing-room'],operation:'action',request:req(),reason:'Authorized test reason',...extra});
test('party invite acceptance, private sharing and leader succession use authenticated accounts',async()=>{
 const {control}=setup(),now=Date.now();await control(a('Player',{operation:'session'}),now);await control(a('Player',{actor:'B2',name:'Friend',operation:'session'}),now);
 await control(a('Player',{action:'party.invite',target:'B2'}),now);let snapshot=await control(a('Player',{actor:'B2',operation:'session'}),now);const invite=snapshot.social.invites[0].id;
 await assert.rejects(control(a('Player',{actor:'C3',action:'party.accept',invite}),now),/InviteExpired/);await control(a('Player',{actor:'B2',action:'party.accept',invite}),now);
 await control(a('Player',{action:'party.room'}),now);snapshot=await control(a('Player',{actor:'B2',operation:'session'}),now);assert.equal(snapshot.social.party.members.length,2);assert.equal(snapshot.social.party.room,'testing-room');
 await assert.rejects(control(a('Player',{actor:'B2',action:'party.invite',target:'C3'}),now),/PartyLeaderRequired/);await control(a('Player',{action:'party.leave'}),now);assert.equal((await control(a('Player',{actor:'B2',operation:'session'}),now)).social.party.leader,'B2');
});
test('flight and speed require verified testing membership and expire',async()=>{
 const {db,control}=setup(),now=Date.now(),old=process.env.MOKRA_VERIFIED_MEMBERSHIP;delete process.env.MOKRA_VERIFIED_MEMBERSHIP;
 try{await assert.rejects(control(a('Owner',{action:'test.grant',speed:2,flight:true}),now),/VerifiedTestingRoomRequired/);process.env.MOKRA_VERIFIED_MEMBERSHIP='true';db.prepare('INSERT INTO members VALUES(?,?,?)').run('A1','testing-room',now);
 await assert.rejects(control(a('Moderator',{action:'test.grant',speed:2}),now),/Forbidden/);await assert.rejects(control(a('Admin',{action:'test.grant',room:'public-room',speed:2}),now),/VerifiedTestingRoomRequired/);
 db.prepare('INSERT INTO rooms VALUES(?,?)').run('public-room',1);db.prepare('INSERT INTO members VALUES(?,?,?)').run('A1','public-room',now);await assert.rejects(control(a('Admin',{action:'test.grant',room:'public-room',testingRooms:['public-room'],speed:2}),now),/VerifiedTestingRoomRequired/);await control(a('Admin',{action:'test.grant',speed:2,flight:true}),now);assert.equal((await control(a('Admin',{operation:'session'}),now)).lease.speed,2);assert.equal((await control(a('Admin',{operation:'session'}),now+30001)).lease,null);
 }finally{if(old===undefined)delete process.env.MOKRA_VERIFIED_MEMBERSHIP;else process.env.MOKRA_VERIFIED_MEMBERSHIP=old;}
});
test('teleport commands require target consent and verified shared membership',async()=>{
 const {db,control}=setup(),now=Date.now(),old=process.env.MOKRA_VERIFIED_MEMBERSHIP;process.env.MOKRA_VERIFIED_MEMBERSHIP='true';
 try{for(const actor of ['A1','B2'])db.prepare('INSERT INTO members VALUES(?,?,?)').run(actor,'testing-room',now);await control(a('Moderator',{action:'teleport.request',target:'B2',mode:'visit'}),now);
 let target=await control(a('Player',{actor:'B2',operation:'session'}),now);assert.equal(target.consents.length,1);assert.equal((await control(a('Moderator',{operation:'session'}),now)).commands.length,0);
 await assert.rejects(control(a('Player',{actor:'C3',action:'teleport.reply',consent:target.consents[0].id,accepted:true}),now),/RequestExpired/);
 await control(a('Player',{actor:'B2',action:'teleport.reply',consent:target.consents[0].id,accepted:true}),now);assert.equal((await control(a('Moderator',{operation:'session'}),now)).commands[0].target,'B2');
 await assert.rejects(control(a('Moderator',{action:'teleport.request',target:'B2',mode:'bring'}),now),/Forbidden/);
 }finally{if(old===undefined)delete process.env.MOKRA_VERIFIED_MEMBERSHIP;else process.env.MOKRA_VERIFIED_MEMBERSHIP=old;}
});
test('scale, duplicate, quantities and triangle budget validate ownership and bounds',async()=>{
 const {db,control}=setup(),now=Date.now(),spawn={action:'spawn',prefab:'p',registry:['p'],pose:[0,0,0,0,0,0,1],quantity:3,definition:{triangles:15000}};
 await control(a('Developer',spawn),now);const object=db.prepare('SELECT * FROM world_objects LIMIT 1').get();assert.equal(db.prepare('SELECT count(*) n FROM world_objects').get().n,3);
 await assert.rejects(control(a('Developer',{actor:'B2',action:'scale',object:object.id,scale:[2,2,2]}),now),/ObjectOwnership/);await assert.rejects(control(a('Developer',{action:'scale',object:object.id,scale:[100,1,1]}),now),/InvalidScale/);
 await control(a('Developer',{action:'scale',object:object.id,scale:[2,2,2]}),now);await control(a('Developer',{action:'duplicate',object:object.id,registry:['p'],quantity:2}),now);assert.equal(db.prepare('SELECT count(*) n FROM world_objects').get().n,5);
 await assert.rejects(control(a('Developer',{...spawn,quantity:6}),now),/InvalidQuantity/);await control(a('Owner',{...spawn,actor:'C3',quantity:5}),now);await assert.rejects(control(a('Owner',{...spawn,actor:'D4',quantity:5}),now),/ObjectLimit/);
});

test('punch requires opt-in verified private testing, has a server 25-second cooldown and cannot target arbitrary players',async()=>{
 process.env.MOKRA_VERIFIED_MEMBERSHIP='true';try{const {db,control}=setup(),now=Date.now();db.prepare('INSERT INTO members VALUES(?,?,?)').run('A1','testing-room',now);db.prepare('INSERT INTO members VALUES(?,?,?)').run('B2','testing-room',now);
 await assert.rejects(control(a('Owner',{action:'punch',target:'B2'}),now),/TargetMustOptIntoTesting/);
 await control(a('Admin',{actor:'B2',action:'test.grant',speed:1,flight:false,punchConsent:true}),now);await control(a('Owner',{action:'punch',target:'B2'}),now);
 await assert.rejects(control(a('Owner',{action:'punch',target:'B2'}),now+24999),/PunchCooldown/);await control(a('Owner',{action:'punch',target:'B2'}),now+25000);
 const commands=(await control(a('Admin',{actor:'B2',operation:'session'}),now+25001)).commands;assert.equal(commands[0].kind,'punch');
 await assert.rejects(control(a('Moderator',{action:'punch',target:'B2'}),now),/Forbidden/);await control(a('Owner',{action:'test.teleport',pose:[1,0,2,0,0,0,1]}),now);await assert.rejects(control(a('Owner',{action:'test.teleport',pose:[NaN,0,2,0,0,0,1]}),now),/InvalidPose/);
 }finally{delete process.env.MOKRA_VERIFIED_MEMBERSHIP;}
});
