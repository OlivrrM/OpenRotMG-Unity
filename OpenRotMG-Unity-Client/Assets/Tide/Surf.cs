using UnityEngine;
using Tide.Net;
using System.Collections.Generic;

namespace Tide {
    public sealed partial class Canvas2D {
        Texture2D wakes;
        readonly Color32[] slopes=new Color32[WaveField.N*WaveField.N];
        public void Occluder(int x,int y) {
            int i=TerrainIndex(x,y);
            if(terrainMask[i].r==0&&terrainMask[i].g==0) terrainMask[i].a=255;
        }
        static byte Channel(float x) { return (byte)Mathf.Clamp(128+195*x,0,255); }
        public void Waves(WaveField field) {
            if(wakes==null) {
                wakes=new Texture2D(WaveField.N,WaveField.N,TextureFormat.RGBA32,false);
                wakes.wrapMode=TextureWrapMode.Repeat; wakes.filterMode=FilterMode.Bilinear;
                groundPass.SetTexture("_Wake",wakes);castPass.SetTexture("_Wake",wakes);
            }
            float[] h=field.Height;
            for(int i=0;i<h.Length;i++) {
                int x=i&127,y=i>>7;
                float sx=h[WaveField.At(x-1,y)]-h[WaveField.At(x+1,y)];
                float sy=h[WaveField.At(x,y-1)]-h[WaveField.At(x,y+1)];
                slopes[i]=new Color32(Channel(sx),Channel(sy),Channel(h[i]),field.Foam[i]);
            }
            wakes.SetPixels32(slopes);wakes.Apply(false,false);
        }
    }

    public sealed partial class Painter {
        readonly WaveField sea=new WaveField();
        World liquidWorld;
        string liquidMap;
        float waveTime,spitDelay;
        int lastDraw;
        readonly System.Random weather=new System.Random(8927);
        Dictionary<int,Vector2> feet=new Dictionary<int,Vector2>(),recent=new Dictionary<int,Vector2>();
        struct Drop {
            public Vector2 p,v;
            public float age,life,scale;
            public bool hot;
        }
        readonly Drop[] drops=new Drop[80];
        int dropIndex;
        float Random01() { return (float)weather.NextDouble(); }
        void Burst(Vector2 at,bool hot,int amount) {
            for(int n=0;n<amount;n++) {
                Drop d=new Drop();
                d.p=at;d.hot=hot;
                d.v=Controls.Rotate(Vector2.right,6.283f*Random01())*(.33f+Random01());
                d.life=hot?.46f+.38f*Random01():.18f+.14f*Random01();
                d.scale=hot?.059f+Random01()*.068f:.04f+Random01()*.045f;
                drops[dropIndex++%drops.Length]=d;
            }
        }
        void FountainFoam(World w,Actor a) {
            // Replay the spray's seeds at contact time. This works even if a
            // render frame misses a burst, and never depends on the camera.
            float now=Time.time-FountainFlight,radius=FountainSpeed*FountainFlight;
            int burst=Mathf.FloorToInt(now*20);
            for(int i=0;i<3;i++) {
                float age=now-(burst-i)*.05f;
                if(age<0||age>=.14f) continue;
                for(int j=0;j<4;j++) {
                    float angle=FountainDirection(a.Id,burst-i,j);
                    float dx=Mathf.Cos(angle),dy=Mathf.Sin(angle);
                    int x=Mathf.FloorToInt((a.X+radius*dx)*8),y=Mathf.FloorToInt((a.Y+radius*dy)*8);
                    if(!IsWater(Terrain(w,x>>3,y>>3))||w.ProtectedFloor(x>>3,y>>3,Kind.StopsSink)) continue;
                    // A bright contact pixel breaks into a fainter outward fleck.
                    sea.SplashPixel(x,y,3-i);
                    if(i>0) {
                        x+=Mathf.RoundToInt(dx);y+=Mathf.RoundToInt(dy);
                        if(!w.ProtectedFloor(x>>3,y>>3,Kind.StopsSink)) sea.SplashPixel(x,y,1);
                    }
                }
            }
        }
        void Current(World w,int mx,int my) {
            bool reset=liquidWorld!=w||liquidMap!=w.Map||Time.frameCount-lastDraw>2;
            lastDraw=Time.frameCount;
            if(reset) {
                liquidMap=w.Map;liquidWorld=w;feet.Clear();sea.Reset();spitDelay=0;waveTime=0;
                System.Array.Clear(drops,0,drops.Length);
            }
            float dt=Mathf.Min(.1f,Time.deltaTime);
            waveTime+=dt; spitDelay-=dt;
            if(waveTime<WaveField.Tick&&!reset) return;
            int lava=0;
            Vector2 source=Vector2.zero;
            for(int y=my-16;y<my+16;y++) for(int x=mx-16;x<mx+16;x++) {
                int t=Terrain(w,x,y);
                bool hot=IsLava(t);
                // A dry guard strip prevents waves wrapping across the edge.
                sea.Tile(x,y,x==mx-16||y==my-16||x==mx+15||y==my+15?0:hot?2:IsWater(t)?1:0);
                if(hot&&spitDelay<=0) {
                    Vector2 screen=Project(x+.5f,y+.5f);
                    if(screen.x>left&&screen.x<right&&screen.y>0&&screen.y<352&&weather.Next(++lava)==0)
                        source=new Vector2(x+.15f+Random01()*.7f,y+.15f+Random01()*.7f);
                }
            }
            if(lava>0) {
                Burst(source,true,2+weather.Next(3)); sea.Push(source.x,source.y,.43f);
                spitDelay=.24f+Random01()*.43f;
            }
            recent.Clear();
            sea.ClearFoam();
            foreach(Actor a in visible) {
                if(a.Type==0x1c7) FountainFoam(w,a);
                if(a!=player&&!a.Kind.Player&&!a.Kind.Enemy) continue;
                int tile=Terrain(w,(int)a.X,(int)a.Y);
                bool hot=IsLava(tile);
                if(!hot&&!IsWater(tile)) continue;
                Vector2 pos=new Vector2(a.X,a.Y),previous;
                bool enter=!feet.TryGetValue(a.Id,out previous);
                bool moving=(pos-previous).sqrMagnitude>(hot?.068f:.17f);
                if(enter||moving) {
                    sea.Push(pos.x,pos.y,hot?-.29f:enter?-.28f:-.17f);
                    if(enter||a==player) Burst(pos,hot,hot?(enter?4:2):(enter?2:1));
                    previous=pos;
                }
                recent[a.Id]=previous;
            }
            var swap=feet; feet=recent; recent=swap;
            while(waveTime>=WaveField.Tick) { waveTime-=WaveField.Tick; sea.Advance(); }
            c.Waves(sea);
        }
        void Spray() {
            if(liquidWorld==null) return;
            for(int i=0;i<drops.Length;i++) {
                Drop d=drops[i];
                if(d.life<=0) continue;
                d.age+=Mathf.Min(.1f,Time.deltaTime);
                Vector2 pos=d.p+d.v*d.age;
                if(d.age>=d.life) {
                    sea.Push(pos.x,pos.y,d.hot?-.17f:-.035f);
                    drops[i].life=0; continue;
                }
                drops[i]=d;
                Vector2 p=Project(pos.x,pos.y);
                float u=d.age/d.life;
                p.y-=size*4.8f*d.age*(d.life-d.age);
                float r=Mathf.Max(1,size*d.scale*(1-.44f*u));
                if(p.x<left+1||p.x>right-1||p.y<0||p.y>360) continue;
                if(d.hot) c.Soft(p.x,p.y,r*6,r*6,93,0xff7215);
                c.BoxAt(p.x-r*.5f,p.y-r*.5f,r,r,d.hot?(u>.75f?0xf05312:0xffbc36):0xb0eeff,d.hot?240:158);
                if(d.hot&&r>2) c.BoxAt(p.x-r*.5f,p.y-r*.5f,r*.55f,r*.55f,0xffeb89);
            }
        }
    }
}
