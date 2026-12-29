using UnityEngine;
namespace Tide {
    // Each finger keeps the control it started on, even when crossing onto the map.
    public sealed class TouchDeck {
        public static bool Mobile {
            get {
#if UNITY_ANDROID && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }
        const int Walk=0,Fire=1,Spell=2,TurnLeft=3,TurnRight=4,Point=5;
        readonly int[] owner={-1,-1,-1,-1,-1,-1};
        readonly Vector2[] values=new Vector2[6];
        Vector2 left,right,cursor=new Vector2(260,195);
        float radius,travel,offset,deckHeight;
        bool portrait,pointFrame,steering,selecting,mapGesture;
        internal bool DraggableItem,WorldLink;
        float fireTime;
        Vector2 fireStart,lastFire;
        float dragThreshold=8;
        int cursorStyle;
        public Vector2 Cursor { get { return cursor; } }
        public bool Portrait { get { return portrait; } }
        public bool Selecting { set { selecting=value; } }
        // The game always has a 480 x 360 touch viewport. Only the controls move on rotation.
        readonly Rect[] keys=new Rect[11];
        const int HomeKey=0,Ability=1,LeftKey=2,RightKey=3,ChatKey=4,Health=5,OptionsKey=6,Reset=7,Map=8,Mana=9,CameraKey=10;
        readonly string[] names={"NEXUS","ABILITY","<",">","CHAT","HP","OPTIONS","RESET","MAP","MP","CAMERA"};
        static readonly string[] totals={"0","1","2","3","4","5","6","7","8"};
        Vector2 spellStart,spellTarget;
        bool release,dragged,reset,overStick,cancel;
        float hpPressed,mpPressed;
        public bool Aborted,Chat;
        public bool AimingAbility { get { return owner[Spell]>=0&&!cancel&&!selecting; } }
        public TouchDeck() { Layout(false,360); }
        public void Layout(bool vertical,float height) {
            if(vertical!=portrait) Clear();
            portrait=vertical;
            if(!vertical) {
                deckHeight=360;offset=0;radius=32;travel=28;
                left=new Vector2(43,239);right=new Vector2(597,239);
                keys[CameraKey]=new Rect(565,148,70,37);
                keys[HomeKey]=new Rect(7,296,66,49);keys[Ability]=new Rect(567,296,66,49);
                keys[LeftKey]=new Rect(565,102,33,41);keys[RightKey]=new Rect(602,102,33,41);
                keys[ChatKey]=new Rect(7,12,66,37);keys[Map]=new Rect(7,56,66,39);
                keys[Health]=new Rect(565,55,33,41);keys[Mana]=new Rect(602,55,33,41);
                keys[OptionsKey]=new Rect(567,12,66,37);keys[Reset]=new Rect(7,102,66,41);
            } else {
                deckHeight=Mathf.Clamp(height-380,235,336);
                offset=360+Mathf.Min(26,(height-deckHeight-360)*.3f);
                float bottom=deckHeight-59,mid=79+(bottom-79)*.5f;
                left=new Vector2(169,mid);right=new Vector2(471,mid);
                radius=Mathf.Min(62,(bottom-79)*.5f-4);travel=radius*.82f;
                keys[HomeKey]=new Rect(96,bottom,101,48);keys[Ability]=new Rect(443,bottom,101,48);
                keys[ChatKey]=new Rect(96,10,80,45);keys[Map]=new Rect(183,10,72,45);
                keys[OptionsKey]=new Rect(263,10,114,45);
                keys[Health]=new Rect(385,10,76,45);keys[Mana]=new Rect(468,10,76,45);
                keys[Reset]=new Rect(205,bottom,83,48);
                keys[CameraKey]=new Rect(280,mid-22,80,44);
                keys[LeftKey]=new Rect(319,bottom,55,48);keys[RightKey]=new Rect(381,bottom,55,48);
            }
        }
#if UNITY_STANDALONE_WIN
        public Vector2 StickPoint(bool fire,Vector2 direction) {
            return (fire?right:left)+new Vector2(0,offset)+direction*travel;
        }
#endif
        public void Clear() {
            for(int j=0;j<owner.Length;j++) {owner[j]=-1;values[j]=Vector2.zero;}
            release=dragged=cancel=overStick=steering=pointFrame=selecting=mapGesture=false;
        }
        public void Begin(Controls pad) {
            Aborted=Chat=reset=release=pointFrame=false;
            pad.TouchPointer=owner[Point]>=0||owner[Fire]>=0;
            pad.TouchAim=false;
            pad.Click=false;
        }
        public void Finger(int id,Vector2 pos,TouchPhase phase,bool playing,Controls pad,Options options) {
            FingerAt(id,pos,phase,playing,pad,Time.realtimeSinceStartup);
        }
        // OpenRotMG mobile.js treats the right pad as a held mouse button.
        // Positions have already gone through the game camera, so their delta
        // is in the same units as the cursor even below the portrait stage.
        internal void FingerAt(int id,Vector2 pos,TouchPhase phase,bool playing,Controls pad,float now) {
            int slot=System.Array.IndexOf(owner,id);
            Vector2 local=pos-new Vector2(0,offset);
            if(phase==TouchPhase.Began) {
                pad.Pad=false;
                if(playing && (portrait?pos.y>=360:pos.x<80||pos.x>=560)) {
                    float reach=radius+11;
                    if((local-left).sqrMagnitude<reach*reach) slot=Walk;
                    else if((local-right).sqrMagnitude<reach*reach) slot=Fire;
                    else for(int k=0;k<keys.Length;k++) if(keys[k].Contains(local)) {
                        if(selecting) return;
                        switch(k) {
                            case HomeKey: pad.Home=true;break;
                            case Ability: slot=Spell;break;
                            case LeftKey: slot=TurnLeft;break;
                            case RightKey: slot=TurnRight;break;
                            case ChatKey: Chat=true;break;
                            case Health: pad.Quick=true;hpPressed=Time.unscaledTime+.14f;break;
                            case OptionsKey: pad.Pause=true;break;
                            case CameraKey: pad.Centered=!pad.Centered;break;
                            case Reset: reset=true;break;
                            case Map: pad.MapPeople=true;break;
                            case Mana: pad.QuickMana=true;mpPressed=Time.unscaledTime+.14f;break;
                        }
                        break;
                    }
                } else slot=Point;
                if(slot<0||owner[slot]>=0) return;
                if(slot==Point&&owner[Fire]>=0||slot==Fire&&owner[Point]>=0) return;
                owner[slot]=id;
                if(slot==Point) pad.Click=true;
                if(slot==Fire) {
                    fireTime=now;fireStart=lastFire=local;steering=false;
                    // A new thumb should be able to steer away from any HUD action.
                    // Only actual item slots need a mouse-down to begin dragging.
                    mapGesture=selecting||WorldLink||cursor.x>=440&&!DraggableItem;
                    pad.Click=!mapGesture;pad.Pointer=cursor;
                }
                if(slot==Spell) {spellStart=local;cancel=dragged=overStick=false;values[Spell]=Vector2.zero;}
            }
            if(slot<0) return;
            bool end=phase==TouchPhase.Ended||phase==TouchPhase.Canceled;
            if(slot==Point) {
                pointFrame=true;
                pad.Pointer=pos;pad.TouchPointer=!end;
                if(playing&&!end) cursor=ClampCursor(pos);
                if(phase==TouchPhase.Canceled) {Aborted=true;pad.Click=false;}
            } else if(slot==Walk||slot==Fire) {
                Vector2 d=(local-(slot==Walk?left:right))/travel;
                values[slot]=end?Vector2.zero:Controls.Stick(d,.105f);
                if(slot==Fire) {
                    pad.TouchPointer=!end;
                    if(phase==TouchPhase.Canceled) { Aborted=true;pad.Click=false; }
                    if(phase==TouchPhase.Moved||mapGesture&&phase==TouchPhase.Ended) {
                        if((mapGesture||now-fireTime>=.15f)&&(steering||(local-fireStart).sqrMagnitude>dragThreshold*dragThreshold)) {
                            steering=true;
                            cursor=ClampCursor(cursor+(local-lastFire)*1.5f);
                        }
                        // Include motion accumulated inside the tap threshold for HUD swipes.
                        if(!mapGesture||steering) lastFire=local;
                    }
                    if(end&&mapGesture) {
                        pad.Click=phase==TouchPhase.Ended&&!steering;
                        mapGesture=false;
                    }
                    pad.Pointer=cursor;
                }
            } else if(slot==Spell) {
                if((local-right).sqrMagnitude<=radius*radius) overStick=true;
                cancel=overStick&&keys[Ability].Contains(local);
                Vector2 v=overStick?(local-right)/travel:(local-spellStart)/travel;
                if(!cancel&&(overStick||v.sqrMagnitude>.0361f)) {
                    values[Spell]=Vector2.ClampMagnitude(v,1);dragged=true;
                }
                if(end) release=phase==TouchPhase.Ended&&!cancel;
            }
            if(end) owner[slot]=-1;
        }
        static Vector2 ClampCursor(Vector2 v) {
            return new Vector2(Mathf.Clamp(v.x,80,559.4f),Mathf.Clamp(v.y,0,359.4f));
        }
        public void SetPixelScale(float stagePerPixel,float dpi) {
            // Eight CSS pixels on the site correspond to eight density-independent pixels.
            dragThreshold=8*stagePerPixel*(dpi>0?dpi/160f:1);
        }
        public void Apply(Controls pad,Options opt,bool playing,bool confused,float dt) {
            if(!playing||pad.Pad) return;
            pad.TouchAim=true;centered=pad.Centered;large=opt.Values[4];cursorStyle=opt.Reticle;
            float turn=(owner[TurnRight]>=0?1:0)-(owner[TurnLeft]>=0?1:0);
            pad.Rotation=reset||opt.Values[8]?opt.CameraAngle:Controls.Turn(pad.Rotation,confused?-turn:turn,dt);
            pad.Move=Controls.Rotate(confused?Controls.Confuse(values[Walk]):values[Walk],-pad.Rotation);
            pad.Precision=owner[Spell]>=0;
            Vector2 center=new Vector2(260,pad.CenterY);
            if((pad.Precision||release)&&dragged&&!cancel) {
                Vector2 v=values[Spell];
                cursor=center+v*(Controls.AimLimit(v.normalized,opt.Scale,false,pad.CenterY,true)*opt.Scale);
            }
            cursor=ClampCursor(cursor);
            if(!pointFrame&&owner[Point]<0) pad.Pointer=cursor;
            pad.OverPanel=pad.Pointer.x>=440||selecting;
            if(cursor.x<440&&!selecting) {
                Vector2 target=cursor-center;
                target.y/=Painter.PitchCos;
                if(target.sqrMagnitude>.001f) pad.ScreenAim=target.normalized;
                pad.Reach=Mathf.Min(16,target.magnitude/opt.Scale);
            }
            // A thumb can leave the UI pointer on the sidebar. Show the actual
            // spell target while held without moving that pointer or changing range.
            if(AimingAbility) spellTarget=center+new Vector2(pad.ScreenAim.x,pad.ScreenAim.y*Painter.PitchCos)*pad.Reach*opt.Scale;
            pad.Aim=Controls.Rotate(pad.ScreenAim,-pad.Rotation);
            pad.Shoot=owner[Fire]>=0&&!pad.Precision&&cursor.x<440&&!selecting&&(!mapGesture||steering);
            pad.Cast=release&&!selecting;
        }
        void Ring(Canvas2D c,Vector2 center,float r,int color,int alpha) {
            Vector2 a=center+Vector2.right*r;
            for(int n=1;n<=32;n++) {
                Vector2 b=center+Controls.Rotate(Vector2.right,Mathf.PI*n/16)*r;
                c.Stroke(a,b,1.1f,color,alpha);a=b;
            }
        }
        void Joystick(Canvas2D c,Vector2 center,int color,int slot) {
            float r=radius;
            c.Soft(center.x,center.y,2.28f*r,2.28f*r,74,color);
            Ring(c,center,r,color,146);
            Vector2 p=center+values[slot]*(r*.60f);
            c.Soft(p.x,p.y,r,r,215,color);
            Ring(c,p,r*.34f,color,229);
            c.BoxAt(p.x-1.6f,p.y-1.6f,3.2f,3.2f,0xffffff);
        }
        public void Draw(Canvas2D c,Net.Types types,Net.Actor hero,bool online) {
            c.TouchRails=true;
            int from=c.QuadCount;
            if(portrait) {
                c.BoxAt(80,0,480,deckHeight,0x0d1119);
                c.BoxAt(80,0,480,1,0x424a57);
            } else for(int j=0;j<2;j++) {
                float x=j==0?0:560;
                c.BoxAt(x,0,80,360,0x0d1119);
                c.BoxAt(x+(j==0?79:0),0,1,360,0x424a57);
            }
            for(int j=0;j<keys.Length;j++) {
                if(!online&&(j==ChatKey||j==Map)) continue;
                Rect r=keys[j];
                bool abort=j==Ability&&owner[Spell]>=0&&cancel;
                int color=j==Health||abort?0xff9591:j==Mana?0x8ebdff:j==HomeKey?0xffb99c:j==Ability?0x72efe2:0xdce3ed;
                bool pressed=j==CameraKey&&centered||j==Ability&&owner[Spell]>=0||j==LeftKey&&owner[TurnLeft]>=0||j==RightKey&&owner[TurnRight]>=0||
                    j==Health&&hpPressed>Time.unscaledTime||j==Mana&&mpPressed>Time.unscaledTime;
                if(selecting) color=0x606b78;
                c.BoxAt(r.x,r.y,r.width,r.height,pressed?color:j<2?color:0x3a4251,pressed?218:151);
                c.BoxAt(r.x+1,r.y+1,r.width-2,r.height-2,j==HomeKey?0x452b2b:j==Ability?0x183637:0x171e29,pressed?100:235);
                if(j==Health||j==Mana) {
                    int n=types.Potions(hero,j==Mana).Doses;
                    float x=(r.center.x-c.Origin)/.6f;
                    c.Label(names[j],x,(r.y+4)/.6f,22,color,true,true,48,false);
                    c.Label(n<totals.Length?totals[n]:n.ToString(),x,(r.y+21)/.6f,20,n>0?0xffffff:0x8494aa,true,true,48,false);
                    continue;
                }
                int font=j==LeftKey||j==RightKey?28:j<2?22:19;
                c.Label(abort?"CANCEL":names[j],(r.center.x-c.Origin)/.6f,r.center.y/.6f-font*.5f,font,color,true,true,(r.width-4)/.6f,false);
            }
            c.Label("MOVE",(left.x-c.Origin)/.6f,(left.y-radius-20)/.6f,17,0xf1bd69,true,true,110,false);
            c.Label("FIRE",(right.x-c.Origin)/.6f,(right.y-radius-20)/.6f,17,0x72efe2,true,true,110,false);
            Joystick(c,left,0xf1bd69,Walk);
            if(owner[Spell]>=0&&overStick) Joystick(c,right,0xffdc71,Spell);
            else Joystick(c,right,0x72efe2,Fire);
            if(portrait) c.PositionDeck(from,offset);
            // Last pass, even above the minimap, loot previews, tooltips and teleport menu.
            float oldDepth=c.Depth;c.Depth=-2;
            c.Reticle(AimingAbility?spellTarget:cursor,cursorStyle,large,AimingAbility);
            c.Depth=oldDepth;
        }
        bool large,centered;
    }
    public sealed partial class Canvas2D {
        public void PositionDeck(int first,float dy) {
            // Separate virtual panel below the stage. Its UVs and hit regions stay in deck coordinates.
            for(int j=first*4;j<count;j++) {vertices[j].y-=dy;vertices[j].z=-4;}
        }
    }

    public sealed partial class Harbour {
        readonly TouchDeck touch=new TouchDeck();
        bool TouchPlay { get { return page==Page.Playing||page==Page.MapPlayers||page==Page.Player||page==Page.Players; } }
        void TouchTargetsAtCursor() {
            Vector2 p=touch.Cursor;
            touch.WorldLink=page==Page.Playing&&remote!=null&&
                ((!options.Values[9]&&painter.ChatTarget(remote,p)!=null)||
                 (options.Enabled(Options.DoubleGold)&&painter.CurrencyBounds.Contains(p)));
            touch.DraggableItem=false;
            if(page!=Page.Playing||p.x<440||world==null||world.Me==null) return;
            int slot=Painter.PointSlot(p,false,c.Legacy);
            if(slot>=0) { touch.DraggableItem=world.Me.Stat[8+slot]>=0;return; }
            if(p.y<302) return;
            var bag=world.Near(false);
            if(bag==null) return;
            int loot=Painter.LootIndex((p.x-440)/.6f,p.y/.6f,world.Near(true)!=null);
            touch.DraggableItem=loot>=0&&bag.Stat[8+loot]>=0;
        }
        bool OnTouch { get { return TouchDeck.Mobile&&!controls.Pad||previewDeck; } }
        bool lastVertical;
        void FitStage(float aspect) {
            bool deck=OnTouch&&TouchPlay;
            bool vertical=deck&&aspect<1;
            if(lastVertical!=vertical) {touch.Clear();drag=-1;dragOwner=tapOwner=null;lastVertical=vertical;}
            float height=vertical?Mathf.Max(620,480/aspect):Mathf.Max(360,(deck?690:world!=null&&page!=Page.Finish&&options.Values[1]?640:480)/aspect);
            if(deck) touch.Layout(vertical,height);
            float pad=vertical?(height-360-Mathf.Clamp(height-380,235,336))*.5f:0;
            cam.orthographicSize=height*.5f;
            cam.transform.position=new Vector3(320,vertical?360+pad-height*.5f:180,-10);
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        TouchScreenKeyboard input;
        void TextInput(string text) {
            bool secret=page==Page.Login&&field!=0;
            input=TouchScreenKeyboard.Open(text,page==Page.Login&&!secret?TouchScreenKeyboardType.EmailAddress:TouchScreenKeyboardType.Default,
                false,page==Page.GuildInput&&GuildLimit>20,secret,false,page==Page.GuildInput?GuildPrompt:page==Page.Chat?"Chat":page==Page.Rename?"Character name":secret?(field==2?"Confirm password":"Password"):"Email");
        }
        void ReadMobile() {
            bool playing=TouchPlay&&focused;
            touch.Selecting=page!=Page.Playing;
            touch.SetPixelScale(cam.orthographicSize*2/Mathf.Max(1,Screen.height),Screen.dpi);
            touch.Begin(controls);
            for(int j=0;j<Input.touchCount;j++) {
                Touch finger=Input.GetTouch(j);
                if(playing&&finger.phase==TouchPhase.Began) TouchTargetsAtCursor();
                Vector3 p=cam.ScreenToWorldPoint(finger.position);
                touch.Finger(finger.fingerId,new Vector2(p.x,360-p.y),finger.phase,playing,controls,options);
            }
            if(touch.Aborted) {drag=-1;dragOwner=tapOwner=null;}
            touch.Apply(controls,options,playing,world!=null&&world.Me!=null&&world.Me.Condition(11),Time.unscaledDeltaTime);
            if(!controls.Pad) {
                if(!playing)controls.OverPanel=true;
                if((page==Page.Chat||page==Page.GuildInput)&&input==null&&Ready) TextInput(line);
                if(page==Page.Login&&!confirmRegistration&&controls.Click) for(int i=0;i<(registering?3:2);i++) {
                    if(Hover(238,LoginY(i)+20,324,41)) { field=i; TextInput(LoginValue(i)); }
                }
                if(page==Page.Rename&&controls.Click&&Hover(232,272,336,39)) TextInput(line);
            }
            if(input!=null&&input.done&&focused) {
                if(!input.wasCanceled) {
                    string value=input.text;
                    int limit=page==Page.Login?field==0?245:128:page==Page.Rename?10:page==Page.GuildInput?GuildLimit:100;
                    if(value.Length>limit) value=value.Substring(0,limit);
                    if(page==Page.Login) LoginValue(field,value);
                    else { line=value; controls.Ok=page==Page.Chat||page==Page.GuildInput; }
                } else if(page==Page.Chat||page==Page.GuildInput) controls.Cancel=true;
                input=null;
            }
        }
#endif
    }
}
