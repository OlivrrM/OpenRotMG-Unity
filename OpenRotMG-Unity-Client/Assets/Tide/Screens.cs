using UnityEngine;
using Tide.Net;

namespace Tide {
    public sealed partial class Harbour {
        bool offline;
        void Traverse(int n) {
            if(!Ready) return;
            int move=controls.Side!=0?controls.Side:controls.Step;
            if(move!=0) { selected=(selected+n+move)%n; sounds.Play(Sounds.Focus); }
        }
        bool Link(int i,string text,float cx,int size=22,float y=532,bool pulse=false) {
            if(c.Legacy&&page==Page.Title) size=size==36?30:17;
            float width=c.Measure(text,size)+12;
            bool hover=Hover(cx-width/2,y-5,width,size+12);
            bool hit=Select(i,hover);
            bool focused=selected==i&&(controls.Pad||hover||keyboardFocus);
            float mag=pulse?1.05f+.05f*Mathf.Sin(Time.unscaledTime*5):1;
            c.Label(text,cx,y+(size==36?4:3)-(mag-1)*size*.5f,size,focused?Amber:0xffffff,true,true,300,true,mag);
            return hit;
        }
        void HomeScreen() {
            Speaker();
#if UNITY_WEBGL && !UNITY_EDITOR
            Traverse(5);
            if(Link(0,"play",400,36,520,true)) { if(offline) Solo(); else Go(Page.Online); return; }
            if(Link(1,"tutorial",510)) { BeginPortable(true);return; }
            if(Link(2,"credits",625)) { Go(Page.Credits);return; }
            if(Link(3,"options",276)) { back=Page.Title;optionsTab=0;Go(Page.Options);return; }
            if(Link(4,offline?"online":"solo",166)) {
                if(offline) Application.ExternalCall("onlineHelp"); else Solo();
            }
#else
            if(Ready) {
                int move=controls.Side!=0?controls.Side:controls.Step;
                if(move!=0) { selected=(selected+move+7)%7; keyboardFocus=true; }
            }
            if(Link(0,"play",400,36,520,true)) { if(offline) Solo(); else Go(Page.Online); return; }
            if(Link(1,"account",496)) {
                if(!review&&profile.SavedLogin) LoginChoice();else StartRegistration();
                return;
            }
            if(Link(2,"legends",588)) { Go(Page.Legends);return; }
            if(Link(3,"quit",669)||Back) { Go(Page.Quit);return; }
            if(Link(4,"options",126)) { back=Page.Title;optionsTab=0;Go(Page.Options);return; }
            if(Link(5,"credits",211)) { Go(Page.Credits);return; }
            if(Link(6,"servers",306)) { Go(Page.Servers);return; }
            if(offline) c.Label(SoloLabel,742,584,12,Silver,false,true);
#endif
        }
        void OtherScreen() {
            if(page==Page.Quit) {
                Panel("Quit game?","Return to the system menu");
                Move(2);
                if(Row(0,"Cancel",181)||Back) Title();
                if(Row(1,"Quit",217)) Application.Quit();
                return;
            }
            if(page==Page.Servers) {
                c.Label("Select a server",400,48,36,0xffffff,true,true);
                Move(3);
                const string current="Current",domain="openrotmg.org";
                float statusX=674-c.Measure(current,18);
                float detailX=statusX-24-c.Measure(domain,18,false);
                for(int i=0;i<2;i++) {
                    int y=148+i*69;
                    bool pressed=Select(i,Hover(104,y,592,57));
                    c.Bevel(104,y,592,57,i==selected?0x646464:Slate);
                    c.Label(i==0?"OpenRotMG":SoloLabel,126,y+15,24,selected==i?Amber:0xffffff);
                    c.Label(i==0?domain:"Offline",detailX,y+19,18,Silver,false);
                    if(i==(offline?1:0)) c.Label(current,statusX,y+19,18,0x7cce55);
                    if(pressed) { offline=i==1; Title(); return; }
                }
                if(Link(2,"back",400,36,520)||Back) Title();
                return;
            }
            if(page==Page.Credits) {
                c.Label("Credits",400,36,36,0xffffff,true,true);
                c.Graphic(9,275,120,250,151);
                c.Label("Realm of the Mad God",400,303,30,0xffffff,true,true);
                c.Label("OpenRotMG",400,357,24,Amber,true,true);
                c.Label(GameName,400,396,20,Silver,true,true);
            } else {
                c.Label("Legends",400,45,36,0xffffff,true,true);
                c.Label(SoloLabel,400,140,24,Silver,true,true);
                c.Bevel(125,205,550,93,Slate);
                c.Emblem(0x30e,148,218,63);
                c.Label("Wizard",235,233,30);
                c.Label(best+" XP",584,235,24,0xffa400,true,true,148);
            }
            if(Link(0,"done",400,36,520)||Back) Title();
        }
        int lastHero;
        bool browseClasses;
        int newsOffset;
        bool newsDrag;
        void Speaker() {
            bool quiet=options.Values[11];
            Frame f=c.Catalog.Interface(quiet?4:3);
            if(f.W>0) c.Outline(f,84,4,12,12);
            if(Ready&&controls.Click&&Hover(0,0,32,32)) options.Toggle(11);
        }
        static string QuestText(int fame) {
            foreach(int target in Account.Goals) if(fame<target) return "Class Quest: "+fame+" of "+target+" Fame";
            return "Class Quests Completed";
        }
        void EnterCharacter(int index) {
            browseClasses=false;
            if(index<account.Characters.Count) {
                chosenClass=account.Characters[index].Type;
                Connect(account.Characters[index].Id,-2,0,new byte[0]);
            } else if(index<account.OwnedRows) Go(Page.Classes);
            else if(index>=account.RosterRows||localGame) return;
            else if(password.Length==0) Notify("Register an account to buy character slots.");
            else if(account.Credits<account.SlotPrice) Notify("You need "+account.SlotPrice+" gold to buy this slot.");
            else { offerPrice=account.SlotPrice;Go(Page.BuySlot); }
        }
        string Fit(string s,int size,float width) {
            s=s.Replace("\u2026","...").Replace("\u2019","'").Replace("\n"," ").Replace("\r","");
            if(c.Measure(s,size,false)<=width) return s;
            int end=Mathf.Min(s.Length,100);
            while(end>0&&c.Measure(s.Substring(0,end)+"...",size,false)>width) end--;
            return s.Substring(0,end)+"...";
        }
        static string Age(int seconds) {
            if(seconds<=0) return "";
            int elapsed=Mathf.Max(0,(int)(System.DateTime.UtcNow-new System.DateTime(1970,1,1)).TotalSeconds-seconds);
            int value=elapsed>=86400?elapsed/86400:elapsed>=3600?elapsed/3600:elapsed/60;
            return value==0?"now":value+(elapsed>=86400?" day":elapsed>=3600?" hour":" min")+(value==1?"":"s");
        }
        void News() {
            int count=account.News.Count,max=Mathf.Max(0,count-7);
            if(count==0) { c.Label("No news",348,116,16,Silver,false);return; }
            float thumb=359f*7/Mathf.Max(7,count);
            if(Ready) {
                if(Hover(332,105,468,414)) newsOffset-=(int)Input.mouseScrollDelta.y;
                if(controls.Pad) newsOffset+=controls.Side;
                if(controls.Click&&Hover(782,105,18,414)) {
                    if(Hover(782,105,18,20)) newsOffset--;
                    else if(Hover(782,490,18,29)) newsOffset++;
                    else newsDrag=true;
                }
                if(!Input.GetMouseButton(0)) newsDrag=false;
                if(newsDrag&&max>0) newsOffset=Mathf.RoundToInt((controls.Pointer.y/.6f-123-thumb*.5f)*max/(359-thumb));
            }
            newsOffset=Mathf.Clamp(newsOffset,0,max);
            for(int i=newsOffset;i<count&&i<newsOffset+7;i++) {
                int y=105+(i-newsOffset)*55;
                if(y+44>520) break;
                if(i<account.Icons.Count&&account.Icons[i]=="fame") c.Coin(false,346,y+7,32);
                else c.Outline(c.Catalog.SmallIcon(4),c.Origin+346*.6f,(y+7)*.6f,19.2f,19.2f);
                c.Label(Fit(account.News[i],18,280),397,y+4,18,Silver,false);
                if(i<account.Tags.Count && y+42<=524) c.Label(Fit(account.Tags[i],14,374),397,y+27,14,Silver,false);
                if(i<account.Dates.Count) c.Label(Age(account.Dates[i]),734,y+4,16,Silver,false,true,85);
            }
            if(max>0) {
                c.RectAt(783,122,15,366,0,126);
                c.Bevel(783,123+newsOffset*(359-thumb)/max,15,thumb,0xffffff,3);
                c.Pointer(new Vector2(554,63),new Vector2(554,70),6,0xffffff);
                c.Pointer(new Vector2(554,303),new Vector2(554,296),6,0xffffff);
            }
        }
        void NewSlot(float x,float y) {
            for(int row=0;row<40;row++) {
                float dy=row-19.5f,outer=Mathf.Sqrt(400-dy*dy),inner=Mathf.Sqrt(Mathf.Max(0,361-dy*dy));
                c.RectAt(x-outer,y+row,2*outer,1,0x4c4444);
                if(inner>0) c.RectAt(x-inner,y+row,2*inner,1,0x393535);
            }
            c.RectAt(x-2,y+12,4,16,0x201e1e); c.RectAt(x-8,y+18,16,4,0x201e1e);
        }
        bool AccountHeader(bool roster) {
            Speaker();
            if(!localGame&&controls.Pad&&roster) {
                c.Label("Y  Account",175,6,16,Amber);
                if(Ready&&Input.GetKeyDown(KeyCode.JoystickButton3)) {
                    if(password.Length==0) StartRegistration();else InspectAccount();
                    return false;
                }
            }
            int current=lastHero>=0&&lastHero<account.Characters.Count?account.Characters[lastHero].Fame:0;
            c.RankPanel(36,account.Stars,current);
            if(localGame) {
                c.Label("Singleplayer",739,7,18,Silver,false,true,150);
            } else if(password.Length==0) {
                bool register=Hover(662,4,86,24),login=Hover(745,4,55,24);
                c.Label("guest account -",539,6,18,Silver,false,false,120);
                c.Label("register",664,6,18,register?Amber:0xffffff);
                c.Label("-",737,6,18,Silver,false);
                c.Label("log in",749,6,18,login?Amber:0xffffff,true,false,46);
                if(Ready&&controls.Click&&register) { StartRegistration();return false; }
                if(Ready&&controls.Click&&login) { LoginChoice();return false; }
            } else {
                string logged="logged in as "+user+" -";
                float width=Mathf.Min(controls.Pad?438:570,c.Measure(logged,18,false));
                bool inspect=Hover(728-width,1,width,26);
                c.Label(logged,728-width,6,18,inspect?Amber:Silver,false,false,width);
                if(Ready&&controls.Click&&inspect) { InspectAccount();return false; }
                bool logout=Hover(730,1,70,26);
                c.Label("log out",765,6,18,logout?Amber:0xffffff,true,true,63);
                if(Ready&&controls.Click&&logout) { if(!ForgetThisLogin()) { Notify("Could not remove saved login.");return false; } Title();return false; }
            }
            if(roster) c.Label(account.Name,400,30,22,Silver,true,true,300);
            string credits=account.Credits.ToString(),fame=account.Fame.ToString();
            float gx=771-c.Measure(credits,18,false),fx=gx-32-c.Measure(fame,18,false);
            c.Label(fame,fx,32,18,0xffffff,false);
            c.Coin(false,gx-28,32,16);
            c.Label(credits,gx,32,18,0xffffff,false);c.Coin(true,776,32,16);
            return true;
        }
        int rosterTop;
        void Characters() {
            int n=account.Characters.Count,total=account.RosterRows;
            Move(total+2);
            if(total>0) lastHero=Mathf.Clamp(selected<total?selected:lastHero,0,total-1);
            if(!AccountHeader(true)) return;
            c.Label("Select a Character",22,77,18,Silver);c.Label("News",348,77,18,Silver);
            c.RectAt(0,99,800,2,0x545454);c.RectAt(329,100,2,424,0x545454);
            // Keep the list still when hovering a different row in a scrolled roster.
            int end=Mathf.Max(0,total-7);
            rosterTop=Mathf.Clamp(rosterTop,0,end);
            if(Ready&&Hover(5,105,320,412)&&Input.mouseScrollDelta.y!=0&&total>7) {
                rosterTop=Mathf.Clamp(rosterTop-(int)Mathf.Sign(Input.mouseScrollDelta.y),0,end);
                selected=lastHero=Mathf.Clamp(lastHero,rosterTop,rosterTop+6);
            }
            int first=rosterTop=Mathf.Clamp(rosterTop,Mathf.Max(0,lastHero-6),Mathf.Min(lastHero,end));
            for(int i=first;i<total&&i<first+7;i++) {
                int y=105+(i-first)*56;
                bool remove=i<n&&Hover(296,y+14,26,25);
                bool hit=Select(i,!remove&&Hover(5,y,320,52));
                c.RectAt(5,y,320,52,selected==i?0x5d5d5d:0x202020);
                if(i>=n) {
                    bool buy=i==account.OwnedRows;
                    NewSlot(32,y+6);
                    c.Label(buy?account.NextSlotName:"New Character",66,y+6,17,0xffffff,true,false,190);
                    string sale=account.SlotPrice<1000?"Normally 1000 gold.  Save "+(100-account.SlotPrice/10)+"%!":"Unlock another character";
                    c.Label(buy?sale:"Choose a class",66,y+27,14,Silver,false,false,245);
                    if(buy) { c.Label(account.SlotPrice.ToString(),280,y+6,17,0xffffff,false,true,40);c.Coin(true,301,y+8,16); }
                } else {
                    Character ch=account.Characters[i];
                    c.Portrait(ch.Type,10,y+6,40,ch.Tex1,ch.Tex2);
                    c.Label(c.Catalog.Label(ch.Type)+" "+ch.Level,66,y+5,18);
                    int bestFame;account.BestFame.TryGetValue(ch.Type,out bestFame);
                    c.RankStar(-1,65,y+27,14,false);
                    c.Label(QuestText(Mathf.Max(bestFame,ch.Fame)),82,y+27,14,Silver,false,false,210);
                    if(selected==i||remove) {
                        c.Bevel(297,y+15,21,21,remove?0xbc3535:0x484848,4);
                        c.Label("x",307,y+14,20,0xffffff,true,true);
                        if(Ready&&(remove&&controls.Click||selected==i&&Input.GetKeyDown(KeyCode.Delete))) {
                            deleting=ch;Go(Page.Delete);return;
                        }
                    }
                }
                if(hit) { EnterCharacter(i); return; }
            }
            News();
            c.RectAt(0,524,800,52,0x545454);
            if(Link(total,"main",307)||Back) { Title(); return; }
            if(Link(total+1,"classes",500)) { browseClasses=true;Go(Page.Classes);return; }
            if(total>0) {
                bool hover=Hover(340,514,120,60);
                c.Label("play",400,524,36,hover?Amber:0xffffff,true,true,130,true,1.05f+.05f*Mathf.Sin(Time.unscaledTime*5));
                if(Ready&&controls.Click&&hover) EnterCharacter(lastHero);
            }
        }
    }
}
