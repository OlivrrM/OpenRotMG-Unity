#if !UNITY_XBOX360
using System;
using System.Collections.Generic;
using UnityEngine;
using Tide.Net;
using Types=Tide.Net.Types;
using Stamp=Tide.Net.Adventure.Stamp;
using Zone=Tide.Net.Adventure.Zone;
using Design=Tide.Net.Adventure.Design;
using Artwork=Tide.Net.Adventure.Artwork;
namespace Tide {
    internal sealed partial class Studio {
        readonly Canvas2D canvas;
        readonly RealmArt art;
        readonly Types types;
        public Adventure Doc=Adventure.Showcase();
        public bool Close;
        public int RunRoom=-1;
        int tab,room;
        Zone Z {get{return Doc.Rooms[room];}}
        const int BG=0x101720, Panel=0x192431, Line=0x324456, Ink=0xeaf2fb, Muted=0x9fb5c7,
            Mint=0x65e4c1, Gold=0xffc465, On=0x225950, Idle=0x2b3b4c, Dark=0x0c131c,Blue=0x7fc7fd;
        static GUIStyle style,input;
        static Event E {get{return Event.current;}}
        static bool Paint {get{return E.type==EventType.Repaint;}}
        static float MX {get{return E.mousePosition.x;}}
        static float MY {get{return E.mousePosition.y;}}
        static Color Tint(int rgb){return new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);}
        public static void Box(float x,float y,float w,float h,int color){
            if(!Paint)return;
            Color last=GUI.color;GUI.color=Tint(color);GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);GUI.color=last;
        }
        static void T(float x,float y,float width,string value,int color=Ink,int size=15,bool bold=false,bool center=false,float height=28) {
            if(!Paint)return;
            if(style==null)style=new GUIStyle(GUI.skin.label){clipping=TextClipping.Clip,padding=new RectOffset(),richText=false};
            style.normal.textColor=Tint(color);style.fontSize=size;style.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            style.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            GUI.Label(new Rect(x,y,width,height),value,style);
        }
        static bool Tap(float x,float y,float w,float h) {
            if(!GUI.Button(new Rect(x,y,w,h),"",GUIStyle.none))return false;
            GUI.FocusControl(null);return true;
        }
        public static bool Btn(float x,float y,float w,float h,string value,int col=Idle) {
            bool hover=new Rect(x,y,w,h).Contains(E.mousePosition)&&GUI.enabled;
            Box(x,y,w,h,hover?0x3a566b:col);
            if(col==On)Box(x,y+h-2,w,2,Mint);
            T(x+3,y,w-6,value,col==On?Mint:Ink,15,true,true,h);
            return Tap(x,y,w,h);
        }
        static void Heading(int x,int y,string s){T(x,y,280,s,Mint,13,true);}
        string Field(int x,int y,int w,string s,int max=48,bool doc=true){
            if(input==null){
                input=new GUIStyle(GUI.skin.textField){fontSize=16,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(7,4,0,0),richText=false};
                input.normal.textColor=input.focused.textColor=Color.white;
            }
            string key="field"+x+"_"+y;GUI.SetNextControlName(key);
            if(doc&&E.type==EventType.MouseDown&&new Rect(x,y,w,31).Contains(E.mousePosition))Remember();
            return GUI.TextField(new Rect(x,y,w,31),s??"",max,input).Replace("\n","").Replace("\r","").Replace("\t","");
        }
        int Number(int x,int y,string label,int value,int min,int max,int w=255){
            T(x,y,w-126,label,Muted);
            if(Btn(x+w-124,y,28,29,"-")){Remember();value-=E.shift?10:1;}
            string s=Field(x+w-93,y,62,value.ToString(),7);
            int n;if(s==""||s=="-")value=0;else if(int.TryParse(s,out n))value=n;
            if(Btn(x+w-28,y,28,29,"+")){Remember();value+=E.shift?10:1;}
            return Mathf.Clamp(value,min,max);
        }
        int Cycle(int x,int y,int w,string s,int v,int count,int first=0) {
            if(Btn(x,y,32,31,"<")){Remember();return v==first?first+count-1:v-1;}
            if(Btn(x+35,y,w-35,31,s)){Remember();return first+(v-first+1)%count;}
            return v;
        }
        void Icon(int id,float x,float y,float n) {
            if(!Paint)return;
            if(id<=-257){Preview(-257-id,x,y,n);return;}
            var d=Doc.Blueprint(id);if(d!=null){if(d.Art>=0){Preview(d.Art,x,y,n);return;}id=d.Source;}
            var def=art.Find(id);if(def==null)return;
            Frame f=def.Select(0,0,0);if(f.W<=0)return;
            var sheet=canvas.Sheet;
            GUI.DrawTextureWithTexCoords(new Rect(x,y,n,n),sheet,new Rect(f.X/(float)sheet.width,f.Y/(float)sheet.height,f.W/(float)sheet.width,f.H/(float)sheet.height));
        }
        string Name(int id){
            if(id<=-257)return -id-257<Doc.Art.Count?Doc.Art[-id-257].Name:"Unknown tile";
            var p=Doc.Blueprint(id);return p==null?art.Label(id):p.Name;
        }
        readonly List<byte[]> undo=new List<byte[]>(),redo=new List<byte[]>();
        string message="";float messageEnd;
        public void Notify(string msg){message=msg;messageEnd=Time.realtimeSinceStartup+6;}
        static void Push(List<byte[]> stack,byte[] data){
            stack.Add(data);long total=0;
            for(int i=stack.Count-1;i>=0;i--){total+=stack[i].Length;if(total>24000000||stack.Count-i>64){stack.RemoveRange(0,i+1);break;}}
        }
        void Remember(){
            try{Push(undo,Doc.Encode());redo.Clear();}catch(System.IO.InvalidDataException){Notify("Large map. Reduce object count before exporting.");}
        }
        void Restore(bool back){
            var a=back?undo:redo;if(a.Count<1)return;
            Push(back?redo:undo,Doc.Encode());Doc=Adventure.Decode(a[a.Count-1]);a.RemoveAt(a.Count-1);ResetSelection();
        }
        void ResetSelection(){
            room=Mathf.Min(room,Doc.Rooms.Count-1);pixel=Mathf.Clamp(pixel,0,Mathf.Max(0,Doc.Art.Count-1));
            design=Mathf.Clamp(design,0,Mathf.Max(0,Doc.Designs.Count-1));frame=0;focus=-1;held=false;choose=null;
            brush=null;group=0;tile=72;clip=null;Invalidate();FillList();GUI.FocusControl(null);
        }
        public Studio(Canvas2D sheet,Types assets){
            canvas=sheet;types=assets;art=sheet.Catalog;Index();FillList();Center();
        }
        static readonly string[] Pages={"Map","Pixels","Designs","World","Files"};
#if UNITY_STANDALONE_WIN
        public void ReviewPage(int section){
            tab=section;group=2;FillList();zoom=24;
            if(section==0){SelectCell(16+18*Z.Width,false);tool=1;}
            if(section==2)designPage=1;
        }
#endif
        void Page(int to){tab=to;choose=null;held=false;GUI.FocusControl(null);FillList();}
        public void Draw(){
            if(E.type==EventType.KeyDown){
                var k=E.keyCode;
                if(k==KeyCode.Escape){if(choose!=null)choose=null;else if(GUI.GetNameOfFocusedControl()!="")GUI.FocusControl(null);else Close=true;E.Use();}
                else if(k==KeyCode.F5){RunRoom=room;E.Use();}
                else if(E.control||E.command){
                    if(k==KeyCode.Z||k==KeyCode.Y){Restore(k==KeyCode.Z&&!E.shift);E.Use();}
                    else if(k==KeyCode.S){SaveBundle();E.Use();}
                }else if(GUI.GetNameOfFocusedControl()==""&&choose==null){
                    if(tab==1)PixelKey(k);
                    if(tab==0)MapKey(k);
                }
            }
            bool dialog=choose!=null;
            GUI.enabled=!dialog;
            Box(0,0,1280,720,BG);Box(0,0,1280,62,Panel);
            Box(19,20,10,10,Mint);Box(31,20,10,10,Gold);Box(19,32,10,10,Blue);Box(31,32,10,10,Mint);
            T(53,16,152,"WORKSHOP",Ink,20,true);
            for(int i=0;i<Pages.Length;i++)if(Btn(219+i*110,11,105,40,Pages[i],i==tab?On:Panel))Page(i);
            if(Btn(818,13,80,36,"Undo",undo.Count>0?Idle:BG))Restore(true);
            if(Btn(903,13,80,36,"Redo",redo.Count>0?Idle:BG))Restore(false);
            if(Btn(999,13,166,36,"Play room   F5",0x197758))RunRoom=room;
            if(Btn(1174,13,90,36,"Exit"))Close=true;
            if(tab==0)MapPage();else if(tab==1)Pixels();else if(tab==2)Designs();else if(tab==3)WorldPage();else Files();
            GUI.enabled=true;
            Box(0,682,1280,38,Dark);
            T(17,686,279,Doc.Name,Gold,15,true);
            T(297,686,970,Time.realtimeSinceStartup<messageEnd?message:
               tab==0?"Wheel to zoom    /    Middle drag to pan    /    Right click to sample    /    F5 returns from a test":
               tab==1?"D Draw     E Erase     A Sample     F Fill     U Undo     R Redo     C Clear     L Load     S Save":
               "Ctrl + S exports a .realm file.   F5 starts or stops a playtest.   Esc closes the Workshop.",Muted);
            if(dialog&&choose!=null)Chooser();
        }
    }
}
#endif
