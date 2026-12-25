using UnityEngine;
namespace Tide {
    public sealed partial class Harbour {
        static readonly string[] tabs={"Controls","Hot Keys","Chat","Graphics","Sound","QoL"};
        // Positive entries are rebindable keys. Negative entries refer to the option array.
        static readonly int[][] rows={
            new int[]{0,1,2,3,-9,4,5,6,7,8,9,26,24,33},
#if (UNITY_XBOX360 || UNITY_WEBGL) && !UNITY_EDITOR
            new int[]{12,13,14,15,16,17,18,19,21,22,10,11,25},
#else
            new int[]{12,13,14,15,16,17,18,19,21,22,34,35,10,11,25,23},
#endif
            new int[]{20,-10,28,29,30,31,32,-15},
            GraphicsRows(),
            new int[]{-12,-8,-11,-1-Options.LegacySounds},
#if UNITY_ANDROID && !UNITY_EDITOR
            new int[]{-4,-5,-17,-18,-19,-20,-21,-22,-1-Options.Maxed,-1-Options.Mundane,-1-Options.FameGain}
#else
            new int[]{-2,-4,-5,-17,-18,-19,-20,-21,-22,-6,-7,-1-Options.Maxed,-1-Options.Mundane,-1-Options.FameGain}
#endif
        };
        static readonly string[] gamepad={"Left stick","Right stick","RT","","LB","RB","RS click","LT","X","A","Y","LS click",
            "Y + X","Y + X","Y + X","Y + X","Y + X","Y + X","Y + X","Y + X","Back","D-pad right","D-pad left","Keyboard","RB + RS","B","Settings",""};
        static readonly int[][] padRows={
            new int[]{0,1,2,7,4,5,6,-9,8,9,10,24,11,25},
            new int[]{12,13,14,15,16,17,18,19,21,22,-97,-96},
            new int[]{20,-10,-15}
        };
        static readonly string[][] touchHelp={
            new string[]{"Move","Drag the left stick","Aim and fire","Drag the right stick","Quick cast","Tap Ability to cast at the crosshair","Aim a spell","Hold Ability. Slide into the Fire circle","Cast","Aim inside the circle, then lift your finger","Cancel","Slide back to Ability before lifting","Rotate","Hold the arrows. Tap Reset to recenter","Camera zoom","Use minus and plus"},
            new string[]{"Wear or use","Double-tap an item","Swap","Drag to another slot","Take loot","Double-tap a bag item","Potions","Tap HP for health or MP for mana","Interact","Tap Use","Return to Nexus","Tap Nexus","Teleport","Tap Map or a minimap marker"}
        };
        int optionsTab,editing=-1;
        bool legacySettings,menuDetails;
        static readonly string[] earlyScreens={"Main Menu","Character Select","Character Create","Death Screen"};
        static readonly int[] earlyRows={Options.Legacy,Options.FameRanks,Options.LegacySounds,Options.ClassicChat,Options.LegacyMenus};
        void LegacySettings() {
            if(menuDetails) {
                c.Label("Legacy Menus",400,40,32,0xffffff,true,true);
                Move(5);
                for(int i=0;i<4;i++) {
                    int y=126+i*66;
                    bool hit=Select(i,Hover(140,y,520,50));
                    bool on=options.Early(1<<i);
                    c.Bevel(140,y,520,50,selected==i?0x646464:0x393939,5);
                    c.Label(earlyScreens[i],159,y+12,22,selected==i?0xffffff:Silver,true,false,330);
                    c.Bevel(530,y+8,112,34,0x242424,4);
                    c.Label(on?"On":"Off",586,y+13,20,on?Amber:0xffffff,true,true,95);
                    if(hit) { options.ChangeMenu(1<<i);return; }
                }
                if(Link(4,"back",400,36,520)||Back) { menuDetails=false;selected=earlyRows.Length-1; }
                return;
            }
            int n=earlyRows.Length-(options.Values[Options.Legacy]?0:1);
            c.Label("Graphics   /   Legacy",400,34,30,0xffffff,true,true);
            c.RectAt(140,88,520,2,0x777777);
            Move(n+1);
            for(int i=0;i<n;i++) {
                int option=earlyRows[i],y=110+62*i;
                bool hit=Select(i,Hover(140,y,520,50));
                bool on=options.Enabled(option),here=selected==i;
                c.Bevel(140,y,520,50,here?0x646464:0x393939,5);
                c.Label(options.Names[option],159,y+12,22,here?0xffffff:Silver,true,false,330);
                c.Bevel(530,y+8,112,34,0x242424,4);
                bool menus=option==Options.LegacyMenus;
                bool detail=menus&&Hover(140,y,520,50)&&(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift));
                if(detail) c.Bevel(530,y+8,112,34,0xffdc85,4);
                c.Label(detail?"Edit >":menus&&options.Mixed?"Custom":on?"On":"Off",586,y+13,20,detail?0x302516:on?Amber:Silver,true,true,95);
                if(here||detail) c.Label(detail?"Choose individual legacy screens":options.Help[option],400,458,16,Silver,false,true,735);
                if(hit&&detail&&controls.Click) { menuDetails=true;selected=0;return; }
                if(hit) { options.Toggle(option);return; }
            }
            if(Link(n,"back",400,36,520)||Back) {
                legacySettings=false;selected=System.Array.IndexOf(rows[3],-99);
            }
        }
        static int[] GraphicsRows() {
            var entries=new System.Collections.Generic.List<int>();
#if (!UNITY_XBOX360 && !UNITY_ANDROID && !UNITY_WEBGL) || UNITY_EDITOR
            entries.Add(-98);
#endif
            entries.Add(-1);
            if(Options.ExaltAvailable)entries.Add(-1-Options.Exalt);
            entries.AddRange(new int[]{-14,-16,-99,-1-Options.ProjectileGlow});
            return entries.ToArray();
        }
        // Remove the final row from both rendering and controller navigation.
        int GraphicsCount() { return rows[3].Length-(options.Enabled(0)&&!c.Compact?0:1); }
        internal static string KeyName(KeyCode key) {
            if(key==KeyCode.None) return "Not Set";
            string name=key.ToString();
            return name.StartsWith("Alpha")?name.Substring(5):name;
        }
        void Settings() {
            if(controls.Pad) editing=-1;
            if(world!=null) {
                c.BoxAt(0,0,640,360,0x2b2b2b,210);
                float extension=c.Wide?80/.6f:0;
                if(!c.Graphic(4,-extension,504,800+2*extension)) c.RectAt(-extension,520,800+2*extension,52,0x545454);
            }
            if(legacySettings) { LegacySettings();return; }
            c.Label("Options",400,18,36,0xffffff,true,true);
            bool capture=editing>=0;
            if(Ready&&capture) {
                if(controls.Cancel||controls.Click) editing=-1;
                else if(Input.anyKeyDown) foreach(KeyCode key in System.Enum.GetValues(typeof(KeyCode))) {
                    if(key==KeyCode.None||(int)key>=(int)KeyCode.Mouse0||key==KeyCode.P||!Input.GetKeyDown(key)) continue;
                    controls.Bind(editing,key==KeyCode.Delete?KeyCode.None:key); editing=-1; break;
                }
            }
            if(Ready&&!capture) {
                int step=Input.GetKeyDown(KeyCode.JoystickButton4)?-1:Input.GetKeyDown(KeyCode.JoystickButton5)?1:
                    Input.GetKeyDown(KeyCode.Tab)?1:controls.Side;
                if(step!=0) { optionsTab=(optionsTab+step+tabs.Length)%tabs.Length; selected=0; keyboardFocus=true; }
            }
            for(int n=0;n<tabs.Length;n++) {
                int x=(2*n+1)*400/tabs.Length;
                bool hover=Hover(x-65,65,130,40);
                if(Ready&&!capture&&controls.Click&&hover) { optionsTab=n; selected=0; }
                c.Label(TouchDeck.Mobile&&!controls.Pad&&n<2?(n==0?"Touch":"Items"):controls.Pad&&n==0?"Controller":tabs[n],x,71,22,n==optionsTab?0xffffff:hover?Amber:Silver,true,true);
                if(n==optionsTab) c.RectAt(x-56,99,112,2,0xffffff);
            }
            int[] entries=controls.Pad&&optionsTab<3?padRows[optionsTab]:rows[optionsTab];int count=entries.Length;
            if(optionsTab==3) count=GraphicsCount();
            bool mobile=TouchDeck.Mobile&&!controls.Pad;
            if(mobile&&optionsTab<2) {
                string[] hints=touchHelp[optionsTab];count=0;
                for(int j=0;j<hints.Length;j+=2) {
                    int y=126+23*j;
                    c.Bevel(48,y,704,37,0x424242,3);
                    c.Label(hints[j],66,y+7,20,0x84e4da);
                    c.Label(hints[j+1],285,y+7,18,Silver,false,false,450);
                }
            }
            if(mobile&&optionsTab==2) { entries=new int[]{-10,-15};count=2; }
            bool tutorial=remote!=null&&remote.Map=="Nexus";
            if(selected>=count+(tutorial?4:3)) selected=0;
            if(!capture) Move(count+(tutorial?4:3));
            string tip="";
            for(int i=0;i<count;i++) {
                int x=i%2==0?20:415,y=122+i/2*44,key=entries[i],index=-key-1;
                bool pressed=!capture && Select(i,Hover(x,y,365,38));
                if(key==-99) {
                    c.Bevel(x,y,124,32,selected==i?0x999999:0x666666,4);
                    c.Bevel(x+2,y+2,120,28,0x262626,3);
                    c.Label("Open",x+62,y+5,20,selected==i?Amber:0xffffff,true,true,110);
                    c.Label("Legacy",x+137,y+6,18,selected==i?0xffffff:Silver);
                    if(selected==i) tip="Choose early interfaces, menus, sounds, rankings and chat.";
                    if(pressed) { legacySettings=true;selected=0;return; }
                    continue;
                }
                bool help=key==-97||key==-96,display=key==-98,isKey=key>=0,on=selected==i;
                string name=help?(key==-97?"Players":"Teleport"):display?"Fullscreen Mode":isKey?controls.KeyNames[key]:options.Names[index];
                string val=help?(key==-97?"D-pad up":"D-pad down"):display?(Screen.fullScreen?"On":"Off"):isKey?(controls.Pad?gamepad[key]:KeyName(controls.Keys[key])):
                    index==Options.Mundane?options.GuardName:(options.Enabled(index)?"On":"Off");
                if(controls.Pad&&key>=0&&key<3) {
                    name=key==0?"Move":key==1?"Aim":"Fire";
                    if(key<2&&options.Values[6]) val=gamepad[1-key];
                }
                bool limited=c.Compact&&index==0||index==Options.Exalt&&!c.HasExalt;
                if(limited) val=index==0?"Classic":"N/A";
                if(key>=0&&editing==key) val="Press key";
                c.Bevel(x,y,124,32,on?0x999999:0x666666,4);
                c.Bevel(x+2,y+2,120,28,0x262626,3);
                c.Label(val,x+62,y+5,20,on?Amber:0xffffff,true,true,110);
                c.Label(name,x+137,y+6,18,on?0xffffff:Silver,true,false,230);
                if(on) tip=help?"Controller shortcuts":display?"Switch between a window and the full display":isKey?(capture?"Press a key, Delete to clear or Escape to cancel":
                    controls.Pad?"LB / RB to change tabs":"Select the binding to change it"):options.Help[index];
                if(on&&controls.Pad&&(key==1||key==7)) tip="Hold LT and nudge the right stick for precise aim. Release LT to cast, B cancels.";
                if(on&&controls.Pad&&key>=12&&key<20) tip="Open the inventory with Y, select a slot, then press X";
                if(on&&controls.Pad&&key==25) tip="Tap B for mana. While aiming with LT, B cancels the cast instead.";
                if(limited) {
                    if(on) tip=index==Options.Exalt?"This build has no matching Exalt sprites.":"This graphics chip uses the lightweight classic renderer.";
                    continue;
                }
                if(pressed) {
                    if(help) return;
                    if(display) { ToggleDisplay(); return; }
                    if(isKey) { if(!controls.Pad) editing=key; }
                    else if(index==Options.Mundane) options.CycleFameGuard();
                    else options.Toggle(index);
                }
            }
            c.Label(tip,400,479,16,Silver,false,true,735);
            if(capture) return;
            if(Link(count,"continue",400,36,520)||Back) { Go(back); return; }
            if(Link(count+1,"reset to defaults",111)) {
                controls.Bind(-1,KeyCode.None);
                controls.Centered=true;options.ZoomSteps=0;
                for(int i=0;i<options.Values.Length;i++) if(options.Values[i]!=(i==8&&!controls.Pad&&!TouchDeck.Mobile)) options.Toggle(i);
            }
            if(Link(count+2,"back to home",690)) { Title();return; }
            if(tutorial&&Link(count+3,"tutorial",400,18,575)) {
                remote.Chat("/tutorial"); Go(Page.Playing);
            }
        }
    }
}
