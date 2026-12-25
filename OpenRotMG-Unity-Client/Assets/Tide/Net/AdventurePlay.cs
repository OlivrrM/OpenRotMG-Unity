#if !UNITY_XBOX360
using System;
using System.Collections.Generic;
using Stamp=Tide.Net.Adventure.Stamp;

namespace Tide.Net {
    public sealed partial class Island {
        public Adventure Story {get;private set;}
        public int RoomIndex {get;private set;}
        public string Result="";
        Adventure.Zone room;
        int roomKills;
        float roomTime;
        readonly HashSet<int> switches=new HashSet<int>();
        readonly Dictionary<int,Stamp> setup=new Dictionary<int,Stamp>();
        readonly Dictionary<int,int> positions=new Dictionary<int,int>();
        readonly Dictionary<int,float> nextRule=new Dictionary<int,float>();
        readonly Dictionary<int,int> artTiles=new Dictionary<int,int>();
        readonly HashSet<int> gone=new HashSet<int>();
        readonly Dictionary<int,int[]> lootState=new Dictionary<int,int[]>();
        public int FloorLook(int x,int y) {
            int value;return artTiles.TryGetValue(Cell(x,y),out value)?value:-1;
        }
        public Island(Types t,WorldPack data,Adventure story,int start) {
            types=t;pack=data;Story=story;random=new Random(512);
            if(!data.Heroes.ContainsKey(story.Hero)) throw new FormatException("Unknown hero class");
            Self=1;hero=new Actor(1,story.Hero,t.Get(story.Hero));hero.Name="Explorer";hero.HasFame=true;
            Actors.Add(Self,hero);
            int[] s=hero.Stat;s[7]=story.Level;
            s[8]=pack.Heroes[story.Hero].Weapon;s[9]=pack.Heroes[story.Hero].Ability;
            for(int i=0;i<12;i++){
                int id=story.Gear[i];
                if(id>=0&&(i>=4||EquipmentSlot(t.Get(id))==i)) s[8+i]=id;
            }
            if(story.Cloth>=0)s[32]=story.Art[story.Cloth].Code(story.Cloth);
            if(story.Trim>=0)s[33]=story.Art[story.Trim].Code(story.Trim);
            LocalStats();hero.Life=s[0];hero.Mana=s[3];OpenRoom(start);
        }
        int Global(int key){return RoomIndex*262144+key;}
        void OpenRoom(int id) {
            if(room!=null) foreach(var p in positions) if(setup[p.Key].Category==Adventure.Bag) {
                Actor bag;
                if(!Actors.TryGetValue(p.Key,out bag)) gone.Add(Global(p.Value));
                else {int[] items=new int[8];Array.Copy(bag.Stat,8,items,0,8);lootState[Global(p.Value)]=items;}
            }
            room=Story.Rooms[id];RoomIndex=id;Map=room.Name;Width=room.Width;Height=room.Height;Area=Cave;
            Actors.Clear();Actors[Self]=hero;Tiles.Clear();Bolts.Clear();Impacts.Clear();Labels.Clear();SpellPixels.Clear();
            blocked.Clear();cover.Clear();walls.Clear();floorFlags.Clear();targets.Clear();dead.Clear();artTiles.Clear();positions.Clear();
            setup.Clear();nextRule.Clear();roomTime=think=0;roomKills=0;hero.Place(room.X+.5f,room.Y+.5f);
            for(int i=0;i<room.Floor.Length;i++){
                int tile=room.Floor[i],key=Cell(i%Width,i/Width);
                if(tile>=256){artTiles[key]=tile-256;tile=Story.Art[tile-256].Base;}
                Tiles[key]=tile;
            }
            foreach(var m in room.Marks){
                int i=m.Key&65535;Stamp t=m.Value;
                if(t.Category==Adventure.Rule||gone.Contains(Global(m.Key))) continue;
                int type=t.Type;
                if(t.Category==Adventure.Bag) type=0x500;
                if(t.Category==Adventure.Portal&&!types.Get(type).Portal) type=0x717;
                if(t.Category==Adventure.Enemy&&!types.Get(type).Enemy) type=0x60a;
                if(t.Category==Adventure.Object&&(types.Get(type).Enemy||types.Get(type).Portal||types.Get(type).Player))continue;
                Actor a=Add(type,i%Width,i/Width,t.Text);
                positions[a.Id]=m.Key;setup[a.Id]=t;a.Stat[2]=t.Scale;a.Look=t.Art;
                if(t.HP>0) a.Stat[0]=a.Life=t.HP;
                if(t.Defense>=0)a.Stat[21]=t.Defense;
                if(t.Category==Adventure.Portal){
                    a.Stat[37]=1;if(a.Name=="")a.Name=Story.Rooms[t.Destination].Name;
                }
                if(t.Category==Adventure.Bag){
                    int[] items;if(!lootState.TryGetValue(Global(m.Key),out items))items=t.Items;
                    Array.Copy(items,0,a.Stat,8,8);
                }
            }
            if(!Free(hero.X,hero.Y)) {
                int n=0;
                for(;n<Width*Height;n++)if(Free(n%Width+.5f,n/Width+.5f)) break;
                if(n>=Width*Height)throw new FormatException("No walkable spawn in "+room.Name);
                hero.Place(n%Width+.5f,n/Width+.5f);
            }
            RebuildTargets();Say(Map);
        }
        void StoryEnter(Actor door) {
            Stamp data;
            if(door==null||!setup.TryGetValue(door.Id,out data))return;
            if(data.Signal!=0&&!switches.Contains(data.Signal)){Say("Locked. Activate signal "+data.Signal);return;}
            try {OpenRoom(data.Destination);}
            catch(FormatException e){Result=e.Message;Ended=true;}
        }
        void StoryKill(Actor a,int x,int y) {
            roomKills++;
            int id;if(positions.TryGetValue(a.Id,out id))gone.Add(Global(id));
            Stamp t;
            if(setup.TryGetValue(a.Id,out t)){
                if(t.Signal!=0)switches.Add(t.Signal);
                foreach(int item in t.Items) if(item>=0) {
                    Actor bag=Add(0x500,x,y,"Loot");Array.Copy(t.Items,0,bag.Stat,8,8);break;
                }
            }
            if(a.Kind.Solid)Unblock(x,y);
            RebuildTargets();
        }
        void Unblock(int x,int y){int k=Cell(x,y);blocked.Remove(k);walls.Remove(k);floorFlags.Remove(k);cover.Remove(k);}
        void StoryEnemy(Actor a,Stamp s,float dt) {
            float d=(float)Math.Sqrt(a.Distance2(hero.X,hero.Y));if(d>14||concealed>0)return;
            var recipe=Story.Blueprint(a.Type);
            bool phase=recipe!=null&&a.Life*100L<=a.Stat[0]*(long)recipe.Values[16]&&recipe.Values[16]>0;
            int mode=phase?recipe.Values[17]:s.AI;
            float ang=(float)Math.Atan2(hero.Y-a.Y,hero.X-a.X),dir=ang;
            float v=s.Speed*.1f;
            if(mode==0&&s.Damage==0&&recipe==null){Enemy(a,dt);return;}
            if(mode==2||mode==4)v=0;
            else if(mode==3)dir+=d>5?.7f:d<3?2.2f:1.57f;
            else if(mode==5)v=d<5?-v:d<7?0:v;
            else if(mode==6)dir=(int)roomTime%4<2?0:3.14159f;
            else if(d<.75f)v=0;
            Move(a,(float)Math.Cos(dir)*v*dt,(float)Math.Sin(dir)*v*dt);
            a.Delay-=dt;if(a.Delay>0||d>11)return;
            Motion raw=types.Shot(a.Type,0);
            int damage=s.Damage>0?s.Damage:Math.Max(8,raw.High);
            if(mode==1&&d>.95f)return;
            if(mode==1){hero.Life=Math.Max(0,hero.Life-Math.Max(1,damage-hero.Stat[21])); Hurt=.27f;}
            else {
                var shot=new Motion { Low=damage,High=damage,Life=1.8f,Speed=7,Flags=raw.Flags };
                if(recipe!=null)shot=recipe.Projectile(damage);
                int count=phase?recipe.Values[18]:s.Count;
                float arc=s.Spread>=360?Tau/count:s.Spread*Tau/(360*Math.Max(1,count-1));
                if(recipe!=null)ang+=recipe.Values[19]*elapsed*.01745329f;
                for(int i=0;i<count&&Bolts.Count<800;i++)
                    Launch(a.Id,bullet++,a.X,a.Y,ang+(i-(count-1)*.5f)*arc,shot,true,false,a.Type);
            }
            a.Delay=s.Delay*(phase?.06f:.1f);a.Aim(ang);
        }
        int FindItem(int id,bool worn) {
            if(id<0)return -1;
            for(int i=8;i<(worn?12:20);i++)if(hero.Stat[i]==id)return i;
            return -1;
        }
        void Volley(Stamp s,int x,int y){
            if(!types.Get(s.Type).Enemy)return;
            float dir=(float)Math.Atan2(hero.Y-y-.5f,hero.X-x-.5f);
            float arc=s.Spread*Tau/(360*Math.Max(1,s.Spread==360?s.Count:s.Count-1));
            for(int j=0;j<s.Count&&Bolts.Count<800;j++)
                Launch(0,bullet++,x+.5f,y+.5f,dir+(j-(s.Count-1)*.5f)*arc,types.Shot(s.Type,0),true,false,s.Type);
        }
        void StoryStep(float dt,bool hazardous) {
            for(int i=1;i<timedEffects.Length;i++)if(timedEffects[i]>0&&(timedEffects[i]-=dt)<=0) hero.Stat[29]&=~(1<<(i-1));
            roomTime+=dt;hazardClock-=dt;concealed-=dt;think-=dt;
            if(hazardous&&hazardClock<=0){hazardClock=.5f;hero.Life=Math.Max(0,hero.Life-20);Hurt=.27f;}
            if(hero.Life<=0){Ended=true;return;}
            if(think>0)return;
            think=.05f;
            foreach(var enemy in targets){
                if(enemy.Life<=0||enemy.Kind.Solid||enemy.Distance2(hero.X,hero.Y)>196)continue;
                Stamp s;if(setup.TryGetValue(enemy.Id,out s))StoryEnemy(enemy,s,.05f);
                else if(concealed<=0)Enemy(enemy,.05f);
            }
            int budget=32;
            foreach(var p in room.Marks){
                Stamp s=p.Value;if(s.Category!=Adventure.Rule)continue;
                float next;if(nextRule.TryGetValue(p.Key,out next)&&roomTime<next)continue;
                int i=p.Key&65535,x=i%Width,y=i/Width;
                if(s.When==0&&hero.Distance2(x+.5f,y+.5f)>s.Radius*s.Radius+.05f||
                   s.When==2&&roomTime<s.Radius||s.When==3&&roomKills<s.Radius||
                   s.When==4&&targets.Count!=0||s.When==5&&!switches.Contains(s.Signal)||
                   s.When==6&&roomTime<Math.Max(1,s.Radius)||s.When==7&&hero.Life*100L>=s.Radius*(long)hero.Stat[0]||
                   (s.When==8||s.When==9)&&FindItem(s.HP-1,s.When==9)<0||
                   s.When==10&&hero.Stat[7]<s.Radius||s.When==11&&switches.Contains(s.Signal))continue;
                nextRule[p.Key]=s.When==6?roomTime+Math.Max(1,s.Radius):float.MaxValue;
                if(s.Text.Length>0) {Say(s.Text);Label(hero,s.Text,0xffe69a);}
                int tx=s.TX,ty=s.TY;
                switch(s.Action) {
                  case 1:
                    if(types.Get(s.Type).Enemy)for(int j=0;j<Math.Min(24,s.Amount)&&targets.Count<200;j++){
                        int bx=x+(j%5)-Math.Min(2,s.Amount/2),by=y+j/5;
                        if(Free(bx+.5f,by+.5f)) {
                            Actor spawn=Add(s.Type,bx,by);targets.Add(spawn);
                            var blueprint=Story.Blueprint(s.Type);
                            if(blueprint!=null){setup[spawn.Id]=blueprint.Place(s.Type);spawn.Look=blueprint.Art;}
                        }
                    }break;
                  case 2:for(int l=12;l<20;l++)if(hero.Stat[l]<0){hero.Stat[l]=s.Type;break;}break;
                  case 3:hero.Life=Math.Min(hero.Stat[0],hero.Life+s.Amount);break;
                  case 4:hero.Life=Math.Max(0,hero.Life-s.Amount);Hurt=.27f;break;
                  case 5:if(Free(tx+.5f,ty+.5f))hero.Place(tx+.5f,ty+.5f);break;
                  case 6:
                    if(!room.Inside(tx,ty))break;
                    int cell=room.Key(tx+ty*Width,1);
                    foreach(var pair in positions)if(pair.Value==cell){gone.Add(Global(cell));Actors.Remove(pair.Key);Unblock(tx,ty);}
                    break;
                  case 7:switches.Add(s.Amount);break;
                  case 8:Won=Ended=true;Result=s.Text.Length>0?s.Text:"Adventure complete!";return;
                  case 9:hero.Mana=Math.Min(hero.Stat[3],hero.Mana+s.Amount);break;
                  case 10:
                    if(!room.Inside(tx,ty))break;
                    int key=Cell(tx,ty);
                    if(s.Type<253){Tiles[key]=s.Type;artTiles.Remove(key);}
                    else if(s.Type>=256&&s.Type-256<Story.Art.Count){
                        artTiles[key]=s.Type-256;Tiles[key]=Story.Art[s.Type-256].Base;
                    }
                    break;
                  case 12:switches.Remove(s.Amount);break;
                  case 13:
                    if(s.Amount>0&&s.Amount<Adventure.EffectIds.Length){
                        int effect=Adventure.EffectIds[s.Amount];timedEffects[effect]=s.Delay*.1f;
                        ApplyConditions(hero,hero.Stat[29]|(1<<(effect-1)));
                    }
                    break;
                  case 14:Volley(s,x,y);break;
                  case 15:
                    foreach(var enemy in targets){
                        Stamp baseAI;
                        if(enemy.Type==s.Type&&setup.TryGetValue(enemy.Id,out baseAI)){
                            var change=baseAI.Copy();change.AI=s.AI;change.Count=s.Count;change.Spread=s.Spread;
                            setup[enemy.Id]=change;
                        }
                    }
                    break;
                  case 16:
                    int slot=FindItem(s.Type,false);if(slot>=0){hero.Stat[slot]=-1;LocalStats();}break;
                  case 17:room.X=x;room.Y=y;break;
                  case 11:if(Actors.Count<3200){var bag=Add(0x500,x,y,"Loot");Array.Copy(s.Items,0,bag.Stat,8,8);}break;
                }
                if(--budget<=0)break;
            }
            if(hero.Life<=0) Ended=true;
        }
    }
}
#endif
