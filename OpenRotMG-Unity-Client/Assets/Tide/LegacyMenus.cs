using System;
using UnityEngine;
using Tide.Net;

namespace Tide {
    public sealed partial class Canvas2D {
        bool graveTiles;
        void LoadGrave() {
            var pack=Resources.Load<TextAsset>("SuppliedLegacyGrave");
            if(pack==null) return;
            byte[] data=pack.bytes;
            Resources.UnloadAsset(pack);
            if(data.Length!=1024) return;
            // Slots 136–139 are between the insignia and the bitmap alphabet.
            for(int i=0;i<256;i++) {
                int p=i*4;
                if(data[p+3]!=0) Paint(136+i/64,i%8,i/8%8,data[p]<<16|data[p+1]<<8|data[p+2]);
            }
            graveTiles=true;
        }
        public void GraveIllustration() {
            if(!graveTiles) { Emblem(0x502,300,15,200);return; }
            // Original death sprite combines the stone, two grass tufts and a mirrored skull.
            int[] px={272,272,400,396},py={0,128,128,158},sz={256,128,128,112};
            for(int n=0;n<4;n++)
                Quad(136+n,Origin+px[n]*Unit,py[n]*Unit,sz[n]*Unit,sz[n]*Unit,0xffffff,255,0,n==3,false,8,8);
        }
    }

    public sealed partial class Harbour {
        int legacySlot;
        bool manageRoster,moreTitle;
        float poseStart=-1;
        bool poseLeft;
        bool UsesSunset {
            get {
                return (page==Page.Classes&&options.Early(Options.CreateMenu)||
                    page==Page.Roster&&!manageRoster&&options.Early(Options.SelectMenu)||
                    page==Page.Title&&options.Early(Options.HomeMenu)&&!moreTitle)&&c.LoadSelector();
            }
        }
        bool BackArrow() {
            c.Label("<",28,15,30,0xffffff,true,true);
            return Ready&&controls.Click&&Hover(0,0,62,60);
        }
        void Sunset() {
            c.Legacy=false;c.Depth=300;
            c.SelectorArt(0,0,0,800,600);
        }
        void EndSunset() {
            c.EndSelector();c.Depth=0;
        }
        void OldButton(float x,float y,float scale,bool focus,bool large=false) {
            float w=large?263:202,h=large?115:76;
            c.SelectorArt(large?19:3,x,y,w*scale,h*scale);
            if(focus) {
                float inset=(large?9:7)*scale;
                c.SelectorArt(large?20:4,x+inset,y+inset,(large?245:195)*scale,(large?95:68)*scale);
            }
        }
        bool EarlyAction(int index,bool hover) {
            if(!Ready) return false;
            if(hover&&(oldPointer!=controls.Pointer||controls.Click)) selected=index;
            return controls.Click&&hover||controls.Ok&&selected==index;
        }
        bool MenuFocus(int index,bool hover) {
            return hover||selected==index&&(controls.Pad||keyboardFocus);
        }
        void LegacyHome() {
            Traverse(2);
            bool play=Hover(269,260,263,115),servers=Hover(299,375,202,61);
            bool playNow=EarlyAction(0,play),list=EarlyAction(1,servers);
            Sunset();
            c.SelectorArt(18,126.5f,0,547,300);
            OldButton(268.5f,260,1,MenuFocus(0,play),true);
            OldButton(299,360,1,MenuFocus(1,servers));
            EndSunset();
            c.Label("Play",400,292,36,0xffffff,true,true,210,true,44f/36);
#if UNITY_WEBGL && !UNITY_EDITOR
            c.Label("Tutorial",400,385,30,0xffffff,true,true,166,true,32f/30);
#else
            c.Label("Servers",400,385,30,0xffffff,true,true,166,true,32f/30);
#endif
            bool more=Hover(674,544,126,56);
            if(more||TouchDeck.Mobile||controls.Pad||keyboardFocus)
                c.Label(controls.Pad?"Y  More":"more",740,562,18,more?Amber:0xffffff,true,true,105);
            if(offline) c.Label(SoloLabel,12,563,16,Silver);
            c.Legacy=true;
            if(!Ready) return;
            if(controls.Pause) { back=Page.Title;optionsTab=3;Go(Page.Options);return; }
            if(controls.Cancel) { Go(Page.Quit);return; }
            if(more&&controls.Click||Input.GetKeyDown(KeyCode.JoystickButton3)||Input.GetKeyDown(KeyCode.Tab)) {
                moreTitle=true;selected=0;return;
            }
            if(playNow) { if(offline) Solo();else Go(Page.Online); }
#if UNITY_WEBGL && !UNITY_EDITOR
            else if(list) BeginPortable(true);
#else
            else if(list) Go(Page.Servers);
#endif
        }
        void LegacyCharacters() {
            int n=account.Characters.Count,total=n+(n<account.Capacity?1:0);
            if(total==0) { manageRoster=true;selected=0;return; }
            legacySlot=Mathf.Clamp(legacySlot,0,total-1);
            bool left=total>1&&Hover(64,250,115,160),right=total>1&&Hover(621,250,115,160);
            if(Ready&&total>1) {
                int step=controls.Click?(left?-1:right?1:0):controls.Side;
                if(step!=0) { legacySlot=(legacySlot+step+total)%total;selected=0;sounds.Carousel(10); }
            }
            lastHero=legacySlot;
            Character ch=legacySlot<n?account.Characters[legacySlot]:null;
            int type=ch==null?0x30e:ch.Type;
            int index=Array.IndexOf(classes,type);
            // CurrentCharacter occasionally turns to either side and attacks
            // for 600 ms. Scale its 0.005 chance per Flash frame to elapsed time.
            float pose=Time.unscaledTime-poseStart;
            if(ch!=null&&pose>=.6f&&!review&&focused&&
                UnityEngine.Random.value<1-Mathf.Pow(.995f,30*Time.unscaledDeltaTime)) {
                poseLeft=UnityEngine.Random.value<.5f;
                poseStart=Time.unscaledTime;pose=0;
            }
            bool animated=ch!=null&&pose<.6f;
            bool dressed=ch!=null&&(ch.Tex1!=0||ch.Tex2!=0);
            bool enter=Hover(578,504,202,76),remove=ch!=null&&Hover(324,500,152,57);
            bool manage=Hover(4,510,188,58);
            Move(ch==null?1:2);
            bool use=EarlyAction(0,enter);
            bool delete=ch!=null&&EarlyAction(1,remove);
            Sunset();
            if(index>=0&&!animated&&!dressed) c.SelectorArt(5+index,276,249,248,222);
            if(total>1) {
                float pulse=1.1f+.1f*Mathf.Sin(Time.unscaledTime/.15f);
                for(int k=-1;k<=1;k+=2) {
                    float mag=(k<0?left:right)?1.4f:pulse;
                    c.SelectorArt(2,400+k*280-24*mag,330-27*mag,48*mag,54*mag,false,k<0);
                }
            }
            if(ch!=null) OldButton(324.25f,500,.75f,MenuFocus(1,remove));
            OldButton(578,504,1,MenuFocus(0,enter));
            EndSunset();
            if(index<0) c.Portrait(type,302,278,196,ch.Tex1,ch.Tex2);
            else if(animated||dressed) {
                bool flip;
                Frame frame=c.Catalog.Find(type).Tiles[0].Animate(animated?0:1,animated&&poseLeft,animated?(pose<.3f?4:5):0,out flip);
                float unit=24*.6f,x=c.Origin+304*.6f-(flip?frame.W-8:0)*unit,y=277*.6f;
                c.Outline(frame,x,y,frame.W*unit,8*unit,flip);
                if(dressed) c.Costume(frame,x,y,unit,flip,ch.Tex1,ch.Tex2,255);
            }
            c.Label(ch==null?"New Character":account.Name+" the "+c.Catalog.Label(type),400,56,30,0xffffff,true,true,540,true,32f/30);
            c.Label(ch==null?"Choose a class":"Level "+ch.Level,400,96,30,0xffffff,true,true,500,true,32f/30);
            if(ch!=null) c.Label("Delete",400,519,24,0xffffff,true,true,115);
            c.Label("Enter",679,529,30,0xffffff,true,true,165,true,32f/30);
            c.Label("Production Build #100",0,581,16,0x7f7f7f,false,false,230,false);
            if(c.FameRanks&&ch!=null) c.RankPanel(TouchDeck.Mobile?62:12,account.Stars,ch.Fame);
            if(manage||TouchDeck.Mobile||controls.Pad||keyboardFocus)
                c.Label(controls.Pad?"Y  Manage":"manage",94,530,18,manage?Amber:0xffffff,true,true,172);
            bool leave=TouchDeck.Mobile&&BackArrow();
            c.Legacy=true;
            if(!Ready) return;
            if(Back||leave) { Title();return; }
            if(manage&&controls.Click||Input.GetKeyDown(KeyCode.JoystickButton3)||Input.GetKeyDown(KeyCode.Tab)) {
                manageRoster=true;selected=lastHero;return;
            }
            if(ch!=null&&(delete||Input.GetKeyDown(KeyCode.Delete))) { deleting=ch;Go(Page.Delete);return; }
            if(use) {
                if(ch!=null) sounds.Carousel(2);
                EnterCharacter(legacySlot);
            }
        }
        void LegacyDeath() {
            if(report==null) return;
            float old=c.Origin;c.Origin=80;
            c.GraveIllustration();
            string killer=report.Killer??"";
            string phrase="";
            if(killer.Length>0) {
                string lower=killer.ToLowerInvariant();
                string article=lower.StartsWith("the ")||lower.StartsWith("an ")||lower.StartsWith("a ")?"":"aeiou".IndexOf(lower[0])>=0?"an ":"a ";
                phrase=" by "+article+killer;
            }
            string name=String.IsNullOrEmpty(report.Name)?"Adventurer":report.Name;
            string job=name+" the "+c.Catalog.Label(report.Type);
            string middle="slain"+phrase;
            if(c.Measure(job+" was",30)<432) job+=" was";else middle="was "+middle;
            c.Label(job,400,303,30,0xffffff,true,true,440,false,1.06f);
            c.Label(middle,400,339,30,0xffffff,true,true,440,false,1.06f);
            c.Label("at level "+report.Level,400,375,30,0xffffff,true,true,440,false,1.06f);
            bool hover=Hover(352,489,96,55);
            int color=hover?Amber:0xffffff;
            c.RectAt(360,496,80,4,color);c.RectAt(360,531,80,4,color);
            c.RectAt(360,496,4,39,color);c.RectAt(436,496,4,39,color);
            c.Label("Exit",400,504,24,color,true,true,65,false);
            c.Origin=old;
            if(Ready&&Time.unscaledTime-deathStart>.45f&&(controls.Ok||Back||hover&&controls.Click)) ExitDeath();
        }
    }
}
