using Newtonsoft.Json.Linq;
namespace Mokra {
 public sealed partial class MokraWardrobe {
  bool playerReportPending;
  void TickPlayerReport(){if(playerReportPending&&services&&!services.Busy){playerReportPending=false;mosStatus=services.Feedback;Invalidate();}}
  public void OpenPlayerReport(string accountId,string playerName){
   if(portable||!services||!services.Verified||services.ControlVersion<6)return;
   reportCategory="harassment";
   OpenScreen(MokraOS.Screen.Safety);
   BeginEntry("Report "+playerName+" / describe what happened","",140,MokraOS.Screen.Safety,reason=>{
    if(reason.Trim().Length<5){mosStatus="Please describe what happened (at least 5 characters).";Invalidate();return;}
    AskConfirmation("SEND REPORT ABOUT "+playerName+"?",()=>{
     services.ControlAction("reports.submit",new JObject{["TargetPlayFabId"]=accountId,["ExpectedName"]=playerName,["Reason"]="player report: "+reason});
     playerReportPending=true;Invalidate();
     mosStatus="Report pending / waiting for the server. See service status for confirmation.";
    });
   });
  }
 }
}
