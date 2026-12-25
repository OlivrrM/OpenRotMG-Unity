using UnityEngine;
using Tide.Net;
using C = Tide.Canvas2D;

namespace Tide {
    public sealed partial class Harbour {
        int changed=-1;
        bool keyboardFocus;
        bool Ready { get { return changed!=Time.frameCount && !review && focused; } }
        bool Back { get { return Ready && (controls.Cancel||controls.Pause); } }
        const int Silver=0xb3b3b3,Amber=0xffdc85,Slate=0x363636;
        void Panel(string heading,string sub) {
            c.BoxAt(0,0,640,360,0,145);
            c.Bevel(76,54,648,489,0x9b9b9b,8);
            c.Bevel(78,56,644,485,Slate,7);
            c.Label(heading,400,78,36,0xffffff,true,true,590);
            c.Label(sub,400,128,16,Silver,false,true,586);
            c.RectAt(100,155,600,2,0x202020);
        }
        void Hint(string label) { c.Label(label,400,514,14,Silver,false,true,600); }
        void Move(int count) {
            if(!Ready || controls.Step==0) return;
            keyboardFocus=true;
            selected=(selected+controls.Step+count)%count; sounds.Play(Sounds.Focus);
        }
        bool Hover(float x,float y,float width,float height) {
            return !controls.Pad && new Rect(80+x*.6f,y*.6f,width*.6f,height*.6f).Contains(controls.Pointer);
        }
        bool Select(int i,bool hover) {
            if(Ready && hover && (oldPointer!=controls.Pointer||controls.Click)) selected=i;
            bool hit=Ready && selected==i && (controls.Ok||controls.Click&&hover);
            if(hit) sounds.Play(Sounds.Select);
            return hit;
        }
        bool Row(int i,string text,int y,int x=158,int w=324,int h=26,string value="") {
            bool hover=!controls.Pad && new Rect(x,y,w,h).Contains(controls.Pointer);
            bool hit=Select(i,hover),on=selected==i;
            float px=(x-80)/.6f,py=y/.6f;
            int font=h<23?18:22;
            c.Bevel(px,py,w/.6f,h/.6f,on?0x646464:0x464646,4);
            c.Label(text,px+16,py+(h/.6f-font)/2,font,on?Amber:0xffffff,true,false,w/.6f-(value==""?32:125));
            if(value!="") c.Label(value,px+w/.6f-49,py+(h/.6f-font)/2,font,on?Amber:Silver,true,true,85);
            return hit;
        }
        void Menu() {
            if(controls.Pointer!=oldPointer&&!controls.Pad) keyboardFocus=false;
            switch(page) {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                case Page.SoloSettings: SoloSettings(); break;
#endif
                case Page.Rename: case Page.ConfirmName: case Page.Buy: case Page.BuySlot: case Page.Notice: case Page.Delete:
                    ConfirmDialog();break;
                case Page.Guild: GuildMenu();break;
                case Page.GuildInput: if(controls.Pad) Keyboard();else GuildInput();break;
                case Page.MapPlayers: MapPlayers(); break;
                case Page.Title: if(UsesSunset) LegacyHome();else HomeScreen();break;
                case Page.Servers: case Page.Legends: case Page.Credits: case Page.Quit: OtherScreen(); break;
                case Page.Online:
                    if(!controls.Pad) { DesktopAccount();break; }
                    Panel("Play","OpenRotMG.org");
                    Move(5);
                    c.Text(profile.Temporary?"Storage unavailable. Guest access is temporary.":"Guest progress belongs to this device.",161,112,1,0xffffff);
                    c.Text("This is an independent client in testing.",161,128,1,Amber);
                    c.Text("Character death online is permanent.",161,144,1,Amber);
                    if(Row(0,"Play as guest",161)) SignIn(true);
                    if(Row(1,"Sign in",191)) { LoginChoice(); }
                    if(Row(2,"Tutorial",221)) BeginPortable(true);
                    if(Row(3,SoloLabel,251)) Solo();
                    if(Row(4,"Back",281)||Back) Title();
                    Hint("A   SELECT      B   BACK");
                    break;
                case Page.LoginChoice: LoginPicker(); break;
                case Page.Login: case Page.Chat:
                    if(controls.Pad) Keyboard();
                    else if(page==Page.Chat) ChatEntry();
                    else LoginDialog();
                    break;
                case Page.Classes: ChooseClass(); break;
                case Page.Roster: if(UsesSunset) LegacyCharacters();else Characters();break;
                case Page.Waiting:
                    Loading();
                    if(Back) Title();
                    break;
                case Page.Failure:
                    Panel("Disconnected",localFailure?SoloLabel:"Online play");
                    c.Text(error,320,145,1,Amber,true,54);
                    if(error.Length>54) c.Text(error.Substring(54),320,160,1,Amber,true,54);
                    Move(2);
                    if(Row(0,localFailure?"Try again":"Online menu",215)) { if(localFailure) Solo(); else Go(Page.Online); }
                    if(Row(1,"Return to title",249)||Back) Title();
                    break;
                case Page.Pause:
                    if(!controls.Pad) { back=Page.Playing; Go(Page.Options); break; }
                    Panel(remote==null?"Paused":"Session menu",remote==null?world.Map+"   /   SOLO":"ONLINE PLAY CONTINUES WHILE THIS MENU IS OPEN");
                    Move(3);
                    if(Row(0,"Resume",117)||Back) Go(Page.Playing);
                    if(Row(1,"Settings",153)) { back=Page.Pause; Go(Page.Options); }
                    if(Row(2,island!=null&&!island.Survival&&!profile.Temporary?"Save and quit":"Return to title",225)) Title();
                    if(controls.Pad) Hint("START   RESUME");
                    break;
                case Page.Options: Settings(); break;
                case Page.Finish: DeathScreen(); break;
                case Page.Bag:
                    c.BoxAt(86,8,348,controls.Pad?29:16,0,192);
                    c.Label(controls.Pad?(slot>=0?"A  Place       B  Cancel move       Y  Close":"A  Move       X  Use / Take       B or Y  Close"):"Click to move     Right-click to use or take     Esc to close",
                        300,18,16,0xffffff,true,true,555);
                    if(controls.Pad) c.Label((focusedBag!=null?"LB  Pack / Loot":"LB  Pack / Equipment")+
                        (remote!=null&&slot<0&&selected>=4&&selected<12&&world.Me.Stat[8+selected]>=0?"       RB  Drop...":""),
                        300,39,15,0xb8e3ff,true,true,550);
                    break;
                case Page.Players: case Page.Player: case Page.Trade: case Page.ConfirmTrade: case Page.Drop: SocialMenu(); break;
            }
        }
        const string Letters="abcdefghij"+"klmnopqrst"+"uvwxyz0123"+"456789@.-_"+" /!?#$%+&=";
        string TypeInto(string text,int limit) {
            if(!Ready||TouchDeck.Mobile) return text;
            foreach(char key in Input.inputString) if(key>=32&&key<127&&text.Length<limit) text+=key;
            if(Input.GetKeyDown(KeyCode.Backspace)&&text.Length>0) text=text.Substring(0,text.Length-1);
            return text;
        }
        string Tail(string text,int size,float width) {
            int start=0;float total=c.Measure(text,size,false);
            while(total>width&&start<text.Length) total-=c.Measure(text[start++].ToString(),size,false);
            return text.Substring(start);
        }
        void ChatEntry() {
            line=TypeInto(line,100);
            float left=options.Values[1]?0:80,w=options.Values[1]?520:360;
            c.BoxAt(left,344,w,16,0,200);
            c.Label(Tail(line+"|",16,w/.6f-16),(left-80)/.6f+6,577,16,0xffffff,false);
            if(Back) { line=""; Go(Page.Playing); }
            else if(Ready&&controls.Ok) { SubmitChat(); }
        }
        void LoginDialog() {
            c.RectAt(0,0,800,600,0,172);
            c.Bevel(209,135,382,330,0x9b9b9b,8);
            c.Bevel(211,137,378,326,Slate,7);
            c.Label("Sign In",400,161,30,0xffffff,true,true);
            if(Ready&&Input.GetKeyDown(KeyCode.Tab)) field=1-field;
            if(field==0) user=TypeInto(user,245); else password=TypeInto(password,128);
            for(int i=0;i<2;i++) {
                int y=208+i*80;
                if(Ready&&controls.Click&&Hover(238,y+20,324,41)) field=i;
                c.Label(i==0?"Email":"Password",238,y,16,Silver);
                c.Bevel(238,y+22,324,39,i==field?0x999999:0x555555);
                c.Bevel(240,y+24,320,35,0x222222);
                string display=i==0?user:new string('*',password.Length);
                if(field==i&&Time.unscaledTime%1<.6f) display+="|";
                c.Label(Tail(display,20,302),248,y+31,20,0xffffff,false);
            }
            bool cancel=Hover(240,390,140,42),submit=Hover(420,390,140,42);
            c.Bevel(240,390,140,42,0x545454);
            c.Bevel(420,390,140,42,0x545454);
            c.Label("Cancel",310,399,22,cancel?Amber:0xffffff,true,true);
            c.Label("Sign In",490,399,22,submit?Amber:0xffffff,true,true);
            if(Back||Ready&&controls.Click&&cancel) { user=password="";Go(Page.Online);return; }
            if(Ready&&(controls.Ok||controls.Click&&submit)) {
                if(user.Length==0) field=0;
                else if(password.Length==0) field=1;
                else SignIn(false);
            }
        }
        bool uppercase,symbols;
        static readonly string Symbols="!@#$%^&*()_+-=[]{};:'\",.<>/?\\|~` 0123456789".PadRight(50);
        void Keyboard() {
            bool rename=page==Page.Rename,chat=page==Page.Chat||page==Page.GuildInput||rename;
            Panel(page==Page.GuildInput?GuildPrompt:rename?"Choose a name":chat?"Chat":field==0?"Email":"Password",chat?"A   TYPE     Y   CASE     X   DELETE     START   SEND":
                "A   TYPE     Y   CASE     X   DELETE     START   NEXT");
            string text=chat?line:field==0?user:password;
            string display=!chat&&field==1?new string('*',text.Length):text;
            c.BoxAt(154,105,332,25,0x242424);
            c.Text(display.Substring(Mathf.Max(0,display.Length-26))+"_",161,111,2,0xffffff);
            if(Ready) selected=(selected+controls.Side+10*controls.Step+50)%50;
            string letters=symbols?Symbols:uppercase?Letters.ToUpperInvariant():Letters;
            for(int i=0;i<50;i++) {
                int x=160+(i%10)*32,y=140+(i/10)*26;
                bool hover=new Rect(x,y,29,23).Contains(controls.Pointer);
                if(Ready && hover && controls.Click) { selected=i; text+=letters[i]; }
                c.BoxAt(x,y,29,23,selected==i?0xeeeeee:C.Panel);
                c.Text(letters[i]==' '?"_":letters[i].ToString(),x+14,y+5,2,selected==i?0x222222:0xffffff,true);
            }
            Hint((symbols?"SYMBOLS":uppercase?"UPPERCASE":"LOWERCASE")+"     RB   SYMBOLS     B   CANCEL");
            if(!Ready) return;
            if(controls.Cancel) { if(chat) Go(Page.Playing); else { password=user=""; Go(Page.Online); } return; }
            if(Input.GetKeyDown(KeyCode.JoystickButton5)) symbols=!symbols;
            if(Input.GetKeyDown(KeyCode.JoystickButton3)) { uppercase=!uppercase;symbols=false; }
            if(Input.GetKeyDown(KeyCode.JoystickButton0)) text+=letters[selected];
            foreach(char ch in Input.inputString) if(ch>=32 && ch<=126) text+=ch;
            if((Input.GetKeyDown(KeyCode.JoystickButton2)||Input.GetKeyDown(KeyCode.Backspace))&&text.Length!=0)
                text=text.Substring(0,text.Length-1);
            text=text.Substring(0,Mathf.Min(text.Length,rename?10:page==Page.GuildInput?GuildLimit:chat?100:field==0?245:128));
            if(chat) line=text; else if(field==0) user=text; else password=text;
            if((text.Length>0||page==Page.GuildInput) && (Input.GetKeyDown(KeyCode.JoystickButton7)||Input.GetKeyDown(KeyCode.Return))) {
                if(rename) CheckName();
                else if(page==Page.GuildInput) GuildSubmit();
                else if(chat) SubmitChat();
                else if(field==0) {field=1;symbols=false;}
                else SignIn(false);
            }
        }
    }
}
