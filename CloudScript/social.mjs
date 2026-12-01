import {randomUUID} from 'node:crypto';
export function createSocial(db){
 db.exec(`CREATE TABLE IF NOT EXISTS parties(id TEXT PRIMARY KEY,leader TEXT,room TEXT DEFAULT '');CREATE TABLE IF NOT EXISTS party_members(actor TEXT PRIMARY KEY,party TEXT,stamp INTEGER);CREATE TABLE IF NOT EXISTS party_invites(id TEXT PRIMARY KEY,party TEXT,actor TEXT,target TEXT,expires INTEGER,UNIQUE(party,target));`);
 const get=(s,...a)=>db.prepare(s).get(...a),all=(s,...a)=>db.prepare(s).all(...a),run=(s,...a)=>db.prepare(s).run(...a),fail=m=>{throw Object.assign(new Error(m),{publicCode:m});};
 function state(a,now){
  run('DELETE FROM party_invites WHERE expires<?',now);
  const membership=get('SELECT party FROM party_members WHERE actor=?',a.actor),party=membership?get('SELECT * FROM parties WHERE id=?',membership.party):null;
  if(party)party.members=all('SELECT m.actor,p.name,m.stamp,p.stamp seen FROM party_members m LEFT JOIN profiles p ON p.id=m.actor WHERE party=? ORDER BY m.stamp',party.id).map(m=>({...m,online:m.seen>now-90000}));
  return {party,invites:all('SELECT i.id,i.expires,p.name FROM party_invites i LEFT JOIN profiles p ON p.id=i.actor WHERE target=? AND expires>? ORDER BY expires DESC LIMIT 10',a.actor,now)};
 }
 function action(a,now){
  if(!a.action.startsWith('party.'))return undefined;
  let member=get('SELECT party FROM party_members WHERE actor=?',a.actor),party=member?get('SELECT * FROM parties WHERE id=?',member.party):null;
  if(a.action==='party.invite'){
   if(!/^[A-Fa-f0-9]{1,64}$/.test(a.target||'')||a.target===a.actor)fail('InvalidTarget');
   if(!party){party={id:randomUUID(),leader:a.actor};run('INSERT INTO parties VALUES(?,?,?)',party.id,a.actor,'');run('INSERT INTO party_members VALUES(?,?,?)',a.actor,party.id,now);}
   if(party.leader!==a.actor)fail('PartyLeaderRequired');
   if(get('SELECT count(*) n FROM party_members WHERE party=?',party.id).n>=10)fail('PartyFull');
   if(get('SELECT 1 FROM party_members WHERE actor=?',a.target))fail('PlayerAlreadyInParty');
   run('INSERT OR REPLACE INTO party_invites VALUES(?,?,?,?,?)',randomUUID(),party.id,a.actor,a.target,now+300000);
  }else if(a.action==='party.accept'||a.action==='party.decline'){
   const invite=get('SELECT * FROM party_invites WHERE id=? AND target=? AND expires>?',a.invite,a.actor,now);if(!invite)fail('InviteExpired');
   if(a.action==='party.accept'){if(member)fail('LeaveCurrentPartyFirst');if(!get('SELECT 1 FROM parties WHERE id=?',invite.party))fail('InviteExpired');if(get('SELECT count(*) n FROM party_members WHERE party=?',invite.party).n>=10)fail('PartyFull');run('INSERT INTO party_members VALUES(?,?,?)',a.actor,invite.party,now);}
   run('DELETE FROM party_invites WHERE id=?',invite.id);
  }else if(a.action==='party.leave'){
   if(!party)fail('NotInParty');run('DELETE FROM party_members WHERE actor=?',a.actor);const next=get('SELECT actor FROM party_members WHERE party=? ORDER BY stamp LIMIT 1',party.id);
   if(!next){run('DELETE FROM parties WHERE id=?',party.id);run('DELETE FROM party_invites WHERE party=?',party.id);}else if(party.leader===a.actor)run('UPDATE parties SET leader=? WHERE id=?',next.actor,party.id);
  }else if(a.action==='party.room'){
   if(!party||party.leader!==a.actor)fail('PartyLeaderRequired');if(!a.room||a.room.length>64)fail('JoinRoomFirst');run('UPDATE parties SET room=? WHERE id=?',a.room,party.id);
  }else fail('UnsupportedAction');
  return {social:state(a,now)};
 }
 return {state,action};
}
