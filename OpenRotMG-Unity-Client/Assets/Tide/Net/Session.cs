using System;
using System.IO;
using System.Collections.Generic;

namespace Tide.Net {
    public sealed partial class Session : World {
        readonly Types types;
        readonly Action<Packet> send;
        public int CharacterId,Destination=-2,Stamp,Ticks;
        public int ClassId=0x30e;
        bool characterRequested;
        float interpolation=.1f;
        readonly HashSet<int> solid=new HashSet<int>(), cover=new HashSet<int>();
        void IndexMap() {
            solid.Clear(); cover.Clear();walls.Clear();floorFlags.Clear();
            foreach(Actor a in Actors.Values) {
                IndexFloor(a);
                if(a.Kind.Full) walls.Add(Cell((int)a.X,(int)a.Y));
                if(a.Kind.Solid) solid.Add(Cell((int)a.X,(int)a.Y));
                if(a.Kind.Cover) cover.Add(Cell((int)a.X,(int)a.Y));
            }
        }
        public byte[] Transfer;
        public string Problem,NextMap="",Killer="";
        public int DeathAccount,DeathCharacter;
        // Native characters start at one. Server-originated volleys use the upper half.
        int bullet=1, nextFire,nextAbility;
        public bool CanTeleport;
        public int Clock,Received,BytesIn,Sent,BytesOut;
        // Arrival times are measured at the game loop, including stalls in the client.
        public int LastTickAt,TickGap,LongestGap,TickPeriod;
        public float TickJitter;
        public int LastPacketAt;
        public Session(Types definitions,int character,Action<Packet> transmit) {
            types=definitions; CharacterId=character;
            send=delegate(Packet packet) {
                transmit(packet);
                Sent++;BytesOut=unchecked(BytesOut+5+packet.Body.Length);
            };
        }

        // Only the server's per-world roster identifies autonomous players.
        readonly HashSet<string> bots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> rosterNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool BotNamed(string name) { return markBots && name!=null && bots.Contains(name); }
        bool markBots,rosterDirty,rosterRetry;
        public bool GuardTeleport,ShowTips;
        static readonly string[] tips={
            "Keep spare gear in your Vault before entering the Realm.",
            "Select a player on the minimap to teleport to them.",
            "Stand near a portal to see its destination.",
            "Return to the Nexus before you run out of health."
        };
        int nextRoster,waitingRoster;
        public void UpdateBotLabels(bool enabled) {
            if(markBots!=enabled) {
                markBots=enabled;
                rosterDirty=enabled;rosterRetry=false;
                // Re-enabling the option should immediately reuse this world's confirmed roster.
                foreach(Actor a in Actors.Values) a.IsBot=enabled&&a.Id!=Self&&a.Kind.Player&&bots.Contains(a.Name);
            }
            if(!enabled||Me==null||Ended||Ticks<2||Clock<nextRoster) return;
            if(!rosterDirty&&waitingRoster==0) return;
            // /who is a private information command. Coalesce arrivals and never poll a quiet world.
            waitingRoster=Clock+6000;nextRoster=Clock+6000;
            rosterDirty=false;
            Chat("/who");
        }
        bool RosterReply(string line) {
            const string prefix="Players online: ";
            if(!line.StartsWith(prefix,StringComparison.Ordinal)) return false;
            bool automatic=waitingRoster>0&&Clock<waitingRoster;
            waitingRoster=0;
            bots.Clear();
            rosterNames.Clear();
            foreach(string part in line.Substring(prefix.Length).Split(',')) {
                string entry=part.Trim();
                if(entry.EndsWith("[bot]",StringComparison.OrdinalIgnoreCase)) {
                    entry=entry.Substring(0,entry.Length-5).TrimEnd();
                    if(entry.Length>0) bots.Add(entry);
                }
                if(entry.Length>0) rosterNames.Add(entry);
            }
            rosterDirty=false;
            bool retry=!rosterRetry;rosterRetry=false;
            foreach(Actor a in Actors.Values) {
                if(a.Id==Self||!a.Kind.Player) continue;
                a.IsBot=BotNamed(a.Name);
                // A player can arrive between sending /who and receiving the reply.
                if(retry&&markBots&&a.Name!=""&&!rosterNames.Contains(a.Name))rosterDirty=rosterRetry=true;
            }
            return automatic;
        }
        public override int PortalClock { get { return Clock; } }
        // UPDATE removes objects outside the view. Keep the original deadline
        // by server object ID across re-entry, for at most the object's lifetime.
        readonly Dictionary<int,int> portalDeadlines=new Dictionary<int,int>();
        readonly Queue<int> portalOrder=new Queue<int>();
        void ObservePortal(Actor a) {
            int lifetime=Actor.PortalLifetime(a.Type);
            // The Incantation opens a native Dungeon Portal for 2400 x 50 ms.
            if(a.Type==0x700&&Map=="Oryx's Chamber") lifetime=120000;
            if(lifetime==0) return;
            int expiry;
            if(!portalDeadlines.TryGetValue(a.Id,out expiry)) {
                while(portalOrder.Count>0&&(portalOrder.Count>=512||portalDeadlines[portalOrder.Peek()]<=Clock))
                    portalDeadlines.Remove(portalOrder.Dequeue());
                portalDeadlines[a.Id]=expiry=Clock+lifetime;
                portalOrder.Enqueue(a.Id);
            }
            a.PortalExpiry=expiry;
        }
        void Status(Reader r,int type) {
            int id=r.Int();
            float x=r.Real(), y=r.Real();
            Actor a;
            if(type>=0) {
                a=new Actor(id,type,types.Get(type));
                a.Place(x,y);
                Actors[id]=a;
                if(a.Kind.Portal) ObservePortal(a);
                if(a.Kind.Bag && Me!=null && Me.Distance2(x,y)<100) Cue(a.Type,11);
            } else if(Actors.TryGetValue(id,out a) && id!=Self) {
                a.MoveTo(x,y,interpolation);
            }
            for(int n=r.Count(3);n>0;n--) {
                int key=r.Byte();
                if(key==31||key==62) {
                    string s=r.Text();
                    if(a!=null && key==31) {
                        if(markBots&&a.Kind.Player&&id!=Self&&a.Name!=s) {
                            if(!rosterNames.Contains(s)){rosterDirty=true;rosterRetry=false;}
                            a.IsBot=BotNamed(s);
                        }
                        a.Name=s;
                    }
                    if(a!=null && key==62) a.Guild=s;
                } else {
                    int value=r.Int();
                    if(a==null || key>=a.Stat.Length) continue;
                    if(type<0 && key==1) {
                        int change=a.Life-value;
                        if(change>a.ReportedDamage) {
                            DamageLabel(a,change-a.ReportedDamage,null);
                            a.Flash=.14f; EnemyHit(a,null,value<=0);
                            if(id==Self) Hurt=.28f;
                        }
                        a.ReportedDamage=0;
                    }
                    if(type<0 && key==7 && value>a.Stat[7]) LevelUp(a);
                    if(type<0 && id==Self && key==6 && value>a.Stat[6]) Label(a,"+"+(value-a.Stat[6])+" XP",0x98ea62);
                    if(key==57||key==35) {
                        bool known=key==57?a.HasFame:a.HasGold;
                        SetRewardStat(a,key,value,type>=0||!known);
                        if(key==57) a.HasFame=true; else a.HasGold=true;
                        continue;
                    }
                    if(key==29&&type<0) ApplyConditions(a,value);
                    else a.Stat[key]=value;
                }
            }
        }
        void DamageLabel(Actor target,int amount,Bolt projectile) {
            if(amount<=0) return;
            bool piercing=target.Condition(27)||(projectile!=null&&(projectile.Pattern.Flags&32)!=0);
            if(projectile==null&&!piercing) {
                for(int i=Impacts.Count-1;i>=0;i--) {
                    Impact hit=Impacts[i];
                    if(hit.Target==target.Id && hit.Directional && hit.Age<.25f) { piercing=hit.Piercing;break; }
                }
            }
            Label(target,"-"+amount,DamageInk(target,target.Life-target.ReportedDamage-amount,piercing,0xff0000));
        }
        void RemoveObject(int id) {
            Actor target;
            // The server excludes the shooter from bullet damage broadcasts.
            // Treat only a recent local contact well inside the view as a possible kill.
            if(Actors.TryGetValue(id,out target)&&target.Kind.Enemy&&Me!=null&&Me.Distance2(target.X,target.Y)<64) {
                for(int i=Impacts.Count-1;i>=0;i--) {
                    Impact hit=Impacts[i];
                    if(hit.Target!=id) continue;
                    if(hit.Directional&&hit.Owner==Self&&!hit.Killed&&hit.Age<=.19f) EnemyHit(target,null,true);
                    break;
                }
            }
            Actors.Remove(id);
        }
        public void Accept(Packet p) {
            LastPacketAt=Clock;Received++; BytesIn=unchecked(BytesIn+p.Body.Length+5);
            var r=new Reader(p.Body);
            switch(p.Id) {
                case 0:
                    r.Int(); Problem=r.Text(); return;
                case 60:
                    // One join request per connection, even if map info is repeated
                    // before the server acknowledges a new character.
                    if(characterRequested) return;
                    Width=r.Int(); Height=r.Int(); Map=r.Text();
                    Say("Production Build #"+Account.Version);Say("Connecting to "+Map);Say("Connected!");
                    if(ShowTips) Say("Tip: "+tips[(Clock&int.MaxValue)%tips.Length]);
                    if(r.Left>=9) { r.Int(); r.Int(); CanTeleport=r.Byte()!=0; }
                    if(Width<=0||Height<=0||Width>65535||Height>65535) throw new IOException("Map bounds");
                    characterRequested=true;
                    send(CharacterId>0?new Writer().Int(CharacterId).End(45):new Writer().Short(ClassId).End(36));
                    return;
                case 31:
                    Self=r.Int(); CharacterId=r.Int(); break;
                case 26:
                    for(int n=r.Count(5);n>0;n--) {
                        int x=r.Short(), y=r.Short(),ground=r.Byte();
                        if(x>=Width||y>=Height) throw new IOException("Tile outside map");
                        Tiles[Cell(x,y)]=ground;
                    }
                    for(int n=r.Count(16);n>0;n--) Status(r,r.Short());
                    for(int n=r.Count(4);n>0;n--) RemoveObject(r.Int());
                    if(Actors.Count>30000 || Tiles.Count>3000000) throw new IOException("World too large");
                    r.Done(); IndexMap(); send(new Writer().End(11)); return;
                case 62:
                    int tick=r.Int(); TickPeriod=r.Int();interpolation=Math.Min(.25f,Math.Max(.025f,TickPeriod*.001f));
                    for(int n=r.Count(14);n>0;n--) Status(r,-1);
                    r.Done();
                    if(Me==null) throw new IOException("Missing local character");
                    if(Ticks>0) {
                        TickGap=Math.Max(0,Clock-LastTickAt);
                        LongestGap=Math.Max(LongestGap,TickGap);
                        TickJitter+=(Math.Abs((float)TickGap-TickPeriod)-TickJitter)*.125f;
                    }
                    LastTickAt=Clock;
                    Ticks++;
                    bool held=Me.Condition(14)||Me.Condition(21);
                    send(new Writer().Int(tick).Int(Clock).Real(held?-1:Me.X).Real(held?-1:Me.Y).Short(0).End(7));
                    return;
                case 6: send(new Writer().Int(r.Int()).Int(Clock).End(16)); break;
                case 52:
                    int id=r.Int(); float gx=r.Real(), gy=r.Real();
                    Actor moved;
                    if(Actors.TryGetValue(id,out moved)) moved.Place(gx,gy);
                    send(new Writer().Int(Clock).End(14)); break;
                case 68:
                    AreaImpact(r.Real(),r.Real(),r.Real());
                    if(Me!=null) send(new Writer().Int(Clock).Real(Me.X).Real(Me.Y).End(59));
                    return;
                case 34: Quest=r.Int(); return;
                case 56: ShowEffect(r);break;
                case 44:
                    int emitter=r.Int(),soundId=r.Byte();
                    Actor soundActor;
                    if(Actors.TryGetValue(emitter,out soundActor)) Cue(soundActor.Type,256+soundId);
                    break;
                case 47:
                    int victim=r.Int(); byte[] effects=r.Bytes(r.Byte()); int damage=r.Short()&65535;
                    bool killed=r.Byte()!=0; int number=r.Byte(),owner=r.Int();
                    Actor hurt;
                    if(Actors.TryGetValue(victim,out hurt)) {
                        Bolt cause=null;
                        if(owner!=0) foreach(Bolt b in Bolts) if(b.Owner==owner&&b.Number==number) { cause=b;break; }
                        hurt.Flash=.12f; EnemyHit(hurt,cause,killed,true);
                        DamageLabel(hurt,damage,cause);
                        float delay=.5f;
                        foreach(byte effect in effects) if(effect<=28&&!hurt.Condition(effect)) ConditionText(hurt,effect,ref delay);
                        hurt.ReportedDamage+=damage; hurt.ReportWindow=.35f;
                        if(victim==Self) Hurt=.25f;
                    }
                    for(int i=Bolts.Count-1;i>=0;i--) if(Bolts[i].Owner==owner && Bolts[i].Number==number &&
                        (Bolts[i].Pattern.Flags&2)==0) Bolts.RemoveAt(i);
                    break;
                case 19: case 13: case 74: Volley(p.Id,r); break;
                case 20:
                    bool named=r.Byte()!=0;Reply=r.Text();ActionPending=false;
                    if(named && pendingName!=null && Me!=null) {
                        Me.Name=pendingName;Me.Stat[56]=1; Reply="Your name is now "+pendingName+".";
                    }
                    pendingName=null;Say(Reply);break;
                case 77:
                    Inviter=r.Text(); InvitedGuild=r.Text(); GuildExpiry=Clock+60000;
                    Say(Inviter+" invited you to "+InvitedGuild+". Type /guildmenu to respond.");break;
                case 58:
                    bool success=r.Byte()!=0; Reply=r.Text(); ActionPending=false;
                    Say(Reply!=""?Reply:success?"Guild updated.":"Guild request declined.");break;
                case 27:
                    int code=r.Int();Reply=r.Text();ActionPending=false;
                    if(Reply=="") Reply=code==0?"Purchase complete.":"Purchase declined.";
                    Say(Reply);break;
                case 46: AccountList(r);return;
                case 25:
                    string name=r.Text(); int speaker=r.Int(),stars=r.Int(),duration=r.Byte(); string to=r.Text();
                    string text=r.Text();
                    if(name==""&&speaker==-1&&stars==-1&&duration==0&&to==""&&RosterReply(text)) return;
                    Actor talker;
                    Actors.TryGetValue(speaker,out talker);
                    // Guild and tell messages can omit the object ID. Resolve those only
                    // against a unique player already in the current world.
                    if(speaker<=0&&stars>=0&&name!="") foreach(Actor candidate in Actors.Values) {
                        if(!candidate.Kind.Player||candidate.Name!=name) continue;
                        if(talker!=null) { talker=null;break; }
                        talker=candidate;
                    }
                    if(Ignored(talker)) return;
                    AddMessage(name,stars,to,text,talker);
                    if(duration>0&&speaker>0&&talker!=null) {
                        talker.Speech=text; talker.SpeechLeft=Math.Min(12,duration);
                        bool guild=to=="*Guild*",tell=to!=""&&!guild;
                        talker.SpeechFill=talker.Kind.Enemy?0x561f1c:guild?0x3e8a00:tell?0x260ab6:0xe1dfdc;
                        talker.SpeechBorder=talker.Kind.Enemy?0xfc8642:guild?0xa6ff5d:tell?0x00f0ff:0xffffff;
                        talker.SpeechColor=talker.Kind.Enemy?0xcdc0bf:guild?0xd3f7cc:tell?0xd3ccf7:0x545454;
                    }
                    return;
                case 63:
                    Actor source;
                    bool known=Actors.TryGetValue(r.Int(),out source);
                    string note=r.Text(); int color=r.Int()&0xffffff;
                    if(known) Label(source,note,color); else Say(note);
                    return;
                case 39:
                    NextMap=r.Text(); string host=r.Text(); int port=r.Int();
                    if(host.Length!=0 || port!=Account.Port) throw new IOException("Unexpected transfer host");
                    Destination=r.Int(); Stamp=r.Int(); Transfer=r.Bytes(r.Short());
                    if(Transfer.Length!=16 || CharacterId<=0) throw new IOException("Invalid transfer ticket");
                    break;
                case 41:
                    DeathAccount=r.Int(); DeathCharacter=r.Int(); Killer=r.Text();
                    Ended=true; Cue(-1,1); Say("Killed by "+Killer); return;
                case 4: if(r.Int()!=0) { Cue(-1,9); Say("Action declined"); } return;
                case 61: case 67: case 23: case 18: case 12: TradePacket(p.Id,r); break;
                default: return; // Unhandled optional events never affect framing.
            }
            r.Done();
        }

        void Volley(int opcode,Reader r) {
            int number=r.Byte(),owner=r.Int(),index=0;
            Actor a;
            Actors.TryGetValue(owner,out a);
            bool enemy=opcode==19;
            int source=enemy?(a==null?-1:a.Type):r.Short();
            if(enemy) index=r.Byte();
            float x=opcode==74?(a==null?0:a.X):r.Real();
            float y=opcode==74?(a==null?0:a.Y):r.Real();
            float angle=r.Real();
            if(opcode!=74) r.Short();
            int count=r.Left==0?1:r.Byte();
            float gap=r.Left==0?0:r.Real();
            if(enemy || (opcode==13 && owner==Self)) send(new Writer().Int(Clock).End(22));
            if(a==null && opcode==74) return;
            if(opcode==74) {
                x+=.3f*(float)Math.Cos(angle); y+=.3f*(float)Math.Sin(angle);
            }
            if(a!=null && count>0) a.Aim(angle+gap*(count-1)*.5f,enemy?.3f:a.ShotPeriod(types.Get(source)));
            for(int j=0;j<count;j++)
                Launch(owner,(number+j)&255,x,y,angle+gap*j,types.Shot(source,index),enemy,owner==Self,source,index);
        }
        bool CanStand(float x,float y) {
            int tile=Ground((int)x,(int)y);
            return x>=0&&y>=0&&tile>=0&&types.Speed[tile]!=0&&
                !solid.Contains(Cell((int)x,(int)y))&&ClearOfWalls(x,y);
        }
        struct GroundHit { public int Cell,Time; }
        readonly List<GroundHit> groundHits=new List<GroundHit>();
        void ReportGround(float x,float y) {
            // Use the exact coordinates going on the wire. The movement tile can be
            // on the opposite side of a lava edge by the time this packet is sent.
            if(!HazardUnder(types,x,y)) return;
            int cell=Cell((int)x,(int)y);
            for(int i=groundHits.Count-1;i>=0;i--) {
                GroundHit hit=groundHits[i];
                if(Clock-hit.Time>500) groundHits.RemoveAt(i);
                else if(hit.Cell==cell) return;
            }
            groundHits.Add(new GroundHit { Cell=cell,Time=Clock });
            send(new Writer().Int(Clock).Real(x).Real(y).End(64));
        }
        public override void Step(float dt,float dx,float dy) {
            Fade(dt);
            Actor p=Me;
            if(p==null||Ended) return;
            int tile=Ground((int)p.X,(int)p.Y);
            if(tile>=0 && !p.Condition(21) && !p.Condition(14)) {
                float speed=p.MoveSpeed;
                float vx=(dx*speed*types.Speed[tile]+types.PushX[tile])*dt;
                float vy=(dy*speed*types.Speed[tile]+types.PushY[tile])*dt;
                float px=p.X,py=p.Y;
                if(vx!=0 && CanStand(px+vx,py)) p.X+=vx;
                if(vy!=0 && CanStand(p.X,py+vy)) p.Y+=vy;
                p.Moved(p.X==px?0:vx,p.Y==py?0:vy);
                p.FaceInput(dx,dy);
            }
            if(!p.Condition(21)) ReportGround(p.X,p.Y);
            for(int i=Bolts.Count-1;i>=0;i--) {
                Bolt b=Bolts[i];
                float ox=b.X,oy=b.Y;
                b.Advance(dt);
                if(b.Age>=b.Pattern.Life || BlockedShot(b,ox,oy,cover) || Ground((int)b.X,(int)b.Y)<0) {
                    Bolts.RemoveAt(i); continue;
                }
                if(b.Hostile && p.Distance2(b.X,b.Y)<.25f) {
                    send(new Writer().Byte(b.Number).Int(b.Owner).End(24));
                    Bolts.RemoveAt(i);
                } else if(b.Local) {
                    foreach(Actor a in Actors.Values) {
                        if(!a.Kind.Enemy||a.Distance2(b.X,b.Y)>.25f || (b.Hits!=null && b.Hits.Contains(a.Id))) continue;
                        EnemyHit(a,b);
                        send(new Writer().Int(Clock).Byte(b.Number).Int(a.Id).Byte(0).End(76));
                        if((b.Pattern.Flags&2)==0) { Bolts.RemoveAt(i); break; }
                        if(b.Hits==null) b.Hits=new System.Collections.Generic.List<int>();
                        b.Hits.Add(a.Id);
                    }
                }
            }
        }
        public override bool Shoot(float angle) {
            Actor p=Me;
            if(p==null || p.Stat[8]<0 || Clock<nextFire || p.Condition(7) || p.Condition(21)) return false;
            int weapon=p.Stat[8];
            Kind k=types.Get(weapon);
            nextFire=Clock+(int)Math.Ceiling(1000*p.ShotPeriod(k));
            Fire(p,weapon,k,angle);
            return true;
        }
        void Fire(Actor p,int weapon,Kind k,float angle) {
            if(k.Shots>0) Cue(weapon,10);
            p.Aim(angle,p.ShotPeriod(k));
            float x=p.X+.3f*(float)Math.Cos(angle), y=p.Y+.3f*(float)Math.Sin(angle);
            for(int j=0;j<k.Shots;j++) {
                float dir=angle+(j-(k.Shots-1)*.5f)*k.Arc;
                send(new Writer().Int(Clock).Byte(bullet).Short(weapon).Real(x).Real(y).Real(dir).End(38));
                Launch(Self,bullet,x,y,dir,types.Shot(weapon,0),false,true,weapon);
                bullet=(bullet+1)&127;
            }
        }
        public void Chat(string line) {
            if(String.IsNullOrEmpty(line)||line.Length>100) return;
            if(GuardTeleport) {
                string command=line.TrimStart();
                if(command.StartsWith("/teleport",StringComparison.OrdinalIgnoreCase)&&
                    (command.Length==9||char.IsWhiteSpace(command[9]))) {
                    Cue(-1,9);Say("Teleport Guard is on.");return;
                }
            }
            send(new Writer().Text(line).End(69));
        }
        public override void Home() { if(Me!=null && Map!="Nexus") send(new Writer().End(42)); }
        public override void Enter() {
            Actor door=Near(true);
            if(door!=null && door.Type==0x72f && String.IsNullOrEmpty(Me.Guild)) {
                Say("Join a guild before entering its hall.");
                Label(Me,"No guild",0xffb455);
                return;
            }
            if(door!=null) send(new Writer().Int(door.Id).End(3));
            else Say("Move closer to a portal");
        }
        Writer Slot(Writer w,Actor a,int index) { return w.Int(a.Id).Byte(index).Short(a.Stat[8+index]); }
        public bool UseBag(Actor bag,int index) {
            if(Me==null || bag==null || bag!=Near(false) || index<0 || index>=8 || Me.Condition(21)) return false;
            int item=bag.Stat[8+index];
            Kind k=types.Get(item);
            if(item<0||!k.Consumable||k.PetType!=0) return false;
            send(Slot(new Writer().Int(Clock),bag,index).Real(Me.X).Real(Me.Y).End(30));
            Cue(-1,8);
            return true;
        }
        public override void Use(int index,float x,float y) {
            if(Me==null || index<0 || index>=12 || Me.Stat[8+index]<0 || Me.Condition(21)) return;
            int item=Me.Stat[8+index];
            var k=types.Get(item);
            if(index==1) {
                if(Me.Condition(2)||Me.Condition(7)||Clock<nextAbility) return;
                if(Me.Mana<k.Cost) { Cue(-1,5); return; }
                if(x<0||y<0||x>=Width||y>=Height) { Cue(-1,9);return; }
                nextAbility=Clock+(int)(1000*k.Cooldown);
            }
            if(index!=1 && !k.InventoryUse) return;
            // Permanent companion activation belongs to a backpack slot. The
            // server decides whether to summon or dismiss and owns the cooldown.
            if(k.PetType!=0) {
                if(index<4) return;
                x=y=0;
            }
            if(k.InventoryUse) Cue(-1,8);
            send(Slot(new Writer().Int(Clock),Me,index).Real(x).Real(y).End(30));
            if(index==1 && k.ShootAbility) Fire(Me,item,k,(float)Math.Atan2(y-Me.Y,x-Me.X));
        }
        public override void Swap(Actor a,int from,Actor b,int to) {
            if(a==null || b==null || Me==null || (a==b&&from==to)) return;
            if(from<0 || from>=(a==Me?12:8) || to<0 || to>=(b==Me?12:8)) return;
            if(a!=Me && a!=Near(false) || b!=Me && b!=Near(false)) return;
            int source=a.Stat[8+from],dest=b.Stat[8+to];
            if(source<0&&dest<0) return;
            if(a==Me&&from<4&&dest>=0&&EquipmentSlot(types.Get(dest))!=from ||
                b==Me&&to<4&&source>=0&&EquipmentSlot(types.Get(source))!=to) {
                Cue(-1,9);return;
            }
            Writer w=new Writer().Int(Clock).Real(Me.X).Real(Me.Y);
            send(Slot(Slot(w,a,from),b,to).End(65));
            Cue(-1,7);
        }
    }
}
