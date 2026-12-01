import { randomUUID } from 'node:crypto';
import {createSocial} from './social.mjs';
import {createStaffWorld} from './staff-world.mjs';

export function createControl(db) {
    db.exec(`CREATE TABLE IF NOT EXISTS profiles(id TEXT PRIMARY KEY,name TEXT,role TEXT,stamp INTEGER,room TEXT DEFAULT '');
CREATE TABLE IF NOT EXISTS control_audit(id INTEGER PRIMARY KEY,actor TEXT,name TEXT,operation TEXT,target TEXT,reason TEXT,stamp INTEGER,result TEXT,request TEXT,UNIQUE(actor,request));
CREATE TABLE IF NOT EXISTS announcements(id TEXT PRIMARY KEY,actor TEXT,scope TEXT,target TEXT,title TEXT,message TEXT,style TEXT,color TEXT,duration INTEGER,sound INTEGER,stamp INTEGER);
CREATE TABLE IF NOT EXISTS world_objects(id TEXT PRIMARY KEY,room TEXT,prefab TEXT,owner TEXT,pose TEXT,stamp INTEGER);
CREATE TABLE IF NOT EXISTS control_policy(id INTEGER PRIMARY KEY CHECK(id=1),maintenance INTEGER,beta INTEGER,message TEXT);
CREATE TABLE IF NOT EXISTS testing_reports(id TEXT PRIMARY KEY,actor TEXT,name TEXT,kind TEXT,message TEXT,stamp INTEGER,state TEXT,reviewer TEXT,target TEXT DEFAULT '',target_name TEXT DEFAULT '');
CREATE TABLE IF NOT EXISTS control_attempts(actor TEXT,stamp INTEGER);
CREATE INDEX IF NOT EXISTS control_attempt_time ON control_attempts(actor,stamp);
CREATE TABLE IF NOT EXISTS control_settings(id INTEGER PRIMARY KEY CHECK(id=1),testing_rooms TEXT,baseline_maintenance INTEGER DEFAULT 0,baseline_beta INTEGER DEFAULT 0);`);
    for(const [table,column,type] of [['control_settings','baseline_maintenance','INTEGER DEFAULT 0'],['control_settings','baseline_beta','INTEGER DEFAULT 0'],['world_objects','triangles','INTEGER DEFAULT 5000'],['world_objects','scale',"TEXT DEFAULT '[1,1,1]'"],['profiles','room',"TEXT DEFAULT ''"],['testing_reports','target',"TEXT DEFAULT ''"],['testing_reports','target_name',"TEXT DEFAULT ''"]])if(!db.prepare('PRAGMA table_info('+table+')').all().some(c=>c.name===column))db.exec('ALTER TABLE '+table+' ADD COLUMN '+column+' '+type);
    const social=createSocial(db),staffWorld=createStaffWorld(db);
    const get=(sql,...a)=>db.prepare(sql).get(...a),all=(sql,...a)=>db.prepare(sql).all(...a),run=(sql,...a)=>db.prepare(sql).run(...a);
    const error=code=>{throw Object.assign(new Error(code),{publicCode:code});};
    const text=(v,n,min=0)=>typeof v==='string'&&v.length>=min&&v.length<=n&&!/[\x00-\x1f\x7f]/.test(v);
    const ranks={Player:0,BetaTester:1,Moderator:2,Admin:3,Developer:4,Owner:5};
    const owner=a=>a.role==='Owner',developer=a=>ranks[a.role]>=4,moderator=a=>ranks[a.role]>=2;
    const testing=a=>ranks[a.role]>=1;
    const secure=()=>process.env.MOKRA_VERIFIED_MEMBERSHIP==='true'&&/^https:\/\//.test(process.env.MOKRA_EVICTION_URL||'')&&(process.env.MOKRA_EVICTION_KEY||'').length>=32;
    function transaction(fn){db.exec('BEGIN IMMEDIATE');try{const value=fn();db.exec('COMMIT');return value;}catch(e){db.exec('ROLLBACK');throw e;}}
    function reserve(a,now){
        if(!/^[a-f0-9]{32}$/.test(a.request||''))error('InvalidRequest');
        if(get('SELECT 1 FROM control_audit WHERE actor=? AND request=?',a.actor,a.request))error('AlreadySubmitted');
        if(get('SELECT count(*) n FROM control_audit WHERE actor=? AND stamp>?',a.actor,now-60000).n>=12)error('RateLimited');
        run('INSERT INTO control_audit(actor,name,operation,target,reason,stamp,result,request) VALUES(?,?,?,?,?,?,?,?)',a.actor,a.name,a.action,a.target||a.room||'',a.reason||'',now,'reserved',a.request);
    }
    function validatePose(p){if(!Array.isArray(p)||p.length!==7||p.some(n=>typeof n!=='number'||!Number.isFinite(n)||Math.abs(n)>10000))error('InvalidPose');const length=p.slice(3).reduce((n,x)=>n+x*x,0);if(length<.95||length>1.05)error('InvalidPose');}
    function permitted(a){
        if(['bug','reports.submit'].includes(a.action))return testing(a)||a.action==='reports.submit';
        if(['spawn','move','remove','duplicate','scale','debug','testing'].includes(a.action))return developer(a);
        if(a.action==='announce')return ranks[a.role]>=3;
        if(a.action.startsWith('party.')||a.action==='teleport.reply')return true;
        if(['warn','teleport.request'].includes(a.action))return moderator(a);
        if(['test.grant','platform','feedback','punch','test.teleport'].includes(a.action))return a.action==='feedback'?testing(a):ranks[a.role]>=3;
        if(['ban','kick','reports.review','history','players'].includes(a.action))return moderator(a);
        if(a.action==='room.lock')return ranks[a.role]>=3;
        if(a.action==='cleanup')return ranks[a.role]>=3;
        return owner(a);
    }
    return async function control(a,now=Date.now()){
        if(!/^[A-Fa-f0-9]{1,64}$/.test(a.actor||'')||!Object.hasOwn(ranks,a.role)||!text(a.name,25))error('InvalidIdentity');
        if(!text(a.room||'',64))error('InvalidRoom');
        if(a.operation==='session'){
            run('INSERT OR REPLACE INTO profiles VALUES(?,?,?,?,?)',a.actor,a.name,a.role,now,a.room||'');
            if(a.room)run('UPDATE members SET stamp=? WHERE actor=? AND room=?',now,a.actor,a.room);
            run('INSERT OR REPLACE INTO control_settings VALUES(1,?,?,?)',JSON.stringify((a.testingRooms||[]).filter(r=>text(r,64,1)).slice(0,20)),a.baselineMaintenance?1:0,a.baselineBeta?1:0);
            run('DELETE FROM world_objects WHERE stamp<?',now-86400000);
            run('DELETE FROM control_attempts WHERE stamp<?',now-60000);
            const policy=get('SELECT * FROM control_policy WHERE id=1')||{maintenance:0,beta:0,message:''};
            const notices=all('SELECT * FROM announcements WHERE stamp+max(duration*1000,15000)>? AND (scope=? OR scope=? AND target=? OR scope=? AND target=?) ORDER BY stamp DESC LIMIT 20',now,'global','room',a.room||'','player',a.actor);
            return {...staffWorld.state(a,now),social:social.state(a,now),policy,notices,objects:a.room?all('SELECT * FROM world_objects WHERE room=? ORDER BY stamp LIMIT 40',a.room):[],restriction:get('SELECT expires,reason FROM restrictions WHERE actor=? AND (room=? OR room=?) AND expires>?',a.actor,a.room||'','',now)||null,
                secureRoomControls:secure(),testing:testing(a),upcoming:testing(a)?String(a.upcoming||"").slice(0,2000):"",testingRooms:testing(a)&&process.env.MOKRA_VERIFIED_MEMBERSHIP==='true'?a.testingRooms||[]:[],prefabs:a.registry||[]};
        }
        if(a.operation==='panel'){
            if(!testing(a))error('Forbidden');
            return {development:testing(a)?all('SELECT title,message,style,stamp FROM announcements WHERE style IN (\'update\',\'event\') AND (scope=\'global\' OR scope=\'room\' AND target=? OR scope=\'player\' AND target=?) ORDER BY stamp DESC LIMIT 30',a.room||'',a.actor):[],staff:all('SELECT name,role FROM profiles WHERE role<>? AND stamp>? ORDER BY role,name LIMIT 100','Player',now-86400000),players:moderator(a)?all('SELECT name,role,stamp,room FROM profiles WHERE stamp>? AND (room=? OR ?=1) ORDER BY name LIMIT 100',now-120000,a.room||'',owner(a)?1:0):[],reports:moderator(a)?all('SELECT * FROM testing_reports ORDER BY stamp DESC LIMIT 50'):all('SELECT * FROM testing_reports WHERE actor=? ORDER BY stamp DESC LIMIT 20',a.actor),history:moderator(a)?all(`SELECT control_audit.name,operation,COALESCE(profiles.name,'') target_name,reason,control_audit.stamp,result FROM control_audit LEFT JOIN profiles ON profiles.id=control_audit.target ORDER BY control_audit.stamp DESC LIMIT 100`):[],announcements:developer(a)?all('SELECT * FROM announcements ORDER BY stamp DESC LIMIT 50'):[],secureRoomControls:secure()};
        }
        if(a.operation==='complete'){
            if(!['applied','needs_review'].includes(a.result))error('InvalidReceipt');run('UPDATE control_audit SET result=? WHERE actor=? AND request=? AND result=?',a.result,a.actor,a.request,'reserved');return {};
        }
        if(!/^[a-f0-9]{32}$/.test(a.request||''))error('InvalidRequest');
        if(get('SELECT count(*) n FROM control_attempts WHERE actor=? AND stamp>?',a.actor,now-60000).n>=24)error('RateLimited');
        run('INSERT INTO control_attempts VALUES(?,?)',a.actor,now);
        if(a.operation==='reject'){run('INSERT OR IGNORE INTO control_audit(actor,name,operation,target,reason,stamp,result,request) VALUES(?,?,?,?,?,?,?,?)',a.actor,a.name,String(a.action||'').slice(0,40),'','Request rejected',now,'denied',a.request);return {};}
        if(!permitted(a)){run('INSERT OR IGNORE INTO control_audit(actor,name,operation,target,reason,stamp,result,request) VALUES(?,?,?,?,?,?,?,?)',a.actor,a.name,String(a.action||'').slice(0,40),'','',now,'denied',a.request);error('Forbidden');}
        if(!text(a.reason||'',240)||!text(a.target||'',64))error('InvalidFields');
        if(a.operation==='reserve')return transaction(()=>{reserve(a,now);return {reserved:true};});
        if(a.operation!=='action')error('InvalidOperation');
        if(['kick','shutdown','room.lock'].includes(a.action)){
            if(!secure()||!a.room)error('SecureRoomControlsUnavailable');
            if(!text(a.reason,240,4))error('ReasonRequired');
            if(a.action==='kick'&&!get('SELECT 1 FROM members WHERE actor=? AND room=? AND stamp>?',a.target,a.room,now-110000))error('PlayerNotInVerifiedRoom');
            transaction(()=>reserve(a,now));
            try{const reply=await fetch(process.env.MOKRA_EVICTION_URL,{method:'POST',headers:{'content-type':'application/json','authorization':'Bearer '+process.env.MOKRA_EVICTION_KEY},body:JSON.stringify({action:a.action,room:a.room,target:a.target,request:a.request,reason:a.reason,enabled:a.enabled===true}),signal:AbortSignal.timeout(5000)});if(!reply.ok)throw new Error('EvictionRejected');run('UPDATE control_audit SET result=? WHERE actor=? AND request=?','applied',a.actor,a.request);return {};}
            catch(e){run('UPDATE control_audit SET result=? WHERE actor=? AND request=?','needs_review',a.actor,a.request);error('ActionNeedsReview');}
        }
        transaction(()=>reserve(a,now));
        try{return transaction(()=>{
            const extra=social.action(a,now)??staffWorld.action(a,now);if(extra!==undefined){run('UPDATE control_audit SET result=? WHERE actor=? AND request=?','applied',a.actor,a.request);return extra;}
            if(a.action==='announce'){
                const n=a.notice;if(n?.scope==='global'&&!developer(a))error('Forbidden');if(!n||!['global','room','player'].includes(n.scope)||!text(n.title,60,1)||!text(n.message,400,1)||!['information','warning','emergency','event','update'].includes(n.style)||!/^#[a-fA-F0-9]{6}$/.test(n.color)||!Number.isInteger(n.duration)||n.duration<3||n.duration>120||n.scope==='room'&&!a.room||n.scope==='player'&&!a.target)error('InvalidAnnouncement');
                run('INSERT INTO announcements VALUES(?,?,?,?,?,?,?,?,?,?,?)',randomUUID(),a.actor,n.scope,n.scope==='global'?'':n.scope==='room'?a.room:a.target,n.title,n.message,n.style,n.color,n.duration,n.sound?1:0,now);
                run('DELETE FROM announcements WHERE stamp<?',now-7*86400000);
            }else if(['spawn','platform','duplicate'].includes(a.action)){
                let original=null;
                if(a.action==='platform'&&(!staffWorld.testRoom(a,now)||ranks[a.role]<3||!a.definition?.testingOnly))error('VerifiedTestingRoomRequired');
                if(a.action==='duplicate'){original=get('SELECT * FROM world_objects WHERE id=? AND room=?',a.object,a.room);if(!original||original.owner!==a.actor&&!owner(a))error('ObjectOwnership');a.prefab=original.prefab;a.pose=JSON.parse(original.pose);a.pose[0]+=1;}
                if(!a.room||!Array.isArray(a.registry)||!a.registry.includes(a.prefab))error('UnregisteredPrefab');if(a.revision>=7&&!original&&(!a.definition||a.definition.id!==a.prefab||!Number.isInteger(a.definition.triangles)))error('PrefabDefinitionRequired');validatePose(a.pose);
                const quantity=a.quantity??1;if(!Number.isInteger(quantity)||quantity<1||quantity>5)error('InvalidQuantity');
                const triangles=original?.triangles||a.definition?.triangles||5000;if(!Number.isInteger(triangles)||triangles<1||triangles>15000)error('PrefabBudgetExceeded');
                if(get('SELECT count(*) n FROM world_objects WHERE room=?',a.room).n+quantity>40||get('SELECT count(*) n FROM world_objects WHERE room=? AND owner=?',a.room,a.actor).n+quantity>15||get('SELECT COALESCE(sum(triangles),0) n FROM world_objects WHERE room=?',a.room).n+triangles*quantity>180000)error('ObjectLimit');
                for(let i=0;i<quantity;i++){const pose=a.pose.slice();pose[0]+=i*1.5;run('INSERT INTO world_objects(id,room,prefab,owner,pose,stamp,triangles,scale) VALUES(?,?,?,?,?,?,?,?)',randomUUID(),a.room,a.prefab,a.actor,JSON.stringify(pose),now,triangles,original?.scale||'[1,1,1]');}
            }else if(['move','remove','scale'].includes(a.action)){
                const object=get('SELECT * FROM world_objects WHERE id=? AND room=?',a.object,a.room);if(!object||object.owner!==a.actor&&!owner(a))error('ObjectOwnership');
                if(a.action==='remove')run('DELETE FROM world_objects WHERE id=?',object.id);
                else if(a.action==='scale'){if(!Array.isArray(a.scale)||a.scale.length!==3||a.scale.some(n=>typeof n!=='number'||!Number.isFinite(n)||n<.1||n>3))error('InvalidScale');run('UPDATE world_objects SET scale=?,stamp=? WHERE id=?',JSON.stringify(a.scale),now,object.id);}
                else{validatePose(a.pose);run('UPDATE world_objects SET pose=?,stamp=? WHERE id=?',JSON.stringify(a.pose),now,object.id);}
            }else if(a.action==='cleanup'){
                if(!a.room)error('InvalidRoom');if(ranks[a.role]<4&&!staffWorld.testRoom(a,now))error('VerifiedTestingRoomRequired');
                if(owner(a)||ranks[a.role]===3)run('DELETE FROM world_objects WHERE room=?',a.room);else run('DELETE FROM world_objects WHERE room=? AND owner=?',a.room,a.actor);
            }
            else if(a.action==='maintenance'||a.action==='beta'){if(!text(a.reason,240,4)||typeof a.enabled!=='boolean')error('ReasonRequired');const p=get('SELECT * FROM control_policy WHERE id=1')||{maintenance:0,beta:0,message:''};p[a.action]=a.enabled===true?1:0;run('INSERT OR REPLACE INTO control_policy VALUES(1,?,?,?)',p.maintenance,p.beta,a.reason||'');}
            else if(a.action==='bug'||a.action==='reports.submit'){if(!text(a.reason,240,8))error('ReportTooShort');if(a.action==='reports.submit'&&(!/^[A-F0-9]{1,64}$/.test(a.target||'')||!text(a.targetName,25,1)||a.target===a.actor))error('InvalidTarget');run('INSERT INTO testing_reports VALUES(?,?,?,?,?,?,?,?,?,?)',randomUUID(),a.actor,a.name,a.action,a.reason,now,'open','',a.target||'',a.targetName||'');}
            else if(a.action==='reports.review'){if(ranks[a.role]<3)error('Forbidden');if(!text(a.report,64,1))error('InvalidReport');if(!run('UPDATE testing_reports SET state=?,reviewer=? WHERE id=? AND state=?','reviewed',a.actor,a.report,'open').changes)error('ReportNotOpen');}
            else error('UnsupportedAction');
            run('UPDATE control_audit SET result=? WHERE actor=? AND request=?','applied',a.actor,a.request);
            run('DELETE FROM world_objects WHERE stamp<?',now-86400000);
            return {};
        });}catch(e){run('UPDATE control_audit SET result=? WHERE actor=? AND request=?','rejected:'+String(e.publicCode||'Failure').slice(0,60),a.actor,a.request);throw e;}
    };
}
