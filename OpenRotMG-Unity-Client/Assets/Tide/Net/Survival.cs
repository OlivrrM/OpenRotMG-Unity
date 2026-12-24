using System;
using System.Collections.Generic;

namespace Tide.Net {
    public sealed partial class Island {
        public const int Compass=0x10000; // outside the unsigned 16-bit network type space
        public readonly bool Survival;
        public const int CampCount=8;
        public int Camps,Wave;
        public float Seconds { get { return elapsed; } }
        readonly Actor[] supplies=new Actor[CampCount];
        readonly int[] camps=new int[CampCount];
        readonly bool[] visited=new bool[CampCount];
        readonly HashSet<int> explored=new HashSet<int>();
        int lastCell=-1;
        float nextHorde=8;
        public bool Seen(int x,int y) { return !Survival||explored.Contains(Cell(x,y)); }
        public int CompassGoal {
            get {
                int best=Cell(44,44); float distance=float.MaxValue;
                for(int i=0;i<CampCount;i++) if(!visited[i]) {
                    float d=hero.Distance2((camps[i]&65535)+.5f,(camps[i]>>16)+.5f);
                    if(d<distance) { distance=d; best=camps[i]; }
                }
                return best;
            }
        }
        void AshCoast() {
            Map="Ash Coast"; Width=Height=89; Actors.Add(Self,hero);
            hero.Place(44.5f,44.5f); hero.Name="Castaway"; hero.Stat[12]=-1;
            Stats();
            double phase=random.NextDouble()*Tau;
            // The eight spokes are guaranteed safe routes across the inlets.
            for(int y=0;y<Height;y++) for(int x=0;x<Width;x++) {
                double a=x-44,b=y-44,r=Math.Sqrt(a*a+b*b);
                double h=Math.Sin(x*.18+phase)+Math.Cos(y*.24)+Math.Sin(.31*(x+y)+phase);
                int ground=r>41+h?0xb1:r>39+h?0xb2:r>37+h?0xb3:h<-1.6?0x72:h<-1.1?0xbe:h>.6?0x46:0x48;
                Tiles[Cell(x,y)]=ground;
            }
            for(int i=0;i<CampCount;i++) {
                double angle=phase+Tau*i/CampCount+.21*(random.NextDouble()-.5);
                int range=random.Next(24,35);
                int tx=44+(int)Math.Round(Math.Cos(angle)*range),ty=44+(int)Math.Round(Math.Sin(angle)*range);
                camps[i]=Cell(tx,ty);
                double bend=random.NextDouble()*8-4;
                for(int t=0;t<=range*2;t++) {
                    double u=t/(2.0*range),curve=bend*Math.Sin(Math.PI*u);
                    int x=44+(int)Math.Round((tx-44)*u-curve*Math.Sin(angle));
                    int y=44+(int)Math.Round((ty-44)*u+curve*Math.Cos(angle));
                    int reach=t==range*2?3:1;
                    for(int dx=-reach;dx<=reach;dx++) for(int dy=-reach;dy<=reach;dy++) {
                        int key=Cell(x+dx,y+dy);
                        Tiles[key]=reach==3?0x18:Tiles[key]==0x72?0x79:0xbd;
                    }
                }
                Actor cache=supplies[i]=Add(0x500,tx,ty,"Supply cache");
                cache.Stat[8]=0xa22; cache.Stat[9]=0xa23;
                cache.Stat[10]=i%3==0?0xa99:i%3==1?0xa5d:0xad4;
                cache.Stat[11]=i%2==0?0xa25:0xa9a;
                Add(0x723,tx-2,ty-2);
                Add(0x724,tx+2,ty-1);
                for(int j=0;j<3;j++) Undead(tx-2+j*2,ty+2,j==1);
            }
            for(int i=0;i<550;i++) {
                int x=random.Next(3,86),y=random.Next(3,86),tile=Ground(x,y);
                if((tile==0x48||tile==0x46)&&hero.Distance2(x,y)>42&&Free(x+.5f,y+.5f))
                    Add(i%6==0?0x723:i%3==0?0x105:0x18e,x,y);
            }
            for(int y=41;y<=47;y++) for(int x=41;x<=47;x++) Tiles[Cell(x,y)]=0x79;
            Add(0x1c7,44,43);
            Actor starter=Add(0x500,44,45,"Salvage");
            starter.Stat[8]=0xa22; starter.Stat[9]=0xa5c;
            Say("Follow the trails. Scout three camps to earn the Cinder Compass.");
            Say("Search all eight camps, then return to the fountain.");
            Explore();
        }
        void Undead(int x,int y,bool heavy) {
            Actor a=Add(heavy?0xe43:0xe42,x,y);
            a.Life=a.Stat[0]=(heavy?82:34)+Wave*5;
            a.Stat[21]=heavy?3:0; a.Stat[2]=heavy?122:88;
        }
        void Explore() {
            int x=(int)hero.X,y=(int)hero.Y;
            if(Cell(x,y)!=lastCell) {
                lastCell=Cell(x,y);
                for(int i=-9;i<=9;i++) for(int j=-9;j<=9;j++)
                    if(i*i+j*j<=81) explored.Add(Cell(x+i,y+j));
                for(int i=0;i<CampCount;i++) if(!visited[i]&&hero.Distance2((camps[i]&65535)+.5f,(camps[i]>>16)+.5f)<6.25f) {
                    visited[i]=true; Camps++; Score+=100;
                    Label(hero,"Camp "+Camps+" / 8",0xffce62);
                    if(Camps==3) {
                        supplies[i].Stat[12]=Compass;
                        Cue(-1,4);
                        Say("Cinder Compass earned! Equip it from this supply cache.");
                    } else Say(Camps==8?"Return to the central fountain!":"Camp secured. Search the supply cache.");
                }
                if(Camps==8&&hero.Distance2(44.5f,43.5f)<4) {
                    Won=Ended=true; Score+=500; return;
                }
            }
            if(elapsed<nextHorde) return;
            Wave++; nextHorde=elapsed+Math.Max(9,20-Wave);
            int live=0;
            foreach(Actor a in Actors.Values) if(a.Kind.Enemy) live++;
            int want=Math.Min(72-live,Math.Min(14,3+Wave));
            double direction=random.NextDouble()*Tau;
            for(int i=0;i<60&&want>0;i++) {
                double ang=direction+i*2.4;
                int tx=x+(int)Math.Round(9*Math.Cos(ang)),ty=y+(int)Math.Round(9*Math.Sin(ang));
                if(!Free(tx+.5f,ty+.5f)) continue;
                Undead(tx,ty,Wave>=3&&random.Next(5)==0); want--;
            }
            Say("Horde "+Wave+" approaches!");
        }
        void Chase(Actor a,float dt,float dist) {
            bool heavy=a.Type==0xe43;
            if(dist>13) return;
            float dir=(float)Math.Atan2(hero.Y-a.Y,hero.X-a.X);
            if(dist>.67f) {
                float step=dt*((heavy?1.5f:2.1f)+Math.Min(1.8f,Wave*.12f));
                float x=a.X,y=a.Y;
                Move(a,step*(float)Math.Cos(dir),step*(float)Math.Sin(dir));
                if(x==a.X&&y==a.Y) {
                    dir+=a.Id%2==0?1.4f:-1.4f;
                    Move(a,step*(float)Math.Cos(dir),step*(float)Math.Sin(dir));
                }
            }
            a.Delay-=dt;
            if(dist>.85f||a.Delay>0||Ended) return;
            a.Delay=heavy?1.3f:.96f; a.Aim(dir);
            int damage=Math.Max(3,(heavy?24:11)+Wave-hero.Stat[21]);
            hero.Life=Math.Max(0,hero.Life-damage); hero.Flash=.11f; Hurt=.27f;
            Label(hero,"-"+damage,0xff5555);Cue(hero.Type,1);
            if(hero.Life==0) Ended=true;
        }
    }
}
