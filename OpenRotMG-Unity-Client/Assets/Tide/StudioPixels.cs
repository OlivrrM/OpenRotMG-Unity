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
        readonly Texture2D[] thumbs=new Texture2D[Adventure.MaxArt];
        readonly int[] lastFrame=new int[Adventure.MaxArt];
        int pixel,frame,mode,sideIndex=1,pencil,color=0xffc658,magnify=10;
        int[] sideOptions={4,8,16,32};
        bool mirror,outline=true;
        string hex="FFC658";
        Artwork A {get{return Doc.Art[pixel];}}
        Texture2D colors,valueBar;
        static readonly string[] Pens={"Draw   D","Erase   E","Sample   A","Fill   F"};
        static readonly int[] swatches={0xffffff,0xffe882,0xf6a94d,0xd76433,0xa73832,0xcf425c,0xff8caf,0xa379ed,0x48377b,0x382655,0x1a1923,0x000000,
            0xc0f7ff,0x52c6f1,0x2f83da,0x20468e,0x214450,0x5fd9b5,0x33935a,0x116540,0x9acd4c,0x68472e,0x909bab,0x454752};
        void Invalidate(){for(int i=0;i<thumbs.Length;i++)lastFrame[i]=-1;}
        void Preview(int index,float x,float y,float n,int still=-1){
            if(!Paint||index<0||index>=Doc.Art.Count)return;
            var a=Doc.Art[index];int f=still>=0?still:a.Index(Time.realtimeSinceStartup);
            Texture2D t=thumbs[index];
            if(t==null||t.width!=a.Side){
                if(t!=null)UnityEngine.Object.Destroy(t);
                t=thumbs[index]=new Texture2D(a.Side,a.Side,TextureFormat.RGBA32,false);
                t.filterMode=FilterMode.Point;t.wrapMode=TextureWrapMode.Clamp;lastFrame[index]=-1;
            }
            if(f!=lastFrame[index]){
                t.SetPixels32(Canvas2D.ColorsOf(a.Frames[f],a.Side));t.Apply(false,false);lastFrame[index]=f;
            }
            GUI.DrawTexture(new Rect(x,y,n,n),t);
        }
        void NewArt(int style,int side){
            if(Doc.Art.Count>=Adventure.MaxArt){Notify("34 drawings per project. Edit an existing drawing.");return;}
            Remember();pixel=Doc.Art.Count;frame=0;
            Doc.Art.Add(new Artwork(style,side){Name=Adventure.Styles[style]+" "+(pixel+1)});Invalidate();
        }
        void SetColor(int c){color=c;hex=c.ToString("X6");pencil=0;}
        void Mark(int x,int y){
            int i=x+A.Side*y;int[] p=A.Frames[frame];int n=A.Side;
            if(pencil==2){if(p[i]!=0)SetColor(p[i]-1);return;}
            int v=pencil==1?0:color+1;
            if(pencil==3){
                int before=p[i];if(before==v)return;
                var q=new Queue<int>();q.Enqueue(i);p[i]=v;
                while(q.Count>0){
                    int j=q.Dequeue();
                    foreach(int k in new int[]{j+1,j-1,j+n,j-n})if(k>=0&&k<p.Length&&Math.Abs(k%n-j%n)<2&&p[k]==before){p[k]=v;q.Enqueue(k);}
                }
            }else{
                p[i]=v;
                if(mirror)p[n-1-x+y*n]=v;
            }
            lastFrame[pixel]=-1;
        }
        void ClearPixels(){if(Doc.Art.Count==0)return;Remember();Array.Clear(A.Frames[frame],0,A.Side*A.Side);Invalidate();}
        void PixelKey(KeyCode k){
            if(k==KeyCode.D)pencil=0;if(k==KeyCode.E)pencil=1;if(k==KeyCode.A)pencil=2;if(k==KeyCode.F)pencil=3;
            if(k==KeyCode.U)Restore(true);if(k==KeyCode.R)Restore(false);if(k==KeyCode.C)ClearPixels();
            if(k==KeyCode.S&&Doc.Art.Count>0)Png();if(k==KeyCode.L)Browse(true);
        }
        void ColorPicker(){
            if(colors==null){
                colors=new Texture2D(256,64,TextureFormat.RGB24,false);
                valueBar=new Texture2D(1,64,TextureFormat.RGB24,false);
                for(int j=0;j<64;j++){
                    for(int i=0;i<256;i++)colors.SetPixel(i,j,Color.HSVToRGB(i/256f,j/63f,1));
                    valueBar.SetPixel(0,j,Color.white*(j/63f));
                }
                colors.Apply();valueBar.Apply();
            }
            Rect spectrum=new Rect(713,528,485,132),tone=new Rect(1209,528,36,132);
            if(Paint){GUI.DrawTexture(spectrum,colors);GUI.DrawTexture(tone,valueBar);}
            if((E.type==EventType.MouseDown||E.type==EventType.MouseDrag)&&GUI.enabled&&(spectrum.Contains(E.mousePosition)||tone.Contains(E.mousePosition))){
                float h,s,v;Color.RGBToHSV(Tint(color),out h,out s,out v);
                if(MX<1200){h=(MX-713)/485f;s=(660-MY)/132f;if(v<.08f)v=1;}
                else v=(660-MY)/132f;
                Color32 c=Color.HSVToRGB(h,s,v);SetColor(c.r*65536+c.g*256+c.b);E.Use();
            }
            for(int i=0;i<24;i++){
                int x=765+i%12*40,y=441+i/12*39;
                Box(x,y,35,35,swatches[i]);if(Tap(x,y,35,35))SetColor(swatches[i]);
            }
            Box(711,442,44,73,color);
        }
        void Pixels(){
            int side=mode==1?8:sideOptions[sideIndex];
            Box(14,75,1250,53,Panel);
            mode=Cycle(28,86,181,Adventure.Styles[mode],mode,3);
            if(mode!=1)sideIndex=Cycle(217,86,129,side+" x "+side,sideIndex,4);else T(228,86,110,"8 x 8");
            if(Btn(356,86,143,31,"+ New art",On))NewArt(mode,mode==1?8:sideOptions[sideIndex]);
            if(Doc.Art.Count==0){
                T(192,278,960,"Draw a sprite, tile or cloth",Ink,35,true,true,60);
                T(192,347,960,"Choose a mode and size above, then click + New art. You can also load a square PNG.",Muted,19,false,true);
                if(Btn(527,413,226,46,"Load PNG"))Browse(true);return;
            }
            int pick=Cycle(528,86,284,(pixel+1)+"  /  "+Doc.Art.Count+"   "+Adventure.Styles[A.Style]+"  "+A.Side+" px",pixel,Doc.Art.Count);
            if(pick!=pixel){pixel=pick;frame=0;}
            A.Name=Field(826,86,252,A.Name);
            if(Btn(1092,86,153,31,A.Style==1?"Paint on map":A.Style==2?"Wear cloth":"Apply sprite",On)){
                if(A.Style==1){group=0;Asset(-257-pixel);Page(0);}
                else if(A.Style==2){Remember();Doc.Cloth=pixel;Page(3);}
                else if(Doc.Designs.Count>0){Remember();Doc.Designs[design].Art=pixel;Page(2);}
                else if(brush!=null&&brush.Category!=5){brush.Art=pixel;Page(0);}
                else {Notify("Create a design, then choose this sprite in the Sprite field.");Page(2);}
            }
            for(int i=0;i<4;i++)if(Btn(17,146+i*42,132,37,Pens[i],pencil==i?On:Idle))pencil=i;
            if(Btn(17,326,132,34,"Mirror",mirror?On:Idle))mirror=!mirror;
            if(Btn(17,365,132,34,"Grid",outline?On:Idle))outline=!outline;
            if(Btn(17,411,132,34,"Clear   C"))ClearPixels();
            if(Btn(17,458,132,34,"Load PNG"))Browse(true);
            if(Btn(17,497,132,34,"Save PNG"))Png();
            Heading(20,560,"HEX COLOR");
            string s=Field(17,593,132,hex,6,false);
            if(s!=hex){int rgb;hex=s;if(s.Length==6&&int.TryParse(s,System.Globalization.NumberStyles.HexNumber,null,out rgb))color=rgb;}
            Box(17,632,132,26,color);
            int n=A.Side,m=512/n;
            int x=(int)((MX-167)/m),y=(int)((MY-147)/m);
            if(new Rect(167,147,512,512).Contains(E.mousePosition)&&GUI.enabled){
                if(E.type==EventType.MouseDown){
                    GUI.FocusControl(null);px=x;py=y;
                    if(E.button==1){int sample=A.Frames[frame][x+y*n];if(sample>0)SetColor(sample-1);}
                    else{Remember();held=pencil<2;Mark(x,y);}E.Use();
                }
                if(E.type==EventType.MouseDrag&&held){
                    int steps=Mathf.Max(1,Math.Abs(px-x),Math.Abs(py-y));
                    for(int i=1;i<=steps;i++)Mark(Mathf.RoundToInt(px+(x-px)*i/(float)steps),Mathf.RoundToInt(py+(y-py)*i/(float)steps));
                    px=x;py=y;E.Use();
                }
            }
            if(E.rawType==EventType.MouseUp)held=false;
            if(Paint){
                for(int i=0;i<32;i++)for(int j=0;j<32;j++)Box(167+16*i,147+16*j,16,16,(i+j)%2==0?0x737373:0x5b5b5b);
                for(int i=0;i<n*n;i++)if(A.Frames[frame][i]!=0)Box(167+m*(i%n),147+m*(i/n),m,m,A.Frames[frame][i]-1);
                if(outline)for(int i=0;i<=n;i++){Box(167+m*i,147,1,512,Line);Box(167,147+m*i,512,1,Line);}
                if(new Rect(167,147,512,512).Contains(E.mousePosition))Outline(167+m*x,147+m*y,m,m,0xffffff);
            }
            Box(710,146,245,275,Panel);Heading(726,160,"LIVE   /   "+magnify+"x");
            if(Btn(869,157,34,29,"-"))magnify=Math.Max(1,magnify-1);if(Btn(908,157,34,29,"+"))magnify=Math.Min(24,magnify+1);
            int size=Math.Min(210,magnify*n);Preview(pixel,833-size/2,298-size/2,size);
            Heading(976,152,"FRAMES");
            for(int i=0;i<A.Frames.Count;i++){
                int u=976+i*66;if(Btn(u,190,60,60,"",frame==i?On:Idle))frame=i;Preview(pixel,u+6,196,48,i);
            }
            if(A.Frames.Count<4&&n<=16&&Btn(976,263,159,33,"Copy frame")){Remember();A.Frames.Add((int[])A.Frames[frame].Clone());frame=A.Frames.Count-1;}
            if(A.Frames.Count>1&&Btn(1142,263,101,33,"Remove")){Remember();A.Frames.RemoveAt(frame);frame=0;Invalidate();}
            A.Fps=Number(976,309,"Frames / s",A.Fps,1,24,267);
            if(A.Style==1&&Btn(976,356,267,36,"Terrain   /   "+Name(-1-A.Base)))Pick(0,"Terrain behavior",id=>A.Base=-1-id,false);
            if(A.Style!=1){T(976,352,270,"Right click a pixel to sample.",Muted);T(976,381,270,"32 px drawings use one frame.",Muted);}
            ColorPicker();
        }
    }
}
#endif
