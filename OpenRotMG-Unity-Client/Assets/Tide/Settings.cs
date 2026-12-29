using UnityEngine;
namespace Tide {
    public sealed partial class Harbour {
        static readonly string[] tabs={"Controls","Hot Keys","Chat","Graphics","Sound","QoL"};
        // Positive entries are rebindable keys. Negative entries refer to the option array.
        static readonly int[][] rows={
            new int[]{0,1,2,3,-9,4,5,6,7,8,9,26,24,33,-1-Options.Context,-1-Options.DoubleGold,-1-Options.RightClick,-1-Options.BagSwap},
#if (UNITY_XBOX360 || UNITY_WEBGL) && !UNITY_EDITOR
            new int[]{12,13,14,15,16,17,18,19,21,22,10,11,25},
#else
            new int[]{12,13,14,15,16,17,18,19,21,22,34,35,10,11,25,23},
#endif
            new int[]{20,-10,28,29,30,31,32,-15,-1-Options.Trades,-1-Options.Guilds,-1-Options.Tips},
            GraphicsRows(),
            new int[]{-12,-8,-11,-1-Options.LegacySounds},
#if UNITY_ANDROID && !UNITY_EDITOR
            new int[]{-4,-5,-17,-18,-19,-20,-21,-22,
#else
            new int[]{-2,-4,-5,-17,-18,-19,-20,-21,-22,-6,-7,
#endif
                -1-Options.Maxed,-1-Options.FameGain,-1-Options.MarkBots,-1-Options.Mundane,-1-Options.Thirsty,-1-Options.TeleportGuard,
                -1-Options.PlayersHP,-1-Options.EnemiesHP,-1-Options.Numbers,-1-Options.DamageColours,-1-Options.Bags,-1-Options.Center}
        };
        static readonly int[] chatRows={-10,-15,-1-Options.Trades,-1-Options.Guilds,-1-Options.Tips};
        // Controls rows reuse keyboard action indices. Submenus keep their
        // fixed buttons, including X to use the selected inventory item.
        static int PadAction(int key) {
            switch(key) {
                case 2:return 15; case 7:return 14; case 4:return 4; case 5:return 5;
                case 6:return 9; case 8:return 2; case 9:return 0; case 10:return 3;
                case 11:return 8; case 25:return 1; case 20:return 6; case 27:return 7;
                case 21:return 11; case 22:return 10; case -97:return 12; case -96:return 13;
                default:return -1;
            }
        }
        string PadValue(int key,int action) {
            PadLayout pad=controls.Layout;
            if(action>=0) return pad.Label(action);
            if(key<2) return (key==0)^options.Values[6]?"Left stick":"Right stick";
            if(key==24) return pad.Label(5)+" + "+pad.Label(9);
            return pad.Label(3)+" + X";
        }
        int padEditing=-1;
        float padDeadline;
        static readonly int[][] padRows={
            new int[]{0,1,2,7,4,5,6,-9,8,9,10,24,11,25,20,27},
            new int[]{12,13,14,15,16,17,18,19,21,22,-97,-96},
            new int[]{-10,-15,-1-Options.Trades,-1-Options.Guilds,-1-Options.Tips}
        };
        static readonly string[][] touchHelp={
            new string[]{"Move","Drag the left stick","Aim and fire","Hold the right stick. Slide to move the cursor.","Click or drag","Tap Fire to click. Hold and slide to drag.","Quick cast","Tap Ability at your current target","Aim a spell","Slide Ability into Fire, then lift to cast","Cancel","Slide back to Ability before lifting","Rotate","Hold the arrows. Reset restores the angle.","Camera","Toggle centering on your character.","Camera zoom","Change the view under Graphics"},
            new string[]{"Wear or use","Double-tap an item","Swap","Drag to another slot","Take loot","Double-tap a bag item","Potions","Tap HP for health or MP for mana","Interact","Tap the action in the lower right","Return to Nexus","Tap Nexus","Teleport","Tap the minimap, select a player, then Teleport"}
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
#if UNITY_ANDROID && !UNITY_EDITOR
            entries.Add(-95);
#endif
            entries.Add(-1);
            entries.Add(-1-Options.CursorStyle);
            if(Options.ExaltAvailable)entries.Add(-1-Options.Exalt);
            entries.AddRange(new int[]{-14,-16,-99,-1-Options.ZoomOut,-1-Options.Opacity,
                -1-Options.Allies,-1-Options.Outlines,-1-Options.Glow,-1-Options.Hits,-1-Options.Effects,-1-Options.Flashing,
#if !UNITY_XBOX360 && !UNITY_WEBGL
                -1-Options.Fps,
#endif
#if UNITY_ANDROID && !UNITY_EDITOR
                -1-Options.BagSwap,
#endif
                -1-Options.ProjectileGlow});
            return entries.ToArray();
        }
        // Remove the final row from both rendering and controller navigation.
        int GraphicsCount() { return rows[3].Length-(options.Enabled(0)&&!c.Compact?0:1); }
        internal static string KeyName(KeyCode key) {
            if(key==KeyCode.None) return "Not Set";
            string name=key.ToString();
            return name.StartsWith("Alpha")?name.Substring(5):name;
        }
        int firstOption,previousTab=-1,returnCell;
        bool scrollingOptions;
        const int ViewRows=8;
        // Within the grid vertical movement preserves the column. The footer is one horizontal row.
        internal static int NextSetting(int at,int count,bool logs,int down,int across) {
            if(at>=count) {
                if(across!=0) {
                    int key=at-count;
                    if(key==0) return count+(across<0?1:logs?3:2);
                    if(logs&&key==3) return count+(across<0?0:2);
                    if(logs&&key==2&&across<0) return count+3;
                    return count;
                }
                if(down>0) return 0;
                if(down<0) return Mathf.Max(0,count-1);
                return at;
            }
            if(down<0) return at<2?count:at-2;
            if(down>0) return Mathf.Min(at+2,count);
            if(across!=0) return Mathf.Min(count-1,(at&~1)+(across>0?1:0));
            return at;
        }
        void ScrollSettings(int count,bool logs,bool capture) {
            int max=Mathf.Max(0,(count+1)/2-ViewRows);
            if(previousTab!=optionsTab||changed==Time.frameCount) {
                previousTab=optionsTab;firstOption=returnCell=0;scrollingOptions=false;
            }
            if(!capture&&Ready) {
                if(controls.Pad) {
                    if(Input.GetKeyDown(KeyCode.JoystickButton3)) {
                        if(selected<count) {returnCell=selected;selected=count;}
                        else selected=Mathf.Min(returnCell,count);
                    } else selected=NextSetting(selected,count,logs,controls.Step,controls.Side);
                } else Move(count+(logs?4:3));
            }
            if(selected<count) firstOption=Mathf.Clamp(firstOption,selected/2-ViewRows+1,selected/2);
            firstOption=Mathf.Clamp(firstOption,0,max);
            if(max==0) {scrollingOptions=false;return;}
            float thumb=348f*ViewRows/(max+ViewRows);
            if(controls.Pad||capture) scrollingOptions=false;
            if(Ready&&!capture&&!controls.Pad) {
                if(controls.Click&&Hover(764,114,36,360)) scrollingOptions=true;
                if(!controls.TouchPointer&&!Input.GetMouseButton(0)&&!controls.Click) scrollingOptions=false;
                float wheel=Input.mouseScrollDelta.y;
                if(scrollingOptions||wheel!=0) {
                    firstOption=Mathf.Clamp(scrollingOptions?Mathf.RoundToInt((controls.Pointer.y/.6f-122-thumb*.5f)*max/(348-thumb)):
                        firstOption+(wheel<0?1:-1),0,max);
                    selected=Mathf.Clamp(selected,firstOption*2,Mathf.Min(count,(firstOption+ViewRows)*2)-1);
                }
            }
            c.RectAt(776,122,12,348,0x222222);
            c.Bevel(773,122+(348-thumb)*firstOption/max,18,thumb,scrollingOptions?Amber:Silver,3);
        }
        int audioDrag=-1;
        void FinishAudioDrag() {
            if(audioDrag<0) return;
            options.SetVolume(audioDrag,options.Volume(audioDrag),true);
            audioDrag=-1;
        }
        void SoundSettings(bool logs,bool changedTab) {
            const int start=275,width=390;
            if(Ready&&audioDrag<0) {
                if(!controls.Pad) Move(logs?8:7);
                else if(Input.GetKeyDown(KeyCode.JoystickButton3)) {
                    if(selected<4) {returnCell=selected;selected=4;}
                    else selected=Mathf.Clamp(returnCell,0,3);
                } else if(selected>=4) selected=controls.Step<0?3:NextSetting(selected,4,logs,controls.Step,controls.Side);
                else if(controls.Step!=0) selected=selected==0&&controls.Step<0?4:selected+controls.Step;
            }
            for(int i=0;i<3;i++) {
                int y=147+72*i,flag=Options.AudioFlags[i];
                bool hover=Hover(68,y-10,664,58);
                if(Ready&&hover&&audioDrag<0&&(oldPointer!=controls.Pointer||controls.Click)) selected=i;
                if(Ready&&controls.Click&&Hover(start-16,y-10,width+32,58)&&audioDrag<0) audioDrag=selected=i;
                if(audioDrag==i) {
                    float f=((controls.Pointer.x-80)/.6f-start)/width;
                    options.SetVolume(i,Mathf.RoundToInt(f*100),false);
                    if(controls.Pad||!controls.TouchPointer&&!Input.GetMouseButton(0)) FinishAudioDrag();
                } else if(Ready&&selected==i&&audioDrag<0) {
                    if(controls.Ok||controls.Click&&Hover(68,y-10,180,58)) options.Toggle(flag);
                    else if(!changedTab&&controls.Side!=0) options.SetVolume(i,options.Volume(i)+5*controls.Side,true);
                }
                int level=options.Volume(i);
                float filled=width*level*.01f;
                bool active=selected==i;
                c.Label(options.Names[flag],68,y+6,21,active?0xffffff:Silver);
                c.Bevel(start-3,y+10,width+6,14,0x222222,4);
                if(level>0) c.RectAt(start,y+13,filled,8,active?Amber:0x92b6d8);
                c.Bevel(start+filled-10,y,20,34,0x222222,4);
                c.Bevel(start+filled-8,y+2,16,30,active?Amber:0xdddddd,3);
                c.Label(level+"%",714,y+6,19,active?Amber:0xffffff,true,true,65);
            }
            bool legacy=options.Enabled(Options.LegacySounds);
            if(audioDrag<0&&Select(3,Hover(68,370,300,41))) options.Toggle(Options.LegacySounds);
            c.Bevel(68,371,108,34,selected==3?0x777777:0x454545,4);
            c.Label(legacy?"On":"Off",122,377,20,selected==3?Amber:0xffffff,true,true);
            c.Label("Legacy Sounds",195,378,20,selected==3?0xffffff:Silver);
            string hint=controls.Pad?"Left / Right   Volume      A   Mute or restore":TouchDeck.Mobile?
                "Drag a slider to adjust volume. Tap its name to mute or restore.":"Drag or use Left / Right to adjust volume. Click a name to mute or restore.";
            c.Label(selected==3?options.Help[Options.LegacySounds]:hint,400,479,16,Silver,false,true,735);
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
            bool capture=editing>=0||padEditing>=0;
            if(Ready&&padEditing>=0) {
                int button=controls.PressedButton;
                if(!controls.Pad||Time.unscaledTime>=padDeadline||Input.GetKeyDown(KeyCode.Escape)) padEditing=-1;
                else if(button>=0) {
                    controls.Layout.Assign(padEditing,button);
                    profile.Save();padEditing=-1;sounds.Play(Sounds.Select);
                }
            } else if(Ready&&capture) {
                if(controls.Cancel||controls.Click) editing=-1;
                else if(Input.anyKeyDown) foreach(KeyCode key in System.Enum.GetValues(typeof(KeyCode))) {
                    if(key==KeyCode.None||(int)key>=(int)KeyCode.Mouse0||key==KeyCode.P||!Input.GetKeyDown(key)) continue;
                    controls.Bind(editing,key==KeyCode.Delete?KeyCode.None:key); editing=-1; break;
                }
            }
            int initialTab=optionsTab;
            if(Ready&&!capture) {
                int step=Input.GetKeyDown(KeyCode.JoystickButton4)?-1:Input.GetKeyDown(KeyCode.JoystickButton5)?1:
                    Input.GetKeyDown(KeyCode.Tab)?1:controls.Pad||optionsTab==4&&selected<4?0:controls.Side;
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
            if(mobile&&optionsTab==2) { entries=chatRows;count=entries.Length; }
            bool logs=false;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            logs=localGame&&world!=null;
#endif
            if(selected>=count+(logs?4:3)) selected=0;
            if(optionsTab==4) SoundSettings(logs,initialTab!=optionsTab);
            else {FinishAudioDrag();ScrollSettings(count,logs,capture);}
            if(controls.Pad) {
                c.Label("LB / RB   Tabs",26,34,17,Silver);
                c.Label(selected<count?"Y   Bottom buttons":"Y   Settings",674,34,17,Amber,true,true);
            }
            string tip="";
            for(int i=firstOption*2;optionsTab!=4&&i<Mathf.Min(count,(firstOption+ViewRows)*2);i++) {
                int x=i%2==0?20:406,y=122+(i/2-firstOption)*44,key=entries[i];
                if(key==-21&&!controls.Pad) key=-1-Options.Angle;
                int index=-key-1;
                bool pressed=!capture&&!scrollingOptions&&Select(i,Hover(x,y,356,38));
                if(key==-95) {
                    c.Bevel(x,y,68,37,0x484848,4);
                    c.Bevel(x+148,y,68,37,0x484848,4);
                    c.Label("-",x+34,y+2,28,0xffffff,true,true);
                    c.Label("+",x+182,y+2,28,0xffffff,true,true);
                    c.Label((options.Scale/30f).ToString("0.0")+"x",x+108,y+5,19,Amber,true,true);
                    c.Label("Camera zoom",x+225,y+6,18,Silver,true,false,130);
                    if(pressed) {
                        if(controls.Pad) options.SetTouchZoom(options.ZoomSteps==4?-2:options.ZoomSteps+1);
                        if(Hover(x,y,68,37)) options.SetTouchZoom(options.ZoomSteps-1);
                        if(Hover(x+148,y,68,37)) options.SetTouchZoom(options.ZoomSteps+1);
                    }
                    if(selected==i) tip="Use minus or plus to zoom. Tap the minimap controls to zoom the map.";
                    continue;
                }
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
                int action=controls.Pad?PadAction(key):-1;
                string val=display?(Screen.fullScreen?"On":"Off"):isKey||help?(controls.Pad?PadValue(key,action):KeyName(controls.Keys[key])):options.Display(index);
                if(controls.Pad&&isKey) {
                    if(key<3) name=key==0?"Move":key==1?"Aim":"Fire";
                    if(key==27) name="Options";
                }
                if(action>=0&&padEditing==action) val="Press...";
                bool limited=c.Compact&&index==0||index==Options.Exalt&&!c.HasExalt;
                if(limited) val=index==0?"Classic":"N/A";
                if(key>=0&&editing==key) val="Press key";
                c.Bevel(x,y,124,32,on?0x999999:0x666666,4);
                c.Bevel(x+2,y+2,120,28,0x262626,3);
                c.Label(val,x+62,y+5,20,on?Amber:0xffffff,true,true,110);
                c.Label(name,x+134,y+6,18,on?0xffffff:Silver,true,false,222);
                if(index==Options.MarkBots) {
                    if(options.Enabled(index)) c.Diamond(x+316,y+8,Canvas2D.RankColor(0));
                    else c.RankStar(0,x+316,y+8);
                }
                if(index==Options.CursorStyle) c.Reticle(new Vector2(80+(x+239)*.6f,(y+16)*.6f),options.Reticle,false);
                if(on) tip=help?"Controller shortcuts":display?"Switch between a window and the full display":isKey?(capture?"Press a key, Delete to clear or Escape to cancel":
                    controls.Pad?"LB / RB to change tabs":"Select the binding to change it"):options.Help[index];
                if(on&&controls.Pad) {
                    if(action>=0) tip="A to rebind. A button already in use swaps assignments. Menus keep their controls.";
                    if(key==0||key==1) tip="Press A to swap the move and aim sticks.";
                    if(key==7) tip="A to rebind. Hold to aim freely, release to cast. Cancel with "+controls.Layout.Label(1)+".";
                    if(key>=12&&key<20) tip="Open inventory with "+controls.Layout.Label(3)+", select a slot, then press X.";
                    if(key==24) tip="Hold Rotate Right and press Reset Camera. Change those bindings to change this shortcut.";
                    if(key==25) tip="A to rebind. During ability aiming this button cancels the cast.";
                    if(padEditing>=0) tip="Press a button, trigger or D-pad direction. Wait "+Mathf.CeilToInt(padDeadline-Time.unscaledTime)+"s to cancel.";
                }
                if(limited) {
                    if(on) tip=index==Options.Exalt?"This build has no matching Exalt sprites.":"This graphics chip uses the lightweight classic renderer.";
                    continue;
                }
                if(pressed) {
                    if(action>=0) {
                        padEditing=action;padDeadline=Time.unscaledTime+7;return;
                    }
                    if(controls.Pad&&(key==0||key==1)) { options.Toggle(6);return; }
                    if(help) return;
                    if(display) { ToggleDisplay(); return; }
                    if(isKey) { if(!controls.Pad) editing=key; }
                    else {
                        options.Toggle(index);
                        if(index==Options.Center) controls.Centered=options.Enabled(index);
                        if(index==Options.Angle) controls.Rotation=options.CameraAngle;
                    }
                }
            }
            c.Label(tip,400,479,16,Silver,false,true,735);
            if(capture) return;
            if(Link(count,"continue",logs?310:400,logs?31:36,logs?525:520)||Back) { Go(back); return; }
            if(Link(count+1,"reset to defaults",logs?101:111,logs?19:22)) {
                controls.Bind(-1,KeyCode.None);
                options.Defaults(controls.Pad);
                controls.Centered=true;controls.Rotation=options.CameraAngle;
            }
            if(Link(count+2,"back to home",690)) { Title();return; }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if(logs&&Link(count+3,"Server logs",504,21)) OpenManager("--logs");
#endif
        }
    }
}
