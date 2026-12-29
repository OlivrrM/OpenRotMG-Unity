using System;
using System.Collections.Generic;
using System.IO;

namespace Tide.Net {
    // Build 111 bands, applied to current character fame (stat 57) for everyone.
    public static class FameRank {
        internal static readonly int[] Minimum={
            1,13,32,63,114,190,300,457,674,
            970,1366,1889,2573,3457,4590,6028,7842,10113,
            12939,16435,20736,26001,32417,40200,49606,60926,74503,
            90730,110062,133023,160214,192325,230147,274583,326663,387561
        };
        public static int Of(int fame) {
            int pos=Array.BinarySearch(Minimum,fame);
            return pos<0?~pos:pos+1;
        }
    }

    public sealed class Motion {
        public int Low,High;
        public byte Flags;
        public float Speed=10, Life=1.6f, Amplitude, Frequency=1, Magnitude=3;
    }
    public sealed class Potion {
        public bool Mana,Shared;
        public int Amount,Doses=1,Next=-1;
    }
    public struct PotionSelection {
        public int Slot,Doses;
    }
    public sealed class Kind {
        public Potion Restore;
        public bool Enemy, Solid, Full, Cover, Consumable, Player, Portal, Bag, ShootAbility;
        public const byte StopsSink=2, StopsDamage=4;
        public byte FloorFlags;
        public bool InvUse,VaultItem,IsPotion;
        public bool InventoryUse { get { return Consumable||InvUse; } }
        public int PetType,PetSize,PetCooldown;
        public int Slot, Shots=1;
        public int Hp,Defense,Cost;
        public float Cooldown;
        public byte[] Slots;
        public float Rate=1, Arc;
    }
    public sealed partial class Types {
        public readonly float[] Speed=new float[256];
        public readonly float[] PushX=new float[256],PushY=new float[256];
        public readonly bool[] Water=new bool[256], Hazard=new bool[256];
        readonly Dictionary<int,Kind> known=new Dictionary<int,Kind>();
        readonly Dictionary<int,Motion> patterns=new Dictionary<int,Motion>();
        internal readonly int[] Hexable;
        readonly Random appearances=new Random();
        readonly Kind empty=new Kind();
        readonly Motion normal=new Motion();
        public Types(byte[] bytes) {
            known[Island.Compass]=new Kind { Slot=9 };
            using(var r=new BinaryReader(new MemoryStream(bytes))) {
                int count=r.ReadUInt16();
                while(count-->0) {
                    int n=r.ReadByte(), b=r.ReadByte();
                    float speed=r.ReadSingle();
                    PushX[n]=r.ReadSingle(); PushY[n]=r.ReadSingle();
                    Speed[n]=(b&1)!=0?0:speed; Water[n]=(b&2)!=0; Hazard[n]=(b&12)!=0;
                }
                Hexable=new int[r.ReadUInt16()];
                for(int i=0;i<Hexable.Length;i++) Hexable[i]=r.ReadUInt16();
                while(r.BaseStream.Position<bytes.Length) {
                    int n=r.ReadUInt16(), b=r.ReadByte();
                    var k=new Kind { Enemy=(b&1)!=0,Solid=(b&6)!=0,Full=(b&4)!=0,Cover=(b&14)!=0&&(b&1)==0,
                        Consumable=(b&16)!=0,Player=(b&32)!=0,Portal=(b&64)!=0,Bag=(b&128)!=0,
                        Slot=r.ReadByte(),Shots=r.ReadByte(),Rate=r.ReadSingle(),Arc=r.ReadSingle()*.01745329252f };
                    int traits=r.ReadByte();
                    k.ShootAbility=(traits&1)!=0;
                    k.FloorFlags=(byte)(traits&(Kind.StopsSink|Kind.StopsDamage));
                    k.InvUse=(traits&8)!=0;
                    k.VaultItem=(traits&16)!=0;
                    k.IsPotion=(traits&128)!=0;
                    known[n]=k;
                    int projectiles=r.ReadByte();
                    k.Hp=r.ReadInt32(); k.Defense=r.ReadInt32(); k.Cost=r.ReadInt32(); k.Cooldown=r.ReadSingle();
                    k.Slots=r.ReadBytes(4);
                    if((traits&32)!=0) {
                        k.PetType=r.ReadUInt16();k.PetSize=r.ReadByte();k.PetCooldown=r.ReadByte();
                    }
                    if((traits&64)!=0) {
                        k.Restore=new Potion { Mana=r.ReadBoolean(),Shared=r.ReadBoolean(),Amount=r.ReadUInt16(),
                            Doses=r.ReadByte(),Next=r.ReadInt32() };
                    }
                    while(projectiles-->0) {
                        int index=r.ReadByte();
                        patterns[n*256+index]=new Motion { Flags=r.ReadByte(),Speed=r.ReadSingle(),Life=r.ReadSingle(),
                            Amplitude=r.ReadSingle(),Frequency=r.ReadSingle(),Magnitude=r.ReadSingle(),
                            Low=r.ReadInt32(),High=r.ReadInt32() };
                    }
                }
            }
        }
        public Kind Get(int type) { Kind k; return known.TryGetValue(type,out k)?k:empty; }
        // The class and equipment stay unchanged. Both projection passes and
        // the actor pass use the same animated form until the curse ends.
        public int PlayerArt(Actor a) {
            if(!a.Kind.Player||!a.Condition(Actor.Hexed)||Hexable.Length==0) {
                a.HexForm=0;
                return a.Type;
            }
            if(a.HexForm==0) a.HexForm=Hexable[appearances.Next(Hexable.Length)];
            return a.HexForm;
        }
        // Flash caches a single lofiChar8x8 frame per GameObject. Only the
        // camera owner's condition changes the world they see.
        internal int Hallucination(Actor viewer,Actor subject) {
            if(!viewer.Condition(Actor.Hallucinating)) return -1;
            if(subject.Illusion<0) subject.Illusion=appearances.Next(239);
            return subject.Illusion;
        }
        // The sidebar, touch buttons and shortcuts all see the same eight slots.
        public PotionSelection Potions(Actor hero,bool mana) {
            var result=new PotionSelection { Slot=-1 };
            if(hero==null) return result;
            int standard=mana?0xa23:0xa22;
            int bestPriority=3,bestAmount=Int32.MaxValue;
            for(int slot=4;slot<12;slot++) {
                int item=hero.Stat[8+slot];
                if(item<0) continue;
                Potion p=Get(item).Restore;
                if(p==null||p.Mana!=mana) continue;
                result.Doses+=p.Doses;
                // Use regular potions first, then smaller restores. Save group
                // potions for last. Equal choices keep backpack order.
                int priority=item==standard?0:p.Shared?2:1;
                if(priority<bestPriority||priority==bestPriority&&p.Amount<bestAmount) {
                    result.Slot=slot;bestPriority=priority;bestAmount=p.Amount;
                }
            }
            // Keep the counts visible even when a shortcut would waste a dose.
            int stat=mana?4:1;
            if(hero.Stat[stat]>=hero.Stat[stat-1]||hero.Condition(mana?2:5)||hero.Condition(21))
                result.Slot=-1;
            return result;
        }
        public Motion Shot(int type,int index) { Motion m; return patterns.TryGetValue(type*256+index,out m)?m:normal; }
    }

    public sealed class Actor {
#if !UNITY_XBOX360
        public int Look=-1;
#endif
        internal const int Hallucinating=9,Hexed=28;
        internal int Illusion=-1;
        internal int HexForm;
        public int Id, Type;
        public bool HasFame,HasGold;
        public int Badge { get { return HasFame?FameRank.Of(Stat[57]):0; } }
        public bool Critical { get { return Kind.Player && Life>0 && Life*5L<Stat[0]; } }
        public float X,Y,TargetX,TargetY,Delay,Flash;
        // Only timed entrances have Decay in the 123.5.1 actors.xml. Static
        // map portals, Nexus exits and Workshop doors must never count down.
        public int PortalExpiry;
        public static int PortalLifetime(int type) {
            switch(type) {
                case 0x70c: case 0x717: case 0x718: case 0x719: case 0x71a: case 0x71b:
                case 0x72c: case 0x730: case 0x733: case 0x739: case 0x741: case 0x742:
                case 0x890: return 30000;
                case 0x721: return 120000;
                default: return 0;
            }
        }
        public float PortalWarning(int now) {
            int left=PortalExpiry-now;
            // No lifetime stat is sent for Decay. Use a five-second warning
            // with the same half-sine as Flash effect 15.
            return PortalExpiry>0&&left>0&&left<=5000?Pulse(left,200):0;
        }
        static float Pulse(float remaining,float period) {
            return .5f*(float)Math.Sin(Math.PI*(remaining%period)/period);
        }
        // SHOW_EFFECT 15 is a timed colour pulse, independent of damage.
        public int PulseColor;
        // Darken the original portal pixels, even when a general-purpose
        // SHOW_EFFECT supplies a light tint. Keep enemy flashes in their own color.
        public int PulseTint { get { return Kind.Portal?0x000000:PulseColor; } }
        public float PulsePeriod,PulseRemaining;
        public float PulseStrength {
            get {
                if(PulseRemaining<=0||PulsePeriod<=0) return 0;
                return Pulse(PulseRemaining,PulsePeriod);
            }
        }
        public bool DamageTint(bool enhanced,bool flashing) {
            return Flash>0&&(!Kind.Enemy||enhanced&&flashing);
        }
        public int[] Palette;
        // An authoritative damage packet may be followed by a batched HP update.
        public int ReportedDamage;
        public float ReportWindow;
        public int SpeechFill,SpeechBorder;
        public float FaceX,FaceY,Stride,Attack,Walk,Slide,AttackPeriod;
        public float ShotPeriod(Kind weapon) {
            float rate=Condition(6)?1.5f:(1.5f+6.5f*Stat[28]/75f)*(Condition(20)?1.5f:1);
            return 1/Math.Max(.1f,weapon.Rate*rate);
        }
        public int StepFrame {
            get {
                if(Attack>0) return Attack>AttackPeriod*.5f?4:5;
                if(Walk<=0) return 0;
                return Stride<.5f?1:2;
            }
        }
        public void Aim(float angle,float period=.3f) {
            FaceX=(float)Math.Cos(angle); FaceY=(float)Math.Sin(angle);
            Attack=AttackPeriod=Math.Max(.001f,period);
        }
        public void Moved(float dx,float dy) {
            if(dx*dx+dy*dy<.000001f) return;
            if(Walk<=0) Stride=0;
            Walk=.045f; Stride=(Stride+(float)Math.Sqrt(dx*dx+dy*dy)/3.5f)%1f;
            if(Attack<=0) { FaceX=dx; FaceY=dy; }
        }
        // Keep walking distance tied to collision-resolved movement, but face
        // the local input even if a wall stops one or both axes.
        public void FaceInput(float x,float y) {
            if(Attack<=0&&x*x+y*y>.000001f) { FaceX=x; FaceY=y; }
        }
        public void MoveTo(float x,float y,float seconds) {
            if(Distance2(x,y)>9) { Place(x,y); return; }
            TargetX=x; TargetY=y; Slide=seconds;
        }
        public string Name="";
        public bool IsBot;
        public string Speech="",Guild="";
        public float SpeechLeft,LevelTime;
        // Local input state belongs to this drop, never to the dungeon type.
        public float NextPortalCall;
        public int Facing=0,SpeechColor=0xffffff;
        public bool FacesLeft;
        public void Orient(float x,float y) {
            float ax=Math.Abs(x),ay=Math.Abs(y);
            // Keep the previous facing in a narrow band around the octant boundary.
            if(ax+ay<.00001f) return;
            if(Facing==0?ay>ax*1.04f:ax<=ay*1.04f) Facing=y>0?1:2;
            else Facing=0;
            if(ax>.03f*ay) FacesLeft=x<0;
        }
        public Kind Kind;
        public readonly int[] Stat=new int[66];
        public int Life { get { return Stat[1]; } set { Stat[1]=value; } }
        public int Mana { get { return Stat[4]; } set { Stat[4]=value; } }
        // Flash's container XML. An explicit server or Workshop scale wins.
        public static int DefaultSize(int type) {
            return type==0x806?75:type==0x500||type==0x503||type>=0x506&&type<=0x509?80:100;
        }
        public Actor(int id,int type,Kind kind) {
            Id=id; Type=type; Kind=kind; Stat[2]=DefaultSize(type); Stat[59]=-1;
            for(int i=8;i<20;i++) Stat[i]=-1;
        }
        public void Place(float x,float y) { X=TargetX=x; Y=TargetY=y; Slide=Walk=Attack=Stride=0; }
        // Slowed overrides Speedy and SPD. Terrain scales the result in both simulations.
        public float MoveSpeed {
            get { return Condition(4)?4f:(4f+5.6f*Stat[22]/75f)*(Condition(15)?1.5f:1f); }
        }
        public bool Condition(int index) { return (Stat[29]&(1<<(index-1)))!=0; }
        public float Distance2(float x,float y) { return (x-X)*(x-X)+(y-Y)*(y-Y); }
    }

    public sealed class Bolt {
        public int Owner, Number,Source,Index;
        public float X,Y,Age,StartX,StartY,Angle;
        public Motion Pattern;
        public bool Hostile, Local;
        public List<int> Hits;
        public void Advance(float dt) {
            Age+=dt;
            Sample(Age,out X,out Y);
        }
        // Sample the same trajectory for rendering without advancing the simulation.
        public void Sample(float time,out float x,out float y) {
            float fraction=time/Math.Max(.001f,Pattern.Life), sign=(Number&1)==0?1:-1;
            float travel=time*Pattern.Speed, lateral=0, direction=Angle;
            if((Pattern.Flags&4)!=0 && fraction>.5f) travel=Pattern.Speed*(Pattern.Life-time);
            if((Pattern.Flags&8)!=0) direction+=sign*.19635f*(float)Math.Sin(time*18.85f);
            if((Pattern.Flags&16)!=0) {
                travel=sign*Pattern.Magnitude*(float)Math.Sin(fraction*6.283185f);
                lateral=Pattern.Magnitude*(float)Math.Sin(fraction*12.56637f)*((Number&2)==0?1:-1);
            } else if(Pattern.Amplitude!=0) lateral=sign*Pattern.Amplitude*(float)Math.Sin(fraction*Pattern.Frequency*6.283185f);
            float c=(float)Math.Cos(direction),s=(float)Math.Sin(direction);
            x=StartX+travel*c-lateral*s; y=StartY+travel*s+lateral*c;
        }
    }

    public sealed class EventLabel {
        public string Text;
        public float X,Y,Time;
        public float Lifetime=1;
        public int Condition;
        public bool Reward;
        public Actor Target;
        public int Color;
    }
    public abstract partial class World {
        public virtual int PortalClock { get { return 0; } }
        public abstract void Home();
        public abstract void Enter();
        public abstract void Use(int index,float x,float y);
        public abstract void Swap(Actor a,int from,Actor b,int to);
        public abstract bool Shoot(float angle);
        public abstract void Step(float dt,float dx,float dy);
        public int EquipmentSlot(Kind k) {
            if(Me!=null && Me.Kind.Slots!=null && k.Slot!=0)
                for(int s=0;s<4;s++) if(Me.Kind.Slots[s]==k.Slot) return s;
            return -1;
        }
        public readonly Dictionary<int,Actor> Actors=new Dictionary<int,Actor>();
        public readonly Dictionary<int,int> Tiles=new Dictionary<int,int>();
        public readonly List<Bolt> Bolts=new List<Bolt>();
        public readonly List<EventLabel> Labels=new List<EventLabel>();
        public readonly List<string> Messages=new List<string>();
        public int Quest=-1;
        public int Self, Width, Height;
        public string Map="",Message="";
        public float Notice, Hurt;
        public bool Ended;
        public Actor Me { get { Actor p; Actors.TryGetValue(Self,out p); return p; } }
        public static int Cell(int x,int y) { return (y<<16)|(x&65535); }
        // A bridge is an object on top of the terrain. Keep the actual ground for rendering.
        protected readonly Dictionary<int,byte> floorFlags=new Dictionary<int,byte>();
        protected void IndexFloor(Actor a) {
            if(a.Kind.FloorFlags==0) return;
            int cell=Cell((int)a.X,(int)a.Y);
            byte flags;
            floorFlags.TryGetValue(cell,out flags);
            floorFlags[cell]=(byte)(flags|a.Kind.FloorFlags);
        }
        public bool ProtectedFloor(int x,int y,byte flag) {
            byte flags;
            return floorFlags.TryGetValue(Cell(x,y),out flags)&&(flags&flag)!=0;
        }
        public bool HazardUnder(Types types,float x,float y) {
            if(!(x>=0 && y>=0 && x<Width && y<Height)) return false;
            int tile=Ground((int)x,(int)y);
            return tile>=0 && tile<types.Hazard.Length && types.Hazard[tile] &&
                !ProtectedFloor((int)x,(int)y,Kind.StopsDamage);
        }
        public int Ground(int x,int y) {
            if(x<0||y<0||x>=Width||y>=Height) return -1;
            int tile;
            return Tiles.TryGetValue(Cell(x,y),out tile)?tile:-1;
        }
        public void Say(string text) {
            AddMessage("",-1,"",text);
        }
        public const int FameColor=0xff8000,GoldColor=0xffd600;
        public bool ShowFameGain,DamageColours,ShowEffects=true;
        public int DamageInk(Actor target,int remaining,bool piercing,int fallback) {
            if(piercing) return 0x9000ff;
            if(!DamageColours||!target.Kind.Enemy||target.Stat[0]<=0) return fallback;
            int percent=(int)(Math.Max(0,Math.Min(remaining,target.Stat[0]))*100L/target.Stat[0]);
            return percent<=50?0xff0000+percent*1280:0x00ff00+(100-percent)*327680;
        }
        // A map snapshot (or a late first balance) establishes a baseline.
        // Stat 39 is account fame, separate from the character's earned fame.
        protected void SetRewardStat(Actor a,int key,int value,bool initial=false) {
            bool gold=key==35;
            int previous=a.Stat[key];
            a.Stat[key]=value;
            if(ShowFameGain&&!initial&&a.Id==Self&&previous>=0&&value>previous)
                Label(a,"+"+(value-previous)+(gold?" Gold":" Fame"),gold?GoldColor:FameColor,true);
        }
        public void Label(Actor a,string text,int col,bool reward=false) {
            if(Labels.Count>40) Labels.RemoveAt(0);
            Labels.Add(new EventLabel { X=a.X,Y=a.Y,Text=text,Color=col,Time=1f,Target=a,Reward=reward });
        }
        // Flash damage overlays use effect numbers, while stat 29 is a bit mask.
        static readonly string[] effects={null,null,"Quiet","Weak","Slowed","Sick","Dazed","Stunned",
            "Blind","Hallucinating","Drunk","Confused","Immune","Invisible","Paralyzed","Speedy",
            "Bleeding",null,"Healing","Damaging","Berserk",null,"Stasis","Immune","Invincible",
            "Invulnerable","Armored","Armor Broken","Hexed"};
        public void ConditionText(Actor a,int effect,ref float delay) {
            if(effect<=0||effect>=effects.Length||effects[effect]==null) return;
            // A damage packet and a status delta may describe the same hit.
            for(int i=Labels.Count-1;i>=0;i--) {
                EventLabel prev=Labels[i];
                if(prev.Target==a&&prev.Condition==effect&&prev.Time>=2.55f) return;
            }
            if(Labels.Count>=40) Labels.RemoveAt(0);
            Labels.Add(new EventLabel { Target=a,X=a.X,Y=a.Y,Text=effects[effect],Color=0xff0000,
                Lifetime=3,Time=3+delay,Condition=effect });
            delay+=.5f;
        }
        public void ApplyConditions(Actor a,int mask) {
            int gained=mask&~a.Stat[29];
            a.Stat[29]=mask;
            if(!a.Condition(Actor.Hexed)) a.HexForm=0;
            float delay=0;
            for(int i=1;i<effects.Length&&gained!=0;i++,gained>>=1)
                if((gained&1)!=0) ConditionText(a,i,ref delay);
        }
        public void Launch(int owner,int number,float x,float y,float angle,Motion m,bool hostile,bool local,int source=-1,int index=0) {
            if(Bolts.Count>=3000) Bolts.RemoveAt(0);
            Bolts.Add(new Bolt { Owner=owner,Number=number,StartX=x,StartY=y,X=x,Y=y,Angle=angle,
                Pattern=m,Hostile=hostile,Local=local,Source=source,Index=index });
        }
        public void Fade(float dt) {
            if(SpellPixels.Count>0) AdvanceEffects(dt);
            Notice-=dt; Hurt-=dt;
            for(int i=Impacts.Count-1;i>=0;i--) if((Impacts[i].Age+=dt)>=.3f) Impacts.RemoveAt(i);
            for(int i=Labels.Count-1;i>=0;i--) if((Labels[i].Time-=dt)<=0) Labels.RemoveAt(i);
            foreach(Actor a in Actors.Values) {
                if(a.Slide<=0&&a.ReportWindow<=0&&a.LevelTime<=0&&a.Flash<=0&&a.PulseRemaining<=0&&a.Walk<=0&&a.Attack<=0&&
                   a.SpeechLeft<=0&&a.X==a.TargetX&&a.Y==a.TargetY) continue;
                if(a.ReportWindow>0 && (a.ReportWindow-=dt)<=0) a.ReportedDamage=0;
                if(a.LevelTime>0) a.LevelTime-=dt;
                if(a.PulseRemaining>0) a.PulseRemaining=Math.Max(0,a.PulseRemaining-dt);
                a.Flash-=dt; a.Walk-=dt; a.Attack-=dt; a.SpeechLeft-=dt;
                if(a.Id==Self) continue;
                float t=a.Slide>0?Math.Min(1,dt/a.Slide):Math.Min(1,dt*11);
                a.Slide-=dt;
                float x=(a.TargetX-a.X)*t,y=(a.TargetY-a.Y)*t;
                a.Moved(x,y);
                a.X+=x; a.Y+=y;
            }
        }
        public Actor Near(bool portal) {
            Actor found=null; float distance=1.0f;
            if(Me==null) return null;
            foreach(Actor a in Actors.Values) {
                if(a.Type==0x505||!(portal?a.Kind.Portal:a.Kind.Bag)) continue;
                float d=a.Distance2(Me.X,Me.Y);
                if(d<=distance) { distance=d; found=a; }
            }
            return found;
        }
    }
}
