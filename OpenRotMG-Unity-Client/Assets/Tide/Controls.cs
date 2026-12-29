using UnityEngine;

namespace Tide {
    // Gameplay uses a permutation of physical inputs. Menu navigation remains
    // fixed so every layout can still enter settings and recover the defaults.
    public sealed class PadLayout {
        public const string Default="0123456789ABCDEF";
        static readonly string[] names={"A","B","X","Y","LB","RB","Back","Start","LS click","RS click",
            "D-pad left","D-pad right","D-pad up","D-pad down","LT","RT"};
        public string Code { get; private set; }
        public PadLayout() { Code=Default; }
        public void Load(string code) {
            Code=Default;
            if(code==null||code.Length!=Default.Length) return;
            for(int i=0;i<Default.Length;i++) if(code.IndexOf(Default[i])<0) return;
            Code=code;
        }
        public void Assign(int action,int button) {
            char[] keys=Code.ToCharArray();
            int previous=Code.IndexOf(Default[button]);
            keys[previous]=keys[action]; keys[action]=Default[button];
            Code=new string(keys);
        }
        public int Physical(int action) { return Default.IndexOf(Code[action]); }
        public string Label(int action) { return names[Physical(action)]; }
    }
    public class Controls {
        public readonly string[] KeyNames={"Move Up","Move Left","Move Down","Move Right","Rotate Left","Rotate Right","Reset Camera","Use Ability",
            "Escape to Nexus","Interact","Inventory","Health Potion","Slot 1","Slot 2","Slot 3","Slot 4","Slot 5","Slot 6","Slot 7","Slot 8","Chat",
            "Mini-Map Zoom In","Mini-Map Zoom Out","Toggle Fullscreen Mode","Toggle Centering of Player","Mana Potion",
            "Toggle Autofire","","Chat Command","Tell","Guild Chat","Scroll Chat Up","Scroll Chat Down","Toggle Performance Stats","Camera Zoom In","Camera Zoom Out"};
        static readonly KeyCode[] defaults={KeyCode.W,KeyCode.A,KeyCode.S,KeyCode.D,KeyCode.Q,KeyCode.E,KeyCode.R,KeyCode.Space,
            KeyCode.Insert,KeyCode.Alpha0,KeyCode.None,KeyCode.None,KeyCode.Alpha1,KeyCode.Alpha2,KeyCode.Alpha3,KeyCode.Alpha4,
            KeyCode.Alpha5,KeyCode.Alpha6,KeyCode.Alpha7,KeyCode.Alpha8,KeyCode.Return,KeyCode.Equals,KeyCode.Minus,KeyCode.F11,
            KeyCode.None,KeyCode.None,KeyCode.I,KeyCode.None,KeyCode.Slash,KeyCode.Tab,KeyCode.G,KeyCode.PageUp,KeyCode.PageDown,KeyCode.F3,KeyCode.RightBracket,KeyCode.LeftBracket};
        public readonly KeyCode[] Keys=(KeyCode[])defaults.Clone();
        public readonly PadLayout Layout;
        public Controls() : this(new PadLayout()) {}
        public Controls(PadLayout layout) {
            Layout=layout;
#if !UNITY_XBOX360 || UNITY_EDITOR
            try {
                int version=PlayerPrefs.GetInt("Tide.Key.Version",0);
                for(int i=0;i<Keys.Length;i++) {
                    KeyCode value=(KeyCode)PlayerPrefs.GetInt("Tide.Key."+i,(int)defaults[i]);
                    if(i==27||value==KeyCode.Escape) value=KeyCode.None;
                    if(version==0 &&
                        (i==6&&value==KeyCode.Z||i==8&&value==KeyCode.R||i==9&&value==KeyCode.F||
                        i==10&&value==KeyCode.Tab||i==11&&value==KeyCode.H)) value=defaults[i];
                    if(version<2&&i==25) value=KeyCode.None;
                    if(version<2&&i==33&&value==KeyCode.None) value=KeyCode.F3;
                    if(value!=KeyCode.None&&System.Array.IndexOf(Keys,value,0,i)>=0) value=KeyCode.None;
                    Keys[i]=value;
                }
            } catch(System.Exception) {}
#endif
        }
        public void Bind(int index,KeyCode key,bool persist=true) {
            if(index==27||key==KeyCode.Escape) return;
            if(index<0) System.Array.Copy(defaults,Keys,Keys.Length);
            else {
                if(key!=KeyCode.None) for(int i=0;i<Keys.Length;i++)
                    if(Keys[i]==key) Keys[i]=KeyCode.None;
                Keys[index]=key;
            }
#if !UNITY_XBOX360 || UNITY_EDITOR
            try {
                if(!persist) return;
                PlayerPrefs.SetInt("Tide.Key.Version",2);
                for(int i=0;i<Keys.Length;i++) PlayerPrefs.SetInt("Tide.Key."+i,(int)Keys[i]);
                PlayerPrefs.Save();
            } catch(System.Exception) { Debug.LogWarning("Key binding active for this session only."); }
#endif
        }
        public Vector2 Move, KeyboardMove, Aim=Vector2.right, Pointer;
        public int Step,Side,Zoom;
        public bool Shoot,Cast,Ok,Cancel,Pause,Interact,Bag,Home,Click,Pad;
        bool callingPortal;
        public void ConsumePortalClick() {
            callingPortal=true;
            Shoot=false;
        }
        public float Reach=5;
        // Flash stores the view angle (7pi/4), while the renderer rotates the map.
        public const float DefaultRotation=Mathf.PI*.25f;
        public float Rotation=DefaultRotation,ResetAngle=DefaultRotation;
        public bool RightCast=true;
        public bool OverPanel,Quick,QuickMana,People,MapPeople,AutoFire,Centered=true;
        public int QuickSlot=-1;
        public Vector2 ScreenAim=Vector2.right;
        public static Vector2 Rotate(Vector2 v,float angle) {
            float co=Mathf.Cos(angle),si=Mathf.Sin(angle);
            return new Vector2(v.x*co-v.y*si,v.x*si+v.y*co);
        }
        Vector3 lastMouse;
        float next;
        int old,oldSide;
        bool trigger,hadPad;
        public bool Lost,Precision,TouchAim,TouchPointer;
        bool stickActive,cancelCast;
        Vector2 filtered;
        float peak,peakTime;
        // Normal aim follows direction quickly and holds its range as the stick springs back.
        // With LT held, the same stick nudges the target freely like a mouse.
        public void AimStick(Vector2 input,bool fine,float dt,float pixels,bool wide) {
            float magnitude=input.magnitude;
            float limit=AimLimit(ScreenAim,pixels,wide,CenterY,fine);
            Reach=Mathf.Min(Reach,limit);
            if(fine) {
                stickActive=false;
                if(magnitude<.04f) return;
                Vector2 cursor=ScreenAim*Reach+input*(1.9f+9.5f*magnitude*magnitude)*dt;
                if(cursor.sqrMagnitude>.0001f) ScreenAim=cursor.normalized;
                Reach=Mathf.Min(cursor.magnitude,AimLimit(ScreenAim,pixels,wide,CenterY,true));
                return;
            }
            Reach=limit;
            if(magnitude<.055f) { stickActive=false; return; }
            if(!stickActive) { filtered=input; peak=magnitude;peakTime=0; }
            // Hold the aim on spring return, but allow immediate flicks to new targets.
            bool releasing=magnitude<peak-.12f && peakTime<.09f&&Vector2.Dot(input.normalized,ScreenAim)>.84f;
            if(!releasing) {
                float response=1-Mathf.Exp(-dt*Mathf.Lerp(22,65,Mathf.Clamp01((filtered-input).magnitude*1.8f)));
                filtered=Vector2.Lerp(filtered,input,response);
                if(filtered.sqrMagnitude>.0009f) ScreenAim=filtered.normalized;
                Reach=AimLimit(ScreenAim,pixels,wide,CenterY);
                if(magnitude>=peak||peakTime>=.09f) { peak=magnitude; peakTime=0; }
            }
            peakTime+=dt;
            stickActive=true;
        }
        float poll;
        int heldMask,pressedMask;
        bool inGame;
        public bool ChatButton;
        public int PressedButton {
            get {
                for(int i=0;i<16;i++) if((pressedMask&(1<<i))!=0) return i;
                return -1;
            }
        }
        int ButtonBit(int action) { return 1<<(inGame?Layout.Physical(action):action); }
        bool Down(int action) { return (pressedMask&ButtonBit(action))!=0; }
        bool Held(int action) { return (heldMask&ButtonBit(action))!=0; }
        internal void SampleButtons(int buttons,int x,int y,float lt,float rt,bool playing) {
            if(x!=0) buttons|=1<<(x<0?10:11);
            if(y!=0) buttons|=1<<(y<0?12:13);
            if(lt>((heldMask&(1<<14))!=0?.22f:.43f)) buttons|=1<<14;
            if(rt>((heldMask&(1<<15))!=0?.22f:.43f)) buttons|=1<<15;
            pressedMask=buttons&~heldMask;
            heldMask=buttons;
            inGame=playing;
        }
        static bool Key(KeyCode k) { return k!=KeyCode.None && Input.GetKeyDown(k); }
        public bool Press(int i) { return Key(Keys[i]); }
        public float CenterY { get { return Centered?195:270; } }
        static float Axis(string name) { return Input.GetAxisRaw(name); }
        public static Vector2 Stick(Vector2 raw,float dead) {
            float m=raw.magnitude;
            if(m<=dead) return Vector2.zero;
            return raw*(Mathf.Clamp01((m-dead)/(1-dead))/m);
        }
        // Distance to the inner edge of the visible field along the current aim ray.
        public static float AimLimit(Vector2 direction,float pixels,bool wide,float centerY=195,bool ability=false) {
            float x=(wide?246f:166f)/Mathf.Max(.001f,Mathf.Abs(direction.x));
            float y=(direction.y<0?centerY-14:346-centerY)/Mathf.Max(.001f,Mathf.Abs(direction.y)*Painter.PitchCos);
            float edge=Mathf.Min(x,y)/pixels;
            return ability?edge:Mathf.Min(9,edge);
        }
        static int Dir(float axis) { return axis>.55f?1:axis<-.55f?-1:0; }
        public static Vector2 Confuse(Vector2 v) { return new Vector2(-v.y,-v.x); }
        public static float Turn(float rotation,float input,float elapsed) { return rotation-input*elapsed*3f; }
        public void Read(Camera cam,float pixels,bool twin,bool left,bool playing,bool wide,bool fixedCamera,bool confused) {
            Vector2 l=Stick(new Vector2(Axis("TideLX"),Axis("TideLY")),.19f);
            Vector2 r=Stick(new Vector2(Axis("TideRX"),Axis("TideRY")),.22f);
            float px=Axis("TideDX"), py=Axis("TideDY");
            // Resolve diagonal D-pad input once so it cannot zoom and open Players together.
            if(Mathf.Abs(px)>Mathf.Abs(py)) py=0; else px=0;
            int bits=0;
            for(int j=0;j<10;j++) if(Input.GetKey((KeyCode)((int)KeyCode.JoystickButton0+j))) bits|=1<<j;
            SampleButtons(bits,Dir(px),Dir(py),Axis("TideLT"),Axis("TideRT"),playing);
            Zoom=!playing?0:Down(10)?-1:Down(11)?1:0;
            if(playing && (Key(Keys[21])||Key(KeyCode.KeypadPlus))) Zoom=1;
            if(playing && (Key(Keys[22])||Key(KeyCode.KeypadMinus))) Zoom=-1;
            People=playing&&Down(12);
            MapPeople=playing&&Down(13);
            ChatButton=playing&&Down(6);
            bool dpad=Dir(px)!=0||Dir(py)!=0;
            int dir=dpad?Dir(py):Mathf.Abs(l.y)>=Mathf.Abs(l.x)?Dir(l.y):0;
            int horiz=dpad?Dir(px):dir==0?Dir(l.x):0;
            Step=Side=0;
            if(dir!=old||horiz!=oldSide||Time.unscaledTime>=next) {
                Step=dir; Side=horiz;
                next=Time.unscaledTime+((dir!=old||horiz!=oldSide)?.34f:.13f);
                old=dir; oldSide=horiz;
            }
            if(Key(KeyCode.UpArrow)||Key(KeyCode.W)) Step=-1;
            if(Key(KeyCode.DownArrow)||Key(KeyCode.S)) Step=1;
            if(Key(KeyCode.LeftArrow)||Key(KeyCode.A)) Side=-1;
            if(Key(KeyCode.RightArrow)||Key(KeyCode.D)) Side=1;
            bool rt=Held(15),lt=Held(14);
            Click=Input.GetMouseButtonDown(0);
            if(Click||!Input.GetMouseButton(0)) callingPortal=false;
            Vector3 pos=Input.mousePosition;
            if((pos-lastMouse).sqrMagnitude>.1f||Click||Input.GetMouseButtonDown(1)) Pad=false;
            lastMouse=pos;
            Vector3 view=cam.ScreenToWorldPoint(pos);
            Pointer=new Vector2(view.x,360-view.y);
            OverPanel=playing && (Pointer.x>=(wide?520:440)||Pointer.x<(wide?0:80)||Pointer.y<0||Pointer.y>=360);
            if(r.sqrMagnitude>0||l.sqrMagnitude>0||heldMask!=0) Pad=true;
            if(Input.inputString.Length>0 || Key(KeyCode.Escape)||Key(KeyCode.UpArrow)||Key(KeyCode.DownArrow)) Pad=false;
#if UNITY_XBOX360 && !UNITY_EDITOR
            Pad=true;
#endif
            Vector2 keys=new Vector2((Input.GetKey(Keys[3])?1:0)-(Input.GetKey(Keys[1])?1:0),
                (Input.GetKey(Keys[2])?1:0)-(Input.GetKey(Keys[0])?1:0));
            KeyboardMove=keys.normalized;
            Move=keys.sqrMagnitude>0?KeyboardMove:left?r:l;
            if(confused) {
                Move=Confuse(Move);
                KeyboardMove=Confuse(KeyboardMove);
            }
            if(playing) {
                bool centerChord=Held(5)&&Down(9);
                if(Press(24)||centerChord) Centered=!Centered;
                if(Press(26)) AutoFire=!AutoFire;
                float turn=(Input.GetKey(Keys[5])||Held(5)?1:0)
                    -(Input.GetKey(Keys[4])||Held(4)?1:0);
                Rotation=fixedCamera?ResetAngle:Turn(Rotation,confused?-turn:turn,Time.unscaledDeltaTime);
                if(Key(Keys[6])||Down(9)&&!centerChord) Rotation=ResetAngle;
                Move=Rotate(Move,-Rotation);
            }
            KeyboardMove=Rotate(KeyboardMove,-Rotation);
            Vector2 stick=left?l:r;
            if(!playing || !Pad) { Precision=stickActive=false; cancelCast=true; }
            if(Pad&&playing) {
                if(lt&&!trigger) { Precision=true;cancelCast=false; }
                if((lt||trigger)&&Down(1)) { Precision=false;cancelCast=true; }
                if(!trigger||lt) AimStick(stick,Precision,Mathf.Min(.05f,Time.unscaledDeltaTime),pixels,wide);
            } else if(!Pad&&!TouchDeck.Mobile) {
                Vector2 offset=Pointer-new Vector2(260,CenterY);
                offset.y/=Painter.PitchCos;
                if(offset.sqrMagnitude>1 && !OverPanel) ScreenAim=offset.normalized;
                if(!OverPanel) Reach=Mathf.Clamp(offset.magnitude/pixels,.05f,16);
            }
            Aim=Rotate(ScreenAim,-Rotation);
            Shoot=rt||(!OverPanel&&!callingPortal&&Input.GetMouseButton(0))||(twin&&!lt&&!trigger&&stick.sqrMagnitude>.25f);
            Cast=(playing&&Pad&&!lt&&trigger&&Precision&&!cancelCast)||Key(Keys[7])||(RightCast&&!OverPanel && Input.GetMouseButtonDown(1));
            if(!lt) Precision=false;
            bool wasAiming=trigger;
            trigger=lt;
            Ok=Down(0)||Key(KeyCode.Return)||Key(KeyCode.KeypadEnter);
            Cancel=Down(1)||Key(KeyCode.Escape);
            Pause=Down(7)||Key(KeyCode.Escape);
            Interact=Down(0)||Key(Keys[9]);
            Quick=Down(8)||Key(Keys[11]);
            QuickMana=Key(Keys[25])||playing&&Down(1)&&!lt&&!wasAiming;
            QuickSlot=-1;
            for(int k=0;k<8;k++) if(Key(Keys[12+k])) QuickSlot=k+4;
            Bag=Down(3)||Key(Keys[10]);
            Home=(playing&&Down(2))||Key(Keys[8]);
            Lost=false;
            if(Time.unscaledTime>poll) {
                poll=Time.unscaledTime+1;
                bool connected=false;
                foreach(string n in Input.GetJoystickNames()) if(!string.IsNullOrEmpty(n)) connected=true;
                Lost=hadPad&&!connected&&Pad; hadPad=connected;
#if !UNITY_XBOX360 || UNITY_EDITOR
                if(!connected) Pad=false;
#endif
            }
        }
    }

    public sealed class Options {
        public readonly string[] Names={"Enhanced Graphics","Wide View","","My Health Bar","Large Reticle","Stick Fires","Swap Sticks","Sound Effects","Allow Camera Rotation","Show Chat","Weapon Sounds","Music","","Draw Shadows","Text Bubbles","Show Quest Portraits",
            "Item Tiers","Mana Bar","Bag Previews","Damage Flash","Aim Guide","Potion Counts","","","","Legacy UI","Projectile Glow","Maxed Stats","Classic Chat","Legacy Rankings","Legacy Sounds","Legacy Menus","Exalt Sprites","Mundane Guard","Thirsty Guard","Show fame gain","Mark Bots",
            "Teleport Guard","Default Camera Angle","Ally Projectiles","Outlines","Glow","Hit Particles","Effects","Flashing",
            "Damage Colours","Player Health Bars","Enemy Health Bars","Bar Numbers","Center On Player","Show Tips","Show Trade Request Panel",
            "Show Guild Invite Panel","Contextual Click","Double Click for Gold","Right-Click Ability","Bag Swap",
            "Zoom Out","Other Players","Frame Rate","Minimap Bags","Cursor"};
        public readonly string[] Help={
            "Lighting, reflections, shadows and color grading",
            "See more of the surrounding terrain",
            "",
            "Show a health bar below your character",
            "Make the aiming marker easier to see",
            "Fire while pushing the aim stick",
            "Aim with the left stick and move with the right",
            "Play sound effects during the game",
            "Use Q and E or the bumpers to rotate the camera",
            "Show messages on the playfield",
            "Play a sound when firing a weapon","Play the original theme","",
            "Draw shadows beneath objects and characters","Show speech above characters","Show the quest target at the edge of the screen",
            "Mark equipment icons with their tier or UT", "Show mana beneath your character",
            "Preview known contents of all visible loot bags","Flash red briefly when you take damage",
            "Show a line from your character towards the controller reticle","Show available HP and MP doses, including elixirs",
            "","","","Pixel lettering, vintage portraits, compact bars and inventory panel",
            "Light around shots and on the ground. Physical attacks give off a faint glow.",
            "Gold marks maxed stats. Hover to see base stats, class caps and potions needed for all eight.",
            "Show yellow system messages and old-style chat names without changing the HUD.",
            "Use 2011 badges based on each character's current fame. Shop rules stay the same.",
            "Play the original effects where available. Keep newer sounds and music unchanged.",
            "Use early menus and death screen. Hold Shift and click for individual screen options.",
            "Use Exalt artwork where available. Unmatched sprites keep their original art.",
            "Block abilities to keep the Mundane fame bonus.","Block inventory potions to keep the Thirsty fame bonus.",
            "Show fame and gold gains above your character, like XP.",
            "Show a diamond in the usual rank color for bots confirmed by the server.",
            "Block player teleports to keep Boots on the Ground.",
            "Set the camera angle for new games and camera resets.",
            "Show shots from other players.",
            "Draw a black border around world sprites.",
            "Show soft halos around world sprites.",
            "Show pixel bursts from hits and deaths.",
            "Show ability and healing particles. Area warnings always stay visible.",
            "Flash enemies and expiring portals. Enhanced Graphics also tints enemies on impact.",
            "Enemy damage numbers change from green to red as health falls.",
            "Show health bars under other players.","Show enemy health bars.",
            "Always show XP or fame, HP and MP values in the sidebar.",
            "Keep your character in the center of the playfield.",
            "Show a gameplay tip when entering a world.",
            "Show incoming trade requests on the sidebar as well as in chat.",
            "Show guild invitations on the sidebar as well as in chat.",
            "Double-click items to use, equip or move them.",
            "Double-click your gold or fame to open the gold page.",
            "Right-click the playfield to use your ability.",
            "Swap compatible gear from a bag when your inventory is full.",
            "Increase the visible area around your character.",
            "Set the opacity of other players and their names.",
            "Choose a frame rate limit. Device and display limits still apply.",
            "Choose the lowest bag rarity shown on the minimap.",
            "Choose an aiming cursor for mouse, controller and touch."
        };
        // Keep the retired graphics bits reserved for existing profiles.
        public const int Legacy=25,ProjectileGlow=26,Maxed=27,ClassicChat=28,FameRanks=29,LegacySounds=30,LegacyMenus=31,Exalt=32,
            Mundane=33,Thirsty=34,FameGain=35,MarkBots=36,
            TeleportGuard=37,Angle=38,Allies=39,Outlines=40,Glow=41,Hits=42,Effects=43,Flashing=44,
            DamageColours=45,PlayersHP=46,EnemiesHP=47,Numbers=48,Center=49,Tips=50,Trades=51,Guilds=52,
            Context=53,DoubleGold=54,RightClick=55,BagSwap=56,ZoomOut=57,Opacity=58,Fps=59,Bags=60,CursorStyle=61,Count=62;
        static readonly int[] opacity={100,75,50,25,10,0}, rates={60,120,144,240};
        static readonly string[] bagNames={"Brown+","Purple+","Blue+","Cyan+","White","Off"};
        static readonly string[] cursorNames={"Flash","Cross","Diamond","Dot","Open Ring"};
        static readonly int[] sizes={5,6,4,6,cursorNames.Length};
        public bool MouseCursor;
        // The original 3-bit field remains the controller/touch selection.
        // Higher bits store a separate desktop cursor. Zero means no mouse override.
        public int Reticle {
            get {
                int saved=Choice(CursorStyle);
                if(!MouseCursor) return saved;
                int mouse=(profile.Choices>>15)&7;
                return mouse>0&&mouse<=cursorNames.Length?mouse-1:(saved==0?1:saved);
            }
        }
        int Choice(int i) { return ((profile.Choices>>(3*(i-ZoomOut)))&7)%sizes[i-ZoomOut]; }
        public int OtherAlpha { get { return opacity[Choice(Opacity)]*255/100; } }
        public int FrameRate { get { return rates[Choice(Fps)]; } }
        public int BagLevel { get { return Choice(Bags); } }
        public float CameraAngle { get { return Values[Angle]?0:Controls.DefaultRotation; } }
        public string Display(int i) {
            switch(i) {
                case Angle:return Values[i]?"0 deg":"45 deg";
                case ZoomOut:return (100+50*Choice(i))+"%";
                case Opacity:return opacity[Choice(i)]+"%";
                case Fps:return FrameRate.ToString();
                case Bags:return bagNames[BagLevel];
                case CursorStyle:return cursorNames[Reticle];
                default:return Enabled(i)?"On":"Off";
            }
        }
        public void Defaults(bool pad) {
            System.Array.Clear(Values,0,Count);
            profile.ResetLevels();
            Values[8]=!pad&&!TouchDeck.Mobile;
            profile.MenuParts=15;profile.Choices=0;profile.Buttons.Load(PadLayout.Default);
            SetTouchZoom(0);SaveOptions();
        }
        // Keep bit 32 reserved so v0.6.3 profiles still load on every platform.
        public static readonly bool ExaltAvailable=false;
        public bool EarlyMenus { get { return Values[Legacy]&&Values[LegacyMenus]; } }
        public const int HomeMenu=1,SelectMenu=2,CreateMenu=4,DeathMenu=8;
        public bool Early(int part) { return EarlyMenus&&(profile.MenuParts&part)!=0; }
        public bool Mixed { get { return EarlyMenus&&profile.MenuParts!=15; } }
        public void ChangeMenu(int part) {
            int mask=(Values[LegacyMenus]?profile.MenuParts:0)^part;
            Values[LegacyMenus]=mask!=0;
            profile.MenuParts=mask==0?15:mask;
            SaveOptions();
        }
        // Default-on options store the opt-out bit, including on pre-existing profiles.
        public bool Enabled(int i) { return Values[i]^(i>=7&&i<=15||i==19||i==20||i==ProjectileGlow||i>=Allies&&i<=Flashing||i==Center||i>=Trades&&i<=Context||i==RightClick||i==BagSwap); }
        public readonly bool[] Values=new bool[Count];
        public int ZoomSteps;
        public float Scale { get { return Mathf.Clamp((Values[1]?20:30)+5*ZoomSteps,20,50)/(1+.5f*Choice(ZoomOut)); } }
        public void ZoomCamera(int delta) {
            ZoomSteps=Mathf.Clamp(ZoomSteps+delta,Values[1]?0:-2,Values[1]?6:4);
        }
        readonly Profile profile;
        public static readonly int[] AudioFlags={11,7,10};
        public int Volume(int channel) { return Values[AudioFlags[channel]]?0:profile.Levels[channel]; }
        public void SetVolume(int channel,int percent,bool save) {
            percent=Mathf.Clamp(percent,0,100);
            Values[AudioFlags[channel]]=percent==0;
            if(percent>0) profile.Levels[channel]=percent;
            if(save) SaveOptions();
        }
        public Options(Profile p) { profile=p; Reload(); }
        public void Reload() {
            if(!ExaltAvailable) profile.Flags&=~(1L<<Exalt);
            for(int i=0;i<Values.Length;i++) Values[i]=i!=2&&i!=12&&(i<22||i>=Legacy)&&(profile.Flags&(1L<<i))!=0;
            ZoomSteps=0;
#if UNITY_ANDROID && !UNITY_EDITOR
            ZoomSteps=Mathf.Clamp(PlayerPrefs.GetInt("Tide.TouchZoom",0),-2,4);
#endif
        }
        public void SetTouchZoom(int steps) {
            ZoomSteps=Mathf.Clamp(steps,-2,4);
#if UNITY_ANDROID && !UNITY_EDITOR
            PlayerPrefs.SetInt("Tide.TouchZoom",ZoomSteps);PlayerPrefs.Save();
#endif
        }
        public void Toggle(int i) {
            if(i==CursorStyle) {
                int next=(Reticle+1)%cursorNames.Length;
                if(MouseCursor) profile.Choices=(profile.Choices&32767)|((next+1)<<15);
                else {
                    if((profile.Choices>>15)==0) {
                        int old=Choice(CursorStyle);
                        profile.Choices|=((old==0?1:old)+1)<<15;
                    }
                    profile.Choices=(profile.Choices&~(7<<12))|(next<<12);
                }
                SaveOptions();return;
            }
            if(i>=ZoomOut) {
                int bit=3*(i-ZoomOut);
                profile.Choices=(profile.Choices&~(7<<bit))|(((Choice(i)+1)%sizes[i-ZoomOut])<<bit);
                if(i==ZoomOut) SetTouchZoom(0);
                SaveOptions();return;
            }
            if(i==Exalt&&!ExaltAvailable)return;
            if(i==LegacyMenus) profile.MenuParts=15;
            Values[i]=!Values[i];
            if(i==1) ZoomSteps=0;
            SaveOptions();
        }
        void SaveOptions() {
            profile.Flags=0;
            for(int j=0;j<Values.Length;j++) if(Values[j]) profile.Flags|=1L<<j;
            profile.Save();
        }
    }
}
