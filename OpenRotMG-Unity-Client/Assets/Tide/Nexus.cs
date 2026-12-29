using UnityEngine;
using Tide.Net;

namespace Tide {
    public sealed partial class Painter {
        void ServicePanel(Actor npc,Controls pad) {
            string shortcut=pad.Pad?" ["+pad.Layout.Label(0)+"]":"";
            if(npc.Type==0x1cb) {
                c.Label("Open RotMG Gold",100,521,18,0xffffff,true,true,184);
                int goldWidth=shortcut.Length>6?184:pad.Pad?114:80;
                c.Bevel(100-goldWidth/2,561,goldWidth,28,0xffffff,4);
                c.Label("Get Gold"+shortcut,100,566,16,0x292929,true,true,goldWidth-5,false);
                return;
            }
            if(GuildRoll.IsService(npc.Type)) {
                c.Label(c.Catalog.Label(npc.Type),100,518,18,0xffffff,true,true,182);
                c.Bevel(shortcut.Length>6?8:36,554,shortcut.Length>6?184:128,32,0xffffff,5);
                c.Label((npc.Type>=0x736?"Upgrade":"Guild")+shortcut,100,561,16,0x292929,true,true,shortcut.Length>6?176:120,false);
                return;
            }
            bool vault=npc.Type==0x505,merchant=npc.Type==0x1ca||vault,rename=npc.Type==0x1dc;
            int type=vault?0x504:merchant?npc.Stat[34]:npc.Type;
            string title=merchant?c.Catalog.Label(type):rename?"Change Name":"Change Character";
            string action=merchant?"Buy":rename?"Change":"Select";
            int price=merchant?npc.Stat[36]:rename&&player.Stat[56]>0?1000:0;
            if(merchant&&!vault&&npc.Stat[42]<=0) { action="Sold out";price=0; }
            else if(merchant&&price<=0) action="Unavailable";
            if(type>0) c.Emblem(type,10,513,32);
            ItemTitle(title,50,518,18,vault?0xffffff:Gray,143);
            if(merchant&&npc.Stat[45]>player.Stat[30]) {
                const string rank="Rank Required:";
                c.Label(rank,Mathf.Min(32,140-c.Measure(rank,16)),558,16);
                c.Bevel(146,554,38,24,0x1d1d1d,6);
                c.Label(npc.Stat[45].ToString(),156,558,16,Gray,true,true,18);
                c.RankStar(npc.Stat[45],165,558,16,false);
                return;
            }
            action+=shortcut;
            if(price>0) action+=" for "+price;
            // Measure the caption and currency as a group, with room for the
            // controller hint and the wider lettering in the legacy HUD.
            const float padding=10,coinSize=18,gap=6;
            float coinSpace=price>0?gap+coinSize:0;
            float available=184-2*padding-coinSpace;
            int font=16;
            while(font>12&&c.Measure(action,font)>available) font--;
            float natural=c.Measure(action,font);
            float scale=Mathf.Min(1,available/Mathf.Max(1,natural));
            float content=natural*scale+coinSpace;
            float width=Mathf.Max(136,Mathf.Ceil(content+2*padding));
            float left=100-width/2;
            float mx=(pad.Pointer.x-right)/.6f,my=pad.Pointer.y/.6f;
            bool hover=!pad.Pad&&mx>=left&&mx<left+width&&my>=554&&my<586;
            c.Bevel(left,554,width,32,hover?0xe1dfdc:0xffffff,5);
            float start=100-content/2;
            c.Label(action,start,570-(font*scale+2)/2,font,0x292929,true,false,800,false,scale);
            if(price>0) c.Coin(!merchant||npc.Stat[40]==0,start+content-coinSize,561,coinSize);
        }
    }
    public sealed partial class Harbour {
        int loadingClass=0x30e,offerPrice,offerItem,offerCurrency;
        string loadingMap="",dialogText="",nameError="";
        Character deleting;
        Actor vendor;
        float loadingFadeUntil;
        void Loading(float opacity=1) {
            int start=c.QuadCount;
            c.BoxAt(0,0,640,360,0);
            string map=remote==null?status:remote.Map==""?loadingMap:remote.Map;
            Definition d=c.Catalog.Find(loadingClass);
            if(remote!=null&&d!=null&&d.Tiles.Length!=0) {
                bool flip;
                Frame f=d.Tiles[0].Animate(0,false,(int)(Time.unscaledTime*5)%2+1,out flip);
                c.Draw(f,308,134,24,24,0,flip);
            }
            c.Label(map,400,remote==null?285:291,30,0xffffff,true,true,710,false);
            if(opacity<1) c.FadeFrom(start,opacity);
        }
        void DesktopAccount() {
            c.Bevel(209,101,382,397,0x999999,8);
            c.Bevel(211,103,378,393,Slate,6);
            c.Label("Play",400,123,30,0xffffff,true,true);
            int modes=5;
            Move(modes+1);
            for(int i=0;i<modes;i++) {
                int y=176+53*i;
                bool hit=Select(i,Hover(242,y,316,42));
                c.Bevel(242,y,316,42,selected==i?0x696969:0x505050);
                c.Label(i==0?"Play as guest":i==1?"Sign in":i==2?"Register":i==3?"Tutorial":SoloLabel,
                    400,y+10,20,selected==i?Amber:0xffffff,true,true);
                if(!hit) continue;
                if(i==0) SignIn(true);
                else if(i==1) { LoginChoice(); }
                else if(i==2) StartRegistration();
                else if(i==3) BeginPortable(true); else Solo();
                return;
            }
            c.Label(profile.Temporary?"Guest progress is temporary.":"Character death online is permanent.",400,453,14,Silver,false,true);
            if(Link(modes,"back",400,36,520)||Back) Title();
        }
        void Notify(string text) { dialogText=text;Go(Page.Notice); }
        void OpenGold() {
                if(localGame) { Notify("Gold from the website is for online accounts only.");return; }
#if UNITY_XBOX360 && !UNITY_EDITOR
                Notify("Visit https://openrotmg.org/gold/ on your computer.");
#else
                if(!review) Application.OpenURL("https://openrotmg.org/gold/");
#endif
        }
        void Interact() {
            if(world==null||world.Me==null) return;
            vendor=remote==null?null:world.Service();
            if(vendor==null||world.Near(true)!=null) { world.Enter();return; }
            if(remote.ActionPending) { Notify("Waiting for the last request to finish.");return; }
            if(GuildRoll.IsService(vendor.Type)) { OpenGuild(vendor);return; }
            if(vendor.Type==0x1cb) { OpenGold();return; }
            if(vendor.Type==0x1cc) { Disconnect();SignIn(false);return; }
            if(vendor.Type==0x1dc) {
                if(password.Length==0) { Notify("Register an account before choosing a name.");return; }
                line=nameError="";
                offerPrice=world.Me.Stat[56]!=0?1000:0;
                Go(Page.Rename);return;
            }
            offerPrice=vendor.Stat[36];offerItem=vendor.Type==0x505?0x504:vendor.Stat[34];offerCurrency=vendor.Stat[40];
            if(vendor.Type!=0x505&&vendor.Stat[42]<=0||offerItem<=0||offerPrice<=0) Notify("This item is unavailable.");
            else if(world.Me.Stat[30]<vendor.Stat[45]) Notify("Requires "+vendor.Stat[45]+" class stars.");
            else if(world.Me.Stat[offerCurrency==0?35:39]<offerPrice) Notify("Not enough "+(offerCurrency==0?"gold.":"fame."));
            else Go(Page.Buy);
        }
        void CheckName() {
            bool valid=line.Length>=3&&line.Length<=10;
            foreach(char ch in line) valid&=ch>='A'&&ch<='Z'||ch>='a'&&ch<='z';
            if(!valid) { nameError="Use 3 to 10 letters, without spaces.";return; }
            if(remote.Me.Stat[35]<offerPrice) { Notify("You need "+offerPrice+" gold to change your name.");return; }
            Go(Page.ConfirmName);
        }
        void ConfirmDialog() {
            Page exit=remote!=null?Page.Playing:Page.Roster;
            if(page==Page.Rename&&controls.Pad) {
                Keyboard();
                if(nameError!="") c.Label(nameError,400,470,16,Amber,true,true);
                return;
            }
            bool entry=page==Page.Rename,notice=page==Page.Notice;
            string title=page==Page.Delete?"Delete Character":page==Page.BuySlot?"Buy Character Slot":page==Page.Buy?"Buy Item":
                page==Page.ConfirmName||entry?"Change Name":"OpenRotMG";
            string message=notice?dialogText:entry?"Enter a name with 3 to 10 letters.":
                page==Page.Delete?"Permanently delete "+c.Catalog.Label(deleting.Type)+" "+deleting.Level+"?":
                page==Page.BuySlot?"Buy a character slot for "+offerPrice+" gold?":
                page==Page.Buy?"Buy "+c.Catalog.Label(offerItem)+" for "+offerPrice+(offerCurrency==0?" gold?":" fame?"):
                "Change your name to "+line+(offerPrice>0?" for "+offerPrice+" gold?":"?");
            c.RectAt(0,0,800,600,0,158);
            c.Bevel(178,182,444,236,0x999999,8);c.Bevel(180,184,440,232,Slate,6);
            c.Label(title,400,202,30,0xffffff,true,true);
            c.Label(message,400,entry?243:276,18,Silver,false,true,413);
            if(entry) {
                line=TypeInto(line,10);
                c.Bevel(232,272,336,39,0x999999);c.Bevel(234,274,332,35,0x222222);
                c.Label(line+"_",245,279,20);
                c.Label(nameError!=""?nameError:offerPrice==0?"Free":offerPrice+" Gold",400,321,16,Amber,true,true);
            }
            if(!entry&&Ready&&!notice&&(controls.Step!=0||controls.Side!=0)) { selected=1-selected;keyboardFocus=true; }
            if(Back) { Go(exit);return; }
            for(int i=0;i<(notice?1:2);i++) {
                int x=notice?318:218+200*i;
                bool hover=Hover(x,354,164,42);
                bool hit=entry?Ready&&(controls.Click&&hover||controls.Ok&&i==1):Select(i,hover);
                bool on=hover||!entry&&selected==i&&(controls.Pad||keyboardFocus);
                c.Bevel(x,354,164,42,on?0x6b6b6b:0x505050);
                string label=notice?"OK":i==0?"Cancel":entry?"Next":page==Page.Delete?"Delete":page==Page.ConfirmName?"Change":"Buy";
                c.Label(label,x+82,364,20,on?Amber:0xffffff,true,true);
                if(!hit) continue;
                if(i==0) Go(exit);
                else if(entry) CheckName();
                else if(page==Page.Delete&&account.Characters.Contains(deleting)) AccountRequest("native-char/delete");
                else if(page==Page.BuySlot&&offerPrice==account.SlotPrice) AccountRequest("account/purchaseCharSlot");
                else if(page==Page.Buy||page==Page.ConfirmName) {
                    bool sent=page==Page.Buy?remote.Buy(vendor,offerItem,offerPrice,offerCurrency):remote.ChangeName(vendor,line,offerPrice);
                    if(sent) Go(Page.Playing);else Notify("The offer changed or you moved away. Try again.");
                }
                return;
            }
        }
    }
}
