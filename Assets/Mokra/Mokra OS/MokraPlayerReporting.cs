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
    bool staffBan=services.IsStaff&&services.Permission("BanPlayers");
    AskConfirmation(staffBan?"REPORT AND BAN "+playerName+" FOR 7 DAYS?":"SEND REPORT ABOUT "+playerName+"?",()=>{
     var payload=new JObject{["TargetPlayFabId"]=accountId,["ExpectedName"]=playerName,["Reason"]=reason};
     if(staffBan){
      Account.Cloud("MokraStaffReport",payload,(result,error)=>{
       mosStatus=error??(result?["Success"]?.Value<bool>()==true?"Seven-day ban applied.":"Staff report unavailable.");
       Invalidate();
      });
      return;
     }
     services.ControlAction("reports.submit",payload);
     playerReportPending=true;Invalidate();
     mosStatus="Report pending / waiting for the server. See service status for confirmation.";
    });
   });
  }
 }
}
