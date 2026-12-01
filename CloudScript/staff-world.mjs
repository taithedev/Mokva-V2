import {randomUUID} from 'node:crypto';
export function createStaffWorld(db){
 db.exec(`CREATE TABLE IF NOT EXISTS testing_leases(actor TEXT PRIMARY KEY,room TEXT,flight INTEGER,speed REAL,expires INTEGER);CREATE TABLE IF NOT EXISTS teleport_consents(id TEXT PRIMARY KEY,actor TEXT,target TEXT,room TEXT,mode TEXT,expires INTEGER,state TEXT);CREATE TABLE IF NOT EXISTS staff_commands(id TEXT PRIMARY KEY,actor TEXT,target TEXT,room TEXT,expires INTEGER);`);
 db.exec('CREATE TABLE IF NOT EXISTS punch_cooldowns(actor TEXT PRIMARY KEY,ready INTEGER)');
 try{db.exec("ALTER TABLE staff_commands ADD COLUMN kind TEXT NOT NULL DEFAULT 'teleport'");}catch(e){if(!String(e.message).includes('duplicate column'))throw e;}
 try{db.exec("ALTER TABLE staff_commands ADD COLUMN pose TEXT");}catch(e){if(!String(e.message).includes('duplicate column'))throw e;}
 try{db.exec("ALTER TABLE testing_leases ADD COLUMN punch INTEGER NOT NULL DEFAULT 0");}catch(e){if(!String(e.message).includes('duplicate column'))throw e;}
 const ranks={Player:0,BetaTester:1,Moderator:2,Admin:3,Developer:4,Owner:5};
 const get=(s,...a)=>db.prepare(s).get(...a),all=(s,...a)=>db.prepare(s).all(...a),run=(s,...a)=>db.prepare(s).run(...a),fail=m=>{throw Object.assign(new Error(m),{publicCode:m});};
 const verified=()=>process.env.MOKRA_VERIFIED_MEMBERSHIP==='true';
 function member(actor,room,now){return verified()&&room&&get('SELECT 1 FROM members WHERE actor=? AND room=? AND stamp>?',actor,room,now-110000);}
 function testRoom(a,now){return member(a.actor,a.room,now)&&Array.isArray(a.testingRooms)&&a.testingRooms.includes(a.room)&&get('SELECT visible FROM rooms WHERE id=?',a.room)?.visible===0;}
 function state(a,now){
  run('DELETE FROM testing_leases WHERE expires<?',now);run('DELETE FROM teleport_consents WHERE expires<?',now);run('DELETE FROM staff_commands WHERE expires<?',now);
  const testing=!!testRoom(a,now),lease=testing&&ranks[a.role]>=3?get('SELECT * FROM testing_leases WHERE actor=? AND room=? AND expires>?',a.actor,a.room,now):null;
  return {punchReadyAt:get("SELECT ready FROM punch_cooldowns WHERE actor=?",a.actor)?.ready||0,testingAccess:testing,lease:lease||null,teleportReady:!!member(a.actor,a.room,now),consents:member(a.actor,a.room,now)?all('SELECT c.id,c.mode,p.name FROM teleport_consents c LEFT JOIN profiles p ON p.id=c.actor WHERE c.target=? AND c.room=? AND c.state=? AND c.expires>?',a.actor,a.room,'pending',now):[],commands:member(a.actor,a.room,now)?all('SELECT * FROM staff_commands WHERE actor=? AND room=? AND expires>?',a.actor,a.room,now):[]};
 }
 function action(a,now){
  const rank=ranks[a.role];
  if(a.action==='test.teleport'){
   if(rank<3||!testRoom(a,now))fail('VerifiedTestingRoomRequired');const p=a.pose;if(!Array.isArray(p)||p.length!==7||p.some(n=>typeof n!=='number'||!Number.isFinite(n)||Math.abs(n)>10000)||Math.abs(p.slice(3).reduce((n,v)=>n+v*v,0)-1)>.05)fail('InvalidPose');
   run('INSERT INTO staff_commands(id,actor,target,room,expires,kind,pose) VALUES(?,?,?,?,?,?,?)',randomUUID(),a.actor,a.actor,a.room,now+15000,'teleport-point',JSON.stringify(p));return {};
  }
  if(a.action==='punch'){
   if(rank<3||!testRoom(a,now)||!member(a.target,a.room,now)||a.actor===a.target)fail('VerifiedTestingRoomRequired');
   if(!get('SELECT 1 FROM testing_leases WHERE actor=? AND room=? AND expires>? AND punch=1',a.target,a.room,now))fail('TargetMustOptIntoTesting');
   if((get('SELECT ready FROM punch_cooldowns WHERE actor=?',a.actor)?.ready||0)>now)fail('PunchCooldown');
   run('INSERT OR REPLACE INTO punch_cooldowns VALUES(?,?)',a.actor,now+25000);run('INSERT INTO staff_commands(id,actor,target,room,expires,kind) VALUES(?,?,?,?,?,?)',randomUUID(),a.target,a.actor,a.room,now+5000,'punch');return {};
  }
  if(a.action==='test.grant'){
   if(rank<3||!testRoom(a,now))fail('VerifiedTestingRoomRequired');if(typeof a.speed!=='number'||!Number.isFinite(a.speed)||a.speed<1||a.speed>2)fail('InvalidTestingSpeed');
   run('INSERT OR REPLACE INTO testing_leases(actor,room,flight,speed,expires,punch) VALUES(?,?,?,?,?,?)',a.actor,a.room,a.flight?1:0,a.speed,now+30000,a.punchConsent===true?1:0);return {};
  }
  if(a.action==='teleport.request'){
   if(rank<2||!member(a.actor,a.room,now)||!member(a.target,a.room,now)||a.actor===a.target)fail('VerifiedRoomRequired');
   if(!['visit','bring'].includes(a.mode)||a.mode==='bring'&&rank<3)fail('Forbidden');
   if(get('SELECT 1 FROM teleport_consents WHERE actor=? AND state=? AND expires>?',a.actor,'pending',now))fail('RequestAlreadyPending');
   run('INSERT INTO teleport_consents VALUES(?,?,?,?,?,?,?)',randomUUID(),a.actor,a.target,a.room,a.mode,now+60000,'pending');run('INSERT INTO announcements VALUES(?,?,?,?,?,?,?,?,?,?,?)',randomUUID(),a.actor,'player',a.target,'TELEPORT REQUEST',a.name+' requests permission. Open your Profile to respond.','information','#FFAA33',15,1,now);return {};
  }
  if(a.action==='teleport.reply'){
   const c=get('SELECT * FROM teleport_consents WHERE id=? AND target=? AND room=? AND state=? AND expires>?',a.consent,a.actor,a.room,'pending',now);if(!c||!member(c.actor,c.room,now)||!member(c.target,c.room,now))fail('RequestExpired');
   run('UPDATE teleport_consents SET state=? WHERE id=?',a.accepted?'accepted':'declined',c.id);
   if(a.accepted)run('INSERT INTO staff_commands(id,actor,target,room,expires) VALUES(?,?,?,?,?)',randomUUID(),c.mode==='visit'?c.actor:c.target,c.mode==='visit'?c.target:c.actor,c.room,now+15000);return {};
  }
  if(a.action==='warn'){
   if(rank<2||typeof a.reason!=='string'||a.reason.trim().length<4||a.reason.length>240)fail('InvalidWarning');
   run('INSERT INTO announcements VALUES(?,?,?,?,?,?,?,?,?,?,?)',randomUUID(),a.actor,'player',a.target,'MODERATION WARNING',a.reason,'warning','#FFAA33',15,1,now);return {};
  }
  if(a.action==='feedback'){
   if(rank<1||typeof a.reason!=='string'||a.reason.trim().length<8||a.reason.length>240)fail('InvalidFeedback');
   run('INSERT INTO testing_reports VALUES(?,?,?,?,?,?,?,?,?,?)',randomUUID(),a.actor,a.name,'feedback',a.reason,now,'open','','','');return {};
  }
  return undefined;
 }
 return {state,action,testRoom};
}
