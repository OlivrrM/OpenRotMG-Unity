using System;
using System.Collections.Generic;

namespace Tide.Net {
    // In-process authority for devices that cannot launch the desktop Rust executable.
    // A 3x3 window moves one block at a time. Only entering strips need decoding.
    public sealed partial class Island {
        public bool Portable { get { return pack!=null; } }
        public bool Tutorial { get; private set; }
        public bool TutorialDone { get; private set; }
        WorldPack pack;
        WorldPack.MapData scene;
        readonly WorldPack.Tile[] cells=new WorldPack.Tile[256];
        readonly List<Actor> targets=new List<Actor>();
        readonly List<Actor> spentTraps=new List<Actor>();
        readonly List<int> remove=new List<int>();
        readonly HashSet<int> loaded=new HashSet<int>(),cleared=new HashSet<int>();
        readonly Dictionary<int,byte[]> chart=new Dictionary<int,byte[]>();
        public int MappedTile(int x,int y) {
            byte[] block;
            if(!chart.TryGetValue(Cell(x>>4,y>>4),out block)) return -1;
            int id=block[(y&15)*16+(x&15)];
            return id==255?-1:id;
        }
        readonly Dictionary<int,int> origins=new Dictionary<int,int>();
        readonly int[] store=new int[8];
        readonly Dictionary<int,int> records=new Dictionary<int,int>();
        int bx,by,region,banked,realmKills;
        float think,spawnClock,concealed,hazardClock;
        Actor chest;
        static readonly int[] Coast={0x600,0x601,0x602,0x603,0x604,0x685};
        static readonly int[] Plains={0x60a,0x614,0x617,0x953,0x945};
        static readonly int[] Mountains={0x652,0x654,0x655,0x659};

        // Save progress separately from the character so death cannot erase the Vault.
        public static int LocalRoster(string save,Account a) {
            if(save.StartsWith("2,")) return 0x30e;
            string[] f=save.Split(';');
            if((f.Length!=6&&f.Length!=7)||f[0]!="3") return 0;
            int type;
            if(!int.TryParse(f[1],out type)) return 0;
            foreach(string pair in f[4].Split(',')) {
                string[] kv=pair.Split('=');int id,level;
                if(kv.Length==2&&int.TryParse(kv[0],out id)&&int.TryParse(kv[1],out level)) a.BestLevel[id]=level;
            }
            return type;
        }
        public Island(Types types,WorldPack data,string saved,int playerType,bool training,int seed=0) {
            this.types=types;pack=data;Tutorial=training;Self=1;
            random=seed==0?new Random():new Random(seed);
            hero=new Actor(Self,training?0x30e:playerType,types.Get(training?0x30e:playerType));
            hero.Name=training?"Student":"Adventurer";
            hero.HasFame=true;
            for(int i=0;i<8;i++) store[i]=-1;
            if(training) saved="";
            var a=new Account();int previous=LocalRoster(saved,a);
            foreach(var p in a.BestLevel) records[p.Key]=p.Value;
            if(saved.StartsWith("3;")) {
                string[] fields=saved.Split(';');
                if(fields.Length!=6&&fields.Length!=7) throw new FormatException();
                string[] items=fields[3].Split(',');
                for(int i=0;i<8;i++) {
                    int item=int.Parse(items[i]);
                    if(item>=0&&item!=Compass&&types.Get(item).Slot>0) store[i]=item;
                }
                banked=int.Parse(fields[5]);saved=fields[2];
                if(fields.Length==7&&ValidHeroName(fields[6])) hero.Name=fields[6];
            }
            if(previous!=hero.Type||!Load(saved)) {
                WorldPack.Starter st=pack.Heroes[hero.Type];
                hero.Stat[7]=1;hero.Stat[8]=st.Weapon;hero.Stat[9]=st.Ability;hero.Stat[12]=0xa22;
            }
            Visit(training?WorldPack.Lesson:WorldPack.Hub);
        }
        static bool ValidHeroName(string value) {
            if(String.IsNullOrEmpty(value)||value.Length>7) return false;
            foreach(char ch in value) if(!(ch>='a'&&ch<='z'||ch>='A'&&ch<='Z'||ch>='0'&&ch<='9'||ch=='['||ch==']')) return false;
            return true;
        }
        string SaveLocal() {
            if(Tutorial) return "";
            if(chest!=null) Array.Copy(chest.Stat,8,store,0,8);
            int old;
            records.TryGetValue(hero.Type,out old);
            records[hero.Type]=Math.Max(old,hero.Stat[7]);
            var levels=new List<string>();
            foreach(var p in records) levels.Add(p.Key+"="+p.Value);
            string[] items=new string[8];for(int j=0;j<8;j++) items[j]=store[j].ToString();
            return "3;"+(Ended?0:hero.Type)+";"+SaveHero()+";"+String.Join(",",items)+";"+
                String.Join(",",levels.ToArray())+";"+(banked+(Ended?hero.Stat[57]:0))+
                (!Ended&&ValidHeroName(hero.Name)?";"+hero.Name:"");
        }
        void LocalStats() {
            int[] s=hero.Stat;
            var d=pack.Heroes[hero.Type];
            for(int i=0;i<8;i++) {
                int key=WorldPack.Stats[i];
                s[WorldPack.Boosts[i]]=0;
                s[key]=Math.Min(d.Limit[i],d.Value[i]+(s[7]-1)*d.Growth[i]/2);
            }
            for(int i=8;i<12;i++) {
                int[] bonus;if(!pack.Bonuses.TryGetValue(s[i],out bonus)) continue;
                for(int j=0;j<bonus.Length;j+=2) {
                    int index=Array.IndexOf(WorldPack.Stats,bonus[j]);
                    if(index<0) continue;
                    s[bonus[j]]+=bonus[j+1];
                    s[WorldPack.Boosts[index]]+=bonus[j+1];
                }
            }
            s[5]=50+100*(s[7]-1);s[39]=banked;s[58]=20;
            hero.Life=Math.Min(hero.Life,s[0]);hero.Mana=Math.Min(hero.Mana,s[3]);
        }
        void Visit(int map) {
            if(chest!=null) Array.Copy(chest.Stat,8,store,0,8);
            chest=null;region=map;Area=map==0?Nexus:map==1?Realm:Cave;
            scene=pack.Maps[map];Width=scene.W;Height=scene.H;Map=WorldPack.Names[map];
            Actors.Clear();Actors.Add(Self,hero);Tiles.Clear();Bolts.Clear();Labels.Clear();Impacts.Clear();
            dead.Clear();blocked.Clear();walls.Clear();cover.Clear();origins.Clear();cleared.Clear();
            loaded.Clear();chart.Clear();targets.Clear();Quest=-1;counter=10;think=spawnClock=fireDelay=Hurt=0;
            Messages.Clear();ChatLog.Clear();Scroll=0;concealed=0;
            int start=scene.Starts[map==WorldPack.Land?random.Next(scene.Starts.Length):0];
            hero.Place((start&65535)+.5f,(start>>16)+.5f);hero.FaceX=1;hero.FaceY=0;
            Stats();
            if(map==WorldPack.Hub||map==WorldPack.Lesson) {hero.Life=hero.Stat[0]; hero.Mana=hero.Stat[3];}
            bx=by=-99;UpdateBlocks();
            if(map==WorldPack.Hub) {
                Add(Realm,77,68,"Realm");Add(Realm,77,37,"Realm");
                Say("Nexus  /  Enter the Realm through the northern portal.");
            } else if(map==WorldPack.Vault) {
                chest=Add(0x504,20,51,"Vault Chest");
                Array.Copy(store,0,chest.Stat,8,8);Say("Vault  /  Items in this chest survive death.");
            } else if(map==WorldPack.Land) {
                realmKills=0;Say("Realm  /  Defeat monsters to open dungeon portals.");
                Populate();
            } else Say(Map);
            Dirty=true;
        }
        void Portal(Actor door) {
            if(door==null) { Say("Move closer to a portal");return; }
            if(door.Type==0x72f) { Say("Guilds are available online.");return; }
            if(Tutorial&&door.Type==0x71c) {TutorialDone=true;return;}
            switch(door.Type) {
                case Realm: case 0x71c: Visit(WorldPack.Land);break;
                case 0x720: Visit(WorldPack.Vault);break;
                case Cave: Visit(WorldPack.Pirate);break;
                case 0x71a: Visit(WorldPack.Lair);break;
                case 0x71e: Visit(WorldPack.Kitchen);break;
                case 0xd7b: Visit(WorldPack.Chamber);break;
                default: Visit(WorldPack.Hub);break;
            }
        }
        void UpdateBlocks() {
            int x=(int)hero.X>>4,y=(int)hero.Y>>4;
            if(x==bx&&y==by) return;
            bx=x;by=y;
            remove.Clear();
            foreach(int k in loaded) if(Math.Abs((k&65535)-x)>1||Math.Abs((k>>16)-y)>1) remove.Add(k);
            foreach(int k in remove) {
                loaded.Remove(k);
                for(int i=0;i<256;i++) {
                    int p=Cell(((k&65535)<<4)+i%16,((k>>16)<<4)+i/16);
                    Tiles.Remove(p);walls.Remove(p);blocked.Remove(p);cover.Remove(p);
                }
            }
            remove.Clear();
            foreach(Actor a in Actors.Values) {
                int pos;
                if(a==hero||a==chest) continue;
                if(!origins.TryGetValue(a.Id,out pos)) {
                    if(a.Kind.Portal&&region==WorldPack.Hub) continue;
                    pos=Cell((int)a.X,(int)a.Y);
                }
                if(!loaded.Contains(Cell((pos&65535)>>4,pos>>20))) remove.Add(a.Id);
            }
            foreach(int id in remove) { Actors.Remove(id);origins.Remove(id); }
            for(int j=Math.Max(0,y-1);j<=y+1&&j*16<Height;j++)
            for(int i=Math.Max(0,x-1);i<=x+1&&i*16<Width;i++) {
                if(!loaded.Add(Cell(i,j))) continue;
                pack.Block(scene,i,j,cells);
                byte[] visited;
                if(!chart.TryGetValue(Cell(i,j),out visited)) chart[Cell(i,j)]=visited=new byte[256];
                for(int k=0;k<256;k++) {
                    visited[k]=(byte)cells[k].Ground;
                    int tx=i*16+k%16,ty=j*16+k/16;
                    if(tx>=Width||ty>=Height) continue;
                    int p=Cell(tx,ty);var cell=cells[k];
                    Tiles[p]=cell.Ground;
                    if(cell.Type==0||cleared.Contains(p)) continue;
                    Actor a=Add(cell.Type,tx,ty,cell.Name);
                    origins[a.Id]=p;a.Stat[2]=cell.Size==100?Actor.DefaultSize(a.Type):cell.Size;
                    if(a.Type==0x806) a.Stat[8]=0xa4f;
                }
            }
            RebuildTargets();
        }
        void RebuildTargets() {
            targets.Clear();Quest=-1;float best=900;
            foreach(Actor a in Actors.Values) if(a.Kind.Enemy&&a.Life>0) {
                targets.Add(a);
                float d=a.Distance2(hero.X,hero.Y);
                if(!a.Kind.Solid&&!IsLairTrap(a.Type)&&d<best) {Quest=a.Id;best=d;}
            }
        }
        void Populate() {
            if(region!=WorldPack.Land) return;
            // The coast, lowlands and mountains use different enemy pools.
            int count=targets.Count;
            for(int j=0;j<30&&count<15;j++) {
                int x=(int)hero.X+random.Next(-13,14),y=(int)hero.Y+random.Next(-13,14);
                if(hero.Distance2(x+.5f,y+.5f)<40||!Free(x+.5f,y+.5f)||types.Water[Ground(x,y)]) continue;
                pack.Block(scene,x>>4,y>>4,cells);
                int terrain=cells[(y&15)*16+(x&15)].Zone;
                int[] group=terrain==11?Coast:terrain==1||terrain==2?Mountains:Plains;
                int id=group[random.Next(group.Length)];
                if(!types.Get(id).Enemy) continue;
                Add(id,x,y);count++;
            }
            RebuildTargets();
        }
        const int LairBurst=0xda2,LairBlast=0xda3;
        static bool IsLairTrap(int type) { return type==LairBurst||type==LairBlast; }
        void Detonate(Actor trap) {
            // 123.5.1 Explode is centered on east, independent of the player's bearing.
            int count=trap.Type==LairBlast?6:1;
            Motion redFire=types.Shot(trap.Type,0);
            float gap=count==1?0:(Tau/4)/(count-1);
            for(int i=0;i<count;i++) {
                float angle=(i-(count-1)*.5f)*gap;
                Launch(trap.Id,bullet++,trap.X,trap.Y,angle,redFire,true,false,trap.Type);
            }
            trap.Life=0;
            EnemyHit(trap,null,true);
            spentTraps.Add(trap);
        }
        void RetireTraps() {
            // Wait until AI finishes iterating targets. A detonation removes the
            // map spawn without awarding kill credit or rolling for loot.
            foreach(Actor trap in spentTraps) {
                Actors.Remove(trap.Id);
#if !UNITY_XBOX360
                int key;
                if(Story!=null&&positions.TryGetValue(trap.Id,out key)) gone.Add(Global(key));
#endif
                RemoveLocalTarget(trap);
            }
            spentTraps.Clear();
        }
        void RemoveLocalTarget(Actor victim) {
            int pos;
            if(origins.TryGetValue(victim.Id,out pos)) {
                cleared.Add(pos);origins.Remove(victim.Id);
                blocked.Remove(pos);walls.Remove(pos);cover.Remove(pos);
            }
            targets.Remove(victim);if(Quest==victim.Id) Quest=-1;
        }
        void LocalKill(Actor victim,int x,int y) {
            RemoveLocalTarget(victim);
            if(victim.Kind.Solid||Tutorial) return;
            bool boss=victim.Type==King||victim.Type==0xd90||victim.Type==0x1740;
            hero.Stat[57]=Score/1000;
            if(boss||Kills==1||random.Next(4)==0) {
                var bag=Add(0x500,x,y,"Loot bag");
                int tier=Math.Min(11,1+hero.Stat[7]/3+(boss?3:0));
                int index=random.Next(4);
                bag.Stat[8]=pack.Loot(hero.Kind.Slots[index],index==1||index==3?tier/2:tier,random);
                bag.Stat[9]=random.Next(2)==0?0xa22:0xa23;
                if(boss) bag.Stat[10]=pack.Loot(hero.Kind.Slots[0],tier,random);
                Cue(-1,4);
            }
            if(boss) {Add(0x71d,x,y,"Nexus");Say("A Nexus portal has opened.");}
            if(region!=WorldPack.Land) return;
            realmKills++;
            if(realmKills%24==0) {Add(0xd7b,x,y,"Oryx's Chamber");Say("Oryx's Chamber has opened!");}
            else if(victim.Type==0x659||realmKills%12==0) Add(0x71a,x,y,"Undead Lair");
            else if(victim.Type==0x685||realmKills%5==0) Add(Cave,x,y,"Pirate Cave");
        }
        void ServerTick(float dt,int tile) {
            UpdateBlocks();
            concealed-=dt;think-=dt;spawnClock-=dt;hazardClock-=dt;
            if(spawnClock<=0) { spawnClock=3;RebuildTargets();Populate(); }
            if(tile>=0&&types.Hazard[tile]&&hazardClock<=0) {
                hazardClock=.5f;hero.Life=Math.Max(0,hero.Life-20);Hurt=.27f;
                if(hero.Life==0) Ended=Dirty=true;
            }
            if(think>0) return;
            think+=.05f;
            foreach(Actor a in targets) {
                if(a.Kind.Solid||a.Life<=0||a.Distance2(hero.X,hero.Y)>121||concealed>0) continue;
                Enemy(a,.05f);
            }
        }
        bool LocalAbility(int item,float x,float y) {
            if(hero.Type==0x30e) return false;
            float angle=(float)Math.Atan2(y-hero.Y,x-hero.X);
            int slot=types.Get(item).Slot;
            if(slot==5||slot==15) {
                int count=slot==5?5:1;
                for(int i=0;i<count;i++) Launch(Self,bullet++,hero.X,hero.Y,angle+(i-count/2)*.16f,types.Shot(item,0),false,true,item);
            } else if(hero.Type==0x300) concealed=4;
            else if(hero.Type==0x324) {
                if(hero.Distance2(x,y)<115&&Free(x,y)) hero.Place(x,y);
                concealed=1;
            } else if(hero.Type==0x310||hero.Type==0x31f) {
                hero.Life=Math.Min(hero.Stat[0],hero.Life+100);Label(hero,"Heal",0x71ff70);
            } else if(hero.Type==0x31d) {
                ApplyConditions(hero,hero.Stat[29]|1<<19);berserk=4;
            } else {
                bool hit=false;
                foreach(Actor a in targets) {
                    if(a.Kind.Solid||a.Distance2(x,y)>12||a.Life<=0) continue;
                    if(hero.Type==0x323) {a.Delay+=3;continue;}
                    int damage=Math.Min(100,a.Life);a.Life-=damage;hit=true;
                    Label(a,"-"+damage,0xff5555);EnemyHit(a,null,a.Life==0);
                    if(a.Life==0) dead.Add(a.Id);
                }
                if(hero.Type==0x321&&hit) hero.Life=Math.Min(hero.Stat[0],hero.Life+50);
            }
            return true;
        }
        float berserk;
    }
}
