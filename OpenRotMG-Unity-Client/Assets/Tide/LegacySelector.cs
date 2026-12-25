using System;
using System.IO;
using UnityEngine;
using Tide.Net;

namespace Tide {
    public sealed partial class Canvas2D {
        // A separate 1024-square sheet lets the scene retain the exact stage
        // coordinates without evicting a single tile from the game atlas.
        Texture2D selector;
        bool selectorFrame,missingSelector;
        readonly Frame[] vintage=new Frame[18];
        readonly string[] classText=new string[7];
        public string ClassText(int index) { return index<classText.Length?classText[index]:null; }
        public bool LoadSelector() {
            if(selector!=null) return true;
            if(missingSelector) return false;
            TextAsset asset=Resources.Load<TextAsset>("SuppliedLegacy");
            if(asset==null) {missingSelector=true;return false;}
            try {
                using(var r=new BinaryReader(new MemoryStream(asset.bytes))) {
                    if(r.ReadInt32()!=0x3030314c) throw new IOException("Legacy pack");
                    selector=new Texture2D(1024,1024,TextureFormat.RGBA32,false);
                    selector.filterMode=FilterMode.Point;selector.wrapMode=TextureWrapMode.Clamp;
                    int[] x={0,0,258,310,516};
                    for(int i=0;i<5;i++) {
                        int w=r.ReadInt32(),h=r.ReadInt32(),y=i==0?0:606;
                        vintage[i]=new Frame { X=x[i],Y=y,W=w,H=h };
                        var strip=new Color32[w];
                        for(int j=0;j<h;j++) {
                            byte[] row=r.ReadBytes(w*4);
                            for(int k=0;k<w;k++) strip[k]=new Color32(row[4*k],row[4*k+1],row[4*k+2],row[4*k+3]);
                            selector.SetPixels32(x[i],y+h-j-1,w,1,strip,0);
                        }
                    }
                    for(int i=0;i<13;i++) {
                        if(i<7) classText[i]=System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
                        MakePortrait(i,r.ReadBytes(256));
                    }
                    selector.Apply(false,true);
                }
            } finally { Resources.UnloadAsset(asset); }
            return true;
        }
        // PreviewBox requests a size-200, downward-facing pose. The early
        // redrawer used ten output pixels per texel and 12/12/12/1 padding.
        void MakePortrait(int index,byte[] art) {
            const int w=104,h=93;
            var pixels=new Color32[w*h];
            var mask=new int[(w+1)*(h+1)];
            for(int y=0;y<h;y++) for(int x=0;x<w;x++) {
                int m=(y+1)*(w+1)+x+1;
                int p=(h-y-1)*w+x;
                int a=0;
                if(x>=12&&x<92&&y>=12&&y<92) {
                    int b=4*((y-12)/10*8+(x-12)/10);
                    a=art[b+3];
                    int shade=Mathf.Max(0,(y-46)*40/47);
                    pixels[p]=new Color32((byte)Math.Max(0,art[b]-shade),(byte)Math.Max(0,art[b+1]-shade),
                        (byte)Math.Max(0,art[b+2]-shade),(byte)a);
                }
                mask[m]=a+mask[m-1]+mask[m-w-1]-mask[m-w-2];
            }
            for(int y=0;y<h;y++) for(int x=0;x<w;x++) {
                int p=(h-y-1)*w+x;
                if(pixels[p].a!=0) continue;
                int alpha=0;
                for(int radius=1;radius<=6;radius+=5) {
                    int l=Math.Max(0,x-radius),r=Math.Min(w,x+radius+1);
                    int t=Math.Max(0,y-radius)*(w+1),b=Math.Min(h,y+radius+1)*(w+1);
                    int sum=mask[b+r]+mask[t+l]-mask[b+l]-mask[t+r];
                    if(radius==1&&sum>0) {alpha=255;break;}
                    alpha=Math.Min(255,sum*3/(5*169));
                }
                pixels[p]=new Color32(0,0,0,(byte)alpha);
            }
            int u=index%8*110,v=700+index/8*100;
            selector.SetPixels32(u,v,w,h,pixels,0);
            vintage[index+5]=new Frame {X=u,Y=v,W=w,H=h};
        }
        public void SelectorArt(int index,float x,float y,float width,float height,bool dark=false,bool reverse=false) {
            int start=count;
            Draw(vintage[index],Origin+x*Unit,y*Unit,width*Unit,height*Unit,0,false,dark?0:0xffffff,dark?128:255,false,reverse?Mathf.PI:0);
            for(int i=start;i<count;i++) uv[i]=new Vector2(uv[i].x*atlas.width/1024f,uv[i].y*atlas.height/1024f);
        }
        public void EndSelector() {selectorFrame=true;groundEnd=effectsEnd=count;}
        public void ReleaseSelector() {
            if(selector!=null) { groundPass.mainTexture=atlas; UnityEngine.Object.Destroy(selector);selector=null; }
        }
    }

    public sealed partial class Harbour {
        float turnStarted;
        int turn,queuedTurn;
        bool editingHero,nameSelected,nameKeyboard;
        string heroName="";
        readonly int[] carouselOrder=new int[7];
        readonly float[] carouselX=new float[7],carouselDepth=new float[7];
        int lastLegacyClass=2;
        void BeginSelector() {
            selected=lastLegacyClass;turn=queuedTurn=0;nameKeyboard=false;
            editingHero=nameSelected=choosingLocal;
            heroName=choosingLocal?"NoName":account==null?"":account.Name??"";
        }
        void TurnSelector(int step) {
            if(step==0) return;
            if(turn!=0) {queuedTurn=step;return;}
            turn=step;turnStarted=Time.unscaledTime;
            editingHero=nameSelected=false;
            sounds.Carousel(10);
        }
        // Keep the seven original silhouettes in place around Wizard, including
        // Paladin to the rear left. Feed the later classes into the back of the ring.
        static readonly int[] ring={0,1,2,3,4,5,7,8,9,10,11,12,6};
        int Around(int delta) {
            return ring[(Array.IndexOf(ring,selected)+ring.Length+delta)%ring.Length];
        }
        // Flash positions seven previews on a 48 by 24 ellipse in perspective.
        void DrawCarousel(float offset) {
            for(int j=0;j<7;j++) {
                float t=(j-3-offset)*2*Mathf.PI/7;
                float z=24*Mathf.Cos(t);
                carouselDepth[j]=z;carouselX[j]=48*Mathf.Sin(t);
                int k=j;
                while(k>0&&carouselDepth[carouselOrder[k-1]]>z) {carouselOrder[k]=carouselOrder[k-1];k--;}
                carouselOrder[k]=j;
            }
            for(int j=0;j<7;j++) {
                int k=carouselOrder[j],delta=k-3;
                if(delta-offset < -3.5f) delta+=7;
                if(delta-offset > 3.5f) delta-=7;
                int index=Around(delta);
                float scale=561.51f/(100-carouselDepth[k]);
                float w=30*scale*104/93;
                c.SelectorArt(index+5,400+carouselX[k]*scale-w*.5f,180+10*scale,w,30*scale,Missing(classes[index])!="");
            }
        }
        static string AllowedName(string text) {
            string result="";
            foreach(char ch in text) {
                if(ch>='a'&&ch<='z'||ch>='A'&&ch<='Z'||ch>='0'&&ch<='9'||ch=='['||ch==']') result+=ch;
                if(result.Length==7) break;
            }
            return result;
        }
        void SelectorDescription(string text) {
            int row=0;
            while(text.Length!=0&&row<3) {
                int cut=text.Length;
                while(cut>0&&c.Measure(text.Substring(0,cut),16)>446) cut=text.LastIndexOf(' ',cut-1);
                if(cut<=0)cut=text.Length;
                c.Label(text.Substring(0,cut),400,103+row*20,16,0xffffff,true,true,446);
                text=text.Substring(cut).TrimStart();row++;
            }
        }
        void LegacyClassScreen() {
            if(!c.LoadSelector()) { ChooseGrid();return; }
            bool left=Hover(223,499,74,62),right=Hover(503,499,74,62),enter=Hover(578,504,202,76);
            bool name=Hover(289,510,222,46),editable=choosingLocal&&!browseClasses;
            if(Ready&&!nameKeyboard) {
                if(Back) { if(choosingLocal) Title();else Go(Page.Roster);return; }
                if(controls.Click) editingHero=nameSelected=editable&&name;
                if(editable&&controls.Pad&&Input.GetKeyDown(KeyCode.JoystickButton3)) {
                    line=nameSelected?"":heroName;nameKeyboard=true;nameSelected=false;selectedKey=0;
                }
                if(editable&&editingHero&&!controls.Pad&&!TouchDeck.Mobile) {
                    bool erase=Input.GetKeyDown(KeyCode.Backspace);
                    if(nameSelected&&(erase||AllowedName(Input.inputString)!="")) {heroName="";nameSelected=false;}
                    heroName=AllowedName(TypeInto(heroName,7));
                }
                int step=controls.Click?(left?-1:right?1:0):controls.Side;
                if(editingHero&&!controls.Pad&&!controls.Click)
                    step=Input.GetKeyDown(KeyCode.LeftArrow)?-1:Input.GetKeyDown(KeyCode.RightArrow)?1:0;
                TurnSelector(step);
            }
            float f=turn==0?0:Mathf.Clamp01((Time.unscaledTime-turnStarted)*2);
#if UNITY_STANDALONE_WIN
            if(review&&turn!=0&&previewTurn>=0) f=previewTurn;
#endif
            if(f>=1) {
                selected=lastLegacyClass=Around(turn);
                turn=0;f=0;
                if(queuedTurn!=0) {TurnSelector(queuedTurn);queuedTurn=0;}
            }
            int id=classes[selected];
            string reason=Missing(id);
            c.Depth=300;
            c.SelectorArt(0,0,0,800,600);
            DrawCarousel(f*turn);
            c.SelectorArt(1,272.5f,490,255,85);
            float pulse=.6f+.1f*Mathf.Sin(Time.unscaledTime/.15f);
            for(int side=-1;side<=1;side+=2) {
                float scale=1.5f*((side<0?left:right)?.75f:pulse);
                c.SelectorArt(2,400+side*140-24*scale,530-27*scale,48*scale,54*scale,false,side<0);
            }
            c.SelectorArt(3,578,504,202,76);
            if(enter) c.SelectorArt(4,585,511,195,68);
            c.EndSelector();c.Depth=0;
            // The early selector used Myriad even when the HUD still used bitmaps.
            c.Legacy=false;
            string title=reason==""?c.Catalog.Label(id):"????";
            string description=c.ClassText(selected);
            if(string.IsNullOrEmpty(description)) {
                Definition def=c.Catalog.Find(id);
                description=def!=null?def.Description??"":"";
            }
            c.Label(title,400,58,36,0xffffff,true,true,660,true,40f/36);
            SelectorDescription(reason==""?description:"Character locked.  "+reason+" to unlock.");
            float width=Mathf.Min(218,c.Measure(heroName,30)*32/30);
            if(nameSelected&&width>0) c.RectAt(400-width/2-1,514,width+2,40,0x626262);
            c.Label(heroName,400,518,30,nameSelected?0:0xffffff,true,true,218,false,32f/30);
            if(editable&&editingHero&&!nameSelected&&Time.unscaledTime%1<.55f) c.RectAt(401+width/2,516,1,35,0xffffff);
            c.Label(browseClasses?"Back":"Enter",679,529,30,0xffffff,true,true,165,true,32f/30);
            c.Label("Production Build #100",0,581,16,0x7f7f7f,false,false,230,false);
            if(controls.Pad&&editable) c.Label("Y   Name",400,575,14,0xeeeeee,true,true);
            if(name&&!editable&&controls.Click) Notify("Your name is managed in the Nexus.");
            if(nameKeyboard) {
                int hero=selected;selected=selectedKey;
                Keyboard();selectedKey=selected;selected=hero;
                if(Back) nameKeyboard=false;
            } else if(Ready&&turn==0&&(controls.Ok||controls.Click&&enter)) {
                if(browseClasses) Go(Page.Roster);
                else if(reason!="") sounds.Carousel(9);
                else {
                    sounds.Carousel(2);lastLegacyClass=selected;
                    if(choosingLocal) {
                        StartPortable(id,false);
                        if(island!=null) island.Me.Name=heroName==""?"NoName":heroName;
                    } else {chosenClass=id; Connect(0,-2,0,new byte[0]);}
                }
            }
            c.Legacy=true;
        }
        int selectedKey;
    }
}
