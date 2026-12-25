using UnityEngine;
using Tide.Net;

namespace Tide {
    public sealed partial class Canvas2D {
        public void Surface(Frame f,Vector3 a,Vector3 b,Vector3 c,Vector3 d,int color,int mode) {
            if(count>=vertices.Length || f.W==0) return;
            int start=count; count+=4;
            vertices[start]=a; vertices[start+1]=b; vertices[start+2]=c; vertices[start+3]=d;
            float u=(f.X+.09f)*unitX,v=(f.Y+.09f)*unitY;
            float r=(f.X+f.W-.09f)*unitX,t=(f.Y+f.H-.09f)*unitY;
            uv[start]=new Vector2(u,t);uv[start+1]=new Vector2(r,t);
            uv[start+2]=new Vector2(r,v);uv[start+3]=new Vector2(u,v);
            // The reflection pass needs the atlas bounds even on a single triangle.
            if(groundEnd>0 && effectsEnd==0) {
                origins[start]=new Vector2(f.X,f.Y);
                spans[start]=new Vector2(f.W,f.H);
            }
            Color32 shade=ColorOf(color,255);
            for(int i=start;i<start+4;i++) { modes[i]=new Vector2(mode,0); colors[i]=shade; }
        }
        // Less ambient light reaches the junction between vertical faces and ground.
        public void WallContact(int first) {
            for(int i=first*4;i<count;i++) if((i&3)>=2) {
                Color32 col=colors[i];
                colors[i]=new Color32((byte)(col.r*9/10),(byte)(col.g*9/10),(byte)(col.b*92/100),col.a);
            }
        }
        public void ScrollTile(Frame tile,Vector2 offset,bool water) {
            Vector2 m=new Vector2((water?10:8)+Mathf.Repeat(offset.x,1),Mathf.Repeat(offset.y,1));
            // Packed sheets may start on a four-pixel boundary. Scroll within
            // this tile's own frame even when its atlas origin is not a multiple of eight.
            Vector2 origin=new Vector2(tile.X,tile.Y);
            for(int i=count-4;i<count;i++) { modes[i]=m;origins[i]=origin; }
        }
        public void MaskTile(Vector2 mask,int quarterTurns) {
            for(int k=0;k<4;k++) {
                int corner=(k-quarterTurns)&3;
                modes[count-4+k]=mask+new Vector2(16+(corner==1||corner==2?3.97f:.03f),corner<2?3.97f:.03f);
            }
        }
        public void Triangle(Frame f,Vector3 a,Vector3 b,Vector3 c,Vector2 ua,Vector2 ub,Vector2 uc,int tint) {
            if(count>=vertices.Length) return;
            int start=count;
            if(f.W==0) f=new Frame { X=2,Y=17,W=1,H=1 };
            Surface(f,a,b,c,c,tint,1);
            Vector2 corner=new Vector2((f.X+.025f)*unitX,(f.Y+.025f)*unitY);
            Vector2 delta=new Vector2((f.W-.05f)*unitX,(f.H-.05f)*unitY);
            uv[start]=corner+Vector2.Scale(ua,delta);
            uv[start+1]=corner+Vector2.Scale(ub,delta);
            uv[start+2]=uv[start+3]=corner+Vector2.Scale(uc,delta);
        }
    }

    public sealed partial class Painter {
        // Flash projects each XY unit to 50 stage pixels and each unit of Z straight up by 50.
        // Depth stays independent of that projection so the ground remains square at every angle.
        public const float PitchCos=1f;
        Vector3 cameraRight,cameraSouth,cameraUp;
        Vector3 pivot;
        float baseX,baseY;
        void Axes(float x,float y,float centerX,float centerY) {
            cameraRight=new Vector3(cos,-sin,-sin*.5f)*size;
            cameraSouth=new Vector3(-sin,-cos,-cos*.5f)*size;
            cameraUp=new Vector3(0,1,-.8660254f)*size;
            baseX=x; baseY=y; pivot=new Vector3(centerX,360-centerY,680);
        }
        Vector3 Point(float x,float y) { return pivot+cameraRight*(x-baseX)+cameraSouth*(y-baseY); }
        void Floor(float x,float y,Frame tile,int mode,float layer,Definition art=null,bool overlay=false) {
            if(tile.W==0 || !c.HasSurfaceSpace) return;
            Vector3 bias=new Vector3(0,0,-layer*size);
            c.Surface(tile,Point(x,y)+bias,Point(x+1,y)+bias,Point(x+1,y+1)+bias,Point(x,y+1)+bias,0xffffff,mode);
            if(art==null || tile.W!=8 || tile.H!=8) return;
            TileScroll motion=overlay?art.Overlay:art.Motion;
            Vector2 delta=new Vector2(art.OffsetX,art.OffsetY);
            if(art.RandomOffset && !overlay) {
                int seed=unchecked((int)x*73856093^(int)y*19349663);
                delta+=new Vector2(seed&7,(seed>>4)&7)*.125f;
            }
            if(motion!=null && motion.Kind!=0) {
                float t=Time.time;
                if(motion.Kind==1) delta+=new Vector2(-motion.X*t,motion.Y*t);
                else delta+=new Vector2(-Mathf.Sin(motion.X*t),Mathf.Sin(motion.Y*t));
            }
            if(delta!=Vector2.zero) c.ScrollTile(tile,delta,mode==2);
        }
        readonly int[] neighborTiles=new int[9];
        void Borders(World w,int x,int y,int id,Definition ground) {
            // Flash builds four quadrants from the higher-priority neighbors only.
            if(id==255) return;
            int pattern=id;
            // Enhanced shores replace the one-way edge mask with a two-sided
            // transition. Keep ordinary ground blends and the title map intact.
            bool shores=enhanced&&w!=null,liquid=shores&&(IsWater(id)||IsLava(id));
            bool any=false;
            for(int i=0;i<9;i++) {
                int ox=x+i%3-1,oy=y+i/3-1;
                int other=w==null?c.Background[2*((oy&127)*128+(ox&127))]:w.Ground(ox,oy);
                Definition d=other==id||other<0||other>=253?null:c.Catalog.Find(-1-other);
                if(d!=null && d.Blend>ground.Blend && (!shores||liquid==(IsWater(other)||IsLava(other)))) {
                    any=true; neighborTiles[i]=other;
                }
                else neighborTiles[i]=-1;
                pattern=unchecked(pattern*31+(neighborTiles[i]<0?id:other));
            }
            if(!any) return;
            maskPattern=pattern;
            for(int q=0;q<4;q++) {
                int col=q%2,row=q/2,turn=row==0?col-1:2-col;
                int hor=neighborTiles[3+col*2],vert=neighborTiles[1+row*6],diag=neighborTiles[col*2+row*6];
                int a=col==row?hor:vert,b=col==row?vert:hor;
                if(a>=0 && b>=0) {
                    if(a==b) Corner(x,y,col,row,a,0,turn);
                    else { Corner(x,y,col,row,a,3,turn); Corner(x,y,col,row,b,4,turn); }
                } else if(a>=0) Corner(x,y,col,row,a,1,turn-1);
                else if(b>=0) Corner(x,y,col,row,b,1,turn);
                else if(diag>=0) Corner(x,y,col,row,diag,2,turn);
            }
        }
        int maskPattern;
        void Corner(int x,int y,int col,int row,int tile,int mask,int turn) {
            Definition art=c.Catalog.Find(-1-tile);
            int seed=(x*73856093)^(y*19349663);
            Frame f=art.Select(seed,0,Time.time);
            if(f.W!=8||f.H!=8||!c.HasSurfaceSpace) return;
            f.W=f.H=4;f.X+=4*col;f.Y+=4*(1-row);
            float u=x+.5f*col,v=y+.5f*row;
            Vector3 bias=new Vector3(0,0,mask==4?-.12f:-.06f);
            c.Surface(f,Point(u,v)+bias,Point(u+.5f,v)+bias,Point(u+.5f,v+.5f)+bias,Point(u,v+.5f)+bias,0xffffff,1);
            Vector2 m=c.Catalog.Masks[mask];
            if(mask==1) m.x+=4*((unchecked(maskPattern^(col*73856093)^(row*19349663))&0x7fffffff)%3);
            c.MaskTile(m,turn);
        }
        int CompareTiles(int a,int b) {
            if(a<0||a>=253) return b>=0&&b<253?b:-1;
            if(b<0||b>=253) return a;
            Definition aa=c.Catalog.Find(-1-a),bb=c.Catalog.Find(-1-b);
            return aa!=null&&(bb==null||aa.Priority>=bb.Priority)?a:b;
        }
        public int Terrain(World w,int x,int y) {
            int id=w.Ground(x,y);
            if(id<0 && w is Island) {
                Island solo=(Island)w;
                return solo.Portable?solo.MappedTile(x,y):solo.Backdrop;
            }
            if(id!=253) return id;
            return CompareTiles(CompareTiles(w.Ground(x-1,y),w.Ground(x+1,y)),
                CompareTiles(w.Ground(x,y-1),w.Ground(x,y+1)));
        }
        // A composite square draws one quarter from each adjacent pair of ground types.
        void Composite(World w,int x,int y,int fallback) {
            for(int row=0;row<2;row++) for(int col=0;col<2;col++) {
                int dx=col*2-1,dy=row*2-1;
                int id=CompareTiles(w.Ground(x+dx,y),w.Ground(x,y+dy));
                if(id<0) id=CompareTiles(w.Ground(x+dx,y+dy),-1);
                if(id<0) id=fallback;
                Definition ground=id<0?null:c.Catalog.Find(-1-id);
                if(ground==null) continue;
                Frame f=ground.Select((x*73856093)^(y*19349663),0,Time.time);
                f.W/=2;f.H/=2;
                f.X+=col*f.W;f.Y+=(1-row)*f.H;
                float u=x+.5f*col,v=y+.5f*row;
                c.Surface(f,Point(u,v),Point(u+.5f,v),Point(u+.5f,v+.5f),Point(u,v+.5f),0xffffff,1);
            }
        }
        void Wall(float x,float y,Frame side,Frame cap,float height,int hidden=0,bool occlusion=false) {
            Vector3 a=Point(x-.5f,y-.5f),b=Point(x+.5f,y-.5f),d=Point(x-.5f,y+.5f),e=Point(x+.5f,y+.5f);
            Vector3 h=cameraUp*height;
            int start=c.QuadCount;
            if((hidden&8)==0) c.Surface(side,a+h,b+h,b,a,0xc9c9c9,1);
            if((hidden&4)==0) c.Surface(side,b+h,e+h,e,b,0xababab,1);
            if((hidden&2)==0) c.Surface(side,e+h,d+h,d,e,0xdddddd,1);
            if((hidden&1)==0) c.Surface(side,d+h,a+h,a,d,0xbababa,1);
            if(occlusion) c.WallContact(start);
            c.Surface(cap,a+h,b+h,e+h,d+h,0xffffff,1);
        }
        readonly System.Collections.Generic.Dictionary<int,int> linked=new System.Collections.Generic.Dictionary<int,int>();
        public int Connections(Actor a) {
            int bits=0,conn=a.Stat[41],x=(int)a.X,y=(int)a.Y;
            // Four cardinal nibbles of the server's eight-neighbor connection word.
            for(int i=0;i<4;i++) {
                int state=(conn>>(8*i))&15;
                int other;
                if(state==1 || (state==0 && linked.TryGetValue(World.Cell(x+(i==0?-1:i==2?1:0),
                    y+(i==1?1:i==3?-1:0)),out other) && other==a.Type)) bits|=1<<i;
            }
            return bits;
        }
        void ConnectedWall(Actor a,Definition d,Frame side) {
            int links=Connections(a);
            int arms=(links&1)+((links>>1)&1)+((links>>2)&1)+((links>>3)&1);
            int shape=arms<2?arms:arms==2?(links==5||links==10?3:2):arms+1;
            Frame cap=d.Shapes[shape];
            if(cap.W==0) cap=side;
            Vector3 center=Point(a.X,a.Y),rise=cameraUp*d.Height;
            float r=d.BaseRadius,t=d.TopRadius;
            Vector3 top=center+rise;
            Frame core=cap,arm=cap,edge=side,endFace=side;
            if(t==.25f && cap.W==8) {
                core.X+=2;core.Y+=2;core.W=core.H=4;
                arm=core;arm.H=2;arm.Y+=2;
                if(t==r && d.Height==.5f) {
                    edge.W=2;edge.H=4;endFace.X+=2;endFace.H=endFace.W=4;
                }
            }
            c.Surface(core,top-t*(cameraRight+cameraSouth),top+t*(cameraRight-cameraSouth),
                top+t*(cameraRight+cameraSouth),top-t*(cameraRight-cameraSouth),0xffffff,1);
            for(int i=0;i<4;i++) {
                Vector3 axis=i==0?-cameraRight:i==1?cameraSouth:i==2?cameraRight:-cameraSouth;
                Vector3 cross=i==0?cameraSouth:i==1?cameraRight:i==2?-cameraSouth:-cameraRight;
                Vector3 b=center+r*axis,u=top+t*axis;
                if((links&(1<<i))==0) {
                    c.Surface(endFace,u-cross*t,u+cross*t,b+cross*r,b-cross*r,i%2==0?0xbdbdbd:0xd9d9d9,1);
                    continue;
                }
                Vector3 end=center+axis*.5f,lip=end+rise;
                if(t<.5f) c.Surface(arm,u-cross*t,u+cross*t,lip+cross*t,lip-cross*t,0xffffff,1);
                for(int s=-1;s<=1;s+=2)
                    c.Surface(edge,u+s*cross*t,lip+s*cross*t,end+s*cross*r,b+s*cross*r,i%2==0?0xd9d9d9:0xbdbdbd,1);
            }
        }
        void Model(float x,float y,Frame texture,Canvas2D.ModelVertex[] data,float scale) {
            Vector3 o=Point(x,y);
            for(int i=0;i<data.Length;i+=3) {
                var a=data[i]; var b=data[i+1]; var d=data[i+2];
                Vector3 normal=Vector3.Cross(b.Position-a.Position,d.Position-a.Position).normalized;
                int l=Mathf.Clamp((int)(180+70*normal.z+27*normal.y-15*normal.x),90,255);
                Vector3 v=a.Position,w=b.Position,u=d.Position;
                c.Triangle(texture,o+scale*(v.x*cameraRight+v.y*cameraSouth+v.z*cameraUp),
                    o+scale*(w.x*cameraRight+w.y*cameraSouth+w.z*cameraUp),
                    o+scale*(u.x*cameraRight+u.y*cameraSouth+u.z*cameraUp),a.UV,b.UV,d.UV,l*0x10101);
            }
        }
    }
}
