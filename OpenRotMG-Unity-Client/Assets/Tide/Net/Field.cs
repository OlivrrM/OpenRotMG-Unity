using System;
using System.Collections.Generic;

namespace Tide.Net {
    public sealed class ChatLine {
        public string Name,To,Body;
        public Actor Speaker;
        public int Stars;
        // Bounded by the chat history. Reflow only on a change of font or name style.
        internal string[] Rows=null;
        internal int LayoutKey=0;
        internal string Prefix="";
        internal float Offset=0;
    }
    public sealed class Impact {
        public float X,Y,Age;
        public int Source,Index,Target,Owner,Number,Size=100;
        public int[] Palette;
        public bool Directional,Killed,Piercing;
        public float Angle,Speed;
        public Fragment[] Particles;
        public struct Fragment {
            public float DX,DY,Life;
            public int Color;
        }
        public void Contact(Bolt b) {
            Directional=true; Owner=b.Owner; Number=b.Number; Angle=b.Angle;
            Speed=b.Pattern.Speed; Piercing=(b.Pattern.Flags&32)!=0;
        }
        public void Emit(Random random,int[] colors,float probability,int overrideColor) {
            if(colors==null||colors.Length==0) { Particles=new Fragment[0];return; }
            bool hit=Directional&&!Killed;
            int count=Target==0?3:Killed?30:10;
            Particles=new Fragment[count];
            // Motion.Speed is already in tiles/s, one tenth of the XML speed.
            double vx=hit?-Math.Cos(Angle)*Speed/60:0,vy=hit?-Math.Sin(Angle)*Speed/60:0;
            double spread=hit?.4:1;
            for(int i=0;i<count;i++) {
                Particles[i]=new Fragment {
                    Color=random.NextDouble()<probability?overrideColor:colors[random.Next(colors.Length)],
                    Life=(200+random.Next(100))*.001f,
                    DX=(float)(8*(vx+(random.NextDouble()-.5)*spread)),
                    DY=(float)(8*(vy+(random.NextDouble()-.5)*spread))
                };
            }
        }
    }
    public abstract partial class World {
        public readonly List<Impact> Impacts=new List<Impact>();
        public void EnemyHit(Actor victim,Bolt bolt=null,bool lethal=false,bool report=false) {
            // Local contacts can be followed by an HP delta. Remote hits can have
            // both a damage event and a stat change. Keep distinct arrows distinct.
            bool fatal=lethal;
            for(int i=Impacts.Count-1;i>=0;i--) {
                Impact last=Impacts[i];
                if(last.Target!=victim.Id||last.Age>.19f) continue;
                if(bolt!=null && last.Directional && (last.Owner!=bolt.Owner||last.Number!=bolt.Number)) continue;
                if(report&&bolt==null&&!fatal&&!last.Directional) break;
                if(!fatal||last.Killed) return;
                Impacts.RemoveAt(i); break;
            }
            if(Impacts.Count>=64) Impacts.RemoveAt(0);
            var hit=new Impact { X=victim.X,Y=victim.Y,Target=victim.Id,Source=victim.Type,
                Palette=victim.Palette,Size=victim.Stat[2],Killed=fatal };
            if(bolt!=null) hit.Contact(bolt);
            Impacts.Add(hit);
            if(Me==null||victim==Me||Me.Distance2(victim.X,victim.Y)<=36) Cue(victim.Type,fatal?2:1);
        }
        public void LevelUp(Actor a) {
            a.LevelTime=2;
            if(a==Me) { Label(a,"Level up!",0x00ff00);Cue(-1,3); }
        }
        public readonly List<ChatLine> ChatLog=new List<ChatLine>();
        public int Scroll;
        public Action<int,int> Sound;
        public void Cue(int source,int kind) { if(Sound!=null) Sound(source,kind); }
        protected readonly HashSet<int> walls=new HashSet<int>();
        public void AddMessage(string name,int stars,string recipient,string text,Actor speaker=null) {
            // A full Realm's /who list can exceed the player-message limit.
            int limit=name==""||name.StartsWith("*")||name.StartsWith("@")?4096:512;
            if(text.Length>limit) text=text.Substring(0,limit);
            if(ChatLog.Count>=100) { ChatLog.RemoveAt(0);Messages.RemoveAt(0); }
            ChatLog.Add(new ChatLine { Name=name,Stars=stars,To=recipient,Body=text,Speaker=speaker });
            Messages.Add(name==""?text:name+"  "+text);
            Message=Messages[Messages.Count-1];
            Notice=12; Scroll=0;
        }
        public bool ClearOfWalls(float x,float y) {
            const float r=.4899f;
            int l=(int)Math.Floor(x-r),t=(int)Math.Floor(y-r),b=(int)(y+r),e=(int)(x+r);
            return !walls.Contains(Cell(l,t))&&!walls.Contains(Cell(l,b))&&!walls.Contains(Cell(e,t))&&!walls.Contains(Cell(e,b));
        }
        // Traverse each square touched by this segment, including short crossings at the corners.
        public bool BlockedShot(Bolt b,float oldX,float oldY,HashSet<int> obstacles) {
            if((b.Pattern.Flags&1)!=0) return false;
            int x=(int)Math.Floor(oldX),y=(int)Math.Floor(oldY);
            float dx=b.X-oldX,dy=b.Y-oldY;
            int sx=dx<0?-1:1,sy=dy<0?-1:1;
            float tx=dx==0?float.MaxValue:(x+(sx>0?1:0)-oldX)/dx;
            float ty=dy==0?float.MaxValue:(y+(sy>0?1:0)-oldY)/dy;
            float t=0;
            for(int i=0;i<128 && t<=1;i++) {
                if(obstacles.Contains(Cell(x,y))) {
                    if(Impacts.Count>=64) Impacts.RemoveAt(0);
                    var hit=new Impact { X=oldX+t*dx,Y=oldY+t*dy,Source=b.Source,Index=b.Index };
                    hit.Contact(b);Impacts.Add(hit);
                    return true;
                }
                if(tx==ty) {
                    if(dx==0) break;
                    t=tx;tx+=1/Math.Abs(dx);ty+=1/Math.Abs(dy);x+=sx;y+=sy;
                }
                else if(tx<ty) { t=tx;tx+=1/Math.Abs(dx);x+=sx; }
                else { t=ty;ty+=1/Math.Abs(dy);y+=sy; }
            }
            return false;
        }
        public Actor Service() {
            if(Me==null) return null;
            Actor best=null;float range=2.25f;
            foreach(Actor a in Actors.Values) {
                if(a.Type!=0x1dc && a.Type!=0x1cc && a.Type!=0x1cb && a.Type!=0x1ca && a.Type!=0x505 && !GuildRoll.IsService(a.Type)) continue;
                float d=Me.Distance2(a.X,a.Y);
                if(d<range) { best=a;range=d; }
            }
            return best;
        }
    }
    public sealed partial class Session {
        public string Reply="";
        public bool ActionPending;
        string pendingName;
        public bool ChangeName(Actor npc,string text,int price) {
            if(Me==null||ActionPending||npc==null||npc.Type!=0x1dc||npc!=Service()||
               text==null||text.Length<3||text.Length>10||price!=(Me.Stat[56]>0?1000:0)||Me.Stat[35]<price) return false;
            foreach(char ch in text) if(!(ch>='A'&&ch<='Z'||ch>='a'&&ch<='z')) return false;
            ActionPending=true;pendingName=text;
            send(new Writer().Text(text).End(33));return true;
        }
        public bool Buy(Actor npc,int item,int price,int currency) {
            if(Me==null||ActionPending||npc==null||npc!=Service()||
                (npc.Type==0x505 ? item!=0x504||currency!=0 : npc.Type!=0x1ca||npc.Stat[34]!=item||npc.Stat[42]<=0)||
                item<=0||npc.Stat[36]!=price||price<=0||Me.Stat[30]<npc.Stat[45]||
                currency!=npc.Stat[40]||currency<0||currency>1||Me.Stat[currency==0?35:39]<price) return false;
            ActionPending=true;
            send(new Writer().Int(npc.Id).End(50));return true;
        }
    }
}
