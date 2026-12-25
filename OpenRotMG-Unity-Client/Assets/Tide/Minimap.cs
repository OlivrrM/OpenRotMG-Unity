using UnityEngine;
using System.Collections.Generic;
using Tide.Net;
using C=Tide.Canvas2D;

namespace Tide {
    public sealed partial class Canvas2D {
        Texture2D radar;
        public void MapImage(Color32[] pixels,bool changed) {
            if(radar==null) {
                radar=new Texture2D(192,192,TextureFormat.RGBA32,false);
                radar.filterMode=FilterMode.Point; radar.wrapMode=TextureWrapMode.Clamp;
                mat.SetTexture("_MiniMap",radar);
                changed=true;
            }
            if(changed) { radar.SetPixels32(pixels); radar.Apply(false,false); }
            if(!HasSurfaceSpace) return;
            int at=count;
            RectAt(4,4,192,192,0xffffff);
            if(at==count) return;
            uv[at]=Vector2.zero; uv[at+1]=Vector2.right;
            uv[at+2]=Vector2.one; uv[at+3]=Vector2.up;
            for(int i=at;i<count;i++) modes[i]=new Vector2(7,0);
        }
    }

    public sealed partial class Painter {
        public bool MapHover;
        readonly Color32[] pixels=new Color32[192*192];
        readonly int[] columns=new int[192];
        World mapWorld;
        string mapName;
        float scale=4,minimum,lastX,lastY,lastScale;
        int tileCount;
        float refreshAt;
        public float MapScale { get { return scale; } }
        void InitMap(World w) {
            if(w==mapWorld && w.Map==mapName) return;
            mapName=w.Map;mapWorld=w;
            scale=4;lastScale=0;
            int shorter=Mathf.Max(1,Mathf.Min(w.Width,w.Height));
            minimum=shorter<48?1:192f/shorter;
        }
        public void ZoomMap(World w,int change) {
            InitMap(w);
            if(change<0) scale=Mathf.Max(minimum,scale*.5f);
            if(change>0) {
                float level=4;
                while(level*.5f>scale+.00001f) level*=.5f;
                scale=level;
            }
        }
        static float Center(float player,int dimension,float radius) {
            return dimension<=radius*2?dimension*.5f:Mathf.Clamp(player,radius,dimension-radius);
        }
        Vector2 MapCenter(World w) {
            float radius=96/scale;
            return new Vector2(Center(w.Me.X,w.Width,radius),Center(w.Me.Y,w.Height,radius));
        }
        Vector2 Marker(Actor a,Vector2 center) {
            Vector2 v=new Vector2((a.X-center.x)*scale,(a.Y-center.y)*scale);
            float d=Mathf.Max(Mathf.Abs(v.x),Mathf.Abs(v.y));
            if(d>94 && a.Kind.Player) v*=94/d;
            return new Vector2(100,100)+v;
        }
        public Vector2 MapPoint(World w,Actor a) {
            InitMap(w);return Marker(a,MapCenter(w));
        }
        bool OnMap(Actor a) {
            Definition d=c.Catalog.Find(a.Type);
            return d==null||!d.Hidden;
        }
        public void FindTargets(World w,Vector2 point,bool all,List<Actor> result) {
            InitMap(w);
            result.Clear();
            if(w.Me==null) return;
            Vector2 center=MapCenter(w);
            foreach(Actor a in w.Actors.Values) {
                if(a==w.Me||!a.Kind.Player||!OnMap(a)) continue;
                if(all||(Marker(a,center)-point).sqrMagnitude<=36) result.Add(a);
            }
            result.Sort(delegate(Actor a,Actor b) {
                float da=all?a.Distance2(w.Me.X,w.Me.Y):(Marker(a,center)-point).sqrMagnitude;
                float db=all?b.Distance2(w.Me.X,w.Me.Y):(Marker(b,center)-point).sqrMagnitude;
                return da==db?a.Id.CompareTo(b.Id):da.CompareTo(db);
            });
        }
        void MapTerrain(World w,Vector2 center) {
            // One small texture keeps the world and HUD within Unity 5's 16-bit mesh limit even at full zoom-out.
            float x0=Mathf.Round(center.x*scale)/scale,y0=Mathf.Round(center.y*scale)/scale;
            bool dirty=lastScale!=scale || tileCount!=w.Tiles.Count || Time.unscaledTime>=refreshAt;
            if(dirty || (Time.unscaledTime>=refreshAt-.45f && (lastX!=x0||lastY!=y0))) {
                dirty=true; lastScale=scale; lastX=x0;lastY=y0; tileCount=w.Tiles.Count;
                refreshAt=Time.unscaledTime+.5f;
                for(int x=0;x<192;x++) columns[x]=Mathf.FloorToInt(x0+(x-95.5f)/scale);
                int prevY=-100000;
                for(int y=0;y<192;y++) {
                    int gy=Mathf.FloorToInt(y0+(y-95.5f)/scale),row=y*192;
                    if(gy==prevY) { System.Array.Copy(pixels,row-192,pixels,row,192); continue; }
                    prevY=gy;
                    int prevX=-100000;
                    Color32 col=new Color32(0,0,0,255);
                    for(int x=0;x<192;x++) {
                        int gx=columns[x];
                        if(gx!=prevX) {
                            prevX=gx;
                            Island land=w as Island;
                            int tile=land!=null&&!land.Seen(gx,gy)||gx<0||gy<0||gx>=w.Width||gy>=w.Height?-1:Terrain(w,gx,gy);
                            Definition d=tile<0?null:c.Catalog.Find(-1-tile);
                            int rgb=tile<0?0:d==null?(types.Water[tile]?0x376baa:0x648344):d.Color;
                            col=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
                        }
                        pixels[row+x]=col;
                    }
                }
            }
            c.MapImage(pixels,dirty);
        }
        void MapBox(World w,Controls pad) {
            InitMap(w);
            Vector2 center=MapCenter(w);
            MapTerrain(w,center);
            Vector2 mouse=new Vector2((pad.Pointer.x-right)/.6f,pad.Pointer.y/.6f);
            bool hover=MapHover&&!pad.Pad&&mouse.x>=4&&mouse.x<196&&mouse.y>=4&&mouse.y<196&&
                !(mouse.x>=172&&mouse.y<35);
            Actor best=null;float dist=37;int nearby=0;
            for(int pass=0;pass<2;pass++) foreach(Actor a in w.Actors.Values) {
                Island land=w as Island;
                if(land!=null&&!land.Seen((int)a.X,(int)a.Y)) continue;
                if(a==player||a.Kind.Player!=(pass==1)||!OnMap(a)) continue;
                int color=a.Kind.Player?(a.Condition(21)?0x7f7f7f:0xffff00):a.Kind.Enemy?0xff0000:a.Kind.Portal?0x00ffff:
                    a.Kind.Bag?0x9f45df:a.Kind.Cover?0x222222:a.Kind.Solid?0x145214:-1;
                if(color<0) continue;
                Vector2 p=Marker(a,center);
                if(p.x<6||p.y<6||p.x>194||p.y>194) continue;
                if(hover && pass==1) {
                    float d=(p-mouse).sqrMagnitude;
                    if(d<=36) {
                        nearby++;
                        if(d<dist) { best=a;dist=d; }
                        c.RectAt(Mathf.Clamp(p.x-3,4,190),Mathf.Clamp(p.y-3,4,190),6,6,0xffffff);
                    }
                }
                float n=(pass==1||a.Kind.Enemy)?4:Mathf.Clamp(scale,1,4);
                c.RectAt(p.x-n*.5f,p.y-n*.5f,n,n,color);
            }
            Vector2 me=Marker(player,center);
            for(int i=0;i<8;i++) for(int j=-(7-i)/2;j<=(7-i)/2;j++) {
                float x=me.x-sin*(i-2)+cos*j, y=me.y-cos*(i-2)-sin*j;
                if(x>=4&&x<195&&y>=4&&y<195) c.RectAt(x,y,1.4f,1.4f,0x0000ff);
            }
            if(!c.Legacy||TouchDeck.Mobile||mouse.x>168&&mouse.x<200&&mouse.y<36&&mouse.y>=0) {
                for(int i=0;i<4;i++) {
                    c.RectAt(183-i,17-i,2*i+2,1,scale>=4?0x777777:0xffffff);
                    c.RectAt(183-i,26+i,2*i+2,1,scale<=minimum?0x777777:0xffffff);
                }
                c.RectAt(178,21,12,2,Gray);
            }
            for(int i=0;i<4;i++) {
                c.RectAt(4-i,196+i,192+i*2,1,0,55-i*12);
                c.RectAt(i,4,1,192,0,10+i*10);
            }
            if(best!=null) {
                float y=Mathf.Clamp(mouse.y-16,4,164);
                c.Bevel(-181,y,177,34,0x222222);
                c.Emblem(best.Type,-176,y+5,24,C.Friend);
                c.RankStar(best.Stat[30],-146,y+8);
                c.Label(best.Name+(nearby>1?" +"+(nearby-1):""),-126,y+7,16,NameColor(best),true,false,116);
            }
        }
    }

    public sealed partial class Harbour {
        readonly List<Actor> targets=new List<Actor>();
        void ShowTargets(Vector2 where,bool all) {
            if(remote==null||remote.Me==null) return;
            painter.FindTargets(remote,where,all,targets);
            if(targets.Count>0) Go(Page.MapPlayers);
            else if(all) remote.Say("No other players on the map.");
        }
        void MapPlayers() {
            if(remote==null || remote.Me==null || targets.Count==0) { Go(Page.Playing);return; }
            int total=targets.Count,count=Mathf.Min(total,6);
            if(Ready && !controls.Pad && Input.mouseScrollDelta.y!=0)
                selected=Mathf.Clamp(selected-(Input.mouseScrollDelta.y>0?1:-1),0,total-1);
            if(controls.Pad||Input.GetKeyDown(KeyCode.UpArrow)||Input.GetKeyDown(KeyCode.DownArrow)) Move(total);
            int first=Mathf.Clamp(selected-5,0,total-count);
            float origin=options.Values[1]?520:440;
            c.Origin=origin;
            int height=75+count*34;
            c.Bevel(-233,5,229,height,0x999999);
            c.Bevel(-232,6,227,height-2,0x363636);
            c.Label("Players", -218,14,18);
            c.Label((selected+1)+" / "+total,-85,17,14,Silver,false,true,94);
            c.Label("x",-20,12,18,Silver,true,true);
            float x=(controls.Pointer.x-origin)/.6f,y=controls.Pointer.y/.6f;
            bool close=Ready&&controls.Click&&(x< -233||x>=-4||y<5||y>5+height||(x> -36&&y<38));
            bool choose=false;
            for(int j=0;j<count;j++) {
                int i=first+j,top=41+34*j;
                Actor a=targets[i];
                bool hover=!controls.Pad&&x>=-225&&x< -12&&y>=top&&y<top+33;
                if(hover&&Ready&&controls.Click) selected=i;
                if(hover&&i!=selected) c.RectAt(-225,top,213,32,0x464646);
                if(i==selected) c.RectAt(-225,top,213,32,0x545454);
                c.Emblem(a.Type,-220,top+4,24,C.Friend);
                c.RankStar(a.Stat[30],-189,top+8);
                c.Label(a.Name,-169,top+6,16,a.Stat[56]>0?0xffdc00:0xdddddd,true,false,106);
                c.Label("Lv "+a.Stat[7],-41,top+7,14,Silver,false,true,54);
                if(hover&&Ready&&controls.Click) choose=true;
            }
            Actor target=targets[selected];
            int ty=42+34*count;
            string reason=remote.TeleportError(target);
            bool hit=!controls.Pad&&x>=-225&&x< -12&&y>=ty&&y<ty+30;
            c.Bevel(-225,ty,213,29,hit&&reason==""?0x666666:0x252525);
            c.Label(reason==""?"Teleport":reason,-119,ty+5,16,reason==""?0xffffff:Silver,true,true,204);
            c.Origin=80;
            if(close||Back) { Go(Page.Playing);return; }
            if(Ready&&!choose&&(controls.Ok||hit&&controls.Click)&&reason=="") {
                remote.Teleport(target);
                Go(Page.Playing);
            }
        }
    }
}
