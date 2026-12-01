using Newtonsoft.Json.Linq;
using UnityEngine;
namespace Mokra {
    public sealed partial class MokraServices {
        public JObject OSApplications {get;private set;}=new JObject();public bool OSAvailable {get;private set;}float nextOSRead;bool osReading;string osIdentity;
        #region Legacy Application Session
        public void RefreshOSApplications(){
            if(osIdentity!=profile){OSAvailable=false;OSApplications=new JObject();osIdentity=profile;nextOSRead=0;osReading=false;}
            if(!Verified||osReading||Time.unscaledTime<nextOSRead)return;osReading=true;nextOSRead=Time.unscaledTime+30;int request=generation;
            account.Cloud("GetMokraOSApplications",new JObject(),(data,error)=>{osReading=false;if(request!=generation)return;OSAvailable=(int?)data?["Version"]==1;OSApplications=data??new JObject();Changed?.Invoke();});
        }
        public void OSApplicationAction(string action,JObject args){
            if(Busy){ReportFeedback("Wait for the current request to finish.");return;}
            if(!OSAvailable||!Verified){ReportFeedback("This application is not available yet. Refresh after the online update.");return;}
            args=args??new JObject();args["Action"]=action;args["RequestId"]=System.Guid.NewGuid().ToString("N");
            Send("MokraOSApplicationAction",args,data=>{nextOSRead=0;RefreshOSApplications();if(action=="daily"){account.Refresh();Refresh();}});
        }
        #endregion
    }
}
