using UnityEngine;
using System.Collections.Generic;
using Tide.Net;
using C = Tide.Canvas2D;
using Types = Tide.Net.Types;

namespace Tide {
    public sealed partial class Painter {
        readonly C c;
        readonly Types types;
        readonly List<Actor> visible=new List<Actor>();
        Vector4 lamp,beacon,fire;
        bool enhanced;
        float size;
        public Painter(C canvas,Types data) { c=canvas; types=data; }
        public void Finish() { c.Finish(enhanced,lamp,beacon,fire); }
        public void Title(bool home=false,bool picking=false) {
            enhanced=false; c.Wide=false; c.Origin=80; c.Depth=1300;
            if(picking&&c.LoadSelector()) return;
            c.ReleaseSelector();
            c.BoxAt(0,0,640,360,0x161616);
            if(c.Background!=null) {
                float x=Time.unscaledTime%128+10;
                size=30; sin=-.70710678f; cos=.70710678f;
                Axes(x,41,320,180);
                for(int dy=-13;dy<=13;dy++) for(int dx=-13;dx<=13;dx++) {
                    int gx=(int)x+dx,gy=41+dy;
                    int m=2*(gy*128+(gx&127));
                    Vector3 p=Point(gx+.5f,gy+.5f);
                    if(p.x<50||p.x>590||p.y< -40||p.y>400) continue;
                    Definition tile=c.Catalog.Find(-1-c.Background[m]);
                    if(tile!=null&&tile.Tiles.Length>0) {
                        Floor(gx,gy,tile.Select(m,0,0),1,0,tile);
                        Borders(null,gx,gy,c.Background[m],tile);
                    }
                }
                // Draw the entire terrain first, then props from the far diagonal to the near one.
                for(int depth=-26;depth<=26;depth++) for(int dx=-13;dx<=13;dx++) {
                    int dy=dx+depth;
                    if(dy< -13||dy>13) continue;
                    int gx=(int)x+dx,gy=41+dy;
                    int m=2*(gy*128+(gx&127));
                    int id=c.Background[m+1]; if(id<0) continue;
                    Vector3 p=Point(gx+.5f,gy+.5f);
                    if(p.x<50||p.x>590||p.y< -40||p.y>400) continue;
                    Definition obj=c.Catalog.Find(id); if(obj==null) continue;
                    Frame f=obj.Select(m,0,Time.time);
                    if(f.W==0) continue;
                    c.Depth=p.z-14;
                    if(obj.Cap.W!=0) Wall(gx+.5f,gy+.5f,f,obj.Cap,1);
                    else c.Outline(f,p.x-f.W*1.5f,368-p.y-f.H*3,f.W*3,f.H*3);
                }
            }
            c.Depth=0;
            c.BoxAt(80,0,480,360,0x2b2b2b,204);
            c.BoxAt(0,0,80,360,0); c.BoxAt(560,0,80,360,0);
            if(home) {
                c.Soft(320,111,276,247,172,0xc80809);
                c.Soft(320,107,235,228,122,0xed080d);
                if(!c.Graphic(30,0,48)) {
                    c.Emblem(0x30e,315,128,170,C.Fox);
                    c.Wordmark(320,201);
                    c.RectAt(0,520,800,52,0x545454);
                }
                c.Label(Harbour.GameName+"   v123.5.1",3,585,12,0x9a9a9a,false);
            } else if(!c.Graphic(4,0,504)) c.RectAt(0,520,800,52,0x545454);
        }
        public void WorldView(World world,Options opts,Controls input) {
            if(world.Me!=null) { Playfield(world,opts,input); return; }
            c.BoxAt(0,0,640,360,C.Ink);
        }
    }
}
