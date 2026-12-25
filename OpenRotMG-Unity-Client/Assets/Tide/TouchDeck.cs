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
        static readonly Vector2 left=new Vector2(40,247),right=new Vector2(600,247);
        readonly Rect[] keys={ new Rect(5,304,70,48),new Rect(565,304,70,48),
            new Rect(5,126,33,37),new Rect(42,126,33,37),new Rect(565,126,33,37),new Rect(602,126,33,37),
            new Rect(5,7,70,34),new Rect(5,47,34,36),new Rect(565,7,70,34),new Rect(565,48,70,34),
            new Rect(5,89,70,30),new Rect(565,89,70,30),new Rect(41,47,34,36) };
        readonly string[] names={"NEXUS","ABILITY","<",">","-","+","CHAT","HP","OPTIONS","USE","RESET","MAP","MP"};
        static readonly string[] totals={"0","1","2","3","4","5","6","7","8"};
        Vector2 spellStart;
        bool release,dragged,reset,overStick,cancel;
        float hpPressed,mpPressed;
        public bool Aborted;
        public bool Chat;
        public void Clear() {
            for(int j=0;j<owner.Length;j++) { owner[j]=-1;values[j]=Vector2.zero; }
            release=dragged=cancel=overStick=false;
        }
        public void Begin(Controls pad) {
            Aborted=Chat=reset=release=false;
            pad.TouchPointer=owner[Point]>=0;
            pad.TouchAim=false;
            pad.Click=false;
        }
        public void Finger(int id,Vector2 pos,TouchPhase phase,bool playing,Controls pad,Options options) {
            int slot=System.Array.IndexOf(owner,id);
            if(phase==TouchPhase.Began) {
                pad.Pad=false;
                if(playing && (pos.x<80||pos.x>=560)) {
                    if(pos.y>166&&pos.y<301) slot=pos.x<80?Walk:Fire;
                    else {
                        for(int k=0;k<keys.Length;k++) if(keys[k].Contains(pos)) {
                            switch(k) {
                                case 0: pad.Home=true;break;
                                case 1: slot=Spell;break;
                                case 2: slot=TurnLeft;break;
                                case 3: slot=TurnRight;break;
                                case 4: case 5: options.ZoomCamera(k==4?-1:1);break;
                                case 6: Chat=true;break;
                                case 7: pad.Quick=true;hpPressed=Time.unscaledTime+.14f;break;
                                case 8: pad.Pause=true;break;
                                case 9: pad.Interact=true;break;
                                case 10: reset=true;break;
                                case 11: pad.MapPeople=true;break;
                                case 12: pad.QuickMana=true;mpPressed=Time.unscaledTime+.14f;break;
                            }
                            break;
                        }
                    }
                } else slot=Point;
                if(slot<0||owner[slot]>=0) return;
                owner[slot]=id;
                if(slot==Point) pad.Click=true;
                if(slot==Spell) { spellStart=pos;cancel=dragged=overStick=false;values[Spell]=Vector2.zero; }
            }
            if(slot<0) return;
            bool end=phase==TouchPhase.Ended||phase==TouchPhase.Canceled;
            if(slot==Point) {
                pad.Pointer=pos;pad.TouchPointer=!end;
                if(phase==TouchPhase.Canceled) Aborted=true;
            } else if(slot==Walk||slot==Fire) {
                Vector2 d=(pos-(slot==Walk?left:right))/31;
                values[slot]=end?Vector2.zero:Controls.Stick(d,.105f);
            } else if(slot==Spell) {
                if((pos-right).sqrMagnitude<35*35) overStick=true;
                // Return a dragged cast to its own button to abort. A tap still
                // casts at the current target, including while firing.
                cancel=overStick&&keys[1].Contains(pos);
                Vector2 v=overStick?(pos-right)/31:(pos-spellStart)/32;
                if(!cancel&&(overStick||v.sqrMagnitude>.0361f)) {
                    values[Spell]=Vector2.ClampMagnitude(v,1);dragged=true;
                }
                if(end) release=phase==TouchPhase.Ended&&!cancel;
            }
            if(end) owner[slot]=-1;
        }
        public void Apply(Controls pad,Options opt,bool playing,bool confused,float dt) {
            if(!playing||pad.Pad) return;
            pad.TouchAim=true;
            float turn=(owner[TurnRight]>=0?1:0)-(owner[TurnLeft]>=0?1:0);
            pad.Rotation=reset||opt.Values[8]?Controls.DefaultRotation:Controls.Turn(pad.Rotation,confused?-turn:turn,dt);
            pad.Move=Controls.Rotate(confused?Controls.Confuse(values[Walk]):values[Walk],-pad.Rotation);
            pad.Precision=owner[Spell]>=0;
            Vector2 aim=(pad.Precision||release)&&dragged?values[Spell]:values[Fire];
            if((pad.Precision||release)&&dragged&&aim.sqrMagnitude<=.001f) pad.Reach=0;
            else if(aim.sqrMagnitude>.001f) {
                pad.ScreenAim=aim.normalized;
                pad.Reach=Mathf.Lerp(.2f,Controls.AimLimit(pad.ScreenAim,opt.Scale,false,pad.CenterY),aim.magnitude);
            } else pad.Reach=Mathf.Min(pad.Reach,Controls.AimLimit(pad.ScreenAim,opt.Scale,false,pad.CenterY));
            pad.Aim=Controls.Rotate(pad.ScreenAim,-pad.Rotation);
            pad.Shoot=values[Fire].sqrMagnitude>.024f&&!pad.Precision;
            pad.Cast=release;
        }
        void Ring(Canvas2D c,Vector2 center,float radius,int color,int alpha) {
            Vector2 a=center+Vector2.right*radius;
            for(int n=1;n<=32;n++) {
                Vector2 b=center+Controls.Rotate(Vector2.right,Mathf.PI*n/16)*radius;
                c.Stroke(a,b,1.1f,color,alpha);a=b;
            }
        }
        void Joystick(Canvas2D c,Vector2 center,int color,int slot) {
            c.Soft(center.x,center.y,83,83,62,color);
            Ring(c,center,35,color,116);
            Vector2 p=center+values[slot]*22;
            c.Soft(p.x,p.y,35,35,207,color);
            Ring(c,p,12,color,210);
            c.BoxAt(p.x-1.3f,p.y-1.3f,2.6f,2.6f,0xffffff);
        }
        public void Draw(Canvas2D c,Net.Actor hero,bool online) {
            c.TouchRails=true;
            for(int j=0;j<2;j++) {
                float x=j==0?0:560;
                c.BoxAt(x,0,80,360,0x0d1119);
                c.BoxAt(x+(j==0?79:0),0,1,360,0x424a57);
            }
            for(int j=0;j<keys.Length;j++) {
                if(!online&&(j==6||j==11)) continue;
                Rect r=keys[j];
                bool abort=j==1&&owner[Spell]>=0&&cancel;
                int color=j==7||abort?0xff9591:j==12?0x8ebdff:j==0?0xffb99c:j==1?0x72efe2:0xdce3ed;
                bool pressed=j==1&&owner[Spell]>=0||j==2&&owner[TurnLeft]>=0||j==3&&owner[TurnRight]>=0||
                    j==7&&hpPressed>Time.unscaledTime||j==12&&mpPressed>Time.unscaledTime;
                c.BoxAt(r.x,r.y,r.width,r.height,pressed?color:j<2?color:0x3a4251,pressed?218:151);
                c.BoxAt(r.x+1,r.y+1,r.width-2,r.height-2,j==0?0x452b2b:j==1?0x183637:0x171e29,pressed?100:235);
                if(j==7||j==12) {
                    int n=0;
                    if(hero!=null) for(int k=12;k<20;k++) if(hero.Stat[k]==(j==7?0xa22:0xa23)) n++;
                    float x=(r.center.x-c.Origin)/.6f;
                    c.Label(names[j],x,(r.y+4)/.6f,21,color,true,true,48,false);
                    c.Label(totals[n],x,(r.y+18)/.6f,20,n>0?0xffffff:0x8494aa,true,true,48,false);
                    continue;
                }
                int font=j>=2&&j<=5?26:j<2?22:18;
                c.Label(abort?"CANCEL":names[j],(r.center.x-c.Origin)/.6f,r.center.y/.6f-font*.5f,font,color,true,true,(r.width-4)/.6f,false);
            }
            c.Label("MOVE",(40-c.Origin)/.6f,298,16,0xf1bd69,true,true,110,false);
            c.Label("FIRE",(600-c.Origin)/.6f,298,16,0x72efe2,true,true,110,false);
            Joystick(c,left,0xf1bd69,Walk);
            if(owner[Spell]>=0&&overStick) Joystick(c,right,0xffdc71,Spell);
            else Joystick(c,right,0x72efe2,Fire);
        }
    }

    public sealed partial class Harbour {
        readonly TouchDeck touch=new TouchDeck();
#if UNITY_ANDROID && !UNITY_EDITOR
        TouchScreenKeyboard input;
        void TextInput(string text) {
            bool secret=page==Page.Login&&field==1;
            input=TouchScreenKeyboard.Open(text,page==Page.Login&&!secret?TouchScreenKeyboardType.EmailAddress:TouchScreenKeyboardType.Default,
                false,page==Page.GuildInput&&GuildLimit>20,secret,false,page==Page.GuildInput?GuildPrompt:page==Page.Chat?"Chat":page==Page.Rename?"Character name":secret?"Password":"Email");
        }
        void ReadMobile() {
            bool playing=page==Page.Playing&&focused;
            touch.Begin(controls);
            for(int j=0;j<Input.touchCount;j++) {
                Touch finger=Input.GetTouch(j);
                Vector3 p=cam.ScreenToWorldPoint(finger.position);
                touch.Finger(finger.fingerId,new Vector2(p.x,360-p.y),finger.phase,playing,controls,options);
            }
            if(touch.Aborted) {drag=-1;dragOwner=tapOwner=null;}
            touch.Apply(controls,options,playing,world!=null&&world.Me!=null&&world.Me.Condition(11),Time.unscaledDeltaTime);
            if(!controls.Pad) {
                controls.OverPanel=true;
                if((page==Page.Chat||page==Page.GuildInput)&&input==null&&Ready) TextInput(line);
                if(page==Page.Login&&controls.Click) for(int i=0;i<2;i++) {
                    if(Hover(238,228+i*80,324,41)) { field=i; TextInput(i==0?user:password); }
                }
                if(page==Page.Rename&&controls.Click&&Hover(232,272,336,39)) TextInput(line);
            }
            if(input!=null&&input.done&&focused) {
                if(!input.wasCanceled) {
                    string value=input.text;
                    int limit=page==Page.Login?field==0?245:128:page==Page.Rename?10:page==Page.GuildInput?GuildLimit:100;
                    if(value.Length>limit) value=value.Substring(0,limit);
                    if(page==Page.Login) { if(field==0) user=value; else password=value; }
                    else { line=value; controls.Ok=page==Page.Chat||page==Page.GuildInput; }
                } else if(page==Page.Chat||page==Page.GuildInput) controls.Cancel=true;
                input=null;
            }
        }
#endif
    }
}
