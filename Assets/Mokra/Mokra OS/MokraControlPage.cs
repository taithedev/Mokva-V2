using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace Mokra {
    public sealed partial class MokraWardrobe {
        #region Control State
        string staffCategory="",controlTab="players",controlAction="ban",controlUser="",controlReason="",controlAmount="24",controlItem="";
        string controlMessage="",controlTitle="",controlColor="999",controlScope="global",controlStyle="information",controlDuration="8";
        string configBulletin="";string spawnSearch="",selectedObject="",controlReviewKey="",controlNotice="";
        bool controlSound,policyValue,controlReviewed,controlHistoryNotices;
        int controlPage,expressionIndex,testingCosmetic,testingMaterial;
        float controlReviewUntil;int spawnQuantity=1;float spawnScale=1;
        MokraSpawnRegistry.Entry spawnSelected;
        MokraObjectPreview propPreview;
        void ControlEntry(int row,string label,string current,Action<string> setter,int limit=140){
            ui.Button(new Rect(258,237+row*61,885,52),label+" / "+current,()=>BeginEntry(label,current,limit,MokraOS.Screen.Staff,text=>{setter(text);controlReviewed=false;controlNotice="";Invalidate();}));
        }
        #endregion
        #region Staff Navigation
        void ControlPage(){
            Title(services.RankLabel+" / RANK "+services.Rank,controlNotice.Length>0?controlNotice:services.Feedback.Length>0?services.Feedback:services.ControlVersion<6?"Staff verified / online tools need configuration":"");
            string[] tabs={"mods","players","staff","development","moderation","reports","history","announcements","objects","policies","powers","testing"};
            var visible=tabs.Where(t=>t=="mods"&&services.IsStaff||t=="development"&&services.Permission("TestingMenu")||t=="powers"&&services.Permission("TestingPowers")||t=="testing"||t=="staff"||t=="players"&&services.Permission("ModeratorMenu")||t=="moderation"&&services.Permission("BanPlayers")||t=="reports"&&services.Permission("ViewReports")||t=="history"&&(services.Permission("ViewHistory")||services.Permission("Announcements"))||t=="announcements"&&services.Permission("Announcements")||t=="objects"&&services.Permission("SpawnObjects")||t=="policies"&&services.Permission("PolicyManagement")).ToArray();
            var categories=new[]{"Beta Tester","Moderation","Administration","Development","Owner"}.Where(c=>services.Permission(c=="Beta Tester"?"TestingMenu":c=="Moderation"?"ModeratorMenu":c=="Administration"?"AdminMenu":c=="Development"?"DeveloperMenu":"OwnerMenu")).ToArray();
            if(!categories.Contains(staffCategory))staffCategory=categories.LastOrDefault()??"Beta Tester";
            for(int i=0;i<categories.Length;i++){string category=categories[i];ui.Button(new Rect(40,232+i*33,185,30),(category=="Administration"?"ADMIN":category=="Development"?"DEVELOPER":category=="Beta Tester"?"BETA TESTER":category.ToUpperInvariant()),()=>{staffCategory=category;controlTab="";controlPage=0;Invalidate();},staffCategory==category);}
            string[] group=staffCategory=="Beta Tester"?new[]{"development","testing"}:staffCategory=="Moderation"?new[]{"players","moderation","reports"}:staffCategory=="Administration"?new[]{"announcements","history","powers","mods"}:staffCategory=="Development"?new[]{"objects","testing"}:new[]{"staff","moderation","policies","mods"};
            visible=visible.Where(group.Contains).ToArray();
            if(!visible.Contains(controlTab))controlTab=visible.FirstOrDefault()??"testing";
            for(int i=0;i<visible.Length;i++){string tab=visible[i];ui.Button(new Rect(40,420+i*33,185,30),tab=="development"?"DEV NOTES":tab=="moderation"?"ACTIONS":tab.ToUpperInvariant(),()=>{controlTab=tab;controlPage=0;controlNotice="";services.RefreshControlPanel();Invalidate();},controlTab==tab);}
            ui.Button(new Rect(40,620,185,40),"REFRESH",()=>{services.Refresh();services.RefreshControlPanel();});
            switch(controlTab){
                case "mods":DrawMods();break;
                case "players":ControlPlayers();break;
                case "powers":ControlPowers();break;
                case "moderation":ControlModeration();break;
                case "announcements":ControlAnnouncements();break;
                case "objects":ControlObjects();break;
                case "policies":ControlPolicies();break;
                case "testing":ControlTesting();break;
                default:ControlRecords();break;
            }
        }
        #endregion
        #region Moderation
        void ControlModeration(){
            string[] actions={"ban","permanent","unban","credits","grant","revoke","kick","shutdown","room.lock","warn","credits.revoke"};
            var allowed=actions.Where(a=>a=="warn"&&services.Permission("WarnPlayers")||a=="credits.revoke"&&services.Permission("RevokeCredits")||a=="ban"&&services.Permission("BanPlayers")||a=="permanent"&&services.Permission("PermanentBans")||a=="unban"&&services.Permission("UnbanPlayers")||a=="credits"&&services.Permission("GrantCredits")||(a=="grant"||a=="revoke")&&services.Permission("GrantCosmetics")||(a=="kick"||a=="shutdown"||a=="room.lock")&&(bool?)services.ControlState["secureRoomControls"]==true&&(a!="shutdown"||services.Permission("ShutdownRooms"))&&(a!="room.lock"||services.Permission("RoomAdministration"))).ToArray();
            if(!allowed.Contains(controlAction)&&allowed.Length>0)controlAction=allowed[0];
            ui.Button(new Rect(258,237,885,52),"ACTION / "+controlAction.ToUpperInvariant(),()=>{controlAction=allowed[(Array.IndexOf(allowed,controlAction)+1)%allowed.Length];controlReviewed=false;Invalidate();},enabled:allowed.Length>0);
            ControlEntry(1,"PLAYER USERNAME",controlUser,v=>controlUser=v,25);
            ControlEntry(2,"REASON",controlReason,v=>controlReason=v);
            ControlEntry(3,controlAction=="ban"?"HOURS":"AMOUNT",controlAmount,v=>controlAmount=v,8);
            if(controlAction=="room.lock")ui.Button(new Rect(258,481,885,52),policyValue?"ADMISSION / CLOSE":"ADMISSION / OPEN",()=>{policyValue=!policyValue;controlReviewed=false;Invalidate();});
            else ControlEntry(4,"COSMETIC ITEM",controlItem,v=>controlItem=v,80);
            string label=controlReviewed&&Time.unscaledTime<controlReviewUntil?"CONFIRM REQUEST":"REVIEW REQUEST";
            ui.Button(new Rect(258,552,430,60),label,()=>ResolveControl(controlAction,new JObject{["Reason"]=controlReason,["DurationInHours"]=int.TryParse(controlAmount,out int hours)?hours:0,["Amount"]=int.TryParse(controlAmount,out int amount)?amount:0,["ItemId"]=controlItem,["Enabled"]=policyValue}),enabled:allowed.Contains(controlAction)&&controlReason.Trim().Length>=4&&!services.Busy);
            ui.Label(new Rect(258,620,885,38),"Room controls appear only when secure server support is available.",18);
        }
        void ResolveControl(string action,JObject args){
            string key=action+"|"+controlUser+"|"+args.ToString(Newtonsoft.Json.Formatting.None);
            if(action=="shutdown"||action=="room.lock"){
                if(!ReviewControl(key,"Review this room and the reason, then confirm."))return;
                AskConfirmation(action.ToUpperInvariant()+" / "+(rooms?rooms.RoomName:"ROOM"),()=>services.ControlAction(action,args));return;
            }
            Account.ResolvePlayerName(controlUser,(id,name,error)=>{
                if(error!=null){controlNotice="Username could not be verified. Check the exact spelling.";controlReviewed=false;Invalidate();return;}
                if(action!="announce"&&!ReviewControl(key,"Verified "+name+". Review the action and reason, then confirm."))return;
                args["TargetPlayFabId"]=id;args["ExpectedName"]=name;AskConfirmation(action.ToUpperInvariant()+" / "+name,()=>services.ControlAction(action,args));
            });
        }
        bool ReviewControl(string key,string message){
            if(!controlReviewed||controlReviewKey!=key||Time.unscaledTime>controlReviewUntil){controlReviewKey=key;controlReviewed=true;controlReviewUntil=Time.unscaledTime+15;controlNotice=message;Invalidate();return false;}
            controlReviewed=false;controlNotice="";return true;
        }
        #endregion
        #region Announcements
        JObject DraftNotice()=>new JObject{["title"]=controlTitle,["message"]=controlMessage,["scope"]=controlScope,["style"]=controlStyle,["color"]=NoticeColorCode(),["duration"]=int.TryParse(controlDuration,out int duration)?duration:8,["sound"]=controlSound};
        string NoticeColorCode(){if(controlColor.Length!=3||controlColor.Any(c=>c<'0'||c>'9'))return "#FFFFFF";return "#"+string.Concat(controlColor.Select(c=>Mathf.RoundToInt((c-'0')*255f/9).ToString("X2")));}
        void ControlAnnouncements(){
            if(!services.Permission("GlobalAnnouncements")&&controlScope=="global")controlScope="room";
            ControlEntry(0,"TITLE",controlTitle,v=>controlTitle=v,60);
            ControlEntry(1,"MESSAGE",controlMessage,v=>controlMessage=v,400);
            ui.Button(new Rect(258,359,280,52),"SCOPE / "+controlScope,()=>{controlScope=controlScope=="global"?"room":controlScope=="room"?"player":services.Permission("GlobalAnnouncements")?"global":"room";Invalidate();});
            ui.Button(new Rect(553,359,280,52),controlStyle,()=>{string[] styles={"information","warning","emergency","event","update"};controlStyle=styles[(Array.IndexOf(styles,controlStyle)+1)%styles.Length];Invalidate();});
            ui.Button(new Rect(848,359,295,52),controlSound?"SOUND ON":"SOUND OFF",()=>{controlSound=!controlSound;Invalidate();});
            ControlEntry(3,"TARGET USERNAME",controlUser,v=>controlUser=v,25);
            ControlEntry(4,"COLOR CODE RGB / 0-9",controlColor,v=>controlColor=v,3);
            ControlEntry(5,"DURATION SECONDS / 3-120",controlDuration,v=>controlDuration=v,3);
            ui.Button(new Rect(258,613,430,45),"PREVIEW",()=>{var notice=DraftNotice();notice["sound"]=controlSound?1:0;services.GetComponent<MokraNotices>()?.Receive(notice);});
            ui.Button(new Rect(713,613,430,45),"SEND ANNOUNCEMENT",()=>{var args=new JObject{["Notice"]=DraftNotice()};if(controlScope=="player")ResolveControl("announce",args);else services.ControlAction("announce",args);},enabled:controlTitle.Trim().Length>0&&controlMessage.Trim().Length>0&&controlColor.Length==3&&controlColor.All(char.IsDigit)&&int.TryParse(controlDuration,out int seconds)&&seconds>=3&&seconds<=120&&(controlScope!="room"||rooms&&rooms.InRoom)&&(controlScope!="player"||controlUser.Length>=3)&&!services.Busy);
        }
        #endregion
        #region Equipment
        static JArray ControlPose(Vector3 p,Quaternion q)=>new JArray(p.x,p.y,p.z,q.x,q.y,q.z,q.w);
        Vector3 EquipmentPosition(){
            Vector3 p=viewCamera.transform.position+Vector3.ProjectOnPlane(viewCamera.transform.forward,Vector3.up).normalized*2;
            if(Physics.Raycast(p,Vector3.down,out var hit,5,1,QueryTriggerInteraction.Ignore))p.y=hit.point.y+.03f;
            return p;
        }
        void ControlObjects(){
            var registry=services.registry?services.registry:Resources.Load<MokraSpawnRegistry>("MokraSpawnRegistry");
            ControlEntry(0,"SEARCH",spawnSearch,v=>{spawnSearch=v;controlPage=0;},60);
            var approved=(services.ControlState["prefabs"] as JArray)?.Values<string>().ToArray()??Array.Empty<string>();
            var entries=registry?registry.entries.Where(e=>approved.Contains(e.id)&&(e.category+" "+e.label+" "+e.path).IndexOf(spawnSearch,StringComparison.OrdinalIgnoreCase)>=0).ToArray():Array.Empty<MokraSpawnRegistry.Entry>();
            controlPage=Mathf.Clamp(controlPage,0,Mathf.Max(0,(entries.Length-1)/4));
            for(int i=0;i<4&&controlPage*4+i<entries.Length;i++){
                var entry=entries[controlPage*4+i];ui.Button(new Rect(258,304+i*44,550,38),entry.category+" / "+entry.label,()=>{spawnSelected=entry;Invalidate();},spawnSelected==entry);
            }
            ui.Button(new Rect(258,490,260,45),"PREVIOUS",()=>{controlPage--;Invalidate();},enabled:controlPage>0);
            ui.Button(new Rect(548,490,260,45),"NEXT",()=>{controlPage++;Invalidate();},enabled:(controlPage+1)*4<entries.Length);
            ui.Button(new Rect(258,552,260,50),"SPAWN x"+spawnQuantity,()=>services.ControlAction("spawn",new JObject{["PrefabId"]=spawnSelected.id,["Quantity"]=spawnQuantity,["Pose"]=ControlPose(EquipmentPosition(),Quaternion.Euler(0,viewCamera.transform.eulerAngles.y,0))}),enabled:spawnSelected!=null&&approved.Contains(spawnSelected.id)&&rooms&&rooms.InRoom&&!services.Busy);
            ui.Button(new Rect(548,552,260,50),services.Permission("OwnerMenu")?"CLEAR ROOM OBJECTS":"CLEAR MY OBJECTS",()=>services.ControlAction("cleanup",new JObject{["Reason"]="Clear test equipment"}),enabled:rooms&&rooms.InRoom&&!services.Busy);
            var objects=(services.ControlState["objects"] as JArray)?.OfType<JObject>().ToArray()??Array.Empty<JObject>();
            if(!objects.Any(o=>(string)o["id"]==selectedObject))selectedObject="";
            ui.Button(new Rect(843,552,300,50),registry?.Find((string)objects.FirstOrDefault(o=>(string)o["id"]==selectedObject)?["prefab"])?.label??"SELECT ROOM OBJECT",()=>{int i=Array.FindIndex(objects,o=>(string)o["id"]==selectedObject);if(objects.Length>0)selectedObject=(string)objects[(i+1)%objects.Length]["id"];Invalidate();},enabled:objects.Length>0);
            if(spawnSelected!=null){propPreview??=new MokraObjectPreview();propPreview.Show(spawnSelected.prefab);ui.Picture(new Rect(843,304,300,230),propPreview.Source);}
            ui.Button(new Rect(258,181,270,35),"QUANTITY / "+spawnQuantity,()=>{spawnQuantity=spawnQuantity%5+1;Invalidate();});
            ui.Button(new Rect(548,181,260,35),"DUPLICATE",()=>services.ControlAction("duplicate",new JObject{["ObjectId"]=selectedObject,["Quantity"]=spawnQuantity}),enabled:selectedObject.Length>0&&!services.Busy);
            ui.Button(new Rect(843,181,300,35),"SCALE / "+spawnScale.ToString("F1"),()=>{spawnScale=spawnScale>=2?.5f:spawnScale+.5f;if(selectedObject.Length>0)services.ControlAction("scale",new JObject{["ObjectId"]=selectedObject,["Scale"]=new JArray(spawnScale,spawnScale,spawnScale)});Invalidate();},enabled:selectedObject.Length>0&&!services.Busy);
            var chosen=objects.FirstOrDefault(o=>(string)o["id"]==selectedObject);
            ui.Button(new Rect(258,614,260,44),"MOVE HERE",()=>services.ControlAction("move",new JObject{["ObjectId"]=selectedObject,["Pose"]=ControlPose(EquipmentPosition(),Quaternion.Euler(0,viewCamera.transform.eulerAngles.y,0))}),enabled:chosen!=null&&!services.Busy);
            ui.Button(new Rect(548,614,260,44),"ROTATE 45",()=>{if(chosen==null)return;var p=JArray.Parse((string)chosen["pose"]).ToObject<float[]>();services.ControlAction("move",new JObject{["ObjectId"]=selectedObject,["Pose"]=ControlPose(new Vector3(p[0],p[1],p[2]),Quaternion.Euler(0,45,0)*new Quaternion(p[3],p[4],p[5],p[6]))});},enabled:chosen!=null&&!services.Busy);
            ui.Button(new Rect(843,614,300,44),"REMOVE",()=>services.ControlAction("remove",new JObject{["ObjectId"]=selectedObject}),enabled:chosen!=null&&!services.Busy);
        }
        #endregion
        #region Policies and Testing
        void ControlPolicies(){
            var policy=services.ControlState["policy"];
            ui.Label(new Rect(258,237,885,45),"Current maintenance / "+policy?["maintenance"]+"    Tester access / "+policy?["beta"],22);
            ui.Button(new Rect(258,298,430,55),policyValue?"CHANGE TO ENABLED":"CHANGE TO DISABLED",()=>{policyValue=!policyValue;Invalidate();});
            ControlEntry(2,"REASON",controlReason,v=>controlReason=v);
            ui.Button(new Rect(258,453,430,60),"APPLY MAINTENANCE",()=>services.ControlAction("maintenance",new JObject{["Enabled"]=policyValue,["Reason"]=controlReason}),enabled:controlReason.Length>=4&&!services.Busy);
            ui.Button(new Rect(713,453,430,60),"APPLY TESTER ACCESS",()=>services.ControlAction("beta",new JObject{["Enabled"]=policyValue,["Reason"]=controlReason}),enabled:controlReason.Length>=4&&!services.Busy);
            ControlEntry(5,"FACILITY BULLETIN",configBulletin,v=>configBulletin=v,400);
            ui.Button(new Rect(258,614,885,42),"UPDATE FACILITY BULLETIN",()=>AskConfirmation("UPDATE THE FACILITY BULLETIN?",()=>services.ControlAction("config",new JObject{["Setting"]="MOTD",["Value"]=configBulletin,["Reason"]="Owner updated the facility bulletin"})),enabled:services.ControlVersion>=7&&configBulletin.Trim().Length>0&&!services.Busy);
        }
            
        void ControlTesting(){
            ui.Button(new Rect(258,181,885,35),PlayerPrefs.GetInt("Mokra.Experimental.ReducedMotion",0)>0?"EXPERIMENTAL / REDUCED UI MOTION":"EXPERIMENTAL / FULL UI MOTION",()=>{PlayerPrefs.SetInt("Mokra.Experimental.ReducedMotion",1-PlayerPrefs.GetInt("Mokra.Experimental.ReducedMotion",0));PlayerPrefs.Save();Invalidate();});
            ControlEntry(0,"BUG REPORT",controlReason,v=>controlReason=v,240);
            ui.Button(new Rect(258,320,430,60),"SUBMIT BUG REPORT",()=>services.ControlAction("bug",new JObject{["Reason"]=controlReason}),enabled:controlReason.Length>=8&&!services.Busy);
            ui.Label(new Rect(258,391,550,38),(string)services.ControlState["upcoming"]??"",20,TextAnchor.UpperLeft);
            if(services.Permission("TestCosmetics")||services.Permission("DeveloperMenu")){
                var items=loadout&&loadout.catalog?loadout.catalog.items:Array.Empty<MokraCosmeticCatalog.Item>();
                var cosmetic=items!=null&&items.Length>0?items[Mathf.Clamp(testingCosmetic,0,items.Length-1)]:null;
                DrawPortrait(new Rect(843,391,300,180),cosmetic);
                if(cosmetic!=null)ui.Button(new Rect(843,579,300,32),"TRY / "+cosmetic.label,()=>{testingCosmetic=(testingCosmetic+1)%items.Length;Invalidate();});
                if(services.Permission("DeveloperMenu")){
                    var materials=services.registry?services.registry.entries.SelectMany(e=>e.prefab.GetComponentsInChildren<Renderer>(true)).SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().ToArray():Array.Empty<Material>();
                    var material=testingMaterial>0&&materials.Length>0?materials[(testingMaterial-1)%materials.Length]:null;portrait?.TestSurface(material);
                    ui.Button(new Rect(258,435,550,38),"SURFACE / "+(material?material.name:"ORIGINAL"),()=>{testingMaterial=(testingMaterial+1)%(materials.Length+1);Invalidate();});
                }
                string expression=services.Permission("DeveloperMenu")?portrait?.Expression(expressionIndex,true)??"":"";
                if(services.Permission("DeveloperMenu"))ui.Button(new Rect(258,480,550,45),"EXPRESSION / "+expression,()=>{expressionIndex=(expressionIndex+1)%26;Invalidate();});
                ui.Label(new Rect(258,532,550,86),"Private diagnostics / "+(rooms?rooms.Status:"Offline")+" / "+Mathf.RoundToInt(1/Mathf.Max(Time.unscaledDeltaTime,.001f))+" fps"+NetworkDiagnostics()+RigDiagnostics(),18,TextAnchor.UpperLeft);
            }
            ui.Button(new Rect(713,320,430,60),"SUBMIT FEEDBACK",()=>services.ControlAction("feedback",new JObject{["Reason"]=controlReason}),enabled:services.ControlVersion>=7&&controlReason.Length>=8&&!services.Busy);
            var testingRooms=services.ControlState["testingRooms"] as JArray;
            if(testingRooms!=null&&testingRooms.Count>0){
                string room=(string)testingRooms[Mathf.Clamp(controlPage,0,testingRooms.Count-1)];
                ui.Button(new Rect(258,619,550,38),"TESTING ROOM / "+room,()=>rooms.JoinExact(room),enabled:rooms&&!rooms.InRoom&&!rooms.Busy&&rooms.Available);
                ui.Button(new Rect(843,619,300,38),"NEXT ROOM",()=>{controlPage=(controlPage+1)%testingRooms.Count;Invalidate();});
            }
        }
        string RigDiagnostics(){var binding=player?player.GetComponent<MokraTrackedAvatarBinding>():null;if(!binding||!binding.avatar)return "";return "\nIK L/R cm / "+(100*Vector3.Distance(binding.avatar.leftArm.tip.position,binding.leftTarget.position)).ToString("F1")+" / "+(100*Vector3.Distance(binding.avatar.rightArm.tip.position,binding.rightTarget.position)).ToString("F1")+" / "+binding.face.meshes.Sum(mesh=>mesh.sharedMesh.blendShapeCount)+" SHAPES";}
        string NetworkDiagnostics(){
#if PHOTON_UNITY_NETWORKING
            return " / "+Photon.Pun.PhotonNetwork.GetPing()+" ms / "+(rooms?rooms.Participants.Length:0)+" peers";
#else
            return "";
#endif
        }
        #endregion
        #region Records
        void ControlRecords(){
            if(controlTab=="history"&&services.Permission("Announcements"))ui.Button(new Rect(843,184,300,35),controlHistoryNotices?"ANNOUNCEMENT HISTORY":"STAFF ACTIVITY",()=>{controlHistoryNotices=!controlHistoryNotices;controlPage=0;Invalidate();});
            string key=controlTab=="history"&&controlHistoryNotices?"announcements":controlTab;
            var rows=(services.ControlPanel[key] as JArray)?.OfType<JObject>().ToArray()??Array.Empty<JObject>();
            controlPage=Mathf.Clamp(controlPage,0,Mathf.Max(0,(rows.Length-1)/5));
            if(rows.Length==0)ui.Label(new Rect(258,250,885,90),"No records to display. Refresh to check again.",25);
            for(int i=0;i<5&&controlPage*5+i<rows.Length;i++){
                var row=rows[controlPage*5+i];string label=(string)(row["name"]??row["title"])??"Record";
                if(!string.IsNullOrEmpty((string)row["target_name"]))label+=" / "+(string)row["target_name"];
                string detail=(string)(row["role"]??row["operation"]??row["message"]??row["kind"])??"";
                ui.Label(new Rect(258,240+i*64,690,60),label+" / "+detail+" "+(string)(row["reason"]??row["message"]??row["state"]??row["result"]),19);
                if(controlTab=="reports"&&services.Permission("ReviewReports")&&(string)row["state"]=="open")ui.Button(new Rect(965,245+i*64,178,48),"REVIEWED",()=>services.ControlAction("reports.review",new JObject{["ReportId"]=(string)row["id"],["Reason"]="Reviewed report"}));
            }
            ui.Button(new Rect(258,590,270,55),"PREVIOUS",()=>{controlPage--;Invalidate();},enabled:controlPage>0);
            ui.Button(new Rect(873,590,270,55),"NEXT",()=>{controlPage++;Invalidate();},enabled:(controlPage+1)*5<rows.Length);
        }
        #endregion
    }
}
