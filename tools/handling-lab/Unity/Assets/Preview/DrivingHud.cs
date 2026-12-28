using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    public sealed partial class HandlingPreview
    {
        static readonly Color Sun = new Color32(255,188,53,255);
        static readonly Color Ink = new Color32(12,20,29,245);
        static readonly Color Panel = new Color32(10,20,31,221);
        static readonly Color Blue = new Color32(191,219,238,255);
        static readonly Color Muted = new Color32(192,206,221,255);
        static readonly Color Faint = new Color32(255,255,255,49);
        static readonly Color White = Color.white;
        readonly Dictionary<int,GUIStyle> styles=new Dictionary<int,GUIStyle>();
        GUIStyle text;
        const TextAnchor L=TextAnchor.MiddleLeft, C=TextAnchor.MiddleCenter, R=TextAnchor.MiddleRight;
        Font type;
        static void Box(float x,float y,float w,float h,Color c,int corner=0)
        {
            if(w>0 && h>0) GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,0,corner);
        }
        void Label(string s,float x,float y,float w,float h,int size,Color color,TextAnchor align=L,bool bold=true,bool slant=false)
        {
            int id=size*100+(int)align*10+(bold?1:0)+(slant?2:0);
            if(!styles.TryGetValue(id,out text))
            {
                if(!type)type=Font.CreateDynamicFontFromOSFont(new[]{"Segoe UI","Arial"},16);
                styles[id]=text=new GUIStyle(GUI.skin.label) {
                    alignment=align, fontSize=size, font=type, padding=new RectOffset(), clipping=TextClipping.Overflow,
                    fontStyle=slant?FontStyle.BoldAndItalic:bold?FontStyle.Bold:FontStyle.Normal
                };
            }
            text.normal.textColor=color;
            GUI.Label(new Rect(x,y,w,h),s,text);
        }
        bool Button(string name,float x,float y,float w,float h,bool on=false,bool flat=false)
        {
            var rect=new Rect(x,y,w,h);
            bool hot=!mouseLook && rect.Contains(Event.current.mousePosition);
            if(on || hot || !flat)Box(x,y,w,h,on ? hot?new Color32(255,212,109,255):Sun:hot?new Color32(56,76,92,255):Panel,6);
            Label(name,x,y,w,h,14,on?Ink:White,C);
            return !mouseLook && GUI.Button(rect,GUIContent.none,GUIStyle.none);
        }
        static void Line(float x,float y,float x2,float y2,Color color,float width)
        {
            var saved=GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(y2-y,x2-x)*Mathf.Rad2Deg,new Vector2(x,y));
            Box(x,y-width/2,Vector2.Distance(new Vector2(x,y),new Vector2(x2,y2))+.5f,width,color);
            GUI.matrix=saved;
        }

        void Comparison(float x,float y)
        {
            Box(x,y,313,215,Ink,12);
            Label("Body roll test",x+18,y+12,166,24,18,White);
            Label("70 KM/H",x+188,y+12,105,24,12,Sun,R);
            Label("Steer right for 0.50 s, then release",x+18,y+38,285,20,13,Muted,L,false);
            float m=.5f;
            for(int j=0;j<2;j++)m=Mathf.Max(m,peaks[j]);
            float mid=y+99, a=x+19;
            Box(a,mid,274,1,Faint);
            Box(a+55,mid-34,1,68,Faint);
            for(int j=0;j<2;j++)
            {
                var color=j==0?Blue:Sun;
                int n=results||j!=RunIndex?125:Mathf.Max(0,tick-1);
                if(Testing && pass==1 && j!=RunIndex)n=0;
                if(Event.current.type==EventType.Repaint)
                    for(int i=1;i<n;i++) Line(a+(i-1)*2.2f,mid-waves[j,i-1]*31/m,a+i*2.2f,mid-waves[j,i]*31/m,color,2);
                float yy=y+155+j*24;
                Box(a,yy+10,12,3,color);
                Label(j==0?"Stock":"Tuned",a+20,yy,70,22,13,color);
                Label(n>1?peaks[j].ToString("0.00")+"°":"—",a+86,yy,80,22,15,White,R);
                Label(n>25?returns[j].ToString("0.00")+"°":"—",a+180,yy,93,22,15,White,R);
            }
            Label("PEAK LEAN",a+70,y+133,96,20,11,Muted,R);
            Label("REBOUND",a+180,y+133,93,20,11,Muted,R);
        }
        void Key(float x,float y,string key,string action,int width=24)
        {
            Box(x,y,width,23,new Color32(68,83,97,234),4);
            Label(key,x,y-1,width,23,12,White,C);
            Label(action,x+width+8,y-2,112,25,13,Muted,L,false);
        }

        void OnGUI()
        {
            if(!drive || hide)return;
            float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            float W=Screen.width/scale, H=Screen.height/scale, c=W/2;
            var saved=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            if(paused)GUI.enabled=false;
            Box(30,24,205,58,Panel,10);
            for(int i=0;i<3;i++)Line(48+i*14,68,64+i*14,38,Sun,8);
            Label("DEAD SIX",105,26,120,30,23,White,L,true,true);
            Label("H A N D L I N G   L A B",107,54,126,18,10,Muted);
            Box(c-204,28,408,47,Panel,9);
            for(int i=0;i<3;i++)
            {
                float x=c-199+i*134;
                if(Button((i+1)+"    "+CarKind.All[i].name,x,33,130,37,i==car,true))Pick(i);
            }
            if(Button("C    "+cameras[view],W-271,30,128,42))ChangeCamera();
            if(Button("Pause",W-134,30,103,42))Pause(true);

            // Bottom left instrument cluster
            float y=H-241;
            Box(30,y,245,164,Panel,12);
            Label(Kind.name.ToUpperInvariant()+"     /     "+(Kind.front>0?"AWD":"RWD"),49,y+10,200,18,12,Muted);
            int km=Mathf.RoundToInt(drive.Velocity.magnitude*3.6f);
            Label(km.ToString(),44,y+18,142,79,65,White,L,true,true);
            Box(196,y+36,47,27,White,5);
            Label(km<=1?"N":drive.Speed<0?"R":drive.Gear.ToString(),196,y+34,47,29,18,Ink,C,true,true);
            Label("KM/H",192,y+63,55,20,12,White,C);
            for(int i=0;i<23;i++)Box(50+i*9,y+96,7,5,i<=drive.Revs*22?i>=20?new Color(1,.36f,.19f):Sun:Faint);
            Label("ROLL",50,y+109,43,22,11,Muted);
            Label(roll.ToString("0.0")+"°",91,y+106,58,26,17,White);
            Label("SLIP",165,y+109,35,22,11,Muted);
            Label(Mathf.Abs(km<2?0:slip).ToString("0.0")+"°",199,y+106,56,26,17,White,R);
            Box(50,y+143,205,2,Faint);Box(152,y+140,1,8,White);
            Box(150+Mathf.Clamp(roll,-12,12)*8,y+139,5,10,Sun,1);

            if(drive.HasTurbo && !Testing && !results)
            {
                float boost=drive.Boost;
                Box(30,y-53,245,45,Panel,9);
                Label("TURBO",49,y-49,74,23,12,boost>0?Sun:White);
                Label(boost>0 ? "+"+Mathf.RoundToInt(boost*drive.Setup.turboGain*100)+"% POWER" : "Hold Shift + W",
                    113,y-49,142,23,13,boost>0?Sun:Muted,R);
                for(int i=0;i<23;i++)Box(50+i*9,y-21,7,5,i<Mathf.RoundToInt(boost*23)?Sun:Faint);
            }

            float bx=W-281;
            Box(bx,H-181,251,49,Panel,9);
            if(Button("Stock",bx+5,H-176,118,39,!tuned,true))Switch(false);
            if(Button("Tuned",bx+128,H-176,118,39,tuned,true))Switch(true);
            if(Button(Testing?"Stop test":results?"Run again":"Run roll test",bx,H-123,251,46,true))Compare();
            if(Testing||results) Comparison(30,98);
            bool locked=hand && drive.RearLocked && !Testing && !results;
            string brakeText=locked?"Rear wheels locked":"Handbrake";
            string notice=Testing?pass+" / 2     "+(tuned?"Tuned":"Stock")+"     ·     "+(tick<0?"Accelerating":tick<=25?"Turning right":"Steering released"):
                          results?"Test complete    ·    R to restart":hand?brakeText:Time.unscaledTime<messageEnd?toast:null;
            if(!string.IsNullOrEmpty(notice))
            {
                Box(c-151,H-126,302,43,Panel,7);
                Label(notice,c-151,H-126,302,43,14,locked?Sun:White,C);
            }
            Box(0,H-56,W,56,Ink);
            var row=H-39;
            Key(32,row,"W S","Drive / brake",43);
            Key(185,row,"A D","Steer",42);
            Key(301,row,"Space","Handbrake",54);
            Key(456,row,"R","Reset");
            Key(558,row,"B","Compare");
            Key(679,row,"V","Roll test");
            Key(788,row,"H","Hide HUD");
            Key(912,row,"Esc","Menu",37);
            Box(W-192,row,50,23,mouseLook?Sun:new Color32(68,83,97,234),4);
            Label("PgUp",W-192,row-1,50,23,12,mouseLook?Ink:White,C);
            Label(mouseLook?"Free cursor":"Mouse look",W-134,row-2,109,25,13,mouseLook?Sun:Muted,L,false);

            GUI.enabled=true;
            if(paused)
            {
                Box(0,0,W,H,new Color(0,0,0,.48f));
                Box(c-164,H/2-120,328,240,Ink,14);
                Label("Paused",c-150,H/2-109,300,51,24,White,C);
                if(Button("Resume",c-137,H/2-52,274,42,true))Pause(false);
                if(Button("Restart",c-137,H/2,274,42))ResetCar();
                if(Button("Exit to desktop",c-137,H/2+51,274,42))
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying=false;
#else
                    Application.Quit();
#endif
                }
            }
            GUI.matrix=saved;
        }
    }
}
