using System;

namespace Tide.Net {
    public sealed partial class Island {
        public override bool Shoot(float angle) {
#if !UNITY_XBOX360
            if(Story!=null&&hero.Condition(7))return false;
#endif
            int item=hero.Stat[8];
            if(fireDelay>0||Ended||item<0) return false;
            Kind k=types.Get(item);
            fireDelay=hero.ShotPeriod(k);
            Cue(item,10);
            hero.Aim(angle,fireDelay);
            float x=hero.X+.3f*(float)Math.Cos(angle),y=hero.Y+.3f*(float)Math.Sin(angle);
            for(int i=0;i<k.Shots;i++)
                Launch(Self,bullet++,x,y,angle+(i-(k.Shots-1)*.5f)*k.Arc,types.Shot(item,0),false,true,item);
            return true;
        }
        public override void Use(int index,float x,float y) {
            if(Ended||index<0||index>=12) return;
            int item=hero.Stat[8+index];
#if !UNITY_XBOX360
            if(Story!=null&&(index==1&&hero.Condition(2)||CustomUse(index,item,x,y)))return;
#endif
            if(index==1 && item>=0) {
                Kind k=types.Get(item);
                if(cooldown>0) return;
                if(hero.Mana<k.Cost) { Cue(-1,5); return; }
                hero.Mana-=k.Cost; cooldown=Math.Max(.2f,k.Cooldown);
                if(Portable&&LocalAbility(item,x,y)) return;
                for(int i=0;i<20;i++) Launch(Self,bullet++,x,y,Tau*i/20,types.Shot(item,0),false,true,item);
                hero.Aim((float)Math.Atan2(y-hero.Y,x-hero.X));

            } else if(item==0xa22 || item==0xa23) {
                int i=item==0xa22?1:4;
                int gain=Math.Min(100,hero.Stat[i-1]-hero.Stat[i]);
                if(gain<=0) return;
                Cue(-1,8);
                hero.Stat[i]+=gain; hero.Stat[8+index]=-1; Dirty=true;
                Label(hero,"+"+gain,i==1?0x6aff66:0x77bbff);
            }
        }
        void Kill(Actor a) {
            bool king=a.Type==King,admiral=a.Type==Admiral;
            int gain=king?240:admiral?65:a.Type==0x60a?22:10;
            if(Portable) gain=a.Kind.Solid?0:Math.Min(2000,Math.Max(5,a.Kind.Hp/10));
            Score+=gain; Kills++; Dirty=true;
            int[] s=hero.Stat; s[6]+=gain;
            if(s[7]<20 && s[6]>=s[5]) {
                s[6]-=s[5]; s[7]++; Stats();
                hero.Life=s[0]; hero.Mana=s[3];
                LevelUp(hero);
            } else Label(hero,"+"+gain+" XP",0x8bf451);
            Actors.Remove(a.Id);
            int x=(int)a.X,y=(int)a.Y;
#if !UNITY_XBOX360
            if(Story!=null){StoryKill(a,x,y);return;}
#endif
            if(Portable) {LocalKill(a,x,y);return;}
            if(Survival) {
                if(random.Next(7)==0&&Actors.Count<670) {
                    Actor cache=Add(0x500,x,y,"Supplies");
                    cache.Stat[8]=random.Next(2)==0?0xa22:0xa23;
                    Cue(-1,4);
                }
                return;
            }
            if(king||admiral||Kills==1||random.Next(3)==0) {
                Actor bag=Add(0x500,x,y,"Loot bag");
                Cue(-1,4);
                bag.Stat[8]=0xa22;
                bag.Stat[9]=king?0xa9a:admiral?0xa99:Kills==1?0xa5c:random.Next(2)==0?0xa98:0xa23;
                if(king||admiral) {
                    bag.Stat[10]=king?0xa5d:0xa7e;
                    bag.Stat[11]=king?0xad5:0xad4;
                    bag.Stat[12]=king?0xa4d:0xa25;
                } else if(random.Next(4)==0) bag.Stat[10]=0xa24+random.Next(3);
            }
            if(a.Id!=Quest) return;
            int at=Free(x+.5f,y-1.5f)?y-2:Free(x+.5f,y+2.5f)?y+2:y;
            Actor portal=Add(king?Nexus:Cave,x,at,king?"Nexus":"Pirate Cave");
            Quest=portal.Id;
            if(king) {
                Won=true; hero.Stat[57]++; Bolts.Clear();
                Say("Dreadstump defeated! Claim your loot");
                Say("Return through the Nexus portal");
            } else Say("Pirate Cave opened! Check the loot bag");
        }
        void Move(Actor a,float dx,float dy) {
            float x=a.X,y=a.Y;
            if(Free(x+dx,y)) a.X+=dx;
            if(Free(a.X,y+dy)) a.Y+=dy;
            a.Moved(a.X==x?0:dx,a.Y==y?0:dy); a.TargetX=a.X; a.TargetY=a.Y;
        }
        void Enemy(Actor a,float dt) {
            if(Portable&&IsLairTrap(a.Type)) {
                if(a.Distance2(hero.X,hero.Y)<=25&&!hero.Condition(13)) Detonate(a);
                return;
            }
            float d=(float)Math.Sqrt(a.Distance2(hero.X,hero.Y));
            if(Survival) { Chase(a,dt,d); return; }
            bool king=a.Type==King,melee=a.Type<=0x601;
            if(Portable) {king=king||a.Type==0xd90||a.Type==0x1740;melee=types.Shot(a.Type,0).High<=0;}
            if(d>(king?10:8)) return;
            float angle=(float)Math.Atan2(hero.Y-a.Y,hero.X-a.X);
            float speed=melee?(d>.85f?2.5f:0):d>4.5f?1.85f:d<2.5f?-.8f:0;
            float sway=(float)Math.Sin(elapsed*2+a.Id)*(king?1.5f:.6f);
            Move(a,dt*(float)(Math.Cos(angle)*speed-Math.Sin(angle)*sway),
                   dt*(float)(Math.Sin(angle)*speed+Math.Cos(angle)*sway));
            if((a.Delay-=dt)>0||melee&&d>2) return;
            if(Portable&&melee) {
                if(d<1.2f) {
                    hero.Life=Math.Max(0,hero.Life-Math.Max(2,Math.Min(50,a.Kind.Hp/15)-hero.Stat[21]));
                    Hurt=.27f;if(hero.Life==0) Ended=Dirty=true;
                }
                a.Delay=.6f;return;
            }
            bool burst=king && ((int)(elapsed*1.2f)%3!=0);
            int count=burst?12:king?5:a.Type==Admiral?3:1;
            int index=king&&!burst?1:0;
            for(int i=0;i<count;i++) {
                float dir=burst?elapsed*.7f+i*Tau/count:angle+(i-(count-1)*.5f)*.19f;
                Launch(a.Id,bullet++,a.X,a.Y,dir,types.Shot(a.Type,index),true,false,a.Type,index);
            }
            a.Aim(angle);
            a.Delay=king?(a.Life<350?.63f:.94f):melee?.8f:a.Type==Admiral?1.33f:1.7f;
        }
        void Damage(Actor a,Bolt b) {
            Motion p=b.Pattern;
            int baseDamage=random.Next(p.Low,Math.Max(p.Low,p.High)+1);
            if(b.Local && (Portable||types.Get(b.Source).Slot==17))
                baseDamage=(int)(baseDamage*(.5f+hero.Stat[20]/50f));
            int damage=Math.Max((baseDamage+6)/7,baseDamage-a.Stat[21]);
#if !UNITY_XBOX360
            if(Story!=null&&a==hero)ApplyCustomHit(b);
#endif
            a.Life=Math.Max(0,a.Life-damage); a.Flash=.11f; EnemyHit(a,b,a.Life==0);
            Label(a,"-"+damage,0xff5555);
            if(a==hero) { Hurt=.27f; if(hero.Life<=0) Ended=Dirty=true; }
            else if(a.Life==0) dead.Add(a.Id);
        }
        public override void Step(float dt,float dx,float dy) {
            if(Ended) return;
            Fade(dt); elapsed+=dt; fireDelay-=dt; cooldown-=dt;
            health+=dt*(1+hero.Stat[26]*.12f); mana+=dt*(.5f+hero.Stat[27]*.06f);
            hero.Life=Math.Min(hero.Stat[0],hero.Life+(int)health); health-=(int)health;
            hero.Mana=Math.Min(hero.Stat[3],hero.Mana+(int)mana); mana-=(int)mana;
            int tile=Ground((int)hero.X,(int)hero.Y);
            float dist=dt*(4+5.6f*hero.Stat[22]/75)*(tile>=0?types.Speed[tile]:1);
#if !UNITY_XBOX360
            if(Story!=null)dist*=hero.Condition(14)?0:hero.Condition(4)?.45f:1;
#endif
            Move(hero,dx*dist,dy*dist);
            if(Survival) { Explore(); if(Ended) return; }
            if(Portable) {
                if(berserk>0&&(berserk-=dt)<=0) hero.Stat[29]&=~(1<<19);
#if !UNITY_XBOX360
                if(Story!=null)StoryStep(dt,tile);else
#endif
                ServerTick(dt,tile);
                if(spentTraps.Count>0) RetireTraps();
                if(Ended)return;
            } else foreach(Actor a in Actors.Values) if(a.Kind.Enemy) Enemy(a,dt);
            for(int i=Bolts.Count-1;i>=0&&!Ended;i--) {
                Bolt b=Bolts[i]; float ox=b.X,oy=b.Y; b.Advance(dt);
                if(b.Age>=b.Pattern.Life || BlockedShot(b,ox,oy,cover)) {
                    Bolts.RemoveAt(i); continue;
                }
                if(b.Hostile) {
                    if(hero.Distance2(b.X,b.Y)<.25f) { Damage(hero,b); Bolts.RemoveAt(i); }
                } else if(Portable) {
                    foreach(Actor a in targets) {
                        if(a.Life<1||a.Distance2(b.X,b.Y)>.25f) continue;
                        Damage(a,b);Bolts.RemoveAt(i);break;
                    }
                } else foreach(Actor a in Actors.Values) {
                    if(!a.Kind.Enemy||a.Life<1||a.Distance2(b.X,b.Y)>.25f) continue;
                    Damage(a,b); Bolts.RemoveAt(i); break;
                }
            }
            foreach(int id in dead) Kill(Actors[id]);
            dead.Clear();
        }
    }
}
