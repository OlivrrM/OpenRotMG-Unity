using UnityEngine;
using Tide.Net;

namespace Tide {
    public sealed partial class Canvas2D {
        // The white stroke and its black keyline share a centre on every device.
        // Make a continuous annulus so joins stay clean even at low resolutions.
        void CursorRing(Vector2 center,float radius,float width,int sides,int ink) {
            Vector2 prev=Vector2.right;
            for(int j=1;j<=sides;j++) {
                Vector2 dir=Controls.Rotate(Vector2.right,2*Mathf.PI*j/sides);
                int q=count;
                BoxAt(80,0,1,1,ink);
                if(count==q) return;
                for(int k=0;k<4;k++) {
                    Vector2 v=center+(k==0||k==3?prev:dir)*(radius+(k<2?.5f:-.5f)*width);
                    vertices[q+k]=new Vector3(v.x,360-v.y,Depth);
                }
                prev=dir;
            }
        }
        // Keep the player's chosen sight and its exact point of impact. Four
        // outlined corners mark a held cast even when the guide line is off.
        void AbilityCorners(Vector2 p,bool large) {
            // Stay inside the 14-unit margin used by Controls.AimLimit.
            float radius=large?11.7f:9.1f,arm=large?4.8f:4;
            for(int layer=0;layer<2;layer++) {
                float half=layer==0?1.65f:.8f;
                int ink=layer==0?0x080603:0xffdc50;
                for(int x=-1;x<=1;x+=2) for(int y=-1;y<=1;y+=2) {
                    float cx=p.x+x*radius,cy=p.y+y*radius;
                    BoxAt(cx-(x>0?arm:0)-half,cy-half,arm+2*half,2*half,ink);
                    BoxAt(cx-half,cy-(y>0?arm:0)-half,2*half,arm+2*half,ink);
                }
            }
        }
        public void Reticle(Vector2 p,int style,bool large,bool ability=false) {
            if(ability) AbilityCorners(p,large);
            float s=large?1.4f:1;
            for(int layer=0;layer<2;layer++) {
                float edge=layer==0?.6f:0;
                float width=(1.2f+2*edge)*s;
                int ink=layer==0?0:0xffffff;
                if(style==0||style==4) CursorRing(p,5.15f*s,width,32,ink);
                if(style==2) CursorRing(p,6.3f*s,width,4,ink);
                if(style==0||style==1) {
                    float end=(7.35f+edge)*s,gap=(style==0?0:2.6f-edge)*s;
                    for(int i=-1;i<=1;i+=2) {
                        float start=i<0?-end:gap;
                        BoxAt(p.x+start,p.y-width*.5f,end-gap,width,ink);
                        BoxAt(p.x-width*.5f,p.y+start,width,end-gap,ink);
                    }
                }
                if(style==2||style==3) {
                    float half=((style==3?1.65f:.85f)+edge)*s;
                    BoxAt(p.x-half,p.y-half,2*half,2*half,ink);
                }
            }
        }
        public void Soft(float cx,float cy,float w,float h,int alpha,int color=0,float angle=0) {
            int i=count;
            BoxAt(cx-w*.5f,cy-h*.5f,w,h,color,alpha,5);
            if(i==count) return;
            uv[i]=Vector2.zero;uv[i+1]=Vector2.right;uv[i+2]=Vector2.one;uv[i+3]=Vector2.up;
            if(angle!=0) {
                float co=Mathf.Cos(angle),si=Mathf.Sin(angle);
                for(int k=i;k<i+4;k++) {
                    float dx=vertices[k].x-cx,dy=360-vertices[k].y-cy;
                    vertices[k]=new Vector3(cx+co*dx-si*dy,360-cy-si*dx-co*dy,Depth);
                }
            }
        }
        public void Stroke(Vector2 a,Vector2 b,float width,int color,int alpha) {
            Vector2 d=(b-a).normalized;
            Vector2 n=new Vector2(-d.y,d.x)*(width*.5f);
            int i=count;
            BoxAt(80,0,1,1,color,alpha);
            if(count==i) return;
            vertices[i]=new Vector3(a.x+n.x,360-a.y-n.y,Depth);
            vertices[i+1]=new Vector3(b.x+n.x,360-b.y-n.y,Depth);
            vertices[i+2]=new Vector3(b.x-n.x,360-b.y+n.y,Depth);
            vertices[i+3]=new Vector3(a.x-n.x,360-a.y+n.y,Depth);
        }
        public void Pointer(Vector2 tip,Vector2 root,float halfWidth,int color) {
            Vector2 d=(tip-root).normalized;
            Vector2 n=new Vector2(-d.y,d.x)*halfWidth;
            int i=count;
            BoxAt(80,0,1,1,color);
            if(i==count) return;
            vertices[i]=new Vector3(root.x+n.x,360-root.y-n.y,Depth);
            vertices[i+1]=new Vector3(root.x-n.x,360-root.y+n.y,Depth);
            vertices[i+2]=vertices[i+3]=new Vector3(tip.x,360-tip.y,Depth);
        }
        public bool FameRanks;
        static readonly string[] metals={"Bronze","Steel","Gold","Platinum"};
        readonly string[] badgeNames=new string[36];
        static readonly int[] metalColors={0xd96216,0x8e9bdd,0xd9a110,0xffffff};
        // The nine silhouettes from the supplied pre-star chart. Grades 4-6
        // reverse the first three chevrons. Slots 127-135 sit between the fonts.
        void FameInsignia() {
            for(int r=0;r<badgeNames.Length;r++) badgeNames[r]=metals[r/9]+" "+(r%9+1);
            int[][] shapes={
                new[]{129,195,231,255,255,126,60,24},
                new[]{195,231,126,60,219,231,126,60,24},
                new[]{129,195,102,189,219,102,189,219,102,60,24},
                new[]{12,30,63,63,30,12},
                new[]{48,120,252,510,1023,1023,510,252,120,48},
                new[]{96,240,504,1020,1950,3855,3855,1950,1020,504,240,96}
            };
            for(int k=0;k<9;k++) {
                int[] rows=shapes[k<6?k%3:k-3];
                int width=k<6?8:k==6?6:k==7?10:12;
                for(int j=0;j<rows.Length;j++) {
                    int bits=rows[k>=3&&k<6?rows.Length-1-j:j];
                    for(int i=0;i<width;i++) if((bits&(1<<i))!=0)
                        Paint(127+k,(16-width)/2+i,(16-rows.Length)/2+j,0xffffff);
                }
            }
        }
        void Insignia(int rank,float x,float y,float size) {
            if(rank<=0) {
                // A hollow chevron marks a character below the first fame threshold.
                float u=size/16;
                for(int i=0;i<5;i++) {
                    RectAt(x+(3+i)*u,y+(5+i)*u,2*u,2*u,0xbfc3ce);
                    RectAt(x+(11-i)*u,y+(5+i)*u,2*u,2*u,0xbfc3ce);
                }
                return;
            }
            int slot=127+(rank-1)%9;
            Sprite(slot,Origin+x*Unit,(y+1)*Unit,size*Unit,0,false,0,195);
            Sprite(slot,Origin+x*Unit,y*Unit,size*Unit,0,false,metalColors[(rank-1)/9]);
        }
        public bool BotMarks;
        public void PlayerRank(Actor who,float x,float y) {
            if(BotMarks&&who!=null&&who.IsBot) {
                int rank=who.Badge;
                int color=FameRanks?(rank==0?0xbfc3ce:metalColors[(rank-1)/9]):RankColor(who.Stat[30]);
                Diamond(x,y,color);return;
            }
            if(!FameRanks) { RankStar(who.Stat[30],x,y);return; }
            Soft(Origin+(x+8)*Unit,(y+8)*Unit,16,16,225);
            Bevel(x,y,16,16,0x121212,4,165);
            Insignia(who.Badge,x,y,16);
        }
        public void RankPanel(float x,int stars,int fame,int opacity=125) {
            if(!FameRanks) {
                Bevel(x,6,38,25,0,6,opacity);
                Label(stars.ToString(),x+10,9,16,0xb3b3b3,true,true,18);
                RankStar(stars,x+18,9,17,false);
                return;
            }
            int rank=FameRank.Of(fame);
            string title=rank==0?"Unranked":badgeNames[rank-1];
            Bevel(x,6,Measure(title,16)+34,25,0,6,165);
            Insignia(rank,x+3,8,20);
            Label(title,x+26,9,16,rank==0?0xbfc3ce:metalColors[(rank-1)/9]);
        }
        public void Diamond(float x,float y,int color) {
            Soft(Origin+(x+8)*Unit,(y+8)*Unit,16,16,235);
            Bevel(x,y,16,16,0x121212,4,140);
            // One rotated solid quad gives all four corners a single tip at any HUD scale.
            const float side=11f*.70710678f;
            Region(2,18,1,1,Origin+(x+8-side*.5f)*Unit,(y+8-side*.5f)*Unit,
                side*Unit,side*Unit,color,255,0,false,false,Mathf.PI*.25f);
        }
        public static int RankColor(int stars) {
            return stars==-2?0x373737:stars<0?0xaaaaaa:stars<13?0x8a98de:stars<26?0x314ddb:stars<39?0xc1272d:stars<52?0xf7931e:stars<65?0xffff00:0xffffff;
        }
        public void RankStar(int stars,float x,float y,float diameter=16,bool backing=true) {
            int color=RankColor(stars);
            if(backing) {
                Soft(Origin+(x+diameter*.5f)*Unit,(y+diameter*.5f)*Unit,diameter,diameter,235);
                Bevel(x,y,diameter,diameter,0x121212,4,140);
                x+=2;y+=2;diameter-=4;
            }
            Frame f;
            if(graphics.TryGetValue(15,out f)) Draw(f,Origin+x*Unit,y*Unit,diameter*Unit,diameter*Unit,0,false,color);
            else Label("*",x,y,14,color);
        }
        public void Coin(bool gold,float x,float y,float diameter) {
            Frame f=Catalog.ObjectIcon(gold?225:224);
            if(f.W>0) Outline(f,Origin+x*Unit,y*Unit,diameter*Unit,diameter*Unit);
            else Label(gold?"G":"F",x,y,16,gold?World.GoldColor:World.FameColor);
        }
    }
    public sealed partial class Painter {
        int NameColor(Actor a) {
            return a.Guild.Length!=0&&a.Guild==player.Guild?0x66ff66:a.Stat[56]>0?0xffdc00:0xdddddd;
        }
        // Solve the drop's arc once. Foam on the water starts at the end
        // of the flight, even when a frame skips over the moment of contact.
        const float FountainStart=.75f,FountainLift=6.5f,FountainGravity=4.9f,FountainSpeed=.8f;
        static readonly float FountainFlight=(FountainLift+Mathf.Sqrt(FountainLift*FountainLift+
            4*FountainGravity*FountainStart))/(2*FountainGravity);
        static float FountainDirection(int id,int burst,int drop) {
            int seed=unchecked(burst*73856093+id*19349663+drop*83492791);
            seed=unchecked((seed^(seed>>16))*0x45d9f3b);
            return (seed&65535)*(2*Mathf.PI/65536);
        }
        void Fountain(Actor a) {
            Vector2 p=Project(a.X,a.Y);
            // The movie schedules bursts on 50 ms boundaries. Each drop gets its
            // own direction, keeping the arc stable when the camera rotates.
            float now=Time.time;
            int burst=Mathf.FloorToInt(now*20);
            for(int i=0;i<30;i++) {
                float t=now-(burst-i)*.05f;
                float height=FountainStart+FountainLift*t-FountainGravity*t*t;
                if(height<=0) continue;
                float radius=FountainSpeed*t,r=size*.10f;
                for(int j=0;j<4;j++) {
                    float direction=rotation+FountainDirection(a.Id,burst-i,j);
                    float x=p.x+size*radius*Mathf.Cos(direction);
                    float y=p.y+size*(radius*Mathf.Sin(direction)-height);
                    c.BoxAt(x-r*.5f-.55f,y-r*.5f-.55f,r+1.1f,r+1.1f,0x131827,230);
                    c.BoxAt(x-r*.5f,y-r*.5f,r,r,0x4165d5);
                }
            }
        }
        readonly System.Random debris=new System.Random();
        // Index is the one-based condition number. Flash cycles Weak and Paralyzed.
        static readonly int[] conditionIcons={-1,-1,32,34,1,39,44,45,41,42,43,2,-1,-1,53,0,46,-1,47,49,50,-1,-1,-1,-1,17,16,55,42};
        void Conditions(Actor a,float x,float top) {
            int count=0,phase=(int)(Time.time*2);
            for(int i=2;i<conditionIcons.Length;i++) if(conditionIcons[i]>=0&&a.Condition(i)) count++;
            x-=count*4.8f;
            for(int i=2;i<conditionIcons.Length;i++) {
                int icon=conditionIcons[i];
                if(icon<0||!a.Condition(i)) continue;
                if(i==3) icon+=phase%4;
                if(i==14) icon+=phase%2;
                c.Outline(c.Catalog.SmallIcon(icon),x+2.4f,top-8.4f,4.8f,4.8f);
                x+=9.6f;
            }
        }
        void LevelSpiral(Actor a) {
            float t=1-a.LevelTime*.5f,edge=size*.10f;
            for(int i=0;i<20;i++) {
                float fraction=i/20f,z=2*t-1+fraction;
                if(z<0||z>1) continue;
                for(int side=0;side<2;side++) {
                    float angle=2*Mathf.PI*(fraction+t)+side*Mathf.PI;
                    Vector2 p=Project(a.X+.5f*Mathf.Cos(angle),a.Y+.5f*Mathf.Sin(angle));
                    float x=p.x-edge*.5f,y=p.y-z*size-edge*.5f;
                    c.BoxAt(x-.6f,y-.6f,edge+1.2f,edge+1.2f,0);
                    c.BoxAt(x,y,edge,edge,0x00ff00);
                }
            }
        }
        void Details(World w,Controls pad,Options opt) {
            foreach(Actor a in visible) {
                if(a.Type==0x1c7) Fountain(a);
                if(a.LevelTime>0) LevelSpiral(a);
            }
            foreach(SpellPixel fx in w.SpellPixels) {
                float t=fx.Age;
                if(t<0) continue;
                float x=fx.X+t*fx.VX,y=fx.Y+t*fx.VY;
                if(fx.Anchor!=null) { x+=fx.Anchor.X;y+=fx.Anchor.Y; }
                float z=fx.Z+t*fx.VZ+fx.Arc*Mathf.Sin(Mathf.PI*t/fx.Life);
                Vector2 p=Project(x,y);
                float side=Mathf.Floor(fx.Size*(fx.Shrink?1-t/fx.Life:1)/20)*size/50;
                if(side<=0) continue;
                x=p.x-.5f*side;y=p.y-z*size-.5f*side;
                c.BoxAt(x-.6f,y-.6f,side+1.2f,side+1.2f,0);
                c.BoxAt(x,y,side,side,fx.Color);
            }
            if(opt.Enabled(Options.Hits)) foreach(Impact hit in w.Impacts) {
                if(hit.Particles==null) {
                    Definition def=hit.Target==0?c.Catalog.Projectile(hit.Source,hit.Index):c.Catalog.Find(hit.Source);
                    if(def==null) continue;
                    hit.Emit(debris,hit.Palette??def.Palette,def.BloodProbability,def.BloodColor);
                }
                float side=Mathf.Max(1,hit.Size/20)*size/50f;
                foreach(Impact.Fragment part in hit.Particles) {
                    if(hit.Age>=part.Life) continue;
                    Vector2 p=Project(hit.X+hit.Age*part.DX,hit.Y+hit.Age*part.DY);
                    float x=p.x-side*.5f,y=p.y-size*.5f-side*.5f;
                    c.BoxAt(x-.6f,y-.6f,side+1.2f,side+1.2f,0);
                    c.BoxAt(x,y,side,side,part.Color);
                }
            }
            foreach(Actor a in visible) {
                if(a==player||!a.Kind.Player||a.Name.Length==0) continue;
                Vector2 p=Project(a.X,a.Y);
                int gap=20;
                float width=Mathf.Min(120,c.Measure(a.Name,16)),x=(p.x-c.Origin)/.6f-(width+gap)/2,y=p.y/.6f+5;
                int nameStart=c.QuadCount;
                c.PlayerRank(a,x,y);
                c.Label(a.Name,x+gap,y,16,NameColor(a),true,false,120);
                c.FadeFrom(nameStart,opt.OtherAlpha);
            }
            // A speaker can be offscreen while part of its balloon is still visible.
            if(!opt.Values[14]) foreach(Actor a in w.Actors.Values) {
                if(a!=player&&a.Kind.Player&&opt.OtherAlpha==0) continue;
                if(a.SpeechLeft>0) Bubble(a,a.Speech,a.SpeechColor,a.SpeechFill,a.SpeechBorder,false);
                else if(a.Type==0x1ca&&a.Stat[34]>0) {
                    int mins=a.Stat[43],discount=a.Stat[44];
                    if(mins>0&&mins<=5&&(discount<=0||(int)Time.time%6<3))
                        Bubble(a,"Going in "+mins+(mins==1?" min!":" mins!"),0xff8d42,0x571d1d);
                    else if(discount>0) Bubble(a,discount+"% off!",0xffff99,0x68771b);
                }
            }
            Actor target;
            if(!opt.Values[15]&&w.Actors.TryGetValue(w.Quest,out target)&&target!=player) Quest(target,pad);
        }
        string NextLine(string text,ref int start,bool bold,float limit) {
            int end=start,space=-1;
            float used=0;
            while(end<text.Length&&text[end]!='\n') {
                char ch=text[end];
                if(ch==' ') space=end;
                float advance=c.Advance(ch,14,bold);
                if(used+advance>limit && end>start) break;
                used+=advance;end++;
            }
            if(end<text.Length&&text[end]!='\n'&&space>start) end=space;
            string part=text.Substring(start,end-start).TrimEnd();
            start=end;
            if(start<text.Length&&text[start]=='\n') start++;
            while(start<text.Length&&text[start]==' ') start++;
            return part;
        }
        int WrapText(string text,bool bold,out float width,float limit) {
            int lines=0,start=0;
            width=0;
            while(start<text.Length&&lines<parts.Length) {
                string part=NextLine(text,ref start,bold,limit);
                parts[lines++]=part;
                width=Mathf.Max(width,c.Measure(part,14,bold));
            }
            return lines;
        }
        void Bubble(Actor a,string text,int ink,int fill,int border=-1,bool bold=true) {
            if(string.IsNullOrEmpty(text)) return;
            if(border<0) border=ink;
            Vector2 p=Project(a.X,a.Y);
            if(p.x<left-120||p.x>right+120||p.y<0) return;
            Definition d=c.Catalog.Find(a.Type);
            float rows=d!=null&&d.Tiles.Length>0?d.Tiles[0].H:8;
            float bottom=(p.y-size*rows*a.Stat[2]*.001f)/.6f-14;
            if(bottom< -16||bottom>600+16+parts.Length*17+12) return;
            float width;
            // Flash TextField has two pixels of gutter on each side of its 150 px box.
            int lines=WrapText(text,bold,out width,146);
            float h=16+lines*17,w=Mathf.Floor(width)+16;
            float x=Mathf.Clamp((p.x-c.Origin)/.6f-w*.5f,(left-c.Origin)/.6f+1,(right-c.Origin)/.6f-w-1);
            // Follow the speaker beyond the edge after the pointer reaches its limit.
            x+=(p.x-Mathf.Clamp(p.x,left,right))/Canvas2D.Unit;
            float y=bottom-h;
            if(y>612||c.Origin+(x+w+12)*Canvas2D.Unit<left||c.Origin+(x-12)*Canvas2D.Unit>right) return;
            // Keep the pointer and its shadow together as the body clamps to either edge.
            float anchor=Mathf.Clamp((p.x-c.Origin)/Canvas2D.Unit,x+9,x+w-9);
            c.BalloonShadow(x,y,w,h,true,255,anchor-(x+w*.5f));
            c.Bevel(x-1,y-1,w+2,h+2,border,5);
            c.Bevel(x+1,y+1,w-2,h-2,fill,3);
            Vector2 root=new Vector2(c.Origin+anchor*Canvas2D.Unit,bottom*Canvas2D.Unit);
            c.Pointer(root+Vector2.up*8.25f,root-Vector2.up*.6f,5.83f,border);
            c.Pointer(root+Vector2.up*6.05f,root-Vector2.up*1.25f,4.88f,fill);
            for(int i=0;i<lines;i++) c.Label(parts[i],x+8,y+9+i*17,14,ink,bold,false,w-15,false);
        }
        readonly string[] parts=new string[32];
        void Quest(Actor a,Controls pad) {
            Vector2 pos=Project(a.X,a.Y),focus=new Vector2(FocusX,focusY);
            if(pos.x>=left+12&&pos.x<=right-12&&pos.y>=15&&pos.y<=345) return;
            Vector2 dir=(pos-focus).normalized;
            float distance=Mathf.Min((right-FocusX-25)/Mathf.Max(.001f,Mathf.Abs(dir.x)),
                (dir.y<0?focusY-25:335-focusY)/Mathf.Max(.001f,Mathf.Abs(dir.y)));
            pos=focus+dir*distance;
            // Reserve both corners for rank and currency. Move the hit target
            // with its portrait so it can still be expanded at a shallow angle.
            float rankEnd=left+(c.FameRanks?106:34);
            float moneyStart=right-44-.6f*(c.Measure(player.Stat[35].ToString(),18,false)+c.Measure(player.Stat[39].ToString(),18,false));
            if(pos.x<rankEnd+24||pos.x>moneyStart-24) pos.y=Mathf.Max(45,pos.y);
            bool hover=!pad.Pad&&Mathf.Abs(pad.Pointer.x-pos.x)<16&&Mathf.Abs(pad.Pointer.y-pos.y)<16;
            float width=38,height=38;
            int lines=0;
            if(hover){
                string label=a.Name==""?c.Catalog.Label(a.Type):a.Name;
                float natural;
                lines=WrapText(label,true,out natural,216);
                width=Mathf.Max(120,Mathf.Ceil(natural)+48);
                height=84+Mathf.Max(0,lines-1)*17;
            }
            float x=(Mathf.Clamp(pos.x,left+width*.3f+18,right-width*.3f-18)-c.Origin)/.6f-width/2;
            float minY=c.Origin+x*.6f<rankEnd+10||c.Origin+(x+width)*.6f>moneyStart-10?34:18;
            float y=Mathf.Clamp(pos.y,height*.3f+minY,342-height*.3f)/.6f-height/2;
            Vector2 mid=new Vector2(c.Origin+(x+width/2)*.6f,(y+height/2)*.6f);
            float extent=Mathf.Min(width/Mathf.Max(.001f,Mathf.Abs(dir.x)),height/Mathf.Max(.001f,Mathf.Abs(dir.y)))*.3f;
            Vector2 root=mid+dir*extent;
            c.PanelShadow(x,y,width,height,128);
            c.Pointer(root+dir*10,root-dir*2,7,0xff9944);
            c.Pointer(root+dir*8.6f,root-dir*2,6,0xab260e);
            c.Bevel(x,y,width,height,0xff963d,5);
            c.Bevel(x+1,y+1,width-2,height-2,0x591d1d,4);
            c.Emblem(a.Type,x+9,y+(hover?46:9),20);
            if(hover) {
                c.Label("Quest!",x+9,y+12,22,0xff8937);
                for(int i=0;i<lines;i++)c.Label(parts[i],x+36,y+48+17*i,14,Gray,true,false,width-44);
            }
        }
        // Keep the hit rectangles of the last displayed frame. A message arriving
        // between display and mouse-down must not change which player was clicked.
        readonly Rect[] chatRects=new Rect[7];
        readonly Actor[] chatPeople=new Actor[7];
        int chatCount;
        public Actor ChatTarget(Session session,Vector2 point) {
            if(session==null||session.Notice<=0) return null;
            for(int i=0;i<chatCount;i++) if(chatRects[i].Contains(point)) {
                Actor person=chatPeople[i],current;
                if(session.Actors.TryGetValue(person.Id,out current)&&current==person&&!session.Ignored(person))
                    return person;
            }
            return null;
        }
        void LayoutChat(ChatLine m,bool classic) {
            int key=(classic?1:0)|(c.Legacy?2:0);
            if(m.Rows!=null&&m.LayoutKey==key)return;
            m.LayoutKey=key;
            bool npc=m.Name.StartsWith("#"),sys=m.Name==""||m.Name.StartsWith("*")||m.Name.StartsWith("@");
            m.Prefix=sys?"":classic&&!npc?m.Name+": ":"<"+(npc?m.Name.Substring(1):m.Name)+"> ";
            m.Offset=Mathf.Min(175,c.Measure(m.Prefix,14));
            var lines=new System.Collections.Generic.List<string>();
            int cursor=0;
            do {
                lines.Add(NextLine(m.Body,ref cursor,true,lines.Count==0?480-m.Offset:477));
            } while(cursor<m.Body.Length);
            m.Rows=lines.ToArray();
        }
        public void ScrollChat(World w,int delta,bool classic) {
            int count=0;
            foreach(ChatLine m in w.ChatLog) {LayoutChat(m,classic);count+=m.Rows.Length;}
            w.Scroll=Mathf.Clamp(w.Scroll+delta,0,Mathf.Max(0,count-chatRects.Length));
        }
        void Messages(World w,Controls pad,bool classic) {
            int skip=w.Scroll;
            float start=(left-c.Origin)/.6f+5;
            int row=0,baseY=c.Legacy?582:568,lineHeight=c.Legacy?16:20;
            for(int i=w.ChatLog.Count-1;i>=0&&row<chatRects.Length;i--) {
                ChatLine m=w.ChatLog[i];
                LayoutChat(m,classic);
                if(skip>=m.Rows.Length) {skip-=m.Rows.Length;continue;}
                bool npc=m.Name.StartsWith("#"),sys=m.Name==""||m.Name.StartsWith("*")||m.Name.StartsWith("@");
                bool tell=m.To!=""&&m.To!="*Guild*";
                int color=m.To=="*Guild*"?0x66ff66:tell?0x66ffff:0xffffff;
                if(sys) color=(classic||c.Legacy)&&m.Name!="*Error*"?0xffff00:m.Name=="*Error*"?0xff3333:m.Name=="@ANNOUNCEMENT"?0xffcc00:m.Name=="*Discord*"?0x9999ff:0x1438ff;
                bool badge=c.FameRanks?m.Speaker!=null:m.Stars>=0;
                float x=start+(badge&&!sys&&!npc?18:0);
                float offset=m.Offset;
                for(int j=m.Rows.Length-1-skip;j>0&&row<chatRects.Length;j--) {
                    c.Label(m.Rows[j],start+18,baseY-row*lineHeight,14,color);
                    row++;
                }
                skip=0;
                if(row==chatRects.Length)break;
                float y=baseY-row*lineHeight;
                if(x>start) {
                    if(c.FameRanks||c.BotMarks&&m.Speaker!=null&&m.Speaker.IsBot) c.PlayerRank(m.Speaker,start,y);
                    else if(c.BotMarks&&w is Session&&((Session)w).BotNamed(m.Name)) c.Diamond(start,y,Canvas2D.RankColor(m.Stars));
                    else c.RankStar(m.Stars,start,y);
                }
                if(!sys) {
                    bool hover=false;
                    Actor speaker=m.Speaker;
                    if(!npc&&speaker!=null&&speaker!=w.Me&&speaker.Kind.Player&&speaker.Name==m.Name) {
                        Rect bounds=new Rect(c.Origin+x*.6f,(y-2)*.6f,(offset-c.Advance(' ',14,true))*.6f,18*.6f);
                        chatRects[chatCount]=bounds;chatPeople[chatCount++]=speaker;
                        hover=!pad.Pad&&MapHover&&bounds.Contains(pad.Pointer);
                        if(hover) c.RectAt(x,y+15,bounds.width/.6f,1,0xffffff);
                    }
                    c.Label(m.Prefix,x,y,14,hover?0xffffff:npc?0xffa500:tell?0x66ffff:0x00ff00,true,false,175);
                }
                c.Label(m.Rows[0],x+offset,y,14,color);
                row++;
            }
        }
    }
}
