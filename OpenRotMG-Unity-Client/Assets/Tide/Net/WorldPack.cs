using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

namespace Tide.Net {
    // Indexed, little-endian server data. Keep one compressed byte array in memory.
    public sealed class WorldPack {
        public const int Hub=0,Land=1,Pirate=2,Lair=3,Vault=4,Lesson=5,Kitchen=6,Chamber=7;
        internal static readonly string[] Names={"Nexus","Realm","Pirate Cave","Undead Lair","Vault","Tutorial","Kitchen","Oryx's Chamber"};
        internal static readonly int[] Stats={0,3,20,21,22,28,26,27};
        internal static readonly int[] Boosts={46,47,48,49,50,53,51,52};
        // HP and MP use permanent capacity, independent of damage or casting.
        internal static int BaseStat(int[] stats,int index) {
            return stats[Stats[index]]-stats[Boosts[index]];
        }
        // The online HUD needs only the class table at the front of the portable pack.
        static Dictionary<int,Starter> ReadClasses(BinaryReader r) {
            if(r.ReadInt32()!=0x504f5231) throw new InvalidDataException();
            var classes=new Dictionary<int,Starter>();
            for(int h=r.ReadUInt16();h>0;h--) {
                int type=r.ReadUInt16();
                var v=new Starter {Weapon=r.ReadInt16(),Ability=r.ReadInt16()};
                for(int i=0;i<8;i++) {v.Value[i]=r.ReadUInt16();v.Limit[i]=r.ReadUInt16();v.Growth[i]=r.ReadByte();}
                classes.Add(type,v);
            }
            return classes;
        }
        internal static Dictionary<int,Starter> Classes(byte[] source) {
            using(var r=new BinaryReader(new MemoryStream(source))) return ReadClasses(r);
        }
        internal class Starter {
            public int Weapon,Ability;
            public readonly int[] Value=new int[8],Limit=new int[8],Growth=new int[8];
            public int PotionsToMax(int[] stats,int index) {
                // Standard permanent Life and Mana potions grant five, all others one.
                int amount=index<2?5:1;
                int missing=Math.Max(0,Limit[index]-BaseStat(stats,index));
                return (missing+amount-1)/amount;
            }
            public int CountMaxed(int[] stats,out int mask) {
                int total=0;mask=0;
                for(int i=0;i<8;i++) {
                    if(BaseStat(stats,i)<Limit[i]) continue;
                    mask|=1<<Stats[i];total++;
                }
                return total;
            }
        }
        internal struct Tile {
            public int Ground,Type,Size,Zone;
            public string Name;
        }
        internal sealed class MapData {
            public int W,H;
            public int[] Starts,Offsets;
            public Tile[] Palette;
        }
        internal readonly Dictionary<int,Starter> Heroes;
        internal readonly Dictionary<int,int[]> Bonuses=new Dictionary<int,int[]>();
        readonly Dictionary<int,List<int>> gear=new Dictionary<int,List<int>>();
        internal readonly MapData[] Maps=new MapData[8];
        internal struct Power {
            public int Amount,Targets;
            public float Radius,Duration;
        }
        internal struct Effect {
            public int Id;
            public float Seconds;
        }
        internal readonly Dictionary<int,Power> Powers=new Dictionary<int,Power>();
        internal readonly Dictionary<int,List<Effect>> OnHit=new Dictionary<int,List<Effect>>();
        internal readonly HashSet<int> StasisImmune=new HashSet<int>();
        readonly byte[] bytes;
        public WorldPack(byte[] source) {
            bytes=source;
            using(var r=new BinaryReader(new MemoryStream(bytes))) {
                Heroes=ReadClasses(r);
                for(int h=r.ReadUInt16();h>0;h--) {
                    int type=r.ReadUInt16(),slot=r.ReadInt16(),tier=r.ReadInt16();
                    int[] values=new int[r.ReadByte()*2];
                    for(int i=0;i<values.Length;i+=2) {values[i]=r.ReadByte();values[i+1]=r.ReadInt16();}
                    if(values.Length>0) Bonuses[type]=values;
                    if(tier<0) continue;
                    int key=slot*100+tier;List<int> list;
                    if(!gear.TryGetValue(key,out list)) gear[key]=list=new List<int>();
                    list.Add(type);
                }
                if(r.ReadByte()!=Maps.Length) throw new InvalidDataException();
                for(int i=0;i<Maps.Length;i++) {
                    var m=Maps[i]=new MapData {W=r.ReadUInt16(),H=r.ReadUInt16()};
                    m.Starts=new int[r.ReadUInt16()];
                    for(int j=0;j<m.Starts.Length;j++) m.Starts[j]=World.Cell(r.ReadUInt16(),r.ReadUInt16());
                    m.Palette=new Tile[r.ReadUInt16()];
                    for(int j=0;j<m.Palette.Length;j++) m.Palette[j]=new Tile {
                        Ground=r.ReadByte(),Type=r.ReadUInt16(),Zone=r.ReadByte(),Size=r.ReadUInt16(),
                        Name=Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()))
                    };
                    m.Offsets=new int[((m.W+15)/16)*((m.H+15)/16)];
                    for(int j=0;j<m.Offsets.Length;j++) {
                        int n=r.ReadUInt16();
                        m.Offsets[j]=(int)r.BaseStream.Position;
                        r.BaseStream.Position+=n;
                    }
                }
                // Older packs stop after the map index.
                if(r.BaseStream.Position==bytes.Length)return;
                for(int n=r.ReadUInt16();n>0;n--) {
                    int key=r.ReadUInt16()*256+r.ReadByte();
                    // One shot can carry multiple conditions with different lifetimes.
                    List<Effect> effects;
                    if(!OnHit.TryGetValue(key,out effects)) OnHit[key]=effects=new List<Effect>(1);
                    effects.Add(new Effect { Id=r.ReadByte(),Seconds=r.ReadSingle() });
                }
                for(int n=r.ReadUInt16();n>0;n--) {
                    int key=r.ReadUInt16();
                    Powers[key]=new Power { Amount=r.ReadUInt16(),Radius=r.ReadSingle(),Duration=r.ReadSingle(),Targets=r.ReadByte() };
                }
                for(int n=r.ReadUInt16();n>0;n--)StasisImmune.Add(r.ReadUInt16());
                if(r.BaseStream.Position!=bytes.Length) throw new InvalidDataException();
            }
        }
        internal void Block(MapData m,int cx,int cy,Tile[] cells) {
            int p=m.Offsets[cy*((m.W+15)/16)+cx],i=0;
            while(i<256) {
                int index=bytes[p]|bytes[p+1]<<8,end=i+1+bytes[p+2];p+=3;
                Tile t=m.Palette[index];
                while(i<end) cells[i++]=t;
            }
        }
        internal int Loot(int slot,int tier,Random rng) {
            List<int> items;
            for(int t=tier;t>=0;t--) if(gear.TryGetValue(slot*100+t,out items)) return items[rng.Next(items.Count)];
            return 0xa22;
        }
    }
}
