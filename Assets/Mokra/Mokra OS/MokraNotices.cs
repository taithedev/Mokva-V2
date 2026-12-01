using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace Mokra {
    public sealed class MokraNotices : MonoBehaviour {
        public MokraServices services;public AudioClip notification;
        readonly Queue<JObject> waiting=new Queue<JObject>();Canvas canvas;TextMeshProUGUI title,message;CanvasGroup fade;float until;
        readonly Queue<string> inbox=new Queue<string>();string inboxIdentity;public string[] Inbox=>inbox.ToArray();
        void SyncInbox(){string id=services&&services.account&&services.account.IsReady?services.account.PlayFabId:"";if(id==inboxIdentity)return;inboxIdentity=id;inbox.Clear();waiting.Clear();until=0;if(id.Length==0)return;try{foreach(var entry in JArray.Parse(PlayerPrefs.GetString("Mokra.Inbox."+id,"[]")))if(entry.Type==JTokenType.String&&inbox.Count<40)inbox.Enqueue((string)entry);}catch(Newtonsoft.Json.JsonException){}}

        #region Presentation
        void OnEnable(){if(!services)services=GetComponent<MokraServices>();if(services)services.NoticeReceived+=Receive;}
        void OnDisable(){if(services)services.NoticeReceived-=Receive;if(canvas)Destroy(canvas.gameObject);canvas=null;waiting.Clear();}
        public void Receive(JObject notice){SyncInbox();if(waiting.Count<8)waiting.Enqueue(notice);inbox.Enqueue(((string)notice["title"]??"Notice")+" / "+((string)notice["message"]??""));while(inbox.Count>40)inbox.Dequeue();if(!string.IsNullOrEmpty(inboxIdentity)){PlayerPrefs.SetString("Mokra.Inbox."+inboxIdentity,new JArray(inbox).ToString(Newtonsoft.Json.Formatting.None));PlayerPrefs.Save();}}
        void Build(){var camera=Camera.main;if(!camera)return;var root=new GameObject("Facility notification",typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup));root.layer=5;canvas=root.GetComponent<Canvas>();fade=root.GetComponent<CanvasGroup>();fade.blocksRaycasts=false;fade.alpha=0;bool vr=UnityEngine.XR.XRSettings.isDeviceActive;canvas.renderMode=vr?RenderMode.WorldSpace:RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=100;var rect=(RectTransform)root.transform;if(vr){rect.SetParent(camera.transform,false);rect.localPosition=new Vector3(0,-.25f,1);rect.sizeDelta=new Vector2(900,250);rect.localScale=Vector3.one*.00065f;}
            var panel=new GameObject("Message",typeof(RectTransform),typeof(Image));panel.layer=5;var area=(RectTransform)panel.transform;area.SetParent(rect,false);area.anchorMin=area.anchorMax=new Vector2(.5f,.18f);area.sizeDelta=new Vector2(vr?900:Mathf.Min(Screen.width*.8f,900),250);panel.GetComponent<Image>().color=new Color(.025f,.027f,.03f,.96f);
            TextMeshProUGUI Label(string name,Vector2 at,int size){var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));go.layer=5;var r=(RectTransform)go.transform;r.SetParent(area,false);r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=at;r.sizeDelta=new Vector2(area.sizeDelta.x-40,60);var t=go.GetComponent<TextMeshProUGUI>();t.font=Resources.Load<TMP_FontAsset>("MokraTerminalTMP")??TMP_Settings.defaultFontAsset;t.fontSize=size;t.color=Color.white;t.richText=false;t.raycastTarget=false;return t;}
            title=Label("Title",new Vector2(20,-12),26);message=Label("Message",new Vector2(20,-78),21);message.rectTransform.sizeDelta=new Vector2(area.sizeDelta.x-40,155);message.enableAutoSizing=true;message.fontSizeMin=16;message.fontSizeMax=21;
        }
        void Update(){SyncInbox();if(!canvas)Build();if(!canvas)return;if(Time.unscaledTime>=until&&waiting.Count>0){var notice=waiting.Dequeue();title.text=((string)notice["style"]??"information").ToUpperInvariant()+" / "+((string)notice["title"]??"Facility notice");message.text=(string)notice["message"]??"";until=Time.unscaledTime+Mathf.Clamp((float?)notice["duration"]??8,3,120);if(ColorUtility.TryParseHtmlString((string)notice["color"],out var color))title.color=color;else title.color=Color.white;if((notice["sound"]?.Type==JTokenType.Boolean?(bool)notice["sound"]:(int?)notice["sound"]==1)&&notification&&Camera.main)AudioSource.PlayClipAtPoint(notification,Camera.main.transform.position,Mathf.Clamp01(PlayerPrefs.GetFloat("Mokra.OS.Volume",.3f)));}fade.alpha=Mathf.MoveTowards(fade.alpha,Time.unscaledTime<until?1:0,Time.unscaledDeltaTime*5);}
        #endregion
    }
}
