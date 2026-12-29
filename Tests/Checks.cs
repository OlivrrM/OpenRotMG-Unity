using System;
using System.IO;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Tide.Net;

class Checks {
    static int passed;
    static void Check(bool valid,string label) {
        if(!valid) throw new Exception("Failed: "+label);
        passed++;
    }
    static byte[] Hex(string s) {
        byte[] b=new byte[s.Length/2];
        for(int i=0;i<b.Length;i++) b[i]=Convert.ToByte(s.Substring(i*2,2),16);
        return b;
    }
    static string Print(byte[] b) { return BitConverter.ToString(b).Replace("-","").ToLowerInvariant(); }
    sealed class Partial : MemoryStream {
        public Partial(byte[] data):base(data){}
        public override int Read(byte[] buffer,int offset,int count) { return base.Read(buffer,offset,Math.Min(2,count)); }
    }
    static void Reject(byte[] b) {
        try { new Wire(false).Read(new MemoryStream(b)); }
        catch(EndOfStreamException) { passed++; return; }
        catch(IOException) { passed++; return; }
        throw new Exception("Malformed frame accepted");
    }
    static void MotionAndTeleport(Types types) {
        var sent=new List<Packet>();
        var game=new Session(types,1,sent.Add);
        var me=new Actor(1,0x30e,types.Get(0x30e));
        var other=new Actor(29,0x310,types.Get(0x310));
        game.Self=1; game.Actors[1]=me; game.Actors[29]=other;
        me.Place(4,4); other.Place(10,11);
        me.Moved(.4f,0); Check(me.StepFrame==1,"walk begins with an actual step");
        me.Moved(1.5f,0); Check(me.StepFrame==2,"alternate step");
        me.Aim(0,.4f); game.Fade(.18f); me.Moved(0,1);
        Check(me.StepFrame==4&&me.FaceX==1,"attack overrides walking");
        game.Fade(.05f); Check(me.StepFrame==5,"release");
        game.Fade(.18f); Check(me.StepFrame==0,"rest after firing");
        me.Stat[28]=10; float slow=me.ShotPeriod(types.Get(0xa97));
        me.Stat[28]=60; Check(me.ShotPeriod(types.Get(0xa97))<slow,"dexterity affects animation");
        other.MoveTo(11,11,.2f); game.Fade(.1f);
        Check(Math.Abs(other.X-10.5f)<.001f && other.StepFrame!=0,"remote interpolation");
        other.MoveTo(21,20,.2f); Check(other.X==21 && other.StepFrame==0,"teleport clears walk");
        Check(!game.Teleport(other),"disabled world");
        game.CanTeleport=true;
        Check(!game.Teleport(me) && !game.Teleport(null),"self and missing targets");
        other.Stat[29]=1<<12; Check(!game.Teleport(other),"invisible target");
        other.Stat[29]=1<<20; Check(!game.Teleport(other),"paused target");
        other.Stat[29]=0; me.Stat[29]=1<<20; Check(!game.Teleport(other),"paused self");
        me.Stat[29]=0;
        Check(!game.Teleport(new Actor(29,0x310,other.Kind))&&sent.Count==0,"stale marker");
        Check(game.Teleport(other)&&sent.Count==1&&sent[0].Id==49&&Print(sent[0].Body)=="0000001d","teleport packet");
        Check(me.X==4&&me.Y==4,"await server position");
        game.Clock=9999;Check(!game.Teleport(other)&&sent.Count==1,"teleport cooldown");
        game.Clock=10000;Check(game.Teleport(other)&&sent.Count==2,"teleport re-enabled");
    }
    static void WallFacing(Types types) {
        var online=new Session(types,1,delegate(Packet packet){}) { Self=1,Width=20,Height=20 };
        online.Actors[1]=new Actor(1,0x30e,types.Get(0x30e));
        var solo=new Island(types,"",3107);
        foreach(World world in new World[]{online,solo}) {
            Actor hero=world.Me;
            world.Tiles[World.Cell(5,5)]=0x74;
            world.Tiles.Remove(World.Cell(5,4));
            hero.Place(5.5f,5.01f);
            hero.FaceX=1;hero.FaceY=0;
            world.Step(.02f,0,-1);
            Check(hero.Y==5.01f&&hero.FaceY==-1&&hero.FaceX==0&&hero.StepFrame==0,"face a blocking wall at rest");
            // Forward input in a rotated view. Y is blocked and only X slides.
            world.Step(.02f,-.707107f,-.707107f);
            hero.Orient(hero.FaceX-hero.FaceY,hero.FaceY+hero.FaceX);
            Check(hero.X<5.5f&&hero.Y==5.01f&&hero.Facing==2&&hero.Walk>0,"face forward while sliding");
            hero.Aim(0,.1f);
            world.Step(.02f,0,-1);
            Check(hero.FaceX==1&&hero.FaceY==0,"attack aim overrides blocked input");
            world.Step(.09f,0,-1);
            Check(hero.FaceY==-1&&hero.StepFrame==0,"held direction resumes after attack without stepping");
        }
    }
    static void GroundAndSpeed(Types types) {
        var sent=new List<Packet>();
        var game=new Session(types,1,sent.Add) { Self=1,Width=12,Height=10,Clock=1000 };
        var me=new Actor(1,0x30e,types.Get(0x30e));
        me.Place(2.99f,5.5f);
        game.Actors.Add(1,me);
        for(int x=0;x<12;x++) game.Tiles[World.Cell(x,5)]=0x74;
        game.Tiles[World.Cell(2,5)]=0x70;
        game.Tiles[World.Cell(1,5)]=0xf4;
        game.Step(.03f,1,0);
        Check(me.X>3&&sent.Count==0,"no report when leaving lava");
        game.Step(.03f,-1,0);
        Check(me.X<3&&sent.Count==1&&sent[0].Id==64,"immediate report when entering lava");
        var r=new Reader(sent[0].Body);
        Check(r.Int()==1000&&r.Real()==me.X&&r.Real()==me.Y&&r.Left==0,"ground packet uses destination");
        me.Place(1.95f,5.5f);game.Clock=1050;game.Step(.01f,0,0);
        Check(sent.Count==2,"different square has separate damage clock");
        me.Place(2.5f,5.5f);game.Clock=1500;game.Step(.01f,0,0);
        Check(sent.Count==2,"no repeat at exactly 500 ms");
        game.Clock++;game.Step(.01f,0,0);
        Check(sent.Count==3,"standing on lava still hurts after 500 ms");
        foreach(int type in new int[]{0x153,0x18a0,0x18a1,0x18a2}) {
            game.Accept(new Writer().Short(0).Short(1).Short(type).Int(2).Real(2.5f).Real(5.5f).Short(0).Short(0).End(26));
            sent.Clear();game.Clock+=600;game.Step(.02f,0,0);
            Check(sent.Count==0&&game.ProtectedFloor(2,5,Kind.StopsSink)&&!types.Get(type).ShootAbility,
                "protected floor prevents damage and sinking "+type);
            game.Accept(new Writer().Short(0).Short(0).Short(1).Int(2).End(26));
            sent.Clear();game.Step(.02f,0,0);
            Check(sent.Count==1&&sent[0].Id==64&&!game.ProtectedFloor(2,5,Kind.StopsSink),"removed floor "+type);
        }
        Check(!game.HazardUnder(types,4,6)&&!game.HazardUnder(types,-.1f,5)&&
            !game.HazardUnder(types,float.NaN,5),"unknown and invalid ground");
        me.Place(4.5f,5.5f);me.Stat[22]=75;
        int tick=0;
        foreach(int mask in new int[]{0,8,8|16384,16384,0}) {
            game.Accept(new Writer().Int(++tick).Int(100).Short(1).Int(1).Real(me.X).Real(me.Y)
                .Short(1).Byte(29).Int(mask).End(62));
            float start=me.X;
            for(int i=0;i<6;i++)game.Step(1f/60,1,0);
            float actual=(me.X-start)*10;
            float expected=(mask&8)!=0?4:mask==16384?14.4f:9.6f;
            Check(Math.Abs(actual-expected)<.001f,"measured speed from server condition mask "+mask);
        }
        me.Stat[22]=10;me.Place(4.5f,5.5f);game.Step(.1f,1,0);
        Check(Math.Abs(me.X-4.974667f)<.0001f,"low SPD baseline");
        game.ApplyConditions(me,8);me.Place(4.5f,5.5f);game.Step(.1f,1,0);
        Check(Math.Abs(me.X-4.9f)<.0001f,"low SPD Slowed");
        game.Tiles[World.Cell(4,5)]=0x72;me.Place(4.5f,5.5f);game.Step(.1f,1,0);
        Check(Math.Abs(me.X-4.7664f)<.0001f,"water multiplier still applies when Slowed");
    }
    static void FieldChecks(Types types) {
        var sent=new List<Packet>();
        var game=new Session(types,1,sent.Add) { Self=1,Width=20,Height=20 };
        Actor me=new Actor(1,0x30e,types.Get(0x30e));me.Place(4.2f,5.5f);game.Actors.Add(1,me);
        for(int x=0;x<12;x++) for(int y=0;y<12;y++) game.Tiles[World.Cell(x,y)]=116;
        game.Accept(new Writer().Short(0).Short(1).Short(0x1c5).Int(2).Real(5.5f).Real(5.5f).Short(0).Short(0).End(26));
        for(int i=0;i<30;i++) game.Step(1f/60,1,0);
        Check(me.X>=4.43f&&me.X<=4.511f,"player radius against Nexus wall");
        game.Step(.02f,1,1);
        Check(me.Y>5.5f&&me.X<=4.511f,"slide along wall");
        game.Launch(1,1,4.3f,5.25f,0,new Motion { Speed=50 },false,true,0xa97);
        game.Step(.06f,0,0);
        Check(game.Bolts.Count==0&&game.Impacts.Count==1&&Math.Abs(game.Impacts[0].X-5)<.001f,"trace fast bullet to first wall");
        game.Launch(1,2,4.3f,5.25f,0,new Motion { Speed=50,Flags=1 },false,true,0xa97);
        game.Step(.06f,0,0);
        Check(game.Bolts.Count==1&&game.Bolts[0].X>7,"passes cover");
        game.Fade(.3f);Check(game.Impacts.Count==0,"particles expire");
        game.Accept(new Writer().Short(0).Short(0).Short(1).Int(2).End(26));
        Check(game.ClearOfWalls(5.5f,5.5f),"removed wall");
        me.Orient(1,0);
        bool stable=true;
        for(int i=0;i<600;i++) { me.Orient(-.999f,1+(i%2==0?.002f:-.002f));stable&=me.Facing==0&&me.FacesLeft; }
        Check(stable,"diagonal does not flap");
        me.Orient(0,-1);Check(me.Facing==2,"vertical overrides diagonal");
        Actor shop=new Actor(9,0x1ca,types.Get(0x1ca));shop.Place(4.5f,5.5f);game.Actors.Add(shop.Id,shop);
        shop.Stat[34]=0xa22;shop.Stat[36]=20;shop.Stat[42]=2;me.Stat[35]=1100;sent.Clear();
        shop.Stat[45]=7;
        Check(!game.Buy(shop,0xa22,20,0)&&sent.Count==0,"star requirement enforced");
        shop.Stat[45]=0;
        Check(me.Stat[59]==-1,"no glow without server qualification");
        var enemy=new Actor(42,0x67e,types.Get(0x67e));
        game.Actors.Add(enemy.Id,enemy);
        game.Impacts.Clear();
        game.Accept(new Writer().Int(enemy.Id).Byte(0).Short(20).Byte(0).Byte(1).Int(1).End(47));
        game.EnemyHit(enemy);
        Check(game.Impacts.Count==1&&game.Impacts[0].Target==42,"damage with duplicate contact emits one particle burst");
        game.Fade(.3f);
        Check(game.Impacts.Count==0,"particle expiry");
        game.Actors.Remove(42);
        Check(!game.Buy(shop,0xa22,19,0)&&!game.Buy(shop,0xa23,20,0)&&sent.Count==0,"stale offer guard");
        Check(game.Buy(shop,0xa22,20,0)&&sent.Count==1&&sent[0].Id==50&&new Reader(sent[0].Body).Int()==9,"buy packet");
        Check(!game.Buy(shop,0xa22,20,0),"pending purchase");
        game.Accept(new Writer().Int(1).Text("Sold out").End(27));
        Check(!game.ActionPending&&game.Reply=="Sold out"&&me.Stat[35]==1100,"server authoritative purchase");
        game.Actors.Remove(shop.Id);
        Actor npc=new Actor(12,0x1dc,types.Get(0x1dc));npc.Place(4,5);game.Actors.Add(npc.Id,npc);
        me.Stat[56]=1;
        Check(!game.ChangeName(npc,"a9",1000)&&!game.ChangeName(npc,"Test",0),"name and price guard");
        Check(game.ChangeName(npc,"Test",1000)&&sent[1].Id==33&&new Reader(sent[1].Body).Text()=="Test","rename packet");
        game.Accept(new Writer().Byte(1).Text("").End(20));
        Check(me.Name=="Test"&&!game.ActionPending,"rename ack");
        game.Accept(new Writer().Text("#Guard").Int(npc.Id).Int(-1).Byte(5).Text("").Text("Welcome").End(25));
        Check(npc.Speech=="Welcome"&&npc.SpeechLeft==5&&game.ChatLog[game.ChatLog.Count-1].Name=="#Guard","chat bubble");
        game.Fade(5.1f);Check(npc.SpeechLeft<=0,"speech timeout");
        int cues=0;game.Sound=delegate(int source,int kind) { if(source==0xa97&&kind==10) cues++; };
        me.Stat[8]=0xa97;game.Clock=100;
        Check(game.Shoot(0)&&!game.Shoot(0)&&cues==1,"one sound per successful volley");
    }
    static void RewardText(Types types) {
        var w=new Session(types,1,delegate(Packet packet){}) {Self=1,ShowFameGain=true};
        w.Accept(new Writer().Short(0).Short(2)
            .Short(0x30e).Int(1).Real(1).Real(1).Short(2).Byte(57).Int(20).Byte(35).Int(100)
            .Short(0x30e).Int(2).Real(2).Real(2).Short(1).Byte(57).Int(8).Short(0).End(26));
        Check(w.Labels.Count==0&&w.Me.HasFame&&w.Me.HasGold,"no reward for initial balances");
        w.Accept(new Writer().Int(1).Int(100).Short(2)
            .Int(2).Real(2).Real(2).Short(1).Byte(57).Int(16)
            .Int(1).Real(1).Real(1).Short(3).Byte(39).Int(200).Byte(35).Int(65).Byte(57).Int(20).End(62));
        Check(w.Labels.Count==0,"other player, account fame, purchase and unchanged fame are silent");
        w.Accept(new Writer().Int(2).Int(100).Short(1).Int(1).Real(1).Real(1).Short(3)
            .Byte(57).Int(23).Byte(6).Int(20).Byte(35).Int(75).End(62));
        Check(w.Labels.Count==3&&w.Labels[0].Text=="+3 Fame"&&w.Labels[0].Color==0xff8000&&
            w.Labels[1].Text=="+20 XP"&&w.Labels[2].Text=="+10 Gold"&&w.Labels[2].Color==0xffd600,
            "separate XP, orange character fame and yellow gold deltas");
        foreach(EventLabel label in w.Labels)
            Check(label.Target==w.Me&&label.Time==1&&label.Lifetime==1,"reward follows hero with XP lifetime");
        w.Fade(1.01f);
        Check(w.Labels.Count==0,"reward expiry");
        w.ShowFameGain=false;
        w.Accept(new Writer().Int(3).Int(100).Short(1).Int(1).Real(1).Real(1).Short(3)
            .Byte(57).Int(70).Byte(35).Int(200).Byte(6).Int(27).End(62));
        Check(w.Labels.Count==1&&w.Labels[0].Text=="+7 XP","XP unaffected by disabled option");
        w.ShowFameGain=true;
        w.Accept(new Writer().Int(4).Int(100).Short(1).Int(1).Real(1).Real(1).Short(2).Byte(35).Int(201).Byte(57).Int(71).End(62));
        Check(w.Labels.Count==3&&w.Labels[1].Text=="+1 Gold"&&w.Labels[2].Text=="+1 Fame","toggle has no retroactive rewards");
        w.Labels.Clear();
        w.Accept(new Writer().Short(0).Short(1).Short(0x30e).Int(1).Real(1).Real(1).Short(0).Short(0).End(26));
        w.Accept(new Writer().Int(5).Int(100).Short(1).Int(1).Real(1).Real(1).Short(2).Byte(35).Int(300).Byte(57).Int(99).End(62));
        Check(w.Labels.Count==0,"late balance after map change");
    }
    static void CombatEffects(Types types) {
        var conditionWorld=new Session(types,1,delegate(Packet p){}) { Self=1 };
        var testHero=new Actor(1,0x30e,types.Get(0x30e));
        conditionWorld.Actors.Add(1,testHero);
        conditionWorld.Accept(new Writer().Int(1).Byte(2).Byte(11).Byte(4).Short(1).Byte(0).Byte(2).Int(3).End(47));
        var notes=conditionWorld.Labels;
        Check(notes.Count==3&&notes[1].Text=="Confused"&&notes[1].Color==0xff0000&&notes[1].Lifetime==3,"Flash condition text");
        Check(notes[2].Text=="Slowed"&&notes[2].Time-notes[1].Time==.5f,"staggered condition text");
        conditionWorld.ApplyConditions(testHero,(1<<10)|(1<<3));
        Check(notes.Count==3,"condition and damage packets do not duplicate");
        conditionWorld.Fade(4.1f);
        conditionWorld.ApplyConditions(testHero,1<<10);
        Check(notes.Count==0,"no repeated label while still confused");
        conditionWorld.ApplyConditions(testHero,0);
        conditionWorld.ApplyConditions(testHero,1<<10);
        Check(notes.Count==1&&notes[0].Text=="Confused","condition can reappear after ending");
        var game=new Session(types,1,delegate(Packet p){}) { Self=1,Width=24,Height=24 };
        var hero=new Actor(1,0x30e,types.Get(0x30e));
        var foe=new Actor(22,0x67e,types.Get(0x67e));
        hero.Place(10,10);foe.Place(12,10);foe.Life=100;
        game.Actors[hero.Id]=hero;game.Actors[foe.Id]=foe;
        int last=0,events=0;
        game.Sound=delegate(int source,int kind) { last=kind;events++; };
        game.Accept(new Writer().Int(22).Byte(3).End(44));
        Check(last==259,"indexed object sound");
        game.Accept(new Writer().Byte(6).Int(22).Short(0xa97).Real(0).End(74));
        Check(events==1,"remote shot does not play local weapon");
        game.Accept(new Writer().Int(22).Byte(0).Short(20).Byte(0).Byte(6).Int(22).End(47));
        game.Accept(new Writer().Int(1).Int(100).Short(1).Int(22).Real(12).Real(10).Short(1).Byte(1).Int(80).End(62));
        Check(foe.Life==80 && game.Labels.Count==1&&game.Labels[0].Text=="-20"&&events==2,"one damage number and hit cue");
        Check(!foe.DamageTint(false,true)&&foe.DamageTint(true,true)&&!foe.DamageTint(true,false),"classic hits leave enemy colours alone");
        game.Accept(Effect(15,22,.2f,2));
        Check(foe.PulseColor==0xaacaee&&foe.PulseStrength<.001f,"separate server flash begins untinted");
        game.Fade(.1f);
        Check(Math.Abs(foe.PulseStrength-.5f)<.001f,"server flash peaks at half strength");
        game.Fade(.31f);
        Check(foe.PulseStrength==0,"server flash ends after specified repeats");
        var doors=new Session(types,1,delegate(Packet packet){}) {Clock=1000};
        Packet spawn=new Writer().Short(0).Short(2)
            .Short(0x717).Int(71).Real(12).Real(10).Short(0)
            .Short(0x712).Int(72).Real(10).Real(11).Short(0).Short(0).End(26);
        doors.Accept(spawn);
        Actor portal=doors.Actors[71];
        Check(portal.PortalExpiry==31000&&portal.PortalWarning(25900)==0&&portal.PortalWarning(26000)==0,"no premature warning");
        Check(portal.PulseTint==0&&Math.Abs(portal.PortalWarning(26100)-.5f)<.001f&&portal.PortalWarning(26200)==0,"dark pulse peaks and resets");
        Check(portal.PortalWarning(30900)>.49f&&portal.PortalWarning(31000)==0&&doors.Actors.ContainsKey(71),"only server retires online portals");
        Check(doors.Actors[72].PortalExpiry==0&&Actor.PortalLifetime(0x721)==120000&&Actor.PortalLifetime(0x71d)==0,"permanent exits and Wine Cellar lifetime");
        doors.Clock=28000;
        doors.Accept(new Writer().Short(0).Short(0).Short(2).Int(71).Int(72).End(26));
        doors.Accept(spawn);
        Check(doors.Actors[71].PortalExpiry==31000,"re-entering view does not reset a portal");
        doors.Accept(Effect(15,71,.4f,3));doors.Fade(.2f);
        Check(doors.Actors[71].PortalExpiry==0&&doors.Actors[71].PulseColor==0xaacaee&&doors.Actors[71].PulseStrength>.49f,"server flash takes priority");
        Check(doors.Actors[71].PulseTint==0&&foe.PulseTint==0xaacaee,"only portals darken during timed flashes");
        int[] colors={0x0000ff,0x00ff00,0x0000ff};
        foe.Palette=colors;foe.Stat[2]=125;
        var bolt=new Bolt { Owner=1, Number=3, Angle=0, Pattern=new Motion { Speed=18,Flags=32 } };
        game.EnemyHit(foe,bolt);
        Impact hit=game.Impacts[0];
        var rng=new Random(174);
        hit.Emit(rng,hit.Palette,0,0xff0000);
        Check(hit.Particles.Length==10&&hit.Size==125&&hit.Piercing,"hit count, size and piercing");
        foreach(Impact.Fragment p in hit.Particles)
            Check(Array.IndexOf(colors,p.Color)>=0&&p.Life>=.2f&&p.Life<.3f&&p.DX<=-.799f&&p.DX>=-4.001f&&Math.Abs(p.DY)<=1.601f,"sprite palette and opposite velocity");
        game.Accept(new Writer().Short(0).Short(0).Short(1).Int(22).End(26));
        hit=game.Impacts[0];hit.Emit(rng,hit.Palette,0,0xff0000);
        Check(hit.Killed&&hit.Particles.Length==30&&last==2,"recent local hit and nearby removal produce death burst");
        var wall=new Impact();wall.Contact(bolt);
        wall.Emit(rng,colors,0,0xff0000);
        Check(wall.Particles.Length==3,"wall fragments");
        game.Fade(.31f); game.Actors[22]=foe;
        foe.Place(21,21); game.EnemyHit(foe,bolt);
        game.Accept(new Writer().Short(0).Short(0).Short(1).Int(22).End(26));
        Check(!game.Impacts[0].Killed,"no kill inferred outside view");
    }
    static Packet Effect(int kind,int who,float x,float y) {
        return new Writer().Byte(kind).Int(who).Real(x).Real(y).Real(0).Real(0).Int(unchecked((int)0xffaacaee)).End(56);
    }
    static void PotionChecks(Types types) {
        var h=new Actor(1,0x30e,types.Get(0x30e));
        h.Stat[0]=h.Stat[3]=400;h.Life=h.Mana=25;
        h.Stat[8]=0xa22; // Equipment and mixed effects must never be picked.
        h.Stat[12]=0xc12;h.Stat[13]=0xc21;h.Stat[14]=0xa1f;h.Stat[15]=0x152d;
        Check(types.Potions(h,false).Slot==-1&&types.Potions(h,true).Slot==-1,"skip mixed, cures, stat boosts and pets");
        h.Stat[16]=0x707;h.Stat[17]=0xb35;h.Stat[18]=0xa22;h.Stat[19]=0xa23;
        Check(types.Potions(h,false).Slot==10&&types.Potions(h,true).Slot==11,"prefer ordinary potions");
        h.Stat[18]=0xa3f;h.Stat[19]=0xc1a;
        Check(types.Potions(h,false).Slot==8&&types.Potions(h,true).Slot==9,"prefer personal to group potions");
        h.Stat[16]=h.Stat[17]=-1;
        Check(types.Potions(h,false).Slot==10&&types.Potions(h,true).Slot==11,"pure group restores count");
        h.Stat[16]=0xb14;h.Stat[17]=0xb18;
        Check(types.Potions(h,false).Doses==8&&types.Potions(h,true).Doses==8,"elixir counts include each dose");
        h.Stat[29]=1<<4;
        Check(types.Potions(h,false).Slot==-1&&types.Potions(h,true).Slot==9,"Sick only blocks HP");
        h.Stat[29]=1<<1;
        Check(types.Potions(h,true).Slot==-1&&types.Potions(h,false).Slot==8,"Quiet only blocks MP");
        h.Stat[29]=0;h.Life=h.Mana=400;
        Check(types.Potions(h,false).Slot==-1&&types.Potions(h,true).Slot==-1&&types.Potions(h,true).Doses==8,"full bars preserve doses");
        h.Life=h.Mana=25;
        for(int slot=12;slot<20;slot++) h.Stat[slot]=0xb14;
        Check(types.Potions(h,false).Doses==56&&types.Potions(h,false).Slot==4,"eight full elixirs and stable tie order");
        h.Stat[19]=0xab0;
        Check(types.Potions(h,false).Slot==11,"prefer smaller fallback");
        int health=0,mana=0,tagged=0;
        for(int item=0;item<=65535;item++) {
            Kind k=types.Get(item);Potion p=k.Restore;
            if(k.IsPotion) tagged++;
            if(p==null) continue;
            if(p.Mana) mana++;else health++;
            Check(k.Consumable&&p.Amount>0&&p.Doses>=1,"only positive consumables restore");
            Potion next=types.Get(p.Next).Restore;
            Check(p.Doses==1?p.Next==-1:next!=null&&next.Mana==p.Mana&&next.Doses==p.Doses-1,"valid potion dose chain");
        }
        Check(tagged==55&&types.Get(0xc12).IsPotion&&types.Get(0xa1f).IsPotion&&!types.Get(0x152d).IsPotion,"Fame Guard follows the Potion tag");
        Check(health==17&&mana==16,"pure HP and MP definitions");
    }
    static void SpellChecks(Types types) {
        var sent=new List<Packet>();
        var game=new Session(types,1,sent.Add) { Self=1,Width=24,Height=24 };
        Actor hero=new Actor(1,0x30e,types.Get(0x30e));hero.Place(10,12);game.Actors[1]=hero;
        Check(types.Hexable.Length==44&&new HashSet<int>(types.Hexable).Count==44,"Flash Hexable group");
        game.ApplyConditions(hero,1<<27);
        int form=types.PlayerArt(hero);
        Check(Array.IndexOf(types.Hexable,form)>=0&&hero.Type==0x30e,"Hexed changes only the player art");
        game.ApplyConditions(hero,(1<<27)|(1<<10));
        Check(types.PlayerArt(hero)==form,"Hexed appearance is stable across condition updates");
        game.ApplyConditions(hero,1<<10);
        Check(types.PlayerArt(hero)==0x30e&&hero.HexForm==0,"clearing Hexed restores the class sprite");
        var other=new Actor(7,0x600,types.Get(0x600));
        game.ApplyConditions(other,1<<8);
        Check(types.Hallucination(hero,other)==-1&&other.Illusion<0,"another actor cannot hallucinate for you");
        game.ApplyConditions(hero,(1<<8)|(1<<27));
        int choice=types.Hallucination(hero,other),disguise=types.PlayerArt(hero);
        Check(choice>=0&&choice<239&&types.Hallucination(hero,other)==choice&&types.Hallucination(hero,hero)>=0,"stable per-object hallucinations");
        game.ApplyConditions(hero,1<<27);
        Check(types.Hallucination(hero,other)==-1&&types.PlayerArt(hero)==disguise&&other.Type==0x600,"Hallucinating expires independently of Hexed");
        game.ApplyConditions(hero,0);game.Labels.Clear();
        game.Accept(Effect(1,1,0,0));
        Check(game.SpellPixels.Count==10&&game.SpellPixels[0].Anchor==hero&&game.SpellPixels[0].Color==0xaacaee,"potion follows actor");
        game.Accept(Effect(2,1,4,9));
        Check(game.SpellPixels.Count==30&&game.SpellPixels[10].Anchor==null&&game.SpellPixels[10].Color==255,"teleport color and particle count");
        game.Fade(1.5f);Check(game.SpellPixels.Count==0,"effect expiry");
        game.Accept(Effect(4,1,16,9));
        SpellPixel p=game.SpellPixels[0];
        Check(p.VX==4&&p.VY==-2&&p.Life==1.5f&&p.Arc==2,"thrown trap flight");
        game.Fade(2);
        game.Accept(Effect(5,1,4,0));
        int count=0;
        foreach(SpellPixel dot in game.SpellPixels) if(dot.Size==200) count++;
        Check(count==12,"four tile nova");
        game.Accept(Effect(7,1,6,7));game.Accept(Effect(11,1,8,9));
        for(int i=0;i<36;i++) game.Accept(Effect(8,1,5,1));
        Check(game.SpellPixels.Count<=768&&hero.X==10&&hero.Y==12&&sent.Count==0,"bounded, visual-only effects");
        game.Fade(2);
        Check(game.SpellPixels.Count==0,"delayed trail expiry");
        Actor bag=new Actor(2,0x500,types.Get(0x500));bag.Place(10,12);game.Actors[2]=bag;
        bag.Stat[8]=0xa22;bag.Stat[9]=0xa97;
        Check(game.UseBag(bag,0)&&sent.Count==1&&sent[0].Id==30,"consume from nearby bag");
        var r=new Reader(sent[0].Body);r.Int();
        Check(r.Int()==2&&r.Byte()==0&&r.Short()==0xa22,"use packet references bag slot");
        Check(!game.UseBag(bag,1),"weapon cannot be consumed");
        int reusable=0,vault=0;
        for(int item=0x1500;item<=0x1541;item++) {
            Kind k=types.Get(item);
            Check(k.PetType==item+256&&k.InventoryUse&&k.Consumable!=k.InvUse,"pet flags "+item);
            if(k.InvUse) reusable++;
            if(k.VaultItem) vault++;
            bag.Stat[10]=item;
            Check(!game.UseBag(bag,2),"take permanent pet before activating");
            hero.Stat[12]=item;
            game.Use(4,6,9);
            Check(sent.Count==2&&sent[1].Id==30&&hero.Stat[12]==item,"request pet with no speculative inventory changes");
            var use=new Reader(sent[1].Body);use.Int();
            Check(use.Int()==hero.Id&&use.Byte()==4&&use.Short()==item&&use.Real()==0&&use.Real()==0,"pet slot and target");
            sent.RemoveAt(1);
        }
        Check(reusable==64&&vault==63&&types.Get(0x152d).VaultItem&&types.Get(0x1541).VaultItem,"pet use and vault hints");
        hero.Stat[12]=0xa97;
        game.Use(4,6,9);
        Check(sent.Count==1,"weapon still requires equipment slot");
        game.Swap(bag,0,hero,0);Check(sent.Count==1,"no potion in weapon slot");
        game.Swap(bag,1,hero,0);Check(sent.Count==2&&sent[1].Id==65,"equip valid weapon");
        bag.Place(3,3);game.Swap(bag,1,hero,4);
        Check(!game.UseBag(bag,0)&&sent.Count==2,"loot out of reach");
    }
    static void Contacts(Types types) {
        var sent=new List<Packet>();
        var game=new Session(types,1,sent.Add) { Self=1 };
        var hero=new Actor(1,0x30e,types.Get(0x30e));hero.Stat[38]=101;game.Actors[1]=hero;
        var other=new Actor(43,0x30e,types.Get(0x30e));other.Stat[38]=803;game.Actors[43]=other;
        Check(!game.EditContact(other,false)&&sent.Count==0,"require account list snapshot");
        game.Accept(new Writer().Int(0).Short(1).Int(803).End(46));
        game.Accept(new Writer().Int(1).Short(0).End(46));
        Check(game.Locked(other)&&!game.Ignored(other)&&!game.CanEdit(hero),"lock uses account ID, excludes self");
        Check(game.EditContact(other,false)&&game.Locked(other),"lock remains until server sync");
        Reader r=new Reader(sent[0].Body);
        Check(sent[0].Id==53&&r.Int()==0&&r.Byte()==0&&r.Int()==43&&r.Left==0,"unlock uses object ID");
        game.Accept(new Writer().Int(0).Short(0).End(46));
        Check(!game.Locked(other)&&game.EditContact(other,true),"unlock confirmed and ignore requested");
        r=new Reader(sent[1].Body);
        Check(sent[1].Id==53&&r.Int()==1&&r.Byte()==1&&r.Int()==43,"ignore request");
        var msg=new Writer().Text("Other").Int(43).Int(5).Byte(4).Text("").Text("Hello").End(25);
        game.Accept(msg);game.Accept(new Writer().Int(1).Short(1).Int(803).End(46));game.Accept(msg);
        Check(other.SpeechLeft<=0&&game.Messages.Count==1,"ignored chat and speech suppressed");
        game.Accept(new Writer().Int(1).Short(0).End(46));game.Accept(msg);
        Check(other.SpeechLeft>0&&game.Messages.Count==2,"unignore restores chat");
        game.Actors.Remove(43);
        Check(!game.EditContact(other,false)&&sent.Count==2,"no stale player edits");
    }
    static void GuildAndVault(Types types) {
        foreach(int bag in new int[]{0x500,0x503,0x506,0x507,0x508,0x509})
            Check(new Actor(1,bag,types.Get(bag)).Stat[2]==80,"default loot scale");
        Check(Actor.DefaultSize(0x806)==75&&Actor.DefaultSize(0x504)==100,"tutorial bag and vault scale");
        var sent=new List<Packet>();
        var game=new Session(types,1,sent.Add) {Self=1};
        var me=new Actor(1,0x30e,types.Get(0x30e)) {Name="Alice"};
        var gate=new Actor(2,0x72f,types.Get(0x72f));
        game.Actors[1]=me;game.Actors[2]=gate;
        Check(game.Near(true)==gate,"guild portal in catalogue");
        game.Enter();Check(sent.Count==0,"no guild hall packet for nonmember");
        me.Guild="Jade";game.Enter();
        Check(sent.Count==1&&sent[0].Id==3,"member enters");
        game.Actors.Remove(2);sent.Clear();me.Guild="";
        var chest=new Actor(3,0x505,types.Get(0x505));
        game.Actors[3]=chest;chest.Stat[36]=500;
        Check(game.Near(false)==null&&game.Service()==chest,"closed chest is a shop");
        Check(!game.Buy(chest,0x504,500,0),"cannot overspend");
        me.Stat[35]=500;chest.Place(1.5f,0);
        Check(!game.Buy(chest,0x504,500,0),"must remain in range");
        chest.Place(1,0);
        Check(!game.Buy(chest,0x504,400,0)&&!game.Buy(chest,0x505,500,0),"reject stale chest confirmations");
        Check(game.Buy(chest,0x504,500,0)&&sent[0].Id==50&&new Reader(sent[0].Body).Int()==3,"buy server priced chest");
        game.Accept(new Writer().Int(0).Text("Done").End(27));
        game.Actors.Remove(3);
        game.Accept(new Writer().Text("Bob").Text("Jade").End(77));
        Check(game.Invited&&!game.JoinGuild("Wrong"),"invite targets only expected guild");
        game.Clock=60000;Check(!game.JoinGuild("Jade"),"invite expired");
        game.Accept(new Writer().Text("Bob").Text("Jade").End(77));
        Check(game.JoinGuild("Jade")&&sent[1].Id==5&&!game.JoinGuild("Jade"),"join once");
        var desk=new Actor(4,0x1df,types.Get(0x1df));
        game.Actors[4]=desk;me.Stat[56]=1;me.Stat[39]=1000;
        Check(!game.CreateGuild(desk,"Bad1")&&game.CreateGuild(desk,"Jade")&&sent[2].Id==15,"create at register");
        game.Accept(new Writer().Byte(1).Text("Created").End(58));
        Check(!game.ActionPending&&game.Reply=="Created","guild reply");
        var roll=GuildRoll.Read("<Guild name='Jade'><HallType>Guild Hall 1</HallType><TotalFame>603</TotalFame><CurrentFame>600</CurrentFame><Member><Name>Bob</Name><Rank>10</Rank><Fame>3</Fame></Member></Guild>");
        Check(roll.Members.Count==1&&roll.Members[0].Name=="Bob"&&roll.Fame==600&&roll.Total==603,"chronicle");
        me.Guild=roll.Name;me.Stat[63]=20;
        Check(!game.ManageGuild("Jade",roll.Members[0],20)&&game.ManageGuild("Jade",roll.Members[0],0)&&sent[3].Id==40,"officer limits");
        game.Accept(new Writer().Byte(1).Text("Changed").End(58));
        Check(game.ManageGuild("Jade",roll.Members[0],-1)&&sent[4].Id==78,"remove");
        game.Accept(new Writer().Byte(1).Text("Removed").End(58));
        var bob=new Actor(5,0x30e,types.Get(0x30e)){Name="Bob"};game.Actors[5]=bob;
        bob.Stat[56]=1;bob.Stat[30]=3;
        Check(game.InviteGuild(bob)&&sent[5].Id==8,"guild invite");
        game.Actors.Remove(4);desk=new Actor(6,0x736,types.Get(0x736));game.Actors[6]=desk;
        Check(!game.UpgradeGuild(desk,"Jade",10000),"officer cannot upgrade");
        me.Stat[63]=30;
        Check(!game.UpgradeGuild(desk,"Jade",100)&&game.UpgradeGuild(desk,"Jade",10000)&&sent[6].Id==50,"hall upgrade");
    }
    static void ChatAndGold(Types types) {
        var sent=new List<Packet>();
        var game=new Session(types,7,sent.Add) { Self=1,CanTeleport=true };
        var me=new Actor(1,0x30e,types.Get(0x30e)) { Name="Alice" };
        var other=new Actor(5,0x30e,types.Get(0x30e)) { Name="Bob" };
        var bank=new Actor(11,0x1cb,types.Get(0x1cb));
        me.Place(10,10);other.Place(30,30);other.Stat[38]=77;bank.Place(10,11);
        game.Actors[1]=me;game.Actors[5]=other;game.Actors[11]=bank;
        Check(game.Service()==bank,"Gold panel within reach");
        Check(!game.Buy(bank,0xa22,10,0)&&sent.Count==0,"money changer cannot issue store purchase");
        bank.Place(12,10);Check(game.Service()==null,"Gold panel dismissed at distance");
        game.Accept(new Writer().Text("Bob").Int(5).Int(8).Byte(5).Text("").Text("Meet here").End(25));
        Check(game.ChatLog[0].Speaker==other&&sent.Count==0,"chat speaker identified without action");
        game.Accept(new Writer().Text("Bob").Int(-1).Int(8).Byte(0).Text("*Guild*").Text("Guild").End(25));
        Check(game.ChatLog[1].Speaker==other,"guild message without ID resolved locally");
        game.Accept(new Writer().Text("Bob").Int(-1).Int(0).Byte(0).Text("Alice").Text("Tell").End(25));
        Check(game.ChatLog[2].Speaker==other&&other.Speech=="Meet here","tell preserves public bubble");
        game.Accept(new Writer().Text("Bob").Int(777).Int(0).Byte(0).Text("").Text("Left").End(25));
        Check(game.ChatLog[3].Speaker==null,"unknown sender ID cannot select a namesake");
        game.Actors[8]=new Actor(8,0x30e,types.Get(0x30e)) { Name="Bob" };
        game.Accept(new Writer().Text("Bob").Int(-1).Int(8).Byte(0).Text("*Guild*").Text("Ambiguous").End(25));
        Check(game.ChatLog[4].Speaker==null,"ambiguous speaker has no target");
        game.Actors.Remove(8);
        game.Accept(new Writer().Int(1).Short(1).Int(77).End(46));
        game.Accept(new Writer().Text("Bob").Int(-1).Int(8).Byte(0).Text("*Guild*").Text("Ignored").End(25));
        Check(game.ChatLog.Count==5,"ignored player cannot add a clickable message");
        game.Actors[5]=new Actor(5,0x30e,types.Get(0x30e)) { Name="Bob" };
        Check(!game.Teleport(game.ChatLog[0].Speaker)&&sent.Count==0,"reused speaker ID cannot redirect teleport");
    }
    static void FameChecks(Types types) {
        List<Packet> sent=new List<Packet>();
        Session game=new Session(types,58,sent.Add) { Self=1 };
        Actor me=new Actor(1,0x30e,types.Get(0x30e)),other=new Actor(2,0x30e,types.Get(0x30e));
        me.Place(2,2);game.Actors.Add(1,me);game.Actors.Add(2,other);
        int calls=0;
        game.Sound=delegate(int source,int kind){ calls++; };
        other.Place(10,2);game.EnemyHit(other);
        Check(calls==0,"distant damage is silent");
        game.Impacts.Clear();other.Place(3,2);game.EnemyHit(other);
        Check(calls==1,"nearby damage is audible");
        game.LevelUp(me);game.Fade(.5f);
        Check(me.LevelTime>1&&me.LevelTime<2&&calls==2,"local level-up spiral and cue");
        game.Fade(2);Check(me.LevelTime<=0,"spiral lifetime");
        me.Stat[8]=0xa97;me.Stat[12]=0xa22;
        game.Drop(4,0xa23);game.Drop(-1,0xa97);game.Drop(12,0xa22);
        Check(sent.Count==0,"ignore stale or invalid drop");
        game.Drop(0,0xa97);Check(sent.Count==1&&sent[0].Id==35,"intentional equipped item drop");
        game.Accept(new Writer().Int(89).Int(58).Text("Medusa").End(41));
        Check(game.Ended&&game.DeathAccount==89&&game.DeathCharacter==58&&game.Killer=="Medusa","server death identity");
        game.Drop(4,0xa22);Check(sent.Count==1,"no drop after death");
        string xml="<Fame><Char id='58'><Account><Name>Test</Name></Account><ObjectType>782</ObjectType><Level>2</Level><Tex1>22</Tex1></Char>"+
            "<CreatedOn>1798113600</CreatedOn><KilledBy>Medusa</KilledBy><TotalFame>32</TotalFame><Shots>194</Shots><ShotsThatDamage>63</ShotsThatDamage>"+
            "<TilesUncovered>6844</TilesUncovered><MonsterKills>1</MonsterKills><BaseFame>2</BaseFame><PirateCavesCompleted>2</PirateCavesCompleted>"+
            "<TombsCompleted>1</TombsCompleted><Bonus id='Ancestor' desc='First death'>30</Bonus></Fame>";
        DeathRecord r=DeathRecord.Parse(xml,58);
        Check(r.Type==0x30e&&r.Level==2&&r.Name=="Test"&&r.Tex1==22&&r.Total==32,"fame portrait and balance");
        Check(r.Rows.Count==7&&r.Rows[1].Percent&&r.Rows[1].Amount==32&&r.Rows[4].Amount==3,"accuracy, dungeons, sparse statistics");
        Check(r.Rows[5].Amount==2&&r.Rows[6].Amount==30&&r.Rows[6].Description=="First death","server bonus breakdown");
        r=DeathRecord.Parse(xml.Replace("<Shots>194","<Shots>0").Replace("<BaseFame>2","<BaseFame>0"),58);
        Check(r.Rows.Count==5&&r.Rows[3].Fame&&r.Rows[3].Amount==0,"zero shots and base fame");
        foreach(string bad in new string[]{xml.Replace("id='58'","id='88'"),"<Error/>","<!DOCTYPE Fame>"+xml}) {
            bool rejected=false;
            try { DeathRecord.Parse(bad,58); } catch(Exception) { rejected=true; }
            Check(rejected,"reject malformed or unrelated receipt");
        }
    }
    static void LairTraps(Types types,WorldPack pack) {
        // Use the actual dungeon, including the block unload / reload path.
        foreach(int type in new int[]{0xda2,0xda3}) {
            var w=new Island(types,pack,"",0x30e,false,42);
            var door=new Actor(200000,0x71a,types.Get(0x71a));
            door.Place(w.Me.X,w.Me.Y);w.Actors[door.Id]=door;w.Enter();
            float x=type==0xda2?14.5f:33.5f,y=type==0xda2?20.5f:13.5f;
            w.Me.Place(x-6,y);w.Step(.05f,0,0);
            Actor trap=null;
            foreach(Actor a in w.Actors.Values) {
                if(a.Type==type&&a.Distance2(x,y)<.1f)trap=a;
                else if(a.Kind.Enemy)a.Life=0;
            }
            Check(trap!=null&&trap.Life>0,"trap loaded "+type);
            w.Bolts.Clear();
            for(int i=0;i<50;i++)w.Step(.05f,0,0);
            Check(trap.X==x&&trap.Y==y&&w.Bolts.Count==0,"trap stays put outside range "+type);
            w.Me.Place(x-5,y);w.Me.Stat[29]|=1<<12;
            w.Step(.05f,0,0);
            Check(w.Actors.ContainsKey(trap.Id)&&w.Bolts.Count==0,"invisible player ignored");
            w.Me.Stat[29]=0;
            int before=w.Actors.Count,xp=w.Me.Stat[6];
            w.Step(.05f,0,0);
            int count=type==0xda2?1:6;
            Check(w.Bolts.Count==count&&!w.Actors.ContainsKey(trap.Id),"single trap volley "+type);
            Check(w.Kills==0&&w.Score==0&&w.Me.Stat[6]==xp&&w.Actors.Count==before-1,"no detonation rewards");
            for(int i=0;i<count;i++) {
                var b=w.Bolts[i];
                Check(b.Hostile&&b.Owner==trap.Id&&b.Source==type&&b.Index==0&&b.StartX==x&&b.StartY==y&&
                    b.Pattern.High==100&&b.Pattern.Low==100&&b.Pattern.Life==1&&b.Pattern.Speed==8&&
                    Math.Abs(b.Angle-(count==1?0:(i-2.5)*Math.PI/10))<.00001,"Red Fire pattern "+type);
            }
            for(int i=0;i<50;i++)w.Step(.05f,0,0);
            Check(w.Bolts.Count==0&&w.Me.Life>0,"no second trap volley");
            w.Me.Place(110.5f,90.5f);w.Step(.01f,0,0);
            w.Me.Place(x-6,y);w.Step(.01f,0,0);
            bool missing=true;
            foreach(var a in w.Actors.Values)if(a.Type==type&&a.Distance2(x,y)<.1f)missing=false;
            Check(missing,"spent trap stays gone after block reload");
        }
        var doc=new Adventure();
        var room=new Adventure.Zone("Trap test",32,32,72){X=12,Y=12};
        doc.Rooms.Add(room);
        room.Put(9,12,new Adventure.Stamp(Adventure.Enemy,0xda2));
        room.Put(12,9,new Adventure.Stamp(Adventure.Enemy,0xda3));
        room.Put(18,12,new Adventure.Stamp(Adventure.Enemy,0xda4));
        var trial=new Island(types,pack,doc,0);
        int life=trial.Me.Life;
        trial.Step(.05f,0,0);
        Check(trial.Bolts.Count==7&&trial.Actors.Count==2,"simultaneous triggers leave only hero and Reaper");
        for(int i=0;i<7;i++)trial.Step(.05f,0,0);
        Check(trial.Me.Life<life,"trap projectile still hits after owner vanishes");
        Check(trial.Quest!=-1&&trial.Actors[trial.Quest].Type==0xda4&&trial.Actors[trial.Quest].X<18.5f,
              "nearby Reaper still pursues hero");
    }
    static void PortableChecks(Types types) {
        var pack=new WorldPack(File.ReadAllBytes("OpenRotMG-Unity-Client/Assets/Tide/Resources/PortableWorld.bytes"));
        Check(pack.Heroes.Count==13,"starter catalog");
        LairTraps(types,pack);
        Workshop(types,pack);
        Check(FameRank.Minimum.Length==36&&FameRank.Of(int.MaxValue)==36,"all four fame tiers");
        for(int i=0;i<36;i++) {
            Check(FameRank.Of(FameRank.Minimum[i]-1)==i,"one below badge cutoff");
            Check(FameRank.Of(FameRank.Minimum[i])==i+1,"inclusive badge cutoff");
        }
        Actor critical=new Actor(1,0x30e,types.Get(0x30e));
        critical.Stat[39]=387561;critical.Stat[30]=65;
        Check(critical.Badge==0,"missing fame has no badge");
        critical.HasFame=true;critical.Stat[57]=970;
        Check(critical.Badge==10,"current fame only");
        critical.Stat[57]=0;
        Check(critical.Badge==0,"unranked");
        critical.Stat[0]=500;critical.Life=100;
        Check(!critical.Critical,"exactly one fifth is safe");
        critical.Life=99;
        Check(critical.Critical,"pulse below one fifth");
        critical.Life=0;
        Check(!critical.Critical,"no pulse after death");
        foreach(int type in pack.Heroes.Keys) {
            var starter=pack.Heroes[type];
            var sheet=new int[66];
            int mask;
            for(int k=0;k<8;k++) sheet[WorldPack.Stats[k]]=starter.Limit[k];
            Check(starter.CountMaxed(sheet,out mask)==8,"all stats at class limits");
            for(int k=0;k<8;k++) {
                sheet[WorldPack.Boosts[k]]=1;
                Check(starter.CountMaxed(sheet,out mask)==7&&(mask&(1<<WorldPack.Stats[k]))==0,"equipment does not count toward cap");
                Check(WorldPack.BaseStat(sheet,k)==starter.Limit[k]-1,"hover excludes gear below cap");
                sheet[WorldPack.Stats[k]]+=19;
                sheet[WorldPack.Boosts[k]]=20;
                Check(WorldPack.BaseStat(sheet,k)==starter.Limit[k]-1,"equipping gear keeps base stat unchanged");
                sheet[WorldPack.Stats[k]]++;
                Check(WorldPack.BaseStat(sheet,k)==starter.Limit[k]&&starter.CountMaxed(sheet,out mask)==8,
                    "class cap tooltip agrees with highlighted stat");
                Check(starter.PotionsToMax(sheet,k)==0,"maxed stat needs no more potions");
                sheet[WorldPack.Stats[k]]-=6;
                Check(starter.PotionsToMax(sheet,k)==(k<2?2:6),"round up Life and Mana, exclude gear");
                sheet[WorldPack.Stats[k]]++;
                Check(starter.PotionsToMax(sheet,k)==(k<2?1:5),"exact potion boundary");
                sheet[WorldPack.Stats[k]]=starter.Limit[k];
                sheet[WorldPack.Boosts[k]]=0;
            }
            var hero=new Island(types,pack,"",type,false,2);
            Check(hero.Me.Type==type&&hero.Me.Life>0&&hero.Me.Mana>0&&hero.Me.Stat[8]>0&&hero.Me.Stat[9]>0,"class starter kit");
            hero.Shoot(0);hero.Use(1,77.5f,70.5f);hero.Step(.02f,0,0);
            Check(Island.LocalRoster(hero.Save(),new Account())==type,"class persisted");
            string prior=hero.Save();
            Check(new Island(types,pack,prior,type,false,2).Me.Name=="Adventurer","six-field save readable");
            hero.Me.Name="Hero[1]";
            Check(Island.LocalRoster(hero.Save(),new Account())==type&&
                new Island(types,pack,hero.Save(),type,false,2).Me.Name=="Hero[1]","portable name retained");
            hero.Me.Name="a;b";
            Check(hero.Save()==prior,"invalid name not serialized");
        }
        var lesson=new Island(types,pack,"",0x30e,true,1);
        Check(lesson.Save()==""&&lesson.Map=="Tutorial","training isolated");
        for(int i=0;i<50;i++) lesson.Step(.016f,0,-1);
        Check(lesson.Me.Y<195,"walk from tutorial spawn");
        lesson.Me.Place(12.5f,164.5f);lesson.Step(.02f,0,0);
        bool sign=false;
        foreach(Actor a in lesson.Actors.Values) if(a.Type==0x1c9&&a.Name.Contains("minimap")) sign=true;
        Check(sign,"tutorial floor notes");
        lesson.Me.Place(15.2f,180.14f);lesson.Step(.02f,0,0);
        int notes=0;
        foreach(Actor a in lesson.Actors.Values) if(a.Type==0x1c9&&(a.Name=="Awesome!"||a.Name=="Doing great!")&&a.Stat[2]==20) notes++;
        Check(notes==2,"two tutorial messages with authored text size");
        lesson.Me.Place(12.5f,4.5f);lesson.Step(.02f,0,0);lesson.Enter();
        Check(lesson.Map=="Kitchen","kitchen transfer");
        lesson.Me.Place(7.5f,5.5f);lesson.Step(.02f,0,0);lesson.Enter();
        Check(lesson.TutorialDone,"tutorial exit");
        var w=new Island(types,pack,"",0x30e,false,1);
        w.Me.Place(79.5f,77.5f);w.Enter();
        Check(w.Map=="Vault","vault entry");
        w.Me.Place(20.5f,51.5f);var chest=w.Near(false);
        Check(chest!=null&&chest.Type==0x504,"vault chest");
        w.Swap(w.Me,4,chest,0);w.Home();
        var resumed=new Island(types,pack,w.Save(),0x30e,false,1);
        Check(resumed.Me.Stat[12]<0&&resumed.Map=="Nexus","inventory persisted");
        resumed.Me.Place(79.5f,77.5f);resumed.Enter();
        resumed.Me.Place(20.5f,51.5f);
        Check(resumed.Near(false).Stat[8]==0xa22,"vault persisted");
        resumed.Home();resumed.Me.Place(77.5f,68.5f);resumed.Enter();
        Check(resumed.Width==2048&&resumed.Map=="Realm","full Realm");
        int max=0;
        for(int k=0;k<130;k++) {
            resumed.Me.Place(12.5f+15*k,1024.5f);
            resumed.Step(.016f,0,0);max=Math.Max(max,resumed.Actors.Count);
            Check(resumed.Tiles.Count<=2304&&resumed.Ground((int)resumed.Me.X,1024)>=0,"bounded map");
        }
        Console.WriteLine("Portable map crossing, peak actors "+max);
        foreach(int portal in new int[]{0x717,0x71a,0xd7b}) {
            var p=new Actor(200000,portal,types.Get(portal));
            p.Place(resumed.Me.X,resumed.Me.Y);resumed.Actors[p.Id]=p;
            resumed.Enter();
            Check(resumed.Map==WorldPack.Names[portal==0x717?2:portal==0x71a?3:7],"dungeon transfer");
            resumed.Home(); Check(resumed.Map=="Nexus","return to Nexus");
        }
    }
    static void Workshop(Types types,WorldPack pack) {
        Adventure original=Adventure.Example();
        var art=new Adventure.Artwork(1,8);
        art.Frames[0][9]=0xffc343+1;
        original.Art.Add(art);original.Rooms[0].Floor[12]=256;
        original.Rooms[0].Put(20,15,new Adventure.Stamp(Adventure.Rule,0){When=1,Action=7,Amount=2});
        original.Rooms[0].At(11*40+20,2).Signal=2;
        byte[] saved=original.Encode();
        var doc=Adventure.Decode(saved);
        Check(doc.Rooms.Count==2&&doc.Art[0].Frames[0][9]==0xffc344,"round trip embedded tile");
        saved[7]^=1;bool refused=false;
        try {Adventure.Decode(saved);} catch(InvalidDataException){refused=true;}
        Check(refused,"corrupt bundle");
        var w=new Island(types,pack,doc,0);
        Check(w.Map=="Ember Coast"&&w.FloorLook(12,0)==0&&w.Ground(12,0)==72,"room terrain");
        w.Me.Place(20.5f,11.5f);w.Enter();
        Check(w.RoomIndex==0,"locked entrance");
        w.Step(.04f,0,0);w.Enter();
        Check(w.RoomIndex==1&&w.Me.Life>0,"signal and room transition");
        w.Me.Place(11.5f,19.5f);w.Enter();Check(w.RoomIndex==0,"return portal");
        w.Me.Place(22.5f,16.5f);var bag=w.Near(false);
        w.Swap(bag,0,w.Me,8);Check(w.Me.Stat[16]==0xa22,"loot");
        w.Me.Place(20.5f,11.5f);w.Enter();w.Me.Place(11.5f,19.5f);w.Enter();
        w.Me.Place(22.5f,16.5f);Check(w.Near(false).Stat[8]==-1,"loot stays taken");
        doc.Rooms[0].Put(18,18,new Adventure.Stamp(Adventure.Rule,0){When=1,Action=8,Text="Clear"});
        var win=new Island(types,pack,doc,0);win.Step(.05f,0,0);
        Check(win.Won&&win.Result=="Clear","custom win condition");
        var data=Adventure.Decode(Adventure.Showcase().Encode());
        var personal=new Types(File.ReadAllBytes("OpenRotMG-Unity-Client/Assets/Tide/Resources/Types.bytes"));
        var privatePack=new WorldPack(File.ReadAllBytes("OpenRotMG-Unity-Client/Assets/Tide/Resources/PortableWorld.bytes"));
        var tonic=new Adventure.Design {Name="Ice",Source=0xa22};tonic.Values[9]=3;tonic.Values[10]=12;
        data.Designs.Add(tonic);data.Gear[5]=-1;data.Gear[6]=Adventure.First+2;
        personal.Custom(data,privatePack);
        var battle=new Island(personal,privatePack,data,0);
        Check(!types.Get(Adventure.First).Enemy&&personal.Get(Adventure.First).Enemy,"offline only");
        Check(battle.Me.Stat[8]==Adventure.First+1&&battle.Shoot(0)&&battle.Bolts.Count==3,"custom staff");
        battle.Me.Mana=0;
        Check(personal.Potions(battle.Me,true).Slot==6,"custom MP potion uses its designed effect");
        battle.Use(6,0,0);Check(battle.Me.Mana==12&&battle.Me.Stat[14]==-1,"custom potion");
        int bats=0;foreach(var actor in battle.Actors.Values)if(actor.Type==Adventure.First){bats++;actor.Life=40;actor.Delay=0;}
        Check(bats==2,"custom enemy");
        for(int i=0;i<15;i++)battle.Step(.016f,0,0);
        int phaseShots=0;foreach(var b in battle.Bolts)if(b.Hostile&&b.Source==Adventure.First)phaseShots++;
        Check(phaseShots==18,"two nine-shot second phase attacks");
        data.Rooms[0].Put(20,18,new Adventure.Stamp(Adventure.Rule,Adventure.First){When=9,HP=Adventure.First+2,Action=14,Count=4,Spread=360});
        data.Rooms[0].Put(19,18,new Adventure.Stamp(Adventure.Rule,0){When=8,HP=0xa22+1,Action=13,Amount=9,Delay=8});
        data.Rooms[0].Put(17,18,new Adventure.Stamp(Adventure.Rule,0){When=10,Radius=5,Action=17});
        var triggered=new Island(personal,privatePack,Adventure.Decode(data.Encode()),0);
        triggered.Step(.016f,0,0);
        Check(triggered.Bolts.Count==4&&triggered.Me.Condition(11),"gear triggers volley, inventory triggers confusion");
        Check(triggered.Story.Rooms[0].X==17&&data.Rooms[0].X==20,"checkpoint stays inside playtest");
        for(int j=0;j<58;j++)triggered.Step(.016f,0,0);
        Check(!triggered.Me.Condition(11),"timed status expires");
        var big=Adventure.Example();
        big.Rooms[0]=Adventure.Generate("Full room",256,256,0,42);
        Check(Adventure.Decode(big.Encode()).Rooms[0].Floor[65535]==72,"65536-cell run splits correctly");
        File.WriteAllBytes("Logs/BigWorkshop.wmap",big.MapBytes(0,id=>"Template "+id));
        File.WriteAllBytes("Logs/CheckWorkshop.wmap",data.MapBytes(0,id=>"Template "+id));
        data.Designs[1].Values[23]=32;refused=false;
        try{Adventure.Decode(data.Encode());}catch(InvalidDataException){refused=true;}
        Check(refused,"invalid custom projectile rejected");
    }
    static void Main() {
        Types types=new Types(File.ReadAllBytes("OpenRotMG-Unity-Client/Assets/Tide/Resources/Types.bytes"));
        GuildAndVault(types);
        ChatAndGold(types);
        PortableChecks(types);
        FameChecks(types);
        SoloChecks(types); ExpeditionChecks(types);
        MotionAndTeleport(types);
        WallFacing(types);
        GroundAndSpeed(types);
        FieldChecks(types);
        CombatEffects(types);
        RewardText(types);
        PotionChecks(types);
        SpellChecks(types);
        Contacts(types);
        Check(types.Get(0x30e).Player && types.Get(0xa97).Shots==2,"type mapping");
        var sent=new List<Packet>();
        var game=new Session(types,0,sent.Add);
        game.Clock=1000;
        Wire enc=null,dec=null;
        int group=0,frames=0;
        var observed=new List<Packet>();
        foreach(string line in File.ReadAllLines("Tests/packets.txt")) {
            if(line.Contains("_to_")) {
                bool toServer=line.StartsWith("client");
                dec=new Wire(toServer); enc=new Wire(!toServer); group++; continue;
            }
            string[] f=line.Split(' ');
            Packet p=dec.Read(new Partial(Hex(f[2])));
            Check(Print(enc.Encode(p))==f[2],f[0]+" encoding");
            Check(Print(p.Body)==f[1].Substring(10) && p.Id==Hex(f[1])[4],f[0]+" decoding");
            if(group==2) { game.Accept(p); observed.Add(p); }
            if(f[0]=="TEXT") { game.Accept(p); Check(game.Message.Contains("caf\u00e9"),"UTF-8"); }
            frames++;
        }
        Check(game.Me!=null && game.Me.Life==100 && game.Me.Name=="Player" && game.Me.X==8.5f,"self");
        Check(game.Ticks==1 && game.Ground(8,196)==202,"map and tick");
        Check(sent.Count==4 && sent[0].Id==36 && sent[1].Id==11 && sent[2].Id==7 && sent[3].Id==16,"replies");
        int replyBytes=0;
        foreach(Packet reply in sent) replyBytes+=5+reply.Body.Length;
        Check(game.Sent==sent.Count&&game.BytesOut==replyBytes,"outgoing diagnostic totals include packet headers");
        Check(game.Shoot(0) && !game.Shoot(0) && sent.Count==6,"shot cadence and spread");
        Check(sent[4].Body[4]==1 && sent[5].Body[4]==2,"first two native bullet IDs");
        var wrap=new Session(types,0,delegate(Packet p) {});
        foreach(Packet packet in observed) wrap.Accept(packet);
        wrap.Clock=175;
        wrap.Accept(new Writer().Int(2).Int(100).Short(0).End(62));
        Check(wrap.LastPacketAt==175&&wrap.TickPeriod==100&&wrap.LongestGap==175&&wrap.TickJitter>0,"tick gap and jitter");
        for(int i=0;i<65;i++) { wrap.Clock+=1000; wrap.Shoot(0); }
        Check(wrap.Bolts[126].Number==127 && wrap.Bolts[127].Number==0 && wrap.Bolts[128].Number==1,"bullet wrap");
        game.Accept(new Writer().Int(1).Real(7).Real(8).End(52));
        Check(game.Me.X==7 && sent[6].Id==14,"position correction");
        game.Accept(new Writer().Byte(1).Int(2).Byte(0).Real(7).Real(8).Real(0).Short(10).End(19));
        Check(sent[7].Id==22,"incoming projectile");
        game.Accept(new Writer().Text("transfer").Text("").Int(2050).Int(9).Int(4).Short(16).Bytes(new byte[16]).End(39));
        Check(game.Destination==9 && game.Transfer.Length==16,"portal ticket");
        Reject(Hex("0000000400")); Reject(Hex("0000000600")); Reject(Hex("7fffffff00"));
        string xml="<Chars maxNumChars='1'><Char id='1'><ObjectType>782</ObjectType><Level>1</Level></Char>"+
            "<Account><Name>Example</Name></Account><Servers><Server><DNS>game.openrotmg.org</DNS></Server></Servers></Chars>";
        Check(Account.Parse(xml).Characters[0].Type==782,"roster");
        Check(Account.RegistrationError("test+guest@example.org","abcde","abcde",true)=="","registration accepts email aliases");
        Check(Account.RegistrationError("test@example.org","abcde","abcde",false)=="Must agree to register","requires explicit terms acceptance");
        Check(Account.RegistrationError("no@email","12345","12345",true)!=""&&Account.RegistrationError("test@example.org","1234","1234",true)!="","reject bad address and short password");
        Check(Account.RegistrationError("test@example.org","12345","123456",true)!=""&&Account.RegistrationError("test@example.org",new string('x',129),new string('x',129),true)!="","reject mismatched or long password");
        bool verified;
        Check(Account.TryVerify("<Account/>",out verified)&&!verified,"unverified account");
        Check(Account.TryVerify("<Account><VerifiedEmail/></Account>",out verified)&&verified,"verified account marker");
        Check(Account.TryVerify("<Account><Other><VerifiedEmail/></Other></Account>",out verified)&&!verified,"verified marker must be a direct child");
        Check(!Account.TryVerify("<Error>invalid</Error>",out verified)&&!Account.TryVerify("<Account>",out verified)&&!Account.TryVerify("<!DOCTYPE Account><Account/>",out verified),"reject bad account responses");
        var reset=Account.AccountForm(Account.ForgotPath,"test@example.org","hidden","hidden");
        Check(reset.Count==1&&reset["guid"]=="test@example.org","reset never sends a password");
        var change=Account.AccountForm(Account.ChangePath,"test@example.org","old-pass","new-pass");
        Check(change.Count==3&&change["password"]=="old-pass"&&change["newPassword"]=="new-pass","change authenticates with entered password");
        var emailRequest=Account.AccountForm(Account.EmailPath,"test@example.org","example","unused");
        Check(emailRequest.Count==2&&emailRequest["password"]=="example","mail verification requires credentials");
        Check(!Account.Succeeded("<Error><Success/></Error>")&&Account.Succeeded("<Success />"),"only accept successful change response");
        var signup=Account.RegistrationForm("guestid","test+guest@example.org","test&+=123");
        Check(signup["guid"]=="guestid"&&signup["newGUID"]=="test+guest@example.org"&&signup["newPassword"]=="test&+=123"&&!signup.ContainsKey("password"),"registration converts guest with new credentials");
        Check(Account.RegistrationReply("<Success/>\n")==""&&Account.RegistrationReply("<Error>email already registered; sign in instead</Error>").Contains("Sign in")&&!Account.RegistrationReply("test&+=123").Contains("123"),"registration reply handling and redaction");
        string pair=xml.Replace("maxNumChars='1'","maxNumChars='2'").Replace("<Account>",
            "<Char id='37'><ObjectType>784</ObjectType><Level>6</Level></Char><Account>");
        Packet info=new Writer().Int(50).Int(50).Text("Nexus").End(60);
        var joins=new List<Packet>();
        var create=new Session(types,0,joins.Add) {ClassId=784};
        create.Accept(info);create.Accept(info);
        Check(joins.Count==1&&joins[0].Id==36&&new Reader(joins[0].Body).Short()==784,"one creation for repeated map info");
        for(int slot=0;slot<2;slot++) {
            Character saved=Account.Parse(pair).Characters[slot];
            Check(saved.Id==(slot==0?1:37)&&saved.Type==(slot==0?782:784),"independent saved class and ID");
            joins.Clear();
            var load=new Session(types,saved.Id,joins.Add);
            load.Accept(info);load.Accept(info);
            Check(joins.Count==1&&joins[0].Id==45&&new Reader(joins[0].Body).Int()==saved.Id,"saved slot loads by ID only");
        }
        Check(Account.Parse(pair.Replace(">784<",">782<")).Characters.Count==2,"same class in two slots is valid");
        try { Account.Parse(pair.Replace("id='37'","id='0'"));throw new Exception("zero saved ID accepted"); }
        catch(IOException) { passed++; }
        string offline=xml.Replace("game.openrotmg.org","127.0.0.1");
        Check(Account.Parse(offline,true).Host=="127.0.0.1","local roster");
        try { Account.Parse(xml,true); throw new Exception("online server accepted for solo"); }
        catch(IOException) { passed++; }
        try { Account.Parse(offline); throw new Exception("local server accepted for online"); }
        catch(IOException) { passed++; }
        Account details=Account.Parse(xml.Replace("</Char>","<CurrentFame>28</CurrentFame></Char>")
            .Replace("</Account>","<Stats><Fame>120</Fame></Stats><Credits>5</Credits></Account><News><Item><Title>Test</Title></Item></News>"));
        Check(details.Characters[0].Fame==28 && details.Fame==120 && details.Credits==5,"character and account fame");
        Check(details.News.Count==1 && details.News[0]=="Test","character list news");
        Account roster=Account.Parse(xml.Replace("</Account>","<Stats><ClassStats objectType='782'><BestLevel>20</BestLevel><BestFame>400</BestFame></ClassStats></Stats><NextCharSlotPrice>600</NextCharSlotPrice></Account><News><Item><Title>Update</Title><TagLine>Tag</TagLine><Icon>fame</Icon><Date>1234</Date></Item></News>"));
        Account offers=new Account();
        offers.Capacity=2;offers.SlotPrice=800;
        Check(offers.OwnedRows==2&&offers.RosterRows==3&&offers.NextSlotName=="Buy 3rd Character Slot","third slot while an owned slot is empty");
        offers.Capacity=14;
        Check(offers.RosterRows==14,"no extra slot at capacity");
        offers.Capacity=2;offers.SlotPrice=0;
        Check(offers.RosterRows==2,"no purchase without a quote");
        Check(roster.SlotPrice==600&&roster.Stars==3&&roster.BestFame[782]==400,"slot quote and class stars");
        Check(roster.Icons[0]=="fame"&&roster.Tags[0]=="Tag"&&roster.Dates[0]==1234,"news details");
        Check(Account.Parse(xml.Replace("</Account>","<Stats><ClassStats objectType='782'><BestLevel>5</BestLevel></ClassStats></Stats></Account>")).Best(782)==5,"class records");
        Check(types.Get(0x30e).Slots[0]==17&&types.Get(0xa2e).Cost==30,"wizard slot and mana");
        SocialChecks(game,sent);
        try { Account.Parse(xml.Replace("game.openrotmg.org","example.org")); throw new Exception("host accepted"); }
        catch(IOException) { passed++; }
        try { Account.Parse("<!DOCTYPE Chars>"+xml); throw new Exception("DTD accepted"); }
        catch(System.Xml.XmlException) { passed++; }
        Packet hello=Account.Hello("local-example","",-2,0,new byte[0]);
        var h=new Reader(hello.Body);
        Check(h.Text()=="123.5.1" && h.Int()==-2 && Convert.FromBase64String(h.Text()).Length==256 && h.Text()=="","HELLO");
        var server=new TcpListener(IPAddress.Loopback,0);
        server.Start();
        using(var link=new Connection("127.0.0.1",((IPEndPoint)server.LocalEndpoint).Port,hello))
        using(var peer=server.AcceptTcpClient()) {
            peer.ReceiveTimeout=3000;
            NetworkStream s=peer.GetStream(); var codec=new Wire(true);
            Check(codec.Read(s).Id==17,"TCP hello");
            var session=new Session(types,0,link.Send);
            foreach(Packet p in observed) { byte[] b=codec.Encode(p); s.Write(b,0,b.Length); }
            for(int i=0;i<500 && session.Ticks==0;i++) {
                Packet packet;
                while((packet=link.Poll())!=null) session.Accept(packet);
                Thread.Sleep(2);
            }
            Check(session.Ticks==1 && session.Me.Life==100,"TCP world");
            Check(codec.Read(s).Id==36 && codec.Read(s).Id==11 && codec.Read(s).Id==7,"TCP replies");
        }
        server.Stop();
        Console.WriteLine("PASS: "+passed+" checks, "+frames+" upstream packet fixtures, loopback TCP");
    }
    static Writer TradeSlots(Writer w) {
        w.Short(12);
        for(int i=0;i<12;i++) w.Int(i==4?0xa22:-1).Int(0).Byte(i==4?1:0).Byte(0);
        return w;
    }
    static void SocialChecks(Session game,List<Packet> sent) {
        int before=sent.Count;
        game.Accept(new Writer().Text("Example").End(61));
        Check(sent.Count==before&&game.Invitation=="Example","incoming trade requires manual reply");
        game.Accept(TradeSlots(TradeSlots(new Writer()).Text("Example")).End(67));
        game.OfferItem(0);
        Check(sent.Count==before,"locked trade slots");
        game.OfferItem(4); game.AcceptTrade();
        Check(sent.Count==before+1&&sent[before].Id==37&&!game.Deal.Agreed,"trade settle");
        game.Clock+=4000;
        Check(game.Deal.Ready(game.Clock),"offer ready");
        game.Accept(game.Deal.Mine.Write(new Writer()).End(23));
        Check(!game.Deal.Ready(game.Clock)&&game.Deal.Theirs.Given[4],"changes require renewed consent");
        game.Clock+=4000; game.AcceptTrade(); game.AcceptTrade();
        Check(sent.Count==before+2&&sent[before+1].Id==57&&sent[before+1].Body.Length==28,"accept exact slots once");
        game.Accept(new Writer().Int(0).Text("Done").End(12));
        Check(game.Deal==null&&game.Message=="Done","end trade");
        game.Drop(4,-1);
        Check(sent.Count==before+2,"stale drop ignored");
    }
    static void ExpeditionChecks(Types types) {
        byte[] key=new byte[64];
        new System.Security.Cryptography.RNGCryptoServiceProvider().GetBytes(key);
        string id,pass;
        string encrypted=LoginEnvelope.Protect(key,"test@example.invalid","synthetic input");
        Check(LoginEnvelope.Open(key,encrypted,out id,out pass)&&pass=="synthetic input"&&id=="test@example.invalid","restore both login fields");
        Check(encrypted!=LoginEnvelope.Protect(key,id,pass),"fresh IV");
        byte[] modified=Convert.FromBase64String(encrypted); modified[19]^=1;
        Check(!LoginEnvelope.Open(key,Convert.ToBase64String(modified),out id,out pass)&&id==""&&pass=="","modified login rejected");
        Check(!LoginEnvelope.Open(new byte[64],encrypted,out id,out pass),"wrong installation rejected");
        var fx=new Session(types,0,delegate(Packet unused){});
        fx.Accept(new Writer().Real(7).Real(8).Real(3).End(68));
        Check(fx.SpellPixels.Count==10&&fx.SpellPixels[0].VX==15,"radial AOE particle speed and count");
        fx.Fade(.21f);Check(fx.SpellPixels.Count==0,"AOE lifetime");
        foreach(byte pattern in new byte[]{0,4,8,16,20}) {
            var testBolt=new Bolt { Number=3,StartX=14,StartY=16,Angle=.85f,
                Pattern=new Motion { Life=1,Speed=12,Flags=pattern,Amplitude=.13f,Frequency=2 } };
            testBolt.Advance(.5f);float sx=testBolt.X,sy=testBolt.Y;
            testBolt.Advance(.125f);float tx=testBolt.X,ty=testBolt.Y;
            float px,py;
            testBolt.Sample(.5f,out px,out py);
            Check(px==sx&&py==sy,"trail matches projectile path");
            Check(testBolt.X==tx&&testBolt.Y==ty&&testBolt.Age==.625f,"trail never moves live projectile");
        }
        var sea=new WaveField();
        for(int y=0;y<12;y++) for(int x=0;x<12;x++) sea.Tile(x,y,x==6?0:x<9?1:2);
        int foam=WaveField.At(16,20);
        sea.SplashPixel(32,40,3);sea.SplashPixel(33,40,1);sea.SplashPixel(32,41,2);
        sea.SplashPixel(32,40,1);
        Check(sea.Foam[foam]==39,"strongest impact per water art pixel, no adjacent bleed");
        sea.SplashPixel(33,41,3);sea.SplashPixel(48,40,3);sea.SplashPixel(72,40,3);
        sea.SplashPixel(33+256,40,3);
        Check(sea.Foam[foam]==231&&sea.Foam[WaveField.At(24,20)]==0&&sea.Foam[WaveField.At(36,20)]==0,
            "foam confined to water, no bank, lava or wrapped hits");
        sea.ClearFoam();
        Check(sea.Foam[foam]==0,"no foam retained between samples");
        sea.Push(4.2f,5.5f,-.45f);
        for(int k=0;k<10;k++) sea.Advance();
        Check(Math.Abs(sea.Height[WaveField.At(20,22)])>.001f,"footstep propagates across water");
        for(int k=0;k<50;k++) sea.Advance();
        Check(sea.Height[WaveField.At(29,22)]==0,"bank blocks wave propagation");
        sea.Push(9.5f,5.5f,.37f);sea.Advance();
        Check(sea.Height[WaveField.At(38,22)]>0,"viscous impulse");
        for(int k=0;k<160;k++) sea.Advance();
        float amplitude=0;
        foreach(float h in sea.Height) amplitude=Math.Max(amplitude,Math.Abs(h));
        Check(amplitude<.01f,"damped simulation stable");
        sea.Tile(4,5,0);
        Check(sea.Height[WaveField.At(17,22)]==0,"drained tile has no residual wave");
        for(int seed=1;seed<=12;seed++) {
            Island coast=new Island(types,"",seed,true);
            coast.Home();coast.Enter();
            Check(coast.Map=="Ash Coast"&&coast.Save()==""&&!coast.Seen(1,1),"no Nexus or persistence");
            var bag=coast.Near(false);
            Check(bag!=null&&bag.Stat[8]==0xa22&&types.Get(0xe42).Enemy&&types.Get(0xe43).Enemy,"salvage and undead");
            foreach(Actor a in coast.Actors.Values) if(a.Kind.Bag)
                Check(Array.IndexOf(a.Stat,Island.Compass)<0,"no free compass");
            for(int i=0;i<8;i++) {
                int target=coast.CompassGoal;
                coast.Me.Place((target&65535)+.5f,(target>>16)+.5f);
                coast.Step(.016f,0,0);
                Check(coast.Camps==i+1&&!coast.Ended,"distinct camps");
                var cache=coast.Near(false);
                Check(cache!=null&&(cache.Stat[12]==Island.Compass)==(i==2),"third cache only");
                if(i==2) {
                    coast.Swap(cache,4,coast.Me,3);
                    Check(coast.Me.Stat[11]==Island.Compass&&coast.Me.Stat[22]==15,"compass equipment");
                }
            }
            coast.Me.Place(44.5f,44.5f);coast.Step(.016f,0,0);
            Check(coast.Ended&&coast.Won,"return to fountain");
        }
        var siege=new Island(types,"",200,true);
        for(int i=0;i<3600&&!siege.Ended;i++) siege.Step(1f/60,0,0);
        Check(siege.Wave>0&&siege.Ended&&!siege.Won,"horde attacks an idle player");
    }
    static void SoloChecks(Types types) {
        Island solo=new Island(types,"",3107);
        Check(solo.Actors.Count>20 && solo.Me.Life==100 && solo.Me.Type==0x30e && solo.Ground(0,0)==0xb1,"island spawn");
        Check(solo.Shoot(0) && !solo.Shoot(0) && solo.Bolts.Count==2,"staff doubles");
        solo.Use(1,20,30); solo.Use(1,20,30);
        Check(solo.Bolts.Count==22 && solo.Me.Mana==70 && solo.Bolts[3].X==20,"spell cost and cooldown");
        for(int i=0;i<4500&&!solo.Ended;i++) solo.Step(1f/60,0,0);
        Check(solo.Ended && solo.Me.Life==0 && solo.Save().Length==0,"permadeath");
        solo=new Island(types,"",3107);
        for(int i=0;i<200;i++) solo.Step(1f/60,0,1);
        Check(solo.Me.Y<46 && solo.Me.Y>42,"shoreline");
        solo.Home(); Check(solo.Map=="Nexus" && solo.Bolts.Count==0,"escape to nexus");
        solo.Enter(); Check(solo.Map=="Saltwind","enter realm");
        // Play through the centre of both zones. No warp, damage or enemy stat overrides.
        for(int phase=0;phase<2;phase++) {
            for(int i=0;i<5000&&!solo.Ended;i++) {
                Actor q=solo.Actors[solo.Quest];
                if(q.Kind.Portal) break;
                Actor target=q; float nearest=999;
                foreach(Actor e in solo.Actors.Values) if(e.Kind.Enemy) {
                    float d=e.Distance2(solo.Me.X,solo.Me.Y);
                    if(d<nearest) { target=e; nearest=d; }
                }
                if(nearest<50) solo.Shoot((float)Math.Atan2(target.Y-solo.Me.Y,target.X-solo.Me.X));
                if(q.Distance2(solo.Me.X,solo.Me.Y)<32) solo.Use(1,q.X,q.Y);
                if(solo.Me.Life<40) solo.Use(4,0,0);
                solo.Step(1f/60,0,nearest>16?-1:0);
            }
            Check(!solo.Ended && solo.Actors[solo.Quest].Kind.Portal,"quest completed "+phase);
            Actor portal=solo.Actors[solo.Quest],drop=null;
            foreach(Actor a in solo.Actors.Values) if(a.Kind.Bag&&a.Stat[11]>0) drop=a;
            Check(drop!=null && solo.Me.Stat[7]>1,"level and rewards");
            WalkTo(solo,drop);
            Check(solo.Near(false)==drop,"loot reachable");
            int robe=solo.Me.Stat[10],staff=drop.Stat[9];
            solo.Swap(drop,1,solo.Me,2);
            Check(solo.Me.Stat[10]==robe && drop.Stat[9]==staff,"invalid equipment rejected");
            solo.Swap(drop,1,solo.Me,0); solo.Swap(drop,2,solo.Me,2);
            Check(solo.Me.Stat[8]==0xa99+phase && solo.Me.Stat[21]==3+phase,"equipment bonuses");
            WalkTo(solo,portal); solo.Enter();
            Check(solo.Map==(phase==0?"Pirate Cave":"Nexus"),"portal transition "+phase);
        }
        var load=new Island(types,solo.Save());
        Check(load.Won && load.Kills==solo.Kills && load.Me.Stat[8]==0xa9a && load.Me.Stat[21]==4,"offline save round trip");
        Check(new Island(types,"bad").Me.Stat[7]==1,"bad save");
    }
    static void WalkTo(Island solo,Actor target) {
        for(int i=0;i<300&&!solo.Ended;i++) {
            float d=(float)Math.Sqrt(target.Distance2(solo.Me.X,solo.Me.Y));
            if(d<.1f) return;
            solo.Step(1f/60,(target.X-solo.Me.X)/d,(target.Y-solo.Me.Y)/d);
        }
    }
}
