using System;
using System.Collections.Generic;
using System.Globalization;

namespace Tide.Net {
    // Local Wizard campaign. All maps, characters and drops stay in memory.
    public sealed partial class Island : World {
        const int Nexus=0x712, Realm=0x704, Cave=0x717, Admiral=0x686, King=0x927;
        const float Tau=6.28318531f;
        public int Score,Kills,Area;
        public int Backdrop { get { return Area==Realm?0xb1:0x72; } }
        public bool Won,Dirty;
        readonly Types types;
        readonly Random random;
        readonly HashSet<int> blocked=new HashSet<int>(),cover=new HashSet<int>();
        readonly List<int> dead=new List<int>();
        readonly Actor hero;
        int counter=10,bullet;
        float elapsed,fireDelay,cooldown,health,mana;
        public Island(Types data,string saved="",int seed=0,bool survival=false) {
            Survival=survival;
            types=data; random=seed==0?new Random():new Random(seed);
            Self=1;
            hero=new Actor(Self,0x30e,types.Get(0x30e));
            if(survival||!Load(saved)) {
                int[] st=hero.Stat;
                st[0]=hero.Life=st[3]=hero.Mana=100;
                st[7]=1; st[5]=50; st[20]=st[26]=st[27]=12; st[22]=10; st[28]=15;
                st[8]=0xa97; st[9]=0xa2e; st[12]=0xa22;
                if(survival) AshCoast(); else Travel(Realm);
            } else Travel(Nexus);
        }
        public string Save() { return Portable?SaveLocal():SaveHero(); }
        string SaveHero() {
            if(Ended||Survival) return "";
            string s="2,"+Score+","+Kills+","+hero.Stat[7]+","+hero.Stat[6]+","+hero.Stat[57];
            for(int i=8;i<20;i++) s+=","+hero.Stat[i];
            return petItem==0?s:s+","+petItem;
        }
        bool Load(string text) {
            if(String.IsNullOrEmpty(text)) return false;
            string[] fields=text.Split(',');
            if((fields.Length!=18&&fields.Length!=19)||fields[0]!="2") return false;
            int pet=0;
            if(fields.Length==19&&(!Int32.TryParse(fields[18],out pet)||types.Get(pet).PetType==0||
                types.Get(pet).PetSize==0)) return false;
            int[] v=new int[18];
            for(int i=1;i<v.Length;i++) if(!Int32.TryParse(fields[i],NumberStyles.Integer,CultureInfo.InvariantCulture,out v[i])) return false;
            if(v[3]<1||v[3]>20||v[4]<0||v[5]<0||v[1]<0||v[2]<0) return false;
            for(int i=6;i<18;i++) if(v[i]!=-1 && (v[i]==Compass||types.Get(v[i]).Slot==0)) return false;
            Score=v[1]; Kills=v[2]; hero.Stat[7]=v[3]; hero.Stat[6]=Portable&&v[3]==20?0:v[4]; hero.Stat[57]=v[5]; Won=v[5]>0;
            for(int i=6;i<18;i++) hero.Stat[i+2]=v[i];
            if(pet!=0) SelectPet(pet);
            return true;
        }
        void Stats() {
            if(Portable) {LocalStats();return;}
            int[] s=hero.Stat;
            int n=s[7]-1;
            s[0]=100+22*n; s[3]=100+11*n; s[5]=50+100*n;
            s[20]=12+2*n; s[22]=10+n; s[28]=15+2*n; s[26]=12+n; s[27]=12+2*n;
            s[21]=s[10]==0xa5c?2:s[10]==0xa7e?3:s[10]==0xa5d?4:0;
            if(s[21]>=3) s[27]++;
            if(s[21]==4) s[3]+=10;
            int ring=s[11];
            if(Survival&&ring==Compass) { s[22]+=5;s[27]+=3; }
            if(ring==0xa24||ring==0xa25||ring==0xa26||ring==0xa4d) s[ring==0xa4d?28:20+ring-0xa24]+=3;
            hero.Life=Math.Min(hero.Life,s[0]); hero.Mana=Math.Min(hero.Mana,s[3]);
        }
        Actor Add(int type,int x,int y,string name="") {
            var a=new Actor(counter++,type,types.Get(type));
            a.Place(x+.5f,y+.5f); a.Name=name;
            a.Stat[0]=a.Life=Portable&&TutorialGun(type)?200:a.Kind.Hp;
            a.Stat[21]=a.Kind.Defense;
            IndexFloor(a);
            if(a.Kind.Solid) blocked.Add(Cell(x,y));
            if(a.Kind.Full) walls.Add(Cell(x,y));
            if(a.Kind.Cover) cover.Add(Cell(x,y));
            if(a.Kind.Enemy) a.Delay=.45f+(float)random.NextDouble();
            Actors.Add(a.Id,a); return a;
        }
        void Travel(int target) {
            Area=target; Actors.Clear(); Actors.Add(Self,hero);
            Quest=-1; Hurt=0; dead.Clear(); Tiles.Clear(); Messages.Clear();
            walls.Clear();floorFlags.Clear();ChatLog.Clear();Impacts.Clear();Scroll=0;
            Labels.Clear(); Bolts.Clear(); blocked.Clear(); cover.Clear();
            fireDelay=0; hero.Attack=hero.Walk=0; hero.FaceX=0; hero.FaceY=1;
            Stats();
            if(target==Nexus) {
                Map="Nexus"; Width=Height=27;
                hero.Life=hero.Stat[0]; hero.Mana=hero.Stat[3];
                hero.Place(13.5f,14.5f);
                for(int y=0;y<Height;y++) for(int x=0;x<Width;x++) {
                    int r=(x-13)*(x-13)+(y-13)*(y-13);
                    Tiles[Cell(x,y)]=r>85?0x72:r>70?0x73:(Math.Abs(x-13)<2||Math.Abs(y-13)<2)?0x79:0x18;
                    if(r==50 && x!=13 && y!=13) Add(0x121,x,y);
                    if(r==18) Add(0x18e,x,y);
                }
                Add(Realm,13,13,"Saltwind"); Say("Nexus  /  Step onto the realm portal");
            } else if(target==Realm) Beach();
            else Dungeon();
            Dirty=true;
        }
        void Beach() {
            Map="Saltwind"; Width=Height=49;
            hero.Place(24.5f,41.5f);
            for(int y=0;y<Height;y++) for(int x=0;x<Width;x++) {
                double r=Math.Sqrt((x-24)*(x-24)+(y-24)*(y-24))+.7*Math.Sin(.58*x)+.4*Math.Sin(.8*y);
                int tile=r>22?0xb1:r>21?0xb2:r>20?0xb3:r>19?0xbe:r>15.2?0xbd:
                    Math.Abs(x-24-Math.Round(Math.Sin(y*.5)*1.35))<1.3?0x79:r<6?0x56:random.Next(5)==0?0x46:0x48;
                Tiles[Cell(x,y)]=tile;
                if(x>=21&&x<=27 || y%5==0 || r>19 || r<3) continue;
                if(random.Next(19)==0) Add(r>12?0x18e:0x105,x,y);
            }
            Add(0x18e,20,40); Add(0x18e,28,39);
            Add(0x600,21,37); Add(0x601,28,37); Add(0x600,24,35);
            Add(0x602,22,32); Add(0x603,26,31);
            for(int i=0;i<54;i++) {
                int x=random.Next(5,44),y=random.Next(5,41);
                if(!Free(x+.5f,y+.5f)||Math.Abs(x-24)<4||Ground(x,y)>=0xb1&&Ground(x,y)<=0xb3) continue;
                Add(y>30?0x600+i%3:i%3==0?0x60a:0x603,x,y);
            }
            Add(0x60a,21,26); Add(0x60a,27,26);
            Quest=Add(Admiral,24,21,"Pirate Admiral").Id;
            Say("Saltwind  /  Find the Pirate Admiral");
            Say("Defeat him to open the Pirate Cave");
        }
        void Dungeon() {
            Map="Pirate Cave"; Width=25; Height=41;
            hero.Place(12.5f,35.5f);
            for(int y=0;y<Height;y++) for(int x=0;x<Width;x++) {
                int dx=Math.Abs(x-12);
                int width=y<=15?9:y>=21&&y<=29?6:2;
                int tile=y<2||y>37||dx>width?0x72:y<=15?0x18:0x1a;
                Tiles[Cell(x,y)]=tile;
                if(dx==width+1 || (y==1||y==38)&&dx<=width || (y==16||y==30||y==20)&&dx>2 && dx<(y==16?10:7))
                    Add(y%4==0?0x121:0x120,x,y);
                if(y==10&&dx==5||y==5&&dx==5) Add(0x121,x,y);
            }
            Add(0x600,11,29); Add(0x601,13,28);
            Add(0x60a,8,24); Add(0x60a,16,24); Add(0x686,12,20);
            Add(0x600,8,14); Add(0x601,16,14);
            Actor king=Add(King,12,7,"Dreadstump"); king.Stat[2]=150; Quest=king.Id;
            Say("Pirate Cave  /  Defeat Dreadstump");
        }
        bool Free(float x,float y) {
            if(x<0||y<0||x>=Width||y>=Height)return false;
            int tile=Ground((int)x,(int)y);
            return tile>=0 && (Portable?tile!=255:tile!=0xb1&&tile!=0xb2&&(Area!=Cave||tile!=0x72)) &&
                 types.Speed[tile]>0 && !blocked.Contains(Cell((int)x,(int)y)) && ClearOfWalls(x,y);
        }
        public override void Enter() {
            if(Survival||Ended) return;
            var door=Near(true);
#if !UNITY_XBOX360
            if(Story!=null) {StoryEnter(door);return;}
#endif
            if(Portable) {Portal(door);return;}
            if(door!=null) Travel(door.Type);
            else Say("Move closer to a portal");
        }
        public override void Home() {
#if !UNITY_XBOX360
            if(Story!=null){Ended=true;Result="Test stopped";return;}
#endif
            if(Survival||Area==Nexus||Ended) return;
            if(Tutorial) TutorialDone=true;
            else if(Portable) Visit(WorldPack.Hub);
            else Travel(Nexus);
        }
        bool Fits(Actor a,int s,int item) {
            if(a==null||s<0||s>=(a==hero?12:8)||a!=hero&&a!=Near(false)) return false;
            return item<0||a!=hero||s>=4||EquipmentSlot(types.Get(item))==s;
        }
        public override void Swap(Actor a,int from,Actor b,int to) {
            if(Ended||!Fits(a,from,-1)||!Fits(b,to,-1)) return;
            int x=a.Stat[8+from],y=b.Stat[8+to];
            if(!Fits(a,from,y)||!Fits(b,to,x)) { Say("This item does not fit"); return; }
            a.Stat[8+from]=y; b.Stat[8+to]=x;
            Cue(-1,7);
            Stats(); Dirty=true;
            RemoveEmptyBag(a!=hero?a:b!=hero?b:null);
        }
        public bool CanDrop {
            get {
#if !UNITY_XBOX360
                if(Story!=null)return false;
#endif
                return Portable&&!Ended;
            }
        }
        public void Drop(int index,int expected) {
            if(!CanDrop||index<0||index>=12||expected<0||hero.Stat[8+index]!=expected)return;
            Actor bag=Near(false);
            int slot=8;
            if(bag!=null&&bag!=chest&&loose.Contains(bag)) {
                while(slot<16&&bag.Stat[slot]>=0)slot++;
                if(slot==16) {Say("Move off the full bag to drop another item");return;}
            } else {
                bag=Leave(0x500,(int)hero.X,(int)hero.Y,"Loot bag");
                bag.Place(hero.X,hero.Y);
            }
            bag.Stat[slot]=expected;hero.Stat[8+index]=-1;
            Cue(-1,7);Stats();Dirty=true;
        }
        void RemoveEmptyBag(Actor bag) {
            if(bag==null||bag==chest) return;
            for(int i=8;i<16;i++) if(bag.Stat[i]>=0) return;
            int p;
            if(origins.TryGetValue(bag.Id,out p)) {cleared.Add(p);origins.Remove(bag.Id);}
            Actors.Remove(bag.Id);
            loose.Remove(bag);
        }
    }
}
