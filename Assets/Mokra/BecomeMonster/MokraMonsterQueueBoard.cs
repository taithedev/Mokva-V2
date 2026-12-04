using UnityEngine;
namespace Mokra {
    [DefaultExecutionOrder(300)]
    public sealed class MokraMonsterQueueBoard : MonoBehaviour {
        public MokraRooms rooms;
        public Canvas canvas;
        public Camera viewCamera;
        public float reach = 5;
        readonly MokraMonsterInput input = new MokraMonsterInput();
        MokraMonsterPanel ui;
        float nextDraw;
        void Awake() { if(!rooms) rooms=FindObjectOfType<MokraRooms>(); if(!viewCamera)viewCamera=Camera.main; if(canvas)ui=new MokraMonsterPanel((RectTransform)canvas.transform,true); }
        void Update() {
            if(ui==null||!rooms)return;
            if(!viewCamera)viewCamera=Camera.main;
            if(Time.unscaledTime>=nextDraw){nextDraw=Time.unscaledTime+.25f;Draw();}
            input.Read(ui,viewCamera,reach,1);
        }
        public void Preview() { ui=new MokraMonsterPanel((RectTransform)canvas.transform,true);Draw(); }
        void Draw() {
            ui.Clear();ui.Fill(new Rect(0,0,1200,680),MokraMonsterPanel.Ink);
            ui.Label(new Rect(40,24,1120,72),"BECOME THE MONSTER",40,bold:true);
            ui.Label(new Rect(40,110,1120,62),"PUBLIC QUEUE / UP TO 10 PLAYERS",26,color:MokraMonsterPanel.Muted);
            ui.Label(new Rect(40,205,1120,142),rooms?rooms.Status:"Join a server to start voting",30,TextAnchor.MiddleCenter);
            ui.Button(new Rect(40,385,1120,100),rooms&&rooms.InRoom?"CONNECTED / "+rooms.RoomMode:"JOIN BECOME THE MONSTER",()=>rooms.QuickJoin(),enabled:rooms&&rooms.Available&&!rooms.Busy&&!rooms.InRoom);
            ui.Button(new Rect(40,510,540,90),"LEAVE SERVER",()=>rooms.Leave(),enabled:rooms&&rooms.InRoom&&!rooms.Busy);
            ui.Button(new Rect(620,510,540,90),"CANCEL SEARCH",()=>rooms.Cancel(),enabled:rooms&&rooms.Busy&&!rooms.InRoom);
            ui.Finish();
        }
    }
}
