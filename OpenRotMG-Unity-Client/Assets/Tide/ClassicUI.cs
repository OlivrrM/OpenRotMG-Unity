using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Tide {
    // Flash's viewport and all menu measurements are in 800 x 600 stage pixels.
    public sealed partial class Canvas2D {
        public const float Unit=.6f;
        const float FontScale=1.6f;
        public float Origin=80,Depth;
        struct Glyph {
            public Frame Frame;
            public int Left,Top;
            public float Advance;
        }
        readonly Dictionary<int,Glyph[]> fonts=new Dictionary<int,Glyph[]>();
        readonly Dictionary<int,Frame> graphics=new Dictionary<int,Frame>();
        public int[] Background;
        public readonly Dictionary<int,ModelVertex[]> Models=new Dictionary<int,ModelVertex[]>();
        public struct ModelVertex {
            public Vector3 Position;
            public Vector2 UV;
        }
        static Frame ReadFrame(BinaryReader r) {
            return new Frame { X=r.ReadInt32(),Y=r.ReadInt32(),W=r.ReadInt32(),H=r.ReadInt32() };
        }
        void LoadScreen(TextAsset pack) {
            using(var r=new BinaryReader(new MemoryStream(pack.bytes))) {
                if(r.ReadInt32()!=0x2012) throw new IOException("Bad interface pack");
                for(int i=r.ReadInt32();i>0;i--) graphics.Add(r.ReadInt32(),ReadFrame(r));
                for(int n=r.ReadInt32();n>0;n--) {
                    int size=r.ReadInt32(),style=r.ReadInt32();
                    var glyphs=new Glyph[r.ReadInt32()+32];
                    for(int i=32;i<glyphs.Length;i++) glyphs[i]=new Glyph { Frame=ReadFrame(r),
                        Left=r.ReadInt32(),Top=r.ReadInt32(),Advance=r.ReadInt32()/(64f*FontScale) };
                    fonts[size*2+style]=glyphs;
                }
                var strip=new Color32[2048*32];
                for(int y=1024;y<2048;y+=32) {
                    byte[] b=r.ReadBytes(strip.Length*4);
                    for(int i=0,k=0;i<strip.Length;i++,k+=4) strip[i]=new Color32(b[k],b[k+1],b[k+2],b[k+3]);
                    atlas.SetPixels32(0,y,2048,32,strip,0);
                }
                Background=new int[128*128*2];
                for(int i=0;i<Background.Length;i++) Background[i]=r.ReadInt32();
                for(int n=r.ReadInt32();n>0;n--) {
                    int[] keys=new int[r.ReadInt32()];
                    for(int i=0;i<keys.Length;i++) keys[i]=r.ReadInt32();
                    var triangles=new ModelVertex[3*r.ReadInt32()];
                    for(int i=0;i<triangles.Length;i++) {
                        triangles[i].Position=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                        triangles[i].UV=new Vector2(r.ReadSingle(),r.ReadSingle());
                    }
                    // Tesla uses top-origin OBJ coordinates in the first eight rows of
                    // its 16x16 cell. The bottom half of this particular texture is blank.
                    if(System.Array.IndexOf(keys,0x188a)>=0)
                        for(int i=0;i<triangles.Length;i++) triangles[i].UV.y=1-triangles[i].UV.y;
                    foreach(int key in keys) Models[key]=triangles;
                }
                Debug.Log("TIDE classic UI: "+fonts.Count+" Myriad faces, "+graphics.Count+" graphics, "+Models.Count+" modeled types");
            }
        }
        public void RectAt(float x,float y,float w,float h,int color,int opacity=255) {
            BoxAt(Origin+x*Unit,y*Unit,w*Unit+.025f,h*Unit+.025f,color,opacity);
        }
        public void Bevel(float x,float y,float w,float h,int color,int cut=4,int opacity=255) {
            RectAt(x,y+cut,w,h-2*cut,color,opacity);
            for(int i=0;i<cut;i++) {
                RectAt(x+cut-i,y+i,w-2*(cut-i),1,color,opacity);
                RectAt(x+cut-i,y+h-1-i,w-2*(cut-i),1,color,opacity);
            }
        }
        public bool Graphic(int id,float x,float y,float width=0,float height=0) {
            Frame f;
            if(!graphics.TryGetValue(id,out f)) return false;
            Draw(f,Origin+x*Unit,y*Unit,(width>0?width:f.W)*Unit,(height>0?height:f.H)*Unit);
            return true;
        }
        public bool Legacy;
        public Frame ClassFrame(int type,Frame normal,int clothing=0,int trim=0) {
            return Legacy&&clothing==0&&trim==0 ? Catalog.VintageHero(type,0,false,normal) : normal;
        }

        // The supplied SWF contains only Myriad. These compact bitmap glyphs
        // use the free 20x20 atlas cells below the supplied texture sheets.
        readonly Frame[] letters=new Frame[95];
        void BuildLetters(string upper,string[] rows) {
            string[] lower={
                "00000e011f111f","10101e1111111e","00000f1010100f","01010f1111110f","00000e111f100e",
                "0609081e080808","00000f11110f010e","10101e11111111","04000c0404040e","020006020202120c",
                "101011121c1211","0c04040404040e","00001a15151515","00001e11111111","00000e1111110e",
                "00001e11111e1010","00000f11110f0101","00001619101010","00000f100e011e","08081e08080906",
                "0000111111110f","00001111110a04","0000111115150a","0000110a040a11","00001111110f010e",
                "00001f0204081f"
            };
            const string extra="&@$;\"^\\{}~`";
            string[] more={"0c12140815120d","0e11151716100e","040f140e051e04","000c0c000c0408",
                "0a0a0000000000","040a1100000000","10100804020101","06040408040406","0c04040204040c",
                "00000815120000","08040000000000"};
            for(int n=0;n<letters.Length;n++) {
                char ch=(char)(32+n);
                int basic=upper.IndexOf(ch),special=extra.IndexOf(ch);
                string glyph=ch>='a'&&ch<='z'?lower[ch-'a']:basic>=0?rows[basic]:special>=0?more[special]:"00";
                int slot=140+n/4,x=(n%2)*9,y=(n/2%2)*9;
                for(int v=0;v<glyph.Length/2;v++) {
                    int bits=System.Convert.ToInt32(glyph.Substring(v*2,2),16);
                    for(int u=0;u<5;u++) if((bits&(16>>u))!=0) {
                        Paint(slot,x+u,y+v,0xffffff);
                        Paint(slot,x+u+1,y+v,0xffffff);
                    }
                }
                letters[n]=new Frame { X=slot%25*Step+x+2, Y=slot/25*Step+18-y-8,W=6,H=8 };
            }
        }
        static float PixelAdvance(char ch,int size) {
            return size*(ch==' '?.38f:ch=='.'||ch==','||ch==':'||ch=='!'||ch=='i'||ch=='l'?.43f:.65f);
        }
        void BitmapLabel(string text,float x,float y,int size,int color,bool center,float limit,bool shadow,float magnify) {
            float width=Measure(text,size),stretch=Mathf.Min(magnify,limit/Mathf.Max(1,width));
            if(center) x-=width*stretch*.5f;
            float h=size*.75f*magnify*Unit,t=(y+.15f*size*magnify)*Unit;
            for(int j=0;j<text.Length;j++) {
                char ch=text[j];
                float dx=PixelAdvance(ch,size)*stretch;
                if(ch!=' ') {
                    Frame f=letters[ch<32||ch>126?'?'-32:ch-32];
                    float w=size*.55f*stretch*Unit,l=Origin+(x+dx*.5f)*Unit-w*.5f;
                    if(shadow) Draw(f,l+Unit,t+Unit,w,h,0,false,0x080808,215);
                    Draw(f,l,t,w,h,0,false,color);
                }
                x+=dx;
            }
        }
        // ClassicFont bakes even sizes from 12 to 24, then 30 and 36.
        // Scale a real Myriad face for intermediate sizes in the normal HUD.
        static int AtlasSize(int size) {
            if(size<=12) return 12;
            if(size<=24) return (size+1)&~1;
            return size<=30?30:36;
        }
        Glyph[] Face(int size,bool bold) {
            Glyph[] font;
            if(fonts.TryGetValue(size*2+(bold||size>=24?1:0),out font)) return font;
            return null;
        }
        static Glyph Letter(Glyph[] face,char ch) {
            return face[ch<32||ch>=face.Length?63:ch];
        }
        public float Advance(char ch,int size,bool bold) {
            if(Legacy) return PixelAdvance(ch,size);
            int packed=AtlasSize(size);
            Glyph[] face=Face(packed,bold);
            return face==null?size*.55f:Letter(face,ch).Advance*(size/(float)packed);
        }
        public float Measure(string s,int size,bool bold=true) {
            if(Legacy) {
                float pixels=0;
                for(int n=0;n<s.Length;n++) pixels+=PixelAdvance(s[n],size);
                return pixels;
            }
            int packed=AtlasSize(size);
            Glyph[] face=Face(packed,bold);
            if(face==null) return s.Length*size*.55f;
            float width=0;
            for(int i=0;i<s.Length;i++) width+=Letter(face,s[i]).Advance;
            return width*(size/(float)packed);
        }
        public void Label(string s,float x,float y,int size,int color=0xffffff,bool bold=true,bool center=false,
            float limit=800,bool shadow=true,float magnify=1) {
            if(string.IsNullOrEmpty(s)) return;
            if(Legacy) { BitmapLabel(s,x,y,size,color,center,limit,shadow,magnify);return; }
            int packed=AtlasSize(size);
            magnify*=size/(float)packed;
            size=packed;
            Glyph[] face=Face(size,bold);
            if(face==null) {
                int scale=Mathf.Max(1,Mathf.RoundToInt(size/15f));
                PixelText(s,Origin+x*Unit,y*Unit+2,scale,color,center,(int)(limit*Unit/(6*scale))); return;
            }
            float width=Measure(s,size,bold);
            float scaleX=Mathf.Min(magnify,limit/Mathf.Max(1,width));
            float pos=center?x-width*scaleX/2:x;
            float baseY=y+size*.81f*magnify;
            for(int i=0;i<s.Length;i++) {
                Glyph glyph=Letter(face,s[i]); Frame f=glyph.Frame;
                if(f.W>0 && f.H>0) {
                    float l=Origin+(pos+glyph.Left*scaleX/FontScale)*Unit,t=(baseY+glyph.Top*magnify/FontScale)*Unit;
                    float w=f.W*Unit*scaleX/FontScale,h=f.H*Unit*magnify/FontScale;
                    if(shadow) {
                        float radius=size>=24?1.65f:.91f;
                        Draw(f,l-radius,t+.25f,w,h,6,false,0,56);
                        Draw(f,l+radius,t+.25f,w,h,6,false,0,56);
                        Draw(f,l,t-radius,w,h,6,false,0,48);
                        Draw(f,l,t+radius,w,h,6,false,0,84);
                        Draw(f,l,t+.35f,w,h,6,false,0,95);
                    }
                    Draw(f,l,t,w,h,6,false,color);
                }
                pos+=glyph.Advance*scaleX;
            }
        }
        public void Text(string s,float x,float y,int scale,int color,bool center=false,int limit=100) {
            if(string.IsNullOrEmpty(s)) return;
            if(fonts.Count==0) { PixelText(s,x,y,scale,color,center,limit); return; }
            if(s.Length>limit) s=s.Substring(0,limit);
            Label(s,(x-Origin)/Unit,y/Unit-1,scale==1?14:scale==2?24:36,color,true,center,limit*10*scale);
        }
        public void Outline(Frame f,float x,float y,float w,float h,bool flip=false,int tint=0xffffff,int alpha=255,
            int mode=0,bool legendary=false) {
            if(f.W<=0||f.H<=0||w<=0||h<=0) return;
            // One stage pixel, measured in the current source frame's texels.
            // Send the frame itself so the shader cannot read a neighboring pose.
            float stroke=Unit*f.W/w,pad=6*Unit,extra=6*stroke;
            int i=count;
            BoxAt(x-pad,y-pad,w+2*pad,h+2*pad,tint,alpha);
            if(count==i) return;
            Vector2 at=new Vector2(f.X,f.Y),span=new Vector2(f.W,f.H);
            for(int k=0;k<4;k++) {
                bool right=(k==1||k==2)!=flip;
                uv[i+k]=new Vector2(right?f.W+extra:-extra,k<2?f.H+extra:-extra);
                modes[i+k]=new Vector2(legendary?-4:mode==4?-3:-2,stroke);
                origins[i+k]=at; spans[i+k]=span;
            }
        }
        // Reserve -16..-20 for a critical player's pose and all of its textile quads.
        public void CriticalFrom(int start) {
            for(int i=start*4;i<count;i++) modes[i].x-=16;
        }
        public const float OverlayDepthSpan=3f;
        // Conform text and translucent overlays to the same projected plane as the floor.
        public void GroundDepth(int start,float foot,float depth) {
            // Separate successive translucent quads to prevent the shadow under
            // each glyph (or a nearby actor) from rejecting parts of the next quad.
            float step=Mathf.Min(.01f,OverlayDepthSpan/Mathf.Max(1,QuadCount-start));
            for(int i=start*4;i<count;i++) vertices[i].z=depth+.5f*(vertices[i].y-(360-foot))-(i/4-start)*step;
        }
        public void FadeFrom(int start,float opacity) {
            for(int i=start*4;i<count;i++) colors[i].a=(byte)(colors[i].a*Mathf.Clamp01(opacity));
        }
        public void PanelShadow(float x,float y,float w,float h,int opacity=255) { BalloonShadow(x,y,w,h,false,opacity); }
        public void BalloonShadow(float x,float y,float w,float h,bool pointer=true,int opacity=255,float pointerOffset=0) {
            int i=count;
            float pad=14,lower=pointer?26:pad;
            RectAt(x-pad,y-pad,w+pad*2,h+pad+lower,0,opacity);
            if(count==i) return;
            Vector2 halfSize=new Vector2(w*.5f,h*.5f);
            for(int k=0;k<4;k++) {
                uv[i+k]=new Vector2((k==1||k==2?1:-1)*(halfSize.x+pad),k<2?-halfSize.y-pad:halfSize.y+lower);
                origins[i+k]=new Vector2(pointerOffset,0);
                modes[i+k]=new Vector2(-5,pointer?1:0);spans[i+k]=halfSize;
            }
        }
        public void Emblem(int id,float x,float y,float side,int fallback=Box) {
            Icon(id,Origin+x*Unit,y*Unit,side*Unit,fallback);
        }
    }
}
