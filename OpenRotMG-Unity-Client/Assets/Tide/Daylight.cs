using UnityEngine;
using Tide.Net;
namespace Tide {
    public sealed partial class Canvas2D {
        Texture2D materialAtlas,fineAtlas,waterMask,bankMap,ripples,shoreMask;
        readonly Color32[] shore=new Color32[64*64];
        public bool CanDouble { get { return !Compact && SystemInfo.maxTextureSize>=2*atlas.width; } }
        public bool FineActive { get { return fineAtlas!=null; } }
        static byte Limit(int x) { return (byte)Mathf.Clamp(x,0,255); }
        // Use one-sided heights at each half pixel, preserving hard boundaries
        // between poses and preventing light from spilling onto transparent texels.
        static Color32 BevelSample(Color32 m,Color32 a,Color32 b,int dx,int dy) {
            if(m.a==2) return m;
            if(a.a==0) a=m;
            if(b.a==0) b=m;
            int ax=a.b-m.b,by=b.b-m.b;
            int gx=m.r+(a.r-m.r)/4+dx*Mathf.Clamp(ax/2,-14,14);
            int gy=m.g+(b.g-m.g)/4+dy*Mathf.Clamp(by/2,-14,14);
            return new Color32(Limit(gx),Limit(gy),Limit(m.b+(ax+by)/9),
                Limit(m.a+(a.a+b.a-2*m.a)/12));
        }
        void DoubleMaps() {
            int w=materialAtlas.width,h=materialAtlas.height;
            Color32[] source=materialAtlas.GetPixels32();
            fineAtlas=new Texture2D(w*2,h*2,TextureFormat.RGBA32,false);
            fineAtlas.filterMode=FilterMode.Point; fineAtlas.wrapMode=TextureWrapMode.Clamp;
            // Upload a strip at a time rather than allocating a second full-size CPU buffer.
            const int rows=16;
            Color32[] strip=new Color32[w*4*rows];
            for(int y=0;y<h;y+=rows) {
                System.Array.Clear(strip,0,strip.Length);
                for(int v=0;v<rows;v++) for(int x=0;x<w;x++) {
                    int i=(y+v)*w+x, j=v*4*w+x*2;
                    Color32 m=source[i]; if(m.a==0) continue;
                    Color32 l=(x&7)==0?m:source[i-1],r=(x&7)==7?m:source[i+1];
                    Color32 b=(v&7)==0?m:source[i-w],t=(v&7)==7?m:source[i+w];
                    strip[j]=BevelSample(m,l,b,-1,-1);
                    strip[j+1]=BevelSample(m,r,b,1,-1);
                    strip[j+2*w]=BevelSample(m,l,t,-1,1);
                    strip[j+2*w+1]=BevelSample(m,r,t,1,1);
                }
                fineAtlas.SetPixels32(0,y*2,w*2,rows*2,strip,0);
            }
            fineAtlas.Apply(false,true);
            Debug.Log("TIDE detailed material maps "+fineAtlas.width+" x "+fineAtlas.height);
        }
        public void SurfaceDetail(bool high) {
            high=high&&CanDouble;
            if(high==FineActive) return;
            if(high) DoubleMaps();
            Texture2D map=high?fineAtlas:materialAtlas;
            mat.SetTexture("_Surface",map); groundPass.SetTexture("_Surface",map);
            mat.SetFloat("_Fine",high?1:0); groundPass.SetFloat("_Fine",high?1:0);
            if(!high) { Object.Destroy(fineAtlas); fineAtlas=null; }
        }
        bool Skin(int x,int y,Color32 p) {
            if(Catalog.PlayerMask==null) return false;
            x-=Catalog.PlayerX; y-=Catalog.PlayerY;
            if(x<0||x>=56||y<0||y>=360||Catalog.PlayerMask[y*56+x].a!=0) return false;
            int pigment=(p.r<<16)|(p.g<<8)|p.b;
            return pigment==0xf7e26b||pigment==0xa29446;
        }
        readonly Color32[] bankColors=new Color32[64*64];
        readonly Color32[] terrainMask=new Color32[64*64];
        static int HeightOf(Color32 p) { return p.a==0?0:48+((p.r*54+p.g*183+p.b*19)>>8); }
        // RG = tangent normal, B = roughness, A = metallic. Keep the original albedo untouched.
        // The importer packs all world sheets into the lower 1024 rows, then the UI above them.
        void BakeSurfaces() {
            int width=atlas.width,height=Mathf.Min(1024,atlas.height);
            Color32[] src=atlas.GetPixels32(),dst=new Color32[width*height];
            for(int j=0;j<dst.Length;j++) {
                Color32 p=src[j];
                if(p.a==0) continue;
                int x=j%width,y=j/width,mid=HeightOf(p);
                int gx=((x&7)==0?mid:HeightOf(src[j-1]))-((x&7)==7?mid:HeightOf(src[j+1]));
                int gy=((y&7)==0?mid:HeightOf(src[j-width]))-((y&7)==7?mid:HeightOf(src[j+width]));
                if(Skin(x,y,p)) {
                    dst[j]=new Color32((byte)(128+gx/18),(byte)(128+gy/18),239,2);
                    continue;
                }
                int chroma=Mathf.Max(p.r,Mathf.Max(p.g,p.b))-Mathf.Min(p.r,Mathf.Min(p.g,p.b));
                bool alloy=(chroma<24&&mid>128)||(p.r>180&&p.g>110&&p.b<85);
                int gloss=Mathf.Clamp((mid-54)/3+(alloy?100:0),0,206);
                dst[j]=new Color32((byte)(128+gx/4),(byte)(128+gy/4),(byte)(236-gloss),(byte)(alloy?181:7));
            }
            materialAtlas=new Texture2D(width,height,TextureFormat.RGBA32,false);
            materialAtlas.filterMode=FilterMode.Point;
            materialAtlas.SetPixels32(dst);materialAtlas.Apply(false,false);
            mat.SetTexture("_Surface",materialAtlas);
            mat.SetFloat("_MaterialScale",atlas.height/(float)height);
            waterMask=new Texture2D(64,64,TextureFormat.RGBA32,false);
            waterMask.wrapMode=TextureWrapMode.Repeat;waterMask.filterMode=FilterMode.Bilinear;
            mat.SetTexture("_Terrain",waterMask);
            shoreMask=new Texture2D(64,64,TextureFormat.RGBA32,false);
            shoreMask.wrapMode=TextureWrapMode.Repeat; shoreMask.filterMode=FilterMode.Bilinear;
            bankMap=new Texture2D(64,64,TextureFormat.RGBA32,false);
            bankMap.wrapMode=TextureWrapMode.Repeat;bankMap.filterMode=FilterMode.Bilinear;
            // Periodic wave slopes. Two drifting samples break up the repeat without screen-space swimming.
            const int n=128;
            ripples=new Texture2D(n,n,TextureFormat.RGBA32,false);
            Color32[] noise=new Color32[n*n];
            for(int y=0;y<n;y++) for(int x=0;x<n;x++) {
                float u=x*(Mathf.PI*2/n),v=y*(Mathf.PI*2/n);
                float a=Mathf.Sin(3*u+5*v+1.1f*Mathf.Cos(4*v-u));
                float b=Mathf.Cos(7*u-3*v+1.7f*Mathf.Sin(u+4*v));
                float d=Mathf.Cos(4*v-2*u+.6f*b);
                float f=Mathf.Sin(2*u+v+1.3f*d);
                noise[y*n+x]=new Color32((byte)(128+70*a+48*b),(byte)(128+77*d-34*a),
                    (byte)(128+51*b+48*a+27*f),(byte)(128+77*f+48*d));
            }
            ripples.SetPixels32(noise);ripples.Apply(false,true);mat.SetTexture("_Ripples",ripples);
        }
        // A bilinear lookup gives both the local material coverage and the colour
        // of the adjacent shore. Empty and liquid cells contribute no land colour.
        public void SetTerrain(int x,int y,int tile,bool water,bool lava) {
            int i=(x&63)+64*(y&63);
            bool sandy=tile==0xbd||tile==0xbe||tile==0xf5||tile==0xf6;
            shore[i].g=(byte)(sandy?255:0);
            int depth=!water?0:tile==0xb3||tile==0x73?45:tile==0xb2?118:221;
            terrainMask[i]=new Color32((byte)(water?255:0),(byte)(lava?255:0),(byte)depth,0);
            Definition bank=water||lava||tile<0||tile>=253?null:Catalog.Find(-1-tile);
            int rgb=bank==null?0:bank.Color;
            bankColors[i]=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,(byte)(bank==null?0:255));
        }
        // Signed distance in tile units around the camera. The shaded wash can
        // cross a dry tile, but collision, submersion and mirrors use the original mask.
        public void TideVisible(bool wet) { groundPass.SetFloat("_Wet",wet?1:0); }
        public void Shore(int mx,int my,int reach,bool nexus) {
            for(int dy=-reach;dy<=reach;dy++) for(int dx=-reach;dx<=reach;dx++) {
                int x=mx+dx,y=my+dy,i=(x&63)+64*(y&63);
                int nearest=9;
                if(terrainMask[i].r>0) nearest=0;
                else if(terrainMask[i].g==0&&terrainMask[i].a==0&&bankColors[i].a!=0) {
                    for(int b=-2;b<=2;b++) for(int a=-2;a<=2;a++) {
                        int d=a*a+b*b;
                        if(d>=nearest||terrainMask[((x+a)&63)+64*((y+b)&63)].r==0) continue;
                        if(d>=4) {
                            int mid=((x+a/2)&63)+64*((y+b/2)&63);
                            if(terrainMask[mid].a!=0||terrainMask[mid].g!=0||bankColors[mid].a==0) continue;
                        }
                        nearest=d;
                    }
                }
                byte sand=shore[i].g;
                shore[i]=new Color32((byte)(Mathf.Sqrt(nearest)*80),nexus?(byte)0:sand,0,255);
            }
            shoreMask.SetPixels32(shore);shoreMask.Apply(false,false);
            groundPass.SetFloat("_Nexus",nexus?1:0);
        }
        public void SetSky(Vector4 basis,Vector4 center,Vector2 sun) {
            waterMask.SetPixels32(terrainMask);waterMask.Apply(false,false);
            bankMap.SetPixels32(bankColors);bankMap.Apply(false,false);
            castPass.SetVector("_Basis",basis); castPass.SetVector("_Center",center);
            groundPass.SetVector("_Basis",basis); groundPass.SetVector("_Center",center);
            mat.SetVector("_Sun",new Vector4(sun.x,sun.y,0,0));
        }
        // Recover height from the oblique camera's independent depth coordinate.
        // A billboard's top is above its foot, while a mesh has one height per vertex.
        public void Cast(int start,float foot,float focus,float scale,Vector2 sun,Vector2 local,float power,bool model,bool block,bool shadows,bool water) {
            int from=start*4,end=count;
            if(end==from) return;
            for(int pass=0;pass<3;pass++) {
                bool mirror=pass==0;
                if(mirror?!water:!shadows||pass==2&&power<.08f) continue;
                Vector2 ray=(pass==1?sun:local)*(model?1:.76f);
                float soften=model?0:Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,.095f,Mathf.Abs(ray.y)));
                for(int j=from;j<end&&count<vertices.Length-18000;j+=4) {
                    bool outline=modes[j].x<=-3;
                    if(!mirror&&!model&&!outline) continue;
                    // A block casts a sweep of its exposed edges. Projecting its lid
                    // and its shared interior faces again produces triangular seams.
                    if(!mirror&&block) {
                        if(j==end-4) continue;
                        Vector3 tangent=vertices[j+1]-vertices[j];
                        if(tangent.x*ray.y+tangent.y*ray.x>=0) continue;
                    }
                    for(int k=j;k<j+4;k++) {
                        Vector3 p=vertices[k];
                        float h=model?(680+.5f*(p.y-360+focus)-p.z)/1.3660254f:p.y-360+foot;
                        if(mirror) p.y-=2*h;
                        else {
                            p.y-=(1+ray.y)*h; p.x+=ray.x*h;
                            p.z=680+.5f*(p.y-360+focus)-.69f;
                        }
                        vertices[count]=p;
                        // Billboard coordinates are local. For mesh faces send a negative
                        // span so the shader clamps the normalized UVs to this face's tile.
                        origins[count]=outline?origins[k]:mirror&&model?origins[j]:Vector2.zero;
                        spans[count]=outline?spans[k]:mirror&&model?-spans[j]:
                            !mirror&&block?new Vector2(-1,-1):Vector2.zero;
                        uv[count]=uv[k];
                        modes[count]=new Vector2(mirror?-7:-6+soften,Mathf.Max(0,h/scale));
                        Color32 col=colors[k];
                        col.a=(byte)(col.a*(mirror?.62f:pass==1?(model?.20f:.355f):power*.16f));
                        colors[count++]=col;
                    }
                }
            }
            int n=count-end;
            if(n>0) {
                System.Array.Copy(vertices,end,vertices,from,n); System.Array.Copy(modes,end,modes,from,n);
                System.Array.Copy(uv,end,uv,from,n);System.Array.Copy(colors,end,colors,from,n);
                System.Array.Copy(origins,end,origins,from,n); System.Array.Copy(spans,end,spans,from,n);
            }
            count=from+n;
        }
    }

    public sealed partial class Painter {
        bool projecting;
        Vector2 shadowSun;
        bool IsLava(int id) { return id==0x21||id==0x70||id==0xf4; }
        bool IsWater(int id) {
            return id>=0&&id<256&&!IsLava(id)&&(types.Water[id]&&!types.Hazard[id]||
                id==0x72||id==0x73||id==0xbc||id==0xb1||id==0xb2||id==0xb3||id==0xc9||id==0xfa||id==0xed);
        }
        void Sunlight(World w,Options opt,int mx,int my,int reach) {
            bool wet=false,liquid=false;
            float hot=1e6f;
            for(int dy=-reach-3;dy<=reach+3;dy++) for(int dx=-reach-3;dx<=reach+3;dx++) {
                int x=mx+dx,y=my+dy,t=Terrain(w,x,y);
                bool lava=IsLava(t),water=IsWater(t);
                wet|=water; liquid|=lava||water;
                c.SetTerrain(x,y,t,water,lava);
                if(lava&&dx*dx+dy*dy<hot) {
                    hot=dx*dx+dy*dy;
                    Vector2 p=Project(x+.5f,y+.5f);
                    fire=new Vector4(p.x,p.y,1/(size*2.6f),.15f);
                }
            }
            if(liquid) Current(w,mx,my);
            else liquidWorld=null;
            foreach(Actor torch in visible) {
                if(!opt.Values[13]&&(torch.Kind.Solid||c.Models.ContainsKey(torch.Type)))
                    c.Occluder((int)torch.X,(int)torch.Y);
                int id=torch.Type;
                if(id!=0x121&&id!=0x131&&id!=0x151&&id!=0x161&&id!=0x171&&id!=0x1c6&&id!=0x201) continue;
                float distance=player.Distance2(torch.X,torch.Y);
                if(distance>=hot) continue;
                hot=distance;
                Vector2 p=Project(torch.X,torch.Y);
                fire=new Vector4(p.x,p.y-size*.55f,1/(size*3.1f),.18f+.016f*Mathf.Sin(Time.time*7));
            }
            foreach(Bolt b in w.Bolts) if(b.Local&&b.Age<.65f) {
                Vector2 p=Project(b.X,b.Y);
                fire=new Vector4(p.x,p.y,1/(size*2.1f),.13f*(1-b.Age/.65f));
            }
            if(wet) c.Shore(mx,my,reach+1,w.Map=="Nexus");
            c.TideVisible(wet);
            Vector2 sun=shadowSun=Controls.Rotate(new Vector2(.69f,.46f),rotation);
            c.SetSky(new Vector4(cos/size,sin/size,-sin/size,cos/size),new Vector4(player.X,player.Y,FocusX,focusY),sun);
            c.StartProjection(); projecting=true;
            foreach(Actor a in visible) {
                Definition d=c.Catalog.Find(a.Type);
                if(d==null||d.Ground) continue;
                bool model=d.Connected!=0||d.Cap.W!=0||c.Models.ContainsKey(a.Type);
                Vector2 p=Project(a.X,a.Y);
                Vector2 ray=p-new Vector2(lamp.x,lamp.y);
                float power=a==player?0:Mathf.Clamp01(1-ray.magnitude/(size*3.2f));
                if(fire.w>0) {
                    Vector2 hotRay=p-new Vector2(fire.x,fire.y);
                    float strength=Mathf.Clamp01(1-hotRay.magnitude*fire.z);
                    if(strength>power) { ray=hotRay;power=strength; }
                }
                int start=c.QuadCount;
                c.Depth=Point(a.X,a.Y).z-size*.35f;
                DrawActor(w,a,opt);
                c.Cast(start,p.y,focusY,size,sun,ray.normalized*.63f,power,model,d.Connected==0&&d.Cap.W>0&&!c.Models.ContainsKey(a.Type),!opt.Values[13],wet);
            }
            c.EndProjection(); projecting=false;
            c.Depth=0;
        }
    }
}
