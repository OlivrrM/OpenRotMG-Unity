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
        Glyph[] Face(int size,bool bold) {
            Glyph[] font;
            if(fonts.TryGetValue(size*2+(bold||size>=24?1:0),out font)) return font;
            return null;
        }
        static Glyph Letter(Glyph[] face,char ch) {
            return face[ch<32||ch>=face.Length?63:ch];
        }
        public float Advance(char ch,int size,bool bold) {
            Glyph[] face=Face(size,bold);
            return face==null?size*.55f:Letter(face,ch).Advance;
        }
        public float Measure(string s,int size,bool bold=true) {
            Glyph[] face=Face(size,bold);
            if(face==null) return s.Length*size*.55f;
            float width=0;
            for(int i=0;i<s.Length;i++) width+=Letter(face,s[i]).Advance;
            return width;
        }
        public void Label(string s,float x,float y,int size,int color=0xffffff,bool bold=true,bool center=false,
            float limit=800,bool shadow=true,float magnify=1) {
            if(string.IsNullOrEmpty(s)) return;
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
        // Conform text and translucent overlays to the same projected plane as the floor.
        public void GroundDepth(int start,float foot,float depth) {
            // Separate successive translucent quads to prevent the shadow under
            // each glyph (or a nearby actor) from rejecting parts of the next quad.
            float step=Mathf.Min(.01f,3f/Mathf.Max(1,QuadCount-start));
            for(int i=start*4;i<count;i++) vertices[i].z=depth+.5f*(vertices[i].y-(360-foot))-(i/4-start)*step;
        }
        public void FadeFrom(int start,float opacity) {
            for(int i=start*4;i<count;i++) colors[i].a=(byte)(colors[i].a*Mathf.Clamp01(opacity));
        }
        public void PanelShadow(float x,float y,float w,float h,int opacity=255) { BalloonShadow(x,y,w,h,false,opacity); }
        public void BalloonShadow(float x,float y,float w,float h,bool pointer=true,int opacity=255) {
            int i=count;
            float pad=14;
            RectAt(x-pad,y-pad,w+pad*2,h+pad*2,0,opacity);
            if(count==i) return;
            Vector2 halfSize=new Vector2(w*.5f,h*.5f);
            for(int k=0;k<4;k++) {
                uv[i+k]=new Vector2((k==1||k==2?1:-1)*(halfSize.x+pad),(k<2?-1:1)*(halfSize.y+pad));
                modes[i+k]=new Vector2(-5,pointer?1:0);spans[i+k]=halfSize;
            }
        }
        public void Emblem(int id,float x,float y,float side,int fallback=Box) {
            Icon(id,Origin+x*Unit,y*Unit,side*Unit,fallback);
        }
    }
}
