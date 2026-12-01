import {randomUUID} from 'node:crypto';
export function createOSApplications(db){
 db.exec(`CREATE TABLE IF NOT EXISTS os_daily(actor TEXT,day TEXT,request TEXT,state TEXT,amount INTEGER,PRIMARY KEY(actor,day));CREATE UNIQUE INDEX IF NOT EXISTS os_daily_request ON os_daily(actor,request);CREATE TABLE IF NOT EXISTS os_invites(id TEXT PRIMARY KEY,actor TEXT,name TEXT,target TEXT,state TEXT,stamp INTEGER);CREATE TABLE IF NOT EXISTS os_privacy(actor TEXT PRIMARY KEY,requests INTEGER);CREATE TABLE IF NOT EXISTS os_blocks(actor TEXT,target TEXT,PRIMARY KEY(actor,target));CREATE TABLE IF NOT EXISTS os_rate(actor TEXT PRIMARY KEY,stamp INTEGER,count INTEGER);`);
 const get=(sql,...args)=>db.prepare(sql).get(...args),run=(sql,...args)=>db.prepare(sql).run(...args),all=(sql,...args)=>db.prepare(sql).all(...args);
 const fail=code=>{throw Object.assign(new Error(code),{publicCode:code});};
 return function(a,now=Date.now()){
  if(!/^[A-F0-9]{1,32}$/.test(a.actor))fail('InvalidActor');const day=new Date(now).toISOString().slice(0,10);
  if(a.operation==='session'){run('DELETE FROM os_invites WHERE stamp<?',now-7*86400000);return {daily:get('SELECT state,amount FROM os_daily WHERE actor=? AND day=?',a.actor,day)||null,requests:all('SELECT id,actor,name FROM os_invites WHERE target=? AND state=? ORDER BY stamp DESC LIMIT 30',a.actor,'pending'),allowRequests:get('SELECT requests FROM os_privacy WHERE actor=?',a.actor)?.requests!==0};}
  if(!/^[a-f0-9]{32}$/.test(a.request))fail('InvalidRequest');
  const rate=get('SELECT stamp,count FROM os_rate WHERE actor=?',a.actor);if(rate&&now-rate.stamp<60000&&rate.count>=12)fail('RateLimited');run('INSERT OR REPLACE INTO os_rate VALUES(?,?,?)',a.actor,rate&&now-rate.stamp<60000?rate.stamp:now,rate&&now-rate.stamp<60000?rate.count+1:1);
  if(a.operation==='daily.reserve'){
   if(!Number.isInteger(a.amount)||a.amount<1||a.amount>1000)fail('DailyUnavailable');
   if(get('SELECT 1 FROM os_daily WHERE actor=? AND day=?',a.actor,day))fail('DailyAlreadyClaimedOrPending');
   run('INSERT INTO os_daily VALUES(?,?,?,?,?)',a.actor,day,a.request,'reserved',a.amount);return {amount:a.amount};
  }
  if(a.operation==='daily.complete'){if(!['applied','needs_review'].includes(a.state))fail('InvalidState');run('UPDATE os_daily SET state=? WHERE actor=? AND request=? AND state=?',a.state,a.actor,a.request,'reserved');return {};}
  if(a.operation==='privacy'){if(typeof a.enabled!=='boolean')fail('InvalidPrivacy');run('INSERT OR REPLACE INTO os_privacy VALUES(?,?)',a.actor,a.enabled?1:0);return {};}
  if(a.operation==='friend.reply'){
   const invite=get('SELECT * FROM os_invites WHERE id=? AND target=? AND state=? AND stamp>?',a.invite,a.actor,'pending',now-7*86400000);if(!invite)fail('InviteExpired');run('UPDATE os_invites SET state=? WHERE id=?',a.accept?'accepted':'declined',invite.id);return {friend:a.accept?invite.actor:null};
  }
  if(!/^[A-F0-9]{1,32}$/.test(a.target)||a.target===a.actor)fail('InvalidTarget');
  if(a.operation==='block'){run('INSERT OR IGNORE INTO os_blocks VALUES(?,?)',a.actor,a.target);run('UPDATE os_invites SET state=? WHERE (actor=? AND target=?) OR (actor=? AND target=?)','blocked',a.actor,a.target,a.target,a.actor);return {};}
  if(a.operation==='friend.request'){
   if(get('SELECT requests FROM os_privacy WHERE actor=?',a.target)?.requests===0||get('SELECT 1 FROM os_blocks WHERE (actor=? AND target=?) OR (actor=? AND target=?)',a.actor,a.target,a.target,a.actor))fail('RequestsUnavailable');
   if(get('SELECT COUNT(*) n FROM os_invites WHERE actor=? AND state=?',a.actor,'pending').n>=20||get('SELECT COUNT(*) n FROM os_invites WHERE target=? AND state=?',a.target,'pending').n>=30)fail('InviteLimit');
   if(get('SELECT 1 FROM os_invites WHERE actor=? AND target=? AND state=?',a.actor,a.target,'pending'))fail('InviteAlreadyPending');run('INSERT INTO os_invites VALUES(?,?,?,?,?,?)',randomUUID(),a.actor,a.name,a.target,'pending',now);return {};
  }
  fail('UnknownAction');
 };
}
