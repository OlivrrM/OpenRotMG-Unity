using System;
using System.IO;
using System.Collections.Generic;

namespace Tide.Net {
    // Compile against the same simulation twice, with Workshop included and excluded.
    public sealed partial class Island {
        static int checkedCases,failed;
        static void Expect(bool ok,string name) {
            checkedCases++;
            if(!ok) { Console.WriteLine("FAIL "+name); failed++; }
        }
        static Island Make(Types t,WorldPack p,int type=0x30e) {
            return new Island(t,p,"",type,false,7);
        }
        static void CompanionTests(Types t,WorldPack p) {
            var w=Make(t,p);
            w.hero.Stat[12]=0x152d;w.hero.Stat[13]=0x1541;
            w.Use(4,0,0);
            Expect(w.companion.Type==0x162d&&w.companion.Stat[2]==60&&w.hero.Stat[12]==0x152d,"Elf summoned without consuming it");
            w.Use(5,0,0);
            Expect(w.companion.Type==0x162d,"shared generator cooldown");
            w.Visit(WorldPack.Vault);w.Step(.05f,0,0);
            Expect(w.Actors[w.companion.Id]==w.companion&&w.companion.Distance2(w.hero.X,w.hero.Y)<2,"pet follows through portals");
            w=new Island(t,p,w.Save(),w.hero.Type,false,7);
            w.Step(.05f,0,0);
            Expect(w.companion.Type==0x162d&&w.Actors.ContainsKey(w.companion.Id),"restore selected pet");
            w.Use(5,0,0);
            Expect(w.companion.Type==0x1641&&w.hero.Stat[13]==0x1541,"switch to Snowman");
            for(int i=0;i<205;i++) w.Step(.05f,0,0);
            w.Use(5,0,0);
            Expect(w.companion==null&&w.hero.Stat[13]==0x1541,"dismiss Snowman without consuming it");
        }
        static void FameTests(Types t,WorldPack p) {
            var w=Make(t,p);
            Expect(w.hero.Stat[57]==0&&w.hero.Stat[58]==20,"first class goal");
            int[] milestones={20,150,400,800,2000};
            for(int i=0;i<milestones.Length;i++) {
                int goal=milestones[i],next=i+1<milestones.Length?milestones[i+1]:-1;
                w.ShowFameGain=i>0;
                w.Score=goal*1000-1;
                w.hero.Stat[57]=goal-1;w.LocalStats();
                Expect(w.hero.Stat[58]==goal,"before fame goal "+goal);
                w.Kill(w.Add(0x600,76,70));
                Expect(w.hero.Stat[57]==goal&&w.hero.Stat[58]==next,"advance fame goal "+goal);
                Expect(w.Labels.Exists(label=>label.Reward&&label.Text=="+1 Fame"&&label.Target==w.hero)==(i>0),
                    "offline fame notification respects toggle "+goal);
                w=new Island(t,p,w.Save(),w.hero.Type,false,7);
                Expect(w.hero.Stat[57]==goal&&w.hero.Stat[58]==next,"restore fame goal "+goal);
                Expect(!w.Labels.Exists(label=>label.Reward),"no reward on reload "+goal);
            }
        }
        static void CombatTests(Types t,WorldPack p) {
            var w=Make(t,p);
            var h=w.hero;
            w.Visit(WorldPack.Lesson);
            foreach(int type in new int[]{0x802,0x804,0x805}) {
                var gun=w.Add(type,12,193);
                gun.Delay=0;
                w.Bolts.Clear();
                w.RebuildTargets();
                Expect(w.targets.Contains(gun)&&gun.Life>0&&w.Quest!=gun.Id,"active tutorial gun "+type);
                w.Enemy(gun,.05f);
                Expect(w.Bolts.Count==1&&gun.X==12.5f&&gun.Y==193.5f&&
                    Math.Abs(w.Bolts[0].Angle-(type==0x802?Tau/4:type==0x804?0:Tau/2))<.001f,
                    "fixed tutorial direction "+type);
                int hp=gun.Life;
                w.Damage(gun,new Bolt {Pattern=new Motion{Low=500,High=500}});
                Expect(hp==gun.Life,"invulnerable gun "+type);
            }
            w.Visit(WorldPack.Hub);
            h.Place(77.5f,68.5f);
            var a=w.Add(0x652,77,68);var b=w.Add(0x652,77,68);
            w.RebuildTargets();
            w.Launch(h.Id,1,h.X,h.Y,0,new Motion {Life=.5f,Speed=0,Flags=3,Low=10,High=10},false,true);
            int start=a.Life;
            w.Step(.01f,0,0);
            Expect(a.Life<start&&a.Life==b.Life&&w.Bolts.Count==1,"piercing shot hits both");
            start=a.Life;
            w.Step(.01f,0,0);
            Expect(a.Life==start&&b.Life==start,"piercing hit counted once");
            w.Damage(a,new Bolt{Pattern=new Motion {Low=10,High=10,Flags=32}});
            Expect(a.Life==start-10,"armor piercing bypasses defense");
            w.Visit(WorldPack.Hub);
            h.Place(77.5f,68.5f);
            var sailor=w.Add(0x600,77,73);
            for(int i=0;i<80;i++) w.Enemy(sailor,.05f);
            Expect(sailor.Distance2(h.X,h.Y)<8,"short range pirate closes in");
            w.Visit(WorldPack.Hub);
            h.Place(77.5f,68.5f);
            w.Tiles[Cell(77,68)]=0x70;
            h.X=77.99f;
            int life=h.Life;
            w.Step(.02f,1,0);
            Expect(h.X>=78&&h.Life==life,"leaving lava does not inflict delayed damage");
            h.Place(77.5f,68.5f);
            w.Add(0x153,77,68);
            w.Step(.02f,0,0);
            Expect(h.Life==life&&w.ProtectedFloor(77,68,Kind.StopsSink),"red floor over lava");
            w.Tiles[Cell(77,68)]=0x74;
            w.Affect(h,4,.15f);
            w.Step(.1f,1,0);
            Expect(h.Condition(4)&&Math.Abs(h.X-77.9f)<.001f,"portable Slowed displacement");
            w.Step(.1f,0,0);
            Expect(!h.Condition(4)&&h.MoveSpeed>4,"portable Slowed expires");
            w.Tiles[Cell(77,68)]=0xb2;
            Expect(w.Free(77.5f,68.5f)&&!w.Free(-.3f,68.5f),"walkable shallows and bounds");
            w.Visit(WorldPack.Hub);
            w.Kill(w.Add(0x1740,77,68));
            Expect(h.Stat[7]>2&&h.Stat[6]<h.Stat[5],"boss XP carries through multiple levels");
            int score=w.Score,kills=w.Kills;
            w.Kill(w.Add(0x163,76,70));
            Expect(w.Score==score&&w.Kills==kills&&!w.blocked.Contains(Cell(76,70)),"breakable walls clear without monster credit");
            w=Make(t,p,0x31e);
            w.Use(1,77,68);
            Expect(w.Bolts.Count==t.Get(w.hero.Stat[9]).Shots,"shield uses actual projectile count");
        }
        static void TravelTests(Types t,WorldPack p) {
            var w=Make(t,p);
            var h=w.hero;
            w.Visit(WorldPack.Pirate);
            int x=(int)h.X,y=(int)h.Y;
            w.Kill(w.Add(King,x,y));
            var bag=w.Near(false);var portal=w.Near(true);
            Expect(bag!=null&&portal!=null,"boss opens portal and drops items");
            int prize=bag.Stat[8];
            h.Place(1.5f,1.5f);w.UpdateBlocks();
            Expect(!w.Actors.ContainsKey(bag.Id),"distant loot leaves active set");
            h.Place(x+.5f,y+.5f);w.UpdateBlocks();
            Expect(w.Near(false)==bag&&bag.Stat[8]==prize&&w.Actors.ContainsKey(portal.Id),"loot and portal restored on return");
            w.Swap(bag,0,h,4);
            h.Place(1.5f,1.5f);w.UpdateBlocks();
            h.Place(x+.5f,y+.5f);w.UpdateBlocks();
            Expect(w.Near(false)==bag&&bag.Stat[8]==0xa22&&h.Stat[12]==prize,"partially looted bag does not refill");
            for(int i=0;i<7;i++) if(bag.Stat[8+i]>=0)w.Swap(bag,i,h,5+i);
            h.Place(1.5f,1.5f);w.UpdateBlocks();
            h.Place(x+.5f,y+.5f);w.UpdateBlocks();
            Expect(w.Near(false)==null,"empty bags stay removed");
            w=Make(t,p);
            w.Visit(WorldPack.Vault);
            w.hero.Place(20.5f,51.5f);
            w.Swap(w.hero,4,w.chest,0);w.Home();
            w.hero.Stat[57]=42;w.hero.Stat[7]=20;
            w.Damage(w.hero,new Bolt{Pattern=new Motion {Low=9999,High=9999}});
            string lost=w.Save();var account=new Account();
            Expect(w.Ended&&LocalRoster(lost,account)==0&&account.BestLevel[0x30e]==20&&w.Save()==lost,"death clears hero once, keeps class record");
            var next=new Island(t,p,lost,0x310,false,7);
            next.Visit(WorldPack.Vault);
            Expect(next.chest.Stat[8]==0xa22&&next.hero.Stat[39]==42&&next.hero.Stat[7]==1,"chest and fame survive death");
            next.hero.Stat[7]=20;next.hero.Stat[6]=1000001;
            var resumed=new Island(t,p,next.Save(),0x310,false,7);
            Expect(resumed.hero.Stat[7]==20,"high XP character can reload");
        }
        static void PotionTests(Types t,WorldPack pack) {
            var w=Make(t,pack);var h=w.hero;
            h.Stat[0]=h.Stat[3]=400;h.Life=h.Mana=25;
            h.Stat[12]=0x707;h.Stat[13]=0xaec;
            w.Use(t.Potions(h,false).Slot,0,0);
            Expect(h.Life==175&&h.Mana==25&&h.Stat[12]==-1,"Ichor restores 150 HP");
            w.Use(t.Potions(h,true).Slot,0,0);
            Expect(h.Mana==225&&h.Life==175&&h.Stat[13]==-1,"Greater Magic restores 200 MP");
            h.Stat[12]=0xb14;h.Stat[13]=0xb18;
            for(int left=7;left>0;left--) {
                h.Life=350;h.Mana=100;
                w.Use(t.Potions(h,false).Slot,0,0);w.Use(t.Potions(h,true).Slot,0,0);
                Expect(h.Life==400&&h.Mana==225&&t.Potions(h,false).Doses==left-1&&t.Potions(h,true).Doses==left-1,
                    "elixirs cap recovery and spend only one dose");
            }
            Expect(h.Stat[12]==-1&&h.Stat[13]==-1,"elixirs leave empty slots after final dose");
        }
        static void InventoryAndEffects(Types t,WorldPack pack) {
            var w=Make(t,pack);
            var h=w.hero;
            w.Drop(4,0xa23);
            Expect(w.Near(false)==null&&h.Stat[12]==0xa22,"stale drag rejected");
            w.Drop(4,0xa22);
            Actor bag=w.Near(false);
            Expect(bag!=null&&bag.Stat[8]==0xa22&&h.Stat[12]==-1,"backpack drop");
            w.Drink(bag,0);
            Expect(bag.Stat[8]==0xa22,"full HP retains potion");
            h.Life-=10; w.Drink(bag,0);
            Expect(h.Life==h.Stat[0]&&w.Near(false)==null,"consume on ground and clean empty bag");
            w.Visit(WorldPack.Land);
            for(int i=1;i<=24;i++) {
                int x=(int)h.X,y=(int)h.Y;
                w.Kill(w.Add(0x600,x,y));
                int expected=i==24?0xd7b:i%12==0?0x71a:i%5==0?0x717:0;
                if(expected!=0)Expect(w.loose[w.loose.Count-1].Type==expected,"portal after "+i+" kills");
            }
            Actor door=w.Leave(0x717,(int)h.X,(int)h.Y,"Pirate Cave");
            Actor exitDoor=w.Leave(0x71d,(int)h.X,(int)h.Y,"Nexus");
            Actor distant=w.Leave(0x71a,1,1,"Undead Lair");
            w.Actors.Remove(distant.Id);
            w.elapsed+=25.1f;w.ExpirePortals();
            Expect(w.Actors.ContainsKey(door.Id)&&door.PortalWarning(w.PortalClock)>.49f,"active portal warning");
            w.elapsed+=5;w.ExpirePortals();
            Expect(!w.Actors.ContainsKey(door.Id)&&!w.loose.Contains(door)&&!w.loose.Contains(distant),"expire dropped portals including unloaded blocks");
            Expect(w.Actors.ContainsKey(exitDoor.Id)&&exitDoor.PortalExpiry==0,"permanent return portal remains");
            for(int j=0;j<180;j++)w.Leave(0x500,(int)h.X,(int)h.Y,"Loot");
            Expect(w.loose.Count<=128,"bounded ground objects");
            w.Home();
            Expect(w.loose.Count==0&&w.Bolts.Count==0&&w.Quest<0,"no stale loot, shots or quests in Nexus");
            var hit=new Bolt { Source=0xda6,Pattern=t.Shot(0xda6,0) };
            w.Damage(h,hit);w.Use(1,h.X,h.Y);
            Expect(h.Condition(2)&&h.Mana==0&&w.Bolts.Count==0,"vampire Quiet blocks casts");
            for(int j=0;j<210;j++)w.Step(1f/60,0,0);
            Expect(!h.Condition(2),"Quiet expires");
            w.Damage(h,new Bolt { Source=0xdd0,Pattern=t.Shot(0xdd0,0) });
            Expect(h.Condition(9)&&h.Condition(2),"Mask Shaman applies Hallucinating and Quiet together");
            for(int j=0;j<75;j++)w.Step(1f/60,0,0);
            Expect(h.Condition(9)&&!h.Condition(2),"Quiet ends before the hallucination");
            for(int j=0;j<180;j++)w.Step(1f/60,0,0);
            Expect(!h.Condition(9),"Mask Shaman hallucination expires");
            h.Stat[12]=0xa51;w.Use(4,0,0);
            Expect(h.Condition(9)&&h.Stat[12]==-1,"Magic Mushroom starts hallucination");
            w.elapsed+=29.9f;w.AdvanceConditions();
            Expect(h.Condition(9),"Magic Mushroom duration");
            w.elapsed+=.2f;w.AdvanceConditions();
            Expect(!h.Condition(9),"Magic Mushroom expires");
            w=Make(t,pack,0x31e);
            h=w.hero;
            var target=w.Add(0x652,(int)h.X,(int)h.Y);
            w.Damage(target,new Bolt{Source=h.Stat[9],Pattern=t.Shot(h.Stat[9],0)});
            Expect(target.Condition(7),"shield applies stun");
            target.Delay=0;w.Enemy(target,.05f);
            Expect(w.Bolts.Count==0,"stun prevents volleys");
            w=Make(t,pack,0x323);
            h=w.hero;
            var minion=w.Add(0x600,(int)h.X,(int)h.Y);
            var boss=w.Add(0x1740,(int)h.X,(int)h.Y);
            w.RebuildTargets();w.Use(1,h.X,h.Y);
            Expect(minion.Condition(22)&&!boss.Condition(22),"stasis honors immunity");
            w=Make(t,pack,0x31d);
            h=w.hero;
            w.Use(1,h.X,h.Y);
            Expect(h.Condition(15)&&h.Condition(20),"Warrior helm buffs");
            w.Visit(WorldPack.Land);
            Expect(h.Stat[29]==0,"map transfer clears timed effects");
        }
        static void Traverse(Types t,WorldPack p) {
            int starts=0;
            for(int i=0;i<p.Maps.Length;i++) {
                var w=Make(t,p);
                w.Visit(i);
                foreach(int pos in p.Maps[i].Starts) {
                    w.hero.Place((pos&65535)+.5f,(pos>>16)+.5f);
                    w.UpdateBlocks();
                    Expect(w.Free(w.hero.X,w.hero.Y),w.Map+" spawn "+pos);
                    starts++;
                }
            }
            // Each class plays all combat maps with variable frame rates and timed casts.
            int ticks=0;
            foreach(int type in p.Heroes.Keys) {
                Island w=Make(t,p,type);
                foreach(int map in new int[]{1,2,3,7}) {
                    w.Visit(map);
                    var h=w.hero;
                    h.Stat[7]=20;w.Stats();h.Life=h.Stat[0];h.Mana=h.Stat[3];
                    int energy=h.Mana;w.cooldown=0;
                    w.Use(1,h.X,h.Y);
                    Expect(h.Mana==energy-t.Get(h.Stat[9]).Cost,"cast "+type);
                    w.Use(1,h.X,h.Y);
                    Expect(h.Mana==energy-t.Get(h.Stat[9]).Cost,"cast cooldown "+type);
                    for(int j=0;j<900&&!w.Ended;j++) {
                        float angle=j*.021f;
                        float dx=(float)Math.Cos(angle),dy=(float)Math.Sin(angle);
                        if(j%3==0) w.Shoot(angle);
                        if(j%89==0)w.Use(1,h.X+3*dx,h.Y+3*dy);
                        w.Step(j%3==0?.033f:.016f,dx,dy);
                        ticks++;
                        if(w.Tiles.Count>2304||w.Bolts.Count>3000||h.Life<0||h.Mana<0||
                            h.Life>h.Stat[0]||h.Mana>h.Stat[3]||w.Ground((int)h.X,(int)h.Y)<0)
                            throw new Exception("invalid simulation state "+type+" / "+w.Map);
                    }
                    if(w.Ended)w=Make(t,p,type);
                    else {
                        string saved=w.Save();
                        w=new Island(t,p,saved,type,false,7);
                        Expect(w.Save()==saved,"save round trip "+type);
                    }
                }
            }
            Console.WriteLine(starts+" spawn points, "+ticks+" combat ticks, "+p.Heroes.Count+" classes");
        }
        static int Main() {
            const string root="OpenRotMG-Unity-Client/Assets/Tide/Resources/";
            var t=new Types(File.ReadAllBytes(root+"Types.bytes"));
            var p=new WorldPack(File.ReadAllBytes(root+"PortableWorld.bytes"));
            CompanionTests(t,p);
            PotionTests(t,p);
            FameTests(t,p);
            CombatTests(t,p);
            TravelTests(t,p);
            InventoryAndEffects(t,p);
            Traverse(t,p);
            Console.WriteLine("Portable: "+checkedCases+" checks, "+failed+" failures");
            return failed==0?0:1;
        }
    }
}
