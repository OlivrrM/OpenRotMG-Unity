using UnityEngine;

namespace Tide {
    public sealed partial class Canvas2D {
        public void Portrait(int type,float x,float y,float side,int clothing,int trim) {
            Definition def=Catalog.Find(type);
            if(def==null||def.Tiles.Length==0) { Emblem(type,x,y,side,Fox); return; }
            Frame f=ClassFrame(type,def.Tiles[0].Pose(0,0),clothing,trim);
            float l=Origin+x*.6f,t=y*.6f,s=side*.6f;
            Outline(f,l,t,s,s);
            if(f.W>0) Costume(f,l,t,s/f.W,false,clothing,trim,255);
        }
        // Masks are indexed relative to the current pose, including the double-width attack.
        // One masked sprite pixel covers five textile pixels at the original scale.
        public void Costume(Frame f,float x,float y,float step,bool flip,int clothing,int trim,int alpha) {
            if((clothing==0&&trim==0)||Catalog.PlayerMask==null||count>vertices.Length-4000) return;
            int left=f.X-Catalog.PlayerX,bottom=f.Y-Catalog.PlayerY;
            if(left<0||bottom<0||left+f.W>56||bottom+f.H>360) return;
            for(int j=0;j<f.H;j++) for(int i=0;i<f.W;i++) {
                Color32 mask=Catalog.PlayerMask[(bottom+f.H-1-j)*56+left+i];
                int code=mask.r!=0?clothing:trim;
                int shade=mask.r!=0?mask.r:mask.g;
                if(shade==0||code==0||mask.a==0) continue;
                int period=(code>>24)&255;
                float px=x+(flip?f.W-1-i:i)*step,py=y+j*step;
                int dark=(int)(40*Mathf.Max(0,(j+.5f-f.H*.5f)/(f.H*.5f+12*.6f/step)));
                if(period==1) {
                    int r=Mathf.Max(0,((code>>16)&255)*shade/255-dark);
                    int g=Mathf.Max(0,((code>>8)&255)*shade/255-dark);
                    int b=Mathf.Max(0,(code&255)*shade/255-dark);
                    BoxAt(px,py,step,step,(r<<16)|(g<<8)|b,alpha);
                } else {
                    Frame swatch;
                    if(period<2||!Catalog.Cloth.TryGetValue(code,out swatch)) continue;
#if !UNITY_XBOX360
                    if((code&0xffff00)==0xf10000) {
                        swatch.X+=i%period;swatch.Y+=period-1-j%period;swatch.W=swatch.H=1;
                    } else
#endif
                    { swatch.X+=(5*i)%period;swatch.Y+=9-(5*j)%period; }
                    int gray=Mathf.Max(0,shade-dark);
                    Draw(swatch,px,py,step,step,0,flip,gray*0x010101,alpha);
                }
            }
        }
    }
}
