#if !UNITY_XBOX360
using System;
using System.Collections.Generic;
using UnityEngine;
using Tide.Net;
using Stamp=Tide.Net.Adventure.Stamp;
using Zone=Tide.Net.Adventure.Zone;
using Design=Tide.Net.Adventure.Design;
using Artwork=Tide.Net.Adventure.Artwork;
namespace Tide {
    internal sealed partial class Studio {
        readonly List<int>[] library=new List<int>[6];
        readonly List<int> list=new List<int>(),matches=new List<int>();
        int group,tile=72,offset,pickOffset,pickKind,focus=-1,layer=1,tool,detail;
        Stamp brush;
        string search="",filter="",pickTitle;
        Action<int> choose;
        static readonly string[] Groups={"Terrain","Scenery","Enemies","Portals","Items","Heroes"};
        void Index(){
            for(int i=0;i<6;i++)library[i]=new List<int>();
            foreach(int id in art.WorkshopIds){
                if(id>=Adventure.First||id< -253)continue;
                var d=art.Find(id);var k=types.Get(id);
                if(d.Tiles==null||d.Tiles.Length==0||d.Hidden||d.Name==null)continue;
                int g=id<0?0:k.Player?5:k.Enemy?2:k.Portal?3:k.Consumable||k.Slot!=0?4:1;
                if(!k.Bag)library[g].Add(id);
            }
            foreach(var a in library)a.Sort((i,j)=>String.Compare(art.Label(i),art.Label(j),StringComparison.OrdinalIgnoreCase));
        }
        void Filter(List<int> dst,int kind,string query,bool custom){
            dst.Clear();
            if(custom){
                if(kind==0)for(int i=0;i<Doc.Art.Count;i++)if(Doc.Art[i].Style==1)dst.Add(-257-i);
                if(kind==2||kind==4)for(int i=0;i<Doc.Designs.Count;i++)if(Doc.Designs[i].Monster==(kind==2))dst.Add(Adventure.First+i);
            }
            dst.AddRange(library[kind]);if(query!="")dst.RemoveAll(id=>Name(id).IndexOf(query,StringComparison.OrdinalIgnoreCase)<0&&Math.Abs(id).ToString()!=query);
        }
        void FillList(){offset=0;Filter(list,group,search,true);}
        void Pick(int kind,string title,Action<int> selected,bool custom=true){
            choose=selected;pickKind=kind;pickTitle=title;filter="";pickOffset=0;pickCustom=custom;Filter(matches,kind,"",custom);
        }
        bool pickCustom;
        int Pager(int x,int y,int w,int start,int count,int each,bool scrolling){
            int dir=0;
            if(scrolling&&E.type==EventType.ScrollWheel){dir=Math.Sign(E.delta.y);E.Use();}
            if(Btn(x,y,42,31,"<"))dir=-1;
            if(Btn(x+w-42,y,42,31,">"))dir=1;
            T(x+43,y,w-86,1+start/each+"  /  "+Mathf.Max(1,(count+each-1)/each),Muted,15,true,true);
            return Mathf.Clamp(start+dir*each,0,Mathf.Max(0,(count-1)/each*each));
        }
        void Chooser(){
            Box(227,69,826,609,Line);Box(229,71,822,605,Panel);
            T(252,87,305,pickTitle,Ink,19,true);
            T(556,86,68,"Search",Muted);string q=Field(622,84,276,filter,45,false);
            if(q!=filter){filter=q;pickOffset=0;Filter(matches,pickKind,filter,pickCustom);}
            if(Btn(910,84,116,32,"Cancel")){choose=null;return;}
            for(int i=0;i<30&&i+pickOffset<matches.Count;i++){
                int id=matches[i+pickOffset],x=249+(i%3)*262,y=131+i/3*47;
                if(Btn(x,y,256,43,"",BG)){var act=choose;choose=null;Remember();act(id);return;}
                Icon(id,x+5,y+5,33);T(x+46,y+6,205,Name(id),id>=Adventure.First?Mint:Ink);
            }
            pickOffset=Pager(450,622,380,pickOffset,matches.Count,30,true);
        }
        void UseBrush(Stamp s){brush=s;focus=-1;tool=0;detail=0;}
        void Asset(int id){
            if(id<0){UseBrush(null);tile=-1-id;return;}
            var p=Doc.Blueprint(id);
            UseBrush(p!=null?p.Place(id):new Stamp(group==2?Adventure.Enemy:group==3?Adventure.Portal:Adventure.Object,id));
        }
        void Palette(){
            Box(12,74,243,596,Panel);
            for(int i=0;i<4;i++)if(Btn(23+i%2*112,86+i/2*36,108,32,Groups[i],group==i?On:Idle)){group=i;search="";FillList();}
            if(Btn(23,158,108,33,"Loot bag",brush!=null&&brush.Category==3?On:Idle))UseBrush(new Stamp(Adventure.Bag,0x500){Items=new int[]{0xa22,-1,-1,-1,-1,-1,-1,-1}});
            if(Btn(135,158,108,33,"+ Rule",brush!=null&&brush.Category==5?On:Idle))UseBrush(new Stamp(Adventure.Rule,0){Text="Welcome!"});
            T(23,200,62,"Find",Muted);string q=Field(73,198,170,search,36,false);
            if(q!=search){search=q;FillList();}
            int hover=brush==null?-tile-1:brush.Type;
            for(int i=0;i<35&&offset+i<list.Count;i++){
                int x=24+i%5*44,y=240+i/5*44,id=list[offset+i];
                if(Btn(x,y,41,41,"",hover==id?On:Dark))Asset(id);
                Icon(id,x+4,y+4,33);if(new Rect(x,y,41,41).Contains(E.mousePosition))hover=id;
            }
            T(24,553,219,Name(hover),Gold,15,true);
            offset=Pager(23,590,220,offset,list.Count,35,MX<255);
            if(Btn(23,630,220,31,"Draw new art   +"))Page(1);
        }
        readonly bool[] visible={true,true,true,true};
        static readonly string[] Tools={"Paint","Inspect","Erase","Line","Rect","Fill","Spawn","Copy","Paste"};
        float zoom=24,cx,cy;
        bool held;
        int ax,ay,px,py;
        Zone clip;
        int BrushLayer {get{return brush==null?0:brush.Category==Adventure.Object?1:brush.Category==Adventure.Rule?3:2;}}
        void Center(){cx=Z.X+.5f;cy=Z.Y+.5f;focus=-1;held=false;}
        void MapKey(KeyCode k){
            if(k==KeyCode.B)tool=0;if(k==KeyCode.I)tool=1;if(k==KeyCode.E)tool=2;
            if(k==KeyCode.Home)Center();
            if(k==KeyCode.Delete&&focus>=0){Remember();Z.Set(focus,layer,null);focus=-1;}
        }
        void PaintCell(int x,int y){
            if(!Z.Inside(x,y))return;
            int i=x+y*Z.Width;
            if(tool==2){
                if(E.shift){if(BrushLayer>0)Z.Set(i,BrushLayer,null);else Z.Floor[i]=72;}
                else {for(int l=3;l>0;l--)if(visible[l]&&Z.At(i,l)!=null){Z.Set(i,l,null);return;}Z.Floor[i]=72;}
            }else if(brush==null)Z.Floor[i]=tile;
            else Z.Put(x,y,brush);
        }
        void Flood(int start){
            int source=Z.Floor[start];if(source==tile)return;
            Queue<int> q=new Queue<int>();q.Enqueue(start);Z.Floor[start]=tile;
            int[] steps={1,-1,Z.Width,-Z.Width};
            while(q.Count>0){
                int i=q.Dequeue();
                foreach(int d in steps){
                    int j=i+d;if(j<0||j>=Z.Floor.Length||Math.Abs(j%Z.Width-i%Z.Width)>1||Z.Floor[j]!=source)continue;
                    Z.Floor[j]=tile;q.Enqueue(j);
                }
            }
        }
        void Stroke(int x,int y,int x2,int y2){
            int n=Mathf.Max(Math.Abs(x-x2),Math.Abs(y-y2),1);
            for(int i=0;i<=n;i++)PaintCell(Mathf.RoundToInt(x+(x2-x)*i/(float)n),Mathf.RoundToInt(y+(y2-y)*i/(float)n));
        }
        void Block(int x,int y){
            int sx=Math.Min(ax,x),sy=Math.Min(ay,y),w=Math.Abs(x-ax)+1,h=Math.Abs(y-ay)+1;
            if(tool==7)clip=new Zone("Selection",w,h,0);
            for(int i=0;i<w;i++)for(int j=0;j<h;j++){
                int n=sx+i+(sy+j)*Z.Width;
                if(tool!=7)PaintCell(sx+i,sy+j);
                else {
                    clip.Floor[i+j*w]=Z.Floor[n];
                    for(int l=1;l<4;l++)clip.Set(i+j*w,l,Z.At(n,l));
                }
            }
            if(tool==7){tool=8;Notify("Copied "+w+" x "+h+" cells. Click the top left of a destination to paste.");}
        }
        void Paste(int x,int y){
            if(clip==null){Notify("Drag a selection with Copy first.");return;}
            for(int i=0;i<clip.Floor.Length;i++){
                int xx=x+i%clip.Width,yy=y+i/clip.Width;if(!Z.Inside(xx,yy))continue;
                int n=xx+yy*Z.Width;
                Z.Floor[n]=clip.Floor[i];for(int l=1;l<4;l++)Z.Set(n,l,clip.At(i,l));
            }
        }
        void SelectCell(int n,bool sample){
            focus=-1;detail=0;
            for(int l=3;l>0;l--){
                Stamp t=Z.At(n,l);if(!visible[l]||t==null)continue;
                if(sample)UseBrush(t.Copy());else {focus=n;layer=l;}
                return;
            }
            if(sample)Asset(-1-Z.Floor[n]);
        }
        static void Outline(float x,float y,float w,float h,int color){
            Box(x,y,w,2,color);Box(x,y+h-2,w,2,color);Box(x,y,2,h,color);Box(x+w-2,y,2,h,color);
        }
        void Viewport(){
            const int W=699,H=500;
            Box(267,126,W,H,Dark);GUI.BeginGroup(new Rect(267,126,W,H));
            float ox=Mathf.Round(W/2-cx*zoom),oy=Mathf.Round(H/2-cy*zoom);
            int x=Mathf.FloorToInt((MX-ox)/zoom),y=Mathf.FloorToInt((MY-oy)/zoom);
            bool inside=MX>=0&&MY>=0&&MX<W&&MY<H&&GUI.enabled;
            if(inside&&E.type==EventType.ScrollWheel){
                float previous=zoom;zoom=Mathf.Clamp(zoom-Math.Sign(E.delta.y)*(zoom>=32?8:4),10,80);
                cx+=(MX-W/2)*(1/previous-1/zoom);cy+=(MY-H/2)*(1/previous-1/zoom);E.Use();
            }
            if(inside&&E.type==EventType.MouseDrag&&E.button==2){
                cx=Mathf.Clamp(cx-E.delta.x/zoom,0,Z.Width);cy=Mathf.Clamp(cy-E.delta.y/zoom,0,Z.Height);E.Use();
            }
            if(inside&&Z.Inside(x,y)&&E.type==EventType.MouseDown&&E.button!=2){
                GUI.FocusControl(null);int n=x+y*Z.Width;
                if(E.button==1||tool==1)SelectCell(n,E.button==1);
                else{
                    if(tool!=7)Remember();focus=-1;ax=px=x;ay=py=y;
                    if(tool==6){Z.X=x;Z.Y=y;}
                    else if(tool==5){if(brush==null)Flood(n);else Notify("Fill works on terrain. Use Rect to place a group of objects.");}
                    else if(tool==8)Paste(x,y);
                    else{held=true;if(tool==0||tool==2)PaintCell(x,y);}
                }
                E.Use();
            }
            if(held&&E.type==EventType.MouseDrag&&inside&&Z.Inside(x,y)){
                if(tool==0||tool==2)Stroke(px,py,x,y);px=x;py=y;E.Use();
            }
            if(held&&E.rawType==EventType.MouseUp){
                if(tool==3)Stroke(ax,ay,px,py);
                if(tool==4||tool==7)Block(px,py);held=false;
            }
            if(Paint){
                int minX=Math.Max(0,(int)(-ox/zoom)-1),minY=Math.Max(0,(int)(-oy/zoom)-1);
                int maxX=Math.Min(Z.Width,(int)((W-ox)/zoom)+2),maxY=Math.Min(Z.Height,(int)((H-oy)/zoom)+2);
                for(int l=0;l<=3;l++)if(visible[l])for(int j=minY;j<maxY;j++)for(int i=minX;i<maxX;i++){
                    float u=ox+i*zoom,v=oy+j*zoom;int n=i+j*Z.Width;
                    if(l==0){Icon(-1-Z.Floor[n],u,v,zoom+.2f);continue;}
                    var s=Z.At(n,l);if(s==null)continue;
                    if(l==3){Box(u+1,v+1,17,17,0x704529);T(u+1,v-5,17,"!",Gold,15,true,true);}
                    else{
                        float w=Mathf.Max(8,zoom*s.Scale/100f);
                        if(s.Art>=0)Preview(s.Art,u+(zoom-w)/2,v+zoom-w,w);
                        else Icon(s.Type,u+(zoom-w)/2,v+zoom-w,w);
                    }
                    if(n==focus&&layer==l)Outline(u,v,zoom,zoom,Gold);
                }
                if(grid){
                    for(int i=minX;i<=maxX;i++)Box(ox+i*zoom,0,1,H,Line);
                    for(int j=minY;j<=maxY;j++)Box(0,oy+j*zoom,W,1,Line);
                }
                float sx=ox+Z.X*zoom,sy=oy+Z.Y*zoom;
                Outline(sx,sy,zoom,zoom,Mint);Box(sx+zoom/2-24,sy-21,48,20,On);T(sx+zoom/2-24,sy-25,48,"START",Mint,12,true,true);
                if(inside&&Z.Inside(x,y)){
                    if(held&&(tool==7||tool==4))Outline(ox+Math.Min(x,ax)*zoom,oy+Math.Min(y,ay)*zoom,(1+Math.Abs(x-ax))*zoom,(1+Math.Abs(y-ay))*zoom,Gold);
                    else if(tool==8&&clip!=null)Outline(ox+x*zoom,oy+y*zoom,clip.Width*zoom,clip.Height*zoom,Gold);
                    else if(held&&tool==3){
                        int n=Math.Max(1,Math.Max(Math.Abs(x-ax),Math.Abs(y-ay)));
                        for(int i=0;i<=n;i++)Outline(ox+Mathf.Round(ax+(x-ax)*i/(float)n)*zoom,oy+Mathf.Round(ay+(y-ay)*i/(float)n)*zoom,zoom,zoom,Gold);
                    }else Outline(ox+x*zoom,oy+y*zoom,zoom,zoom,ColorKey());
                }
            }
            GUI.EndGroup();
            T(268,637,175,inside&&Z.Inside(x,y)?"X "+x+"    Y "+y+"   /   "+Name(-1-Z.Floor[x+y*Z.Width]):Z.Width+" x "+Z.Height+"   /   "+Z.Marks.Count+" marks",Muted);
        }
        int ColorKey(){return tool==2?0xff6454:0xffffff;}
        bool grid;
        static readonly string[] Layers={"Floor","Scenery","Actors","Rules"};
        void MapPage(){
            Palette();
            for(int i=0;i<Tools.Length;i++)if(Btn(267+78*i,79,74,37,Tools[i],i==tool?On:Idle)){tool=i;focus=-1;held=false;}
            Viewport();
            for(int i=0;i<4;i++)if(Btn(449+76*i,635,73,32,Layers[i],visible[i]?On:Idle))visible[i]=!visible[i];
            if(Btn(756,635,65,32,"Grid",grid?On:Idle))grid=!grid;
            if(Btn(825,635,141,32,"Center   "+zoom+" px"))Center();
            if(Z.Marks.Count>=3000)Notify("Room limit reached. Remove some objects to add more.");
            Inspector();
        }
    }
}
#endif
