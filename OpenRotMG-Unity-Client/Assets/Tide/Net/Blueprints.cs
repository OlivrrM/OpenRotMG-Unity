#if !UNITY_XBOX360
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Tide.Net {
    public sealed partial class Adventure {
        public const int First=60000;
        public readonly List<Design> Designs=new List<Design>();
        public Design Blueprint(int id){return id>=First&&id<First+Designs.Count?Designs[id-First]:null;}
        public static readonly string[] Attributes={"Damage","Shots","Arc (degrees)","Speed","Lifetime (ms)","Trajectory","Rate %","Mana","Cooldown (ms)","On use","Strength","Bonus stat","Bonus","HP","Defense","Movement","Phase at HP %","Phase movement","Phase shots","Spin (deg/s)","Walk speed / 10","Fire delay / 10","Tier","Shot sprite","On hit","Duration / 10"};
        public static readonly string[] Effects={"Inherit","Burst","Heal","Restore MP","Blink","Cloak","Berserk","Nova","Cleanse"};
        public static readonly string[] Paths={"Straight","Boomerang","Wavy","Figure eight","Sine"};
        public static readonly string[] Auras={"None","Quiet","Weak","Slowed","Sick","Dazed","Stunned","Blind","Drunk","Confused","Paralyzed","Bleeding"};
        public static readonly int[] EffectIds={0,2,3,4,5,6,7,8,10,11,14,16};
        public static readonly string[] Stats={"Health","Mana","Attack","Defense","Speed","Dexterity","Vitality","Wisdom"};
        public static readonly int[] StatKeys={0,3,20,21,22,28,26,27};
        public static readonly int[] Min={1,1,0,1,50,0,10,0,50,0,1,0,-100,1,0,0,0,0,1,-720,0,2,-1,-1,0,1};
        public static readonly int[] Max={999,24,360,50,9000,4,500,999,30000,8,999,7,250,999999,500,6,99,6,24,720,150,600,20,33,11,300};
        public sealed class Design {
            public string Name="New design",Info="";
            public int Source,Art=-1;
            public bool Monster;
            public int[] Values={24,3,22,9,1150,0,100,30,700,0,100,2,0,250,3,3,40,4,9,0,20,16,-1,-1,0,20};
            public Stamp Place(int id) {
                int[] v=Values;
                return new Stamp(Monster?Enemy:Bag,id){Art=Art,HP=v[13],Defense=v[14],AI=v[15],Speed=v[20],Delay=v[21],Count=v[1],Damage=v[0],Spread=v[2]};
            }
            public Motion Projectile(int damage){
                int[] v=Values;
                return new Motion{Low=damage,High=damage,Speed=v[3],Life=.001f*v[4],Flags=(byte)(v[5]==1?4:v[5]==2?8:v[5]==3?16:0),
                    Amplitude=v[5]==4?.65f:0,Frequency=2,Magnitude=4};
            }
        }
        public byte[] MapBytes(int index,Func<int,string> name) {
            Zone z=Rooms[index];
            var lookup=new Dictionary<string,int>();
            using(var defs=new MemoryStream())using(var grid=new MemoryStream())using(var dw=new BinaryWriter(defs))using(var gw=new BinaryWriter(grid)){
                for(int i=0;i<z.Floor.Length;i++){
                    int ground=z.Floor[i];if(ground>=256)ground=Art[ground-256].Base;
                    Stamp t=z.At(i,2)??z.At(i,1);
                    string obj="",cfg="";
                    if(t!=null){
                        int source=t.Category==Bag?0x500:t.Type;
                        var d=Blueprint(source);if(d!=null)source=d.Source;
                        obj=name(source);
                        if(String.IsNullOrEmpty(obj)||obj.StartsWith("#"))throw new FormatException("Unknown object at "+i%z.Width+", "+i/z.Width);
                        if(t.Scale!=100)cfg="size:"+t.Scale+";";
                        if(t.Text.Length!=0)cfg+="name:"+t.Text.Replace(";"," ").Replace(":"," ")+";";
                    }
                    byte spawn=(byte)(i==z.X+z.Width*z.Y?1:0);
                    string key=ground+"\n"+obj+"\n"+cfg+"\n"+spawn;
                    int slot;
                    if(!lookup.TryGetValue(key,out slot)){
                        if(lookup.Count>=65535)throw new FormatException("Too many unique cells in one room.");
                        slot=lookup.Count;lookup.Add(key,slot);
                        dw.Write((ushort)ground);dw.Write(obj);dw.Write(cfg);dw.Write((byte)0);dw.Write(spawn);
                    }
                    gw.Write((ushort)slot);
                }
                using(var raw=new MemoryStream())using(var w=new BinaryWriter(raw)){
                    w.Write((ushort)lookup.Count);w.Write(defs.ToArray());w.Write(z.Width);w.Write(z.Height);w.Write(grid.ToArray());
                    return Zlib(raw.ToArray());
                }
            }
        }
        // RFC 1950 with uncompressed DEFLATE blocks, also works in old WebGL builds.
        static byte[] Zlib(byte[] b) {
            using(var dst=new MemoryStream())using(var w=new BinaryWriter(dst)){
                w.Write((byte)120);w.Write((byte)1);
                uint a=1,c=0;
                for(int p=0;p<b.Length;){
                    int n=Math.Min(65535,b.Length-p);
                    w.Write((byte)(p+n==b.Length?1:0));w.Write((ushort)n);w.Write((ushort)(65535-n));w.Write(b,p,n);p+=n;
                }
                foreach(byte x in b){a=(a+x)%65521;c=(c+a)%65521;}
                w.Write((byte)(c>>8));w.Write((byte)c);w.Write((byte)(a>>8));w.Write((byte)a);return dst.ToArray();
            }
        }
    }
    public sealed partial class Types {
        // Call only on the private offline type table constructed for this test.
        public void Custom(Adventure doc,WorldPack pack){
            for(int i=0;i<doc.Designs.Count;i++){
                int id=i+Adventure.First;var d=doc.Designs[i];var k=Get(d.Source);int[] v=d.Values;
                if(known.ContainsKey(id)||d.Monster&&!k.Enemy||!d.Monster&&k.Slot==0&&!k.Consumable)throw new FormatException("Invalid template for "+d.Name);
                // The design's selected action overrides its template.
                Potion restore=k.Consumable&&!d.Monster&&(v[9]==2||v[9]==3)
                    ?new Potion { Mana=v[9]==3, Amount=v[10] } : null;
                known.Add(id,new Kind {Restore=restore,IsPotion=k.IsPotion,Enemy=d.Monster,Slot=k.Slot,Shots=v[1],Arc=v[2]*.01745329f/(v[2]==360?v[1]:Math.Max(1,v[1]-1)),
                    Hp=v[13],Defense=v[14],Cost=v[7],Cooldown=.001f*v[8],Rate=.01f*v[6],Consumable=k.Consumable,ShootAbility=k.ShootAbility});
                patterns[id*256]=d.Projectile(v[0]);
                if(!d.Monster&&v[12]!=0)pack.Bonuses[id]=new int[]{Adventure.StatKeys[v[11]],v[12]};
            }
        }
    }
    public sealed partial class Island {
        readonly float[] timedEffects=new float[29];
        void ApplyCustomHit(Bolt b) {
            var d=Story.Blueprint(b.Source);if(d==null||d.Values[24]==0)return;
            int idx=Adventure.EffectIds[d.Values[24]];
            timedEffects[idx]=d.Values[25]*.1f;ApplyConditions(hero,hero.Stat[29]|(1<<(idx-1)));
        }
        bool CustomUse(int slot,int item,float x,float y) {
            Adventure.Design d=Story.Blueprint(item);
            if(d==null)return false;
            Kind k=types.Get(item);if(!k.Consumable&&slot!=1)return false;
            int[] v=d.Values;int effect=v[9];
            if(effect==0&&!k.Consumable)return false;
            if(cooldown>0||!k.Consumable&&hero.Mana<k.Cost)return true;
            cooldown=k.Cooldown;if(k.Consumable)hero.Stat[8+slot]=-1;else hero.Mana-=k.Cost;
            Cue(item,8);int n=v[10];
            switch(effect){
                case 1:case 7:
                    float dir=(float)Math.Atan2(y-hero.Y,x-hero.X);
                    for(int j=0;j<k.Shots;j++)Launch(Self,bullet++,effect==1?x:hero.X,effect==1?y:hero.Y,dir+(j-(k.Shots-1)*.5f)*k.Arc,types.Shot(item,0),false,true,item);
                    break;
                case 3:hero.Mana=Math.Min(hero.Stat[3],hero.Mana+n);break;
                case 4:if(Free(x,y)&&hero.Distance2(x,y)<n*n)hero.Place(x,y);break;
                case 5:concealed=n*.1f;break;
                case 6:berserk=n*.1f;ApplyConditions(hero,hero.Stat[29]|(1<<19));break;
                case 8:Array.Clear(timedEffects,0,timedEffects.Length);hero.Stat[29]=0;break;
                default:hero.Life=Math.Min(hero.Stat[0],hero.Life+n);break;
            }
            return true;
        }
    }
}
#endif
