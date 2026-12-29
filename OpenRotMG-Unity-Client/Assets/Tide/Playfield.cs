using UnityEngine;
using System.Collections.Generic;
using Tide.Net;
using C = Tide.Canvas2D;

namespace Tide {
    public sealed partial class Painter {
        const float FocusX=260;
        public const float FocusY=195;
        float focusY=FocusY;
        float sin,cos,rotation;
        int left,right;
        Actor player;
        Vector2 Project(float x,float y) {
            float a=(x-player.X)*size,b=(y-player.Y)*size;
            return new Vector2(FocusX+a*cos-b*sin,focusY+(b*cos+a*sin)*PitchCos);
        }
        // Mouse input targets the last frame the player actually saw, including
        // zoom and rotation. Keep portals clickable through players and loot.
        struct PortalHit {
            public Actor Door;
            public Rect Bounds;
        }
        readonly List<PortalHit> portalHits=new List<PortalHit>();
        public Actor PortalAt(World world,Vector2 pointer) {
            if(pointer.x<left||pointer.x>=right||pointer.y<0||pointer.y>=360) return null;
            for(int i=portalHits.Count-1;i>=0;i--) {
                PortalHit hit=portalHits[i];
                Actor current;
                if(hit.Bounds.Contains(pointer)&&world.Actors.TryGetValue(hit.Door.Id,out current)&&
                   current==hit.Door&&current.Stat[2]>0) return current;
            }
            return null;
        }
        int previewClothing,previewTrim;
        readonly System.Collections.Generic.Dictionary<Actor,float> statusRows=
            new System.Collections.Generic.Dictionary<Actor,float>();
#if UNITY_STANDALONE_WIN
        public bool LiquidProbe;
#endif
        int ProjectedOrder(Actor a,Actor b) {
            float dy=(a.X-b.X)*sin+(a.Y-b.Y)*cos;
            if(dy==0) return a.Id.CompareTo(b.Id);
            return dy>0?1:-1;
        }
        // The original stage is 800 x 600. At 60% scale, its 600-pixel square world is 360 wide.
        public Rect CurrencyBounds;
        public Vector2 AimTarget { get; private set; }
        void Playfield(World w,Options opt,Controls pad) {
            c.SpriteStyle(opt.Enabled(Options.Outlines),opt.Enabled(Options.Glow));
            enhanced=opt.Values[0]&&!c.Compact; size=opt.Scale;
            focusY=pad.CenterY;c.Wide=opt.Values[1];
            left=c.Wide?0:80; right=520-left;
            player=w.Me;
            rotation=pad.Rotation;
            cos=Mathf.Cos(rotation); sin=Mathf.Sin(rotation);
            lamp=new Vector4(FocusX,focusY-10,1/(size*3.2f),.065f);
            beacon=fire=Vector4.zero;
            Axes(player.X,player.Y,FocusX,focusY);
            c.Depth=1250;
            c.BoxAt(0,0,640,360,0x0b0a0c);
            int reach=(int)Mathf.Ceil(Mathf.Sqrt((right-FocusX)*(right-FocusX)+(focusY+20)*(focusY+20))/size)+1;
            int mx=(int)player.X,my=(int)player.Y;
            for(int y=my-reach;y<=my+reach;y++) for(int x=mx-reach;x<=mx+reach;x++) {
                Vector2 p=Project(x+.5f,y+.5f);
                if(p.x<left-size||p.x>right+size||p.y<-size||p.y>360+size) continue;
                int tile=Terrain(w,x,y);
                if(w.Ground(x,y)==253) { Composite(w,x,y,tile); continue; }
                if(tile<0) continue;
#if !UNITY_XBOX360
                Island test=w as Island;
                if(test!=null&&test.Story!=null) {
                    int look=test.FloorLook(x,y);
                    if(look>=0){Floor(x,y,Canvas2D.ArtFrame(test.Story,look,Time.time),types.Water[tile]?2:1,0);continue;}
                }
#endif
                Definition art=c.Catalog.Find(-1-tile);
                if(art==null || art.Tiles.Length==0) {
                    c.Sprite(types.Water[tile]?C.Water:types.Speed[tile]==0?C.Pave:C.Grass,p.x-size/2,p.y-size/2,size,1);
                    continue;
                }
                Frame f=art.Select((x*73856093)^(y*19349663),0,Time.time);
                Floor(x,y,f,types.Water[tile]?2:1,0,art);
                Borders(w,x,y,tile,art);
                if(art.Cap.W!=0) Floor(x,y,art.Cap,2,.01f,art,true);
            }
            visible.Clear();portalHits.Clear();
            linked.Clear();
            foreach(Actor a in w.Actors.Values) {
                if(a.Type==0x1c9&&w.Map=="Tutorial"||a!=player&&a.Kind.Player&&opt.OtherAlpha==0) continue;
                Vector2 p=Project(a.X,a.Y);
                Definition obj=c.Catalog.Find(a.Type);
                if(obj!=null && (obj.Connected!=0||obj.Cap.W!=0)) linked[World.Cell((int)a.X,(int)a.Y)]=a.Type;
                if(p.x>left-3*size && p.x<right+3*size && p.y>-2*size && p.y<360+4*size) visible.Add(a);
            }
            previewClothing=player.Stat[32];previewTrim=player.Stat[33];
            Actor seller=w.Service();
            Definition offer=seller!=null&&seller.Type==0x1ca?c.Catalog.Find(seller.Stat[34]):null;
            if(offer!=null&&offer.Dye) {
                if(offer.Accessory) previewTrim=offer.Fabric; else previewClothing=offer.Fabric;
                // The preview changes only the costume. The seller still participates in depth sorting.
            }
            visible.Sort(ProjectedOrder);
            // Ground props must be composited before any depth-writing shadow.
            // Otherwise a translucent footprint can cut a hard circle out of the prop.
            foreach(Actor a in visible) {
                Definition d=c.Catalog.Find(a.Type);
                if(d!=null&&d.Ground&&a.Stat[2]>0)
                    Floor(a.X-.5f,a.Y-.5f,d.Select(a.Id,a.Stat[61],Time.time),enhanced?3:1,.015f);
            }
            int groundOverlays=c.QuadCount;
            if(enhanced) Sunlight(w,opt,mx,my,reach);
            float nearest=1000;
            foreach(Actor a in visible) {
                Definition d=c.Catalog.Find(a.Type);
                Vector2 p=Project(a.X,a.Y);
                if(d!=null && (d.Ground || d.Cap.W>0 || d.Connected!=0)) continue;
                if(a.Kind.Portal && a.Distance2(player.X,player.Y)<nearest) {
                    nearest=a.Distance2(player.X,player.Y);
                    beacon=new Vector4(p.x,p.y-9,1/(size*2.7f),.05f);
                }
                if(opt.Values[13] || d==null || d.Tiles.Length==0 || c.Models.ContainsKey(a.Type)) continue;
                float k=Mathf.Clamp(a.Stat[2]*.01f,.4f,2.2f)*size;
                if(!a.Kind.Player&&Submerged(w,a)) continue;
                float span=Mathf.Max(.60f*size,k*Mathf.Clamp(d.Tiles[0].W/8f,.6f,2));
                int shadowStart=c.QuadCount;
                if(enhanced) {
                    c.Soft(p.x,p.y-.7f,1.18f*span,.55f*span,113);
                    c.Soft(p.x,p.y-.3f,span*.73f,span*.30f,89);
                    float thin=Mathf.InverseLerp(.32f,.07f,Mathf.Abs(shadowSun.y));
                    if(thin>0) c.Soft(p.x+shadowSun.x*.43f*span,p.y+shadowSun.y*.35f*span,
                        span*1.43f,span*.39f,(int)(85*thin),0x0c1523);
                    if(a!=player&&a.Kind.Player)c.FadeFrom(shadowStart,opt.OtherAlpha);
                    continue;
                }
                c.Soft(p.x,p.y-.7f,1.34f*span,.62f*span,146);
                c.Soft(p.x,p.y-.36f*span,1.32f*span,1.38f*span,57);
                if(a!=player&&a.Kind.Player)c.FadeFrom(shadowStart,opt.OtherAlpha);
            }
            float overlayDepth=pivot.z-.9f;
            // Even a faint glow or shadow writes depth. Keep the entire floor stack
            // behind the wall foot, including when there is no tile under the wall.
            // Shift actors and shots together to preserve their relative depth.
            pivot.z=overlayDepth-Canvas2D.OverlayDepthSpan-.1f;
            bool glow=enhanced&&opt.Enabled(Options.ProjectileGlow);
            float density=Mathf.Clamp(45f/Mathf.Max(1,w.Bolts.Count),.34f,1);
            PrepareShots(w,glow,density,opt.Enabled(Options.Allies));
            // Anchor every object caption to its owner in the floor pass. A
            // passing player covers the text without changing its position.
            foreach(Actor owner in visible) {
                if(owner.Name.Length==0) continue;
                if(owner.Type!=0x712) {
                    Definition definition=c.Catalog.Find(owner.Type);
                    if(definition==null||!definition.ShowName) continue;
                }
                Vector2 p=Project(owner.X,owner.Y);
                c.Label(owner.Name,(p.x-c.Origin)/.6f,(p.y+3)/.6f,16,0xffffff,true,true,210);
            }
            if(w.Map=="Tutorial") FloorNotes(w,pad);
            c.GroundDepth(groundOverlays,focusY,overlayDepth);
            pointedMerchant=null;
            inspectMerchants=MapHover&&w is Session&&!pad.Pad&&!pad.TouchAim&&InventoryIndex<0&&HeldIndex<0&&
                pad.Pointer.x>=left&&pad.Pointer.x<right&&pad.Pointer.y>=0&&pad.Pointer.y<360;
            merchantPointer=pad.Pointer;
            // Draw solid geometry first so translucent light blends over the
            // wall texture. Merge the two billboard lists from far to near.
            sprites.Clear();
            foreach(Actor a in visible) {
                Definition d=c.Catalog.Find(a.Type);
                if(d!=null&&(d.Connected!=0||d.Cap.W>0||c.Models.ContainsKey(a.Type))) {
                    c.Depth=Point(a.X,a.Y).z-size*.35f;
                    DrawActor(w,a,opt);
                } else sprites.Add(a);
            }
            int nextShot=0,lights=ShotBudget(w);
            foreach(Actor a in sprites) {
                float z=Point(a.X,a.Y).z-size*.35f;
                while(nextShot<shots.Count&&shots[nextShot].Depth>z)
                    DrawShot(w,shots[nextShot++],glow,density,ref lights);
                c.Depth=z;
                DrawActor(w,a,opt);
            }
            while(nextShot<shots.Count) DrawShot(w,shots[nextShot++],glow,density,ref lights);
            c.Depth=0;
            if(enhanced) {
#if UNITY_STANDALONE_WIN
                // Inspect the liquid surface without transient airborne particles.
                // The next camera capture includes the full spray.
                if(!LiquidProbe)
#endif
                    Spray();
            }
            // Conditions can arrive together (e.g. Stunned, Speedy and Hexed
            // in the lab). Preserve the stagger and keep older captions above.
            statusRows.Clear();
            float rewardRow=float.PositiveInfinity;
            for(int j=w.Labels.Count-1;j>=0;j--) {
                EventLabel label=w.Labels[j];
                if(label.Time>label.Lifetime) continue;
                Actor subject=label.Target;
                Vector2 p=subject==null?Project(label.X,label.Y):Project(subject.X,subject.Y);
                Definition d=subject==null?null:c.Catalog.Find(subject.HexForm!=0?subject.HexForm:subject.Type);
                float height=d!=null&&d.Tiles.Length>0?d.Tiles[0].H*subject.Stat[2]*.001f:.8f;
                float y=(p.y-height*size)/.6f-20-40*(1-label.Time/label.Lifetime);
                // XP, fame and gold can arrive in either order on the same tick. Reserve
                // a row above normal combat text and stack successive gains.
                if(label.Reward) {
                    if(!opt.Enabled(Options.FameGain)) continue;
                    y=Mathf.Min(y-26,rewardRow);
                    rewardRow=y-26;
                }
                if(subject!=null&&label.Condition!=0) {
                    float below;
                    if(statusRows.TryGetValue(subject,out below)) y=Mathf.Min(y,below-26);
                    statusRows[subject]=y;
                }
                c.Label(label.Text,(p.x-c.Origin)/.6f,y-14,24,label.Color,true,true,360);
            }
            // At zero opacity those players bypass all sprite, label and shadow passes.
            if(opt.OtherAlpha==0&&opt.Values[Options.PlayersHP]) foreach(Actor a in w.Actors.Values) {
                if(a==player||!a.Kind.Player||a.Life<=0||a.Stat[0]<=0) continue;
                Vector2 p=Project(a.X,a.Y);
                if(p.x>=left-10&&p.x<right+10) HealthBar(a,p.x,p.y);
            }
            Details(w,pad,opt);
            // Account counters travel with the player. Survival has its own wave HUD.
            Island coast=w as Island;
            if(coast==null||!coast.Survival) {
                c.RankPanel((left-c.Origin)/.6f+6,player.Stat[30],player.Stat[57],114);
                float rx=(right-c.Origin)/.6f-24;
                string credits=player.Stat[35].ToString(),fame=player.Stat[39].ToString();
                float goldX=rx-c.Measure(credits,18,false)-6;
                c.Label(credits,goldX,10,18,0xffffff,false); c.Coin(true,rx,10,16);
                c.Label(fame,goldX-31-c.Measure(fame,18,false),10,18,0xffffff,false);
                c.Coin(false,goldX-26,10,16);
                float start=c.Origin+.6f*(goldX-34-c.Measure(fame,18,false));
                CurrencyBounds=new Rect(start,3,right-start,17);
            }
            if(w.Hurt>0&&opt.Enabled(19) || player.Condition(8)) {
                int alpha=player.Condition(8)?180:(int)(320*w.Hurt);
                c.BoxAt(left,0,right-left,360,player.Condition(8)?0x000000:0xd31517,alpha);
            }
            chatCount=0;
            if(w.Notice>0 && !opt.Values[9]) Messages(w,pad,opt.Enabled(Options.ClassicChat));
            if(MapHover && InventoryIndex<0 && !(pad.TouchAim&&pad.OverPanel) && (pad.Pad||pad.TouchAim||!pad.OverPanel&&ChatTarget(w as Session,pad.Pointer)==null)) {
                Vector2 p=new Vector2(FocusX,focusY)+new Vector2(pad.ScreenAim.x,pad.ScreenAim.y*PitchCos)*pad.Reach*size;
                AimTarget=p;
                Vector2 origin=new Vector2(FocusX,focusY);
                Vector2 dir=new Vector2(pad.ScreenAim.x,pad.ScreenAim.y*PitchCos).normalized;
                float len=(p-origin).magnitude;
                float lead=Mathf.Max(size*.6f,16);
                float gap=pad.Precision?(opt.Values[4]?19:15):(opt.Values[4]?13:10);
                if(pad.Pad&&opt.Enabled(20)&&len>lead+Mathf.Max(14,gap)) {
                    Vector2 a=origin+dir*lead,b=p-dir*gap;
                    c.Stroke(a,b,1.9f,0,160);
                    c.Stroke(a,b,.8f,0xffffff,205);
                }
                if(!pad.TouchAim&&!pad.Pad) c.Reticle(p,opt.Reticle,opt.Values[4]);
            }
            if(left!=0) { c.BoxAt(0,0,left,360,0x080808); c.BoxAt(560,0,80,360,0x080808); }
            // Keep both personal bars in the HUD pass. Other actors retain their world ordering.
            bool ownHealth=opt.Values[3]&&player.Life>0&&player.Stat[0]>0;
            if(ownHealth) HealthBar(player,FocusX,focusY);
            if(opt.Values[17]&&player.Stat[3]>0) {
                float y=focusY+(ownHealth?8:2);
                c.BoxAt(FocusX-11,y,22,4,0x10162b);
                c.BoxAt(FocusX-10,y+1,20*Mathf.Clamp01((float)player.Mana/player.Stat[3]),2,0x619aff);
            }
            if(opt.Values[18]) BagContents();
            slotOptions=opt;
            Sidebar(w,pad);
            if(coast!=null&&coast.Survival) TravelGuide(coast);
            if(w.Map=="Tutorial") Lesson(w,pad);
        }
        // Blend the four nearest tile centres. The edge fades continuously at
        // snow boundaries, independent of screen position or camera rotation.
        float GroundLight(World w,int x,int y) {
            int tile=Terrain(w,x,y);
            if(tile<0||tile>=253||IsWater(tile)||IsLava(tile)) return 0;
            Definition ground=c.Catalog.Find(-1-tile);
            if(ground==null) return 0;
            int rgb=ground.Color;
            float brightness=.21f*(rgb>>16)+.72f*((rgb>>8)&255)+.07f*(rgb&255);
            return Mathf.SmoothStep(0,1,Mathf.InverseLerp(142,214,brightness));
        }
        internal float BrightGround(World w,float x,float y) {
            int tx=Mathf.FloorToInt(x-.5f),ty=Mathf.FloorToInt(y-.5f);
            float u=x-tx-.5f,v=y-ty-.5f;
            return Mathf.Lerp(Mathf.Lerp(GroundLight(w,tx,ty),GroundLight(w,tx+1,ty),u),
                Mathf.Lerp(GroundLight(w,tx,ty+1),GroundLight(w,tx+1,ty+1),u),v);
        }
        void ShotEdge(Frame f,Vector2 center,float width,float height,float angle,int alpha) {
            // Reuse the rotated alpha mask at flight depth. The original
            // projectile covers the centre and retains its exact lighting.
            float r=Mathf.Clamp(size*.022f,.6f,.98f);
            for(int i=0;i<4;i++)
                c.Draw(f,center.x-width*.5f+((i&1)==0?-r:r),center.y-height*.5f+(i<2?-r:r),
                    width,height,-1,false,0x284369,alpha,false,angle);
        }
        // Shots face the camera just like other sprites. A sloped floor
        // depth across their corners cuts them in half on contact with a sprite.
        // Sort a render-only list so collision and packet order never change.
        struct Flight : System.IComparable<Flight> {
            public Bolt Bolt;
            public Vector2 Position;
            public float Depth;
            public Definition Art;
            public int Order;
            public int CompareTo(Flight other) {
                int byDepth=other.Depth.CompareTo(Depth);
                return byDepth!=0?byDepth:Order.CompareTo(other.Order);
            }
        }
        readonly List<Flight> shots=new List<Flight>();
        readonly List<Actor> sprites=new List<Actor>();
        int ShotBudget(World w) {
            return enhanced?Mathf.Min(192,Mathf.Max(0,(8800-c.QuadCount-w.Bolts.Count)/7)):0;
        }
        void PrepareShots(World w,bool glow,float density,bool allies) {
            shots.Clear();
            int lights=glow?ShotBudget(w):0;
            foreach(Bolt bolt in w.Bolts) {
                if(!allies&&!bolt.Hostile&&!bolt.Local&&bolt.Owner!=w.Self) continue;
                Vector2 p=Project(bolt.X,bolt.Y);
                if(p.x<left-30||p.x>right+30||p.y< -30||p.y>390) continue;
                Definition d=c.Catalog.Projectile(bolt.Source,bolt.Index);
                if(lights>0&&ShotLight(bolt,d,p,true,true,density)) lights--;
                shots.Add(new Flight { Bolt=bolt,Position=p,Art=d,Order=shots.Count,
                    Depth=Point(bolt.X,bolt.Y).z+cameraUp.z*.5f });
            }
            if(shots.Count>1) shots.Sort();
        }
        void DrawShot(World w,Flight shot,bool glow,float density,ref int lights) {
            Bolt bolt=shot.Bolt;
            Vector2 p=shot.Position;
            Definition d=shot.Art;
            c.Depth=shot.Depth;
            if(lights>0&&ShotLight(bolt,d,p,false,glow,density)) lights--;
            if(d==null||d.Tiles.Length==0) {
                c.BoxAt(p.x-2,p.y-2,5,5,bolt.Hostile?C.Coral:C.Gold);
                return;
            }
            Frame f=d.Select(bolt.Number,0,Time.time);
            float scale=Mathf.Clamp(d.Size/100f,.35f,2)*size/10;
            float angle=ShotAngle(bolt,d);
            float bw=f.W*scale,bh=f.H*scale;
            if(enhanced&&c.QuadCount<10800) {
                float pale=c.Catalog.LightShape(f).Pale;
                if(pale>0) {
                    int opacity=Mathf.RoundToInt(155*pale*BrightGround(w,bolt.X,bolt.Y));
                    if(opacity>0) ShotEdge(f,p,bw,bh,angle,opacity);
                }
            }
            c.Draw(f,p.x-bw*.5f,p.y-bh*.5f,bw,bh,enhanced?4:0,false,0xffffff,255,false,angle);
        }
        float ShotAngle(Bolt b,Definition art) {
            return b.Angle+rotation+art.Correction*.7853982f+(art.Rotation==0?0:Time.time*1000/art.Rotation);
        }
        bool ShotLight(Bolt b,Definition art,Vector2 tip,bool ground,bool glow,float density) {
            float emission=RealmArt.Emission(types.Get(b.Source).Slot,art);
            if(emission<=0) return false;
            int ink=art.ShotColor;
            int high=Mathf.Max(ink>>16,Mathf.Max((ink>>8)&255,ink&255));
            float brightness=Mathf.Clamp01(high/230f)*density*(b.Hostile?.79f:b.Local?1:.64f);
            float intensity=brightness*emission;
            float scale=size*Mathf.Clamp(art.Size*.01f,.38f,1.35f);
            float shape=0,axis=0;
            Vector2 center=tip;
            if(glow&&art.Tiles.Length>0) {
                RealmArt.Footprint light=c.Catalog.LightShape(art.Select(b.Number,0,Time.time));
                float angle=ShotAngle(b,art),co=Mathf.Cos(angle),si=Mathf.Sin(angle);
                center+=new Vector2(co*light.X-si*light.Y,si*light.X+co*light.Y)*scale;
                shape=light.Stretch;axis=angle+light.Angle;
            }
            if(ground) {
                c.Soft(center.x,center.y+scale*.12f,scale*(1.9f+.18f*shape),scale*(1.23f-.24f*shape),
                    (int)(53*intensity),ink,shape>.35f?axis:0);
            } else {
                if(glow) c.Soft(center.x,center.y,scale*(1.1f+.48f*shape),scale*(1.1f-.41f*shape),
                    (int)(76*intensity),ink,shape>0?axis:0);
                float duration=Mathf.Min(b.Age,Mathf.Min(.086f,.9f/Mathf.Max(1,b.Pattern.Speed)));
                Vector2 last=tip;
                for(int j=1;j<=3&&duration>.005f;j++) {
                    float x,y;
                    b.Sample(b.Age-duration*j/3,out x,out y);
                    Vector2 next=Project(x,y);
                    if((next-tip).sqrMagnitude>size*size) break;
                    if((next-last).sqrMagnitude<.25f) continue;
                    float width=Mathf.Max(1,scale*(.22f-.052f*j));
                    // Retain the short motion cue even when the halo is disabled.
                    c.Stroke(last,next,width,ink,(int)(brightness*(.5f+.5f*emission)*(105-27*j)));
                    if(glow&&j==2&&intensity>.45f) {
                        float tail=Mathf.Max(1,scale*.07f);
                        c.BoxAt(next.x-tail*.5f,next.y-tail*.5f,tail,tail,ink,(int)(intensity*159));
                    }
                    last=next;
                }
            }
            return true;
        }
        void Marker(Vector2 p,float r,int color) {
            c.BoxAt(p.x-r-1,p.y-r-1,2*r+2,2*r+2,0x111111);
            c.BoxAt(p.x-r,p.y-r,2*r,2*r,color);
        }
        void BagContents() {
            foreach(Actor bag in visible) {
                if(!bag.Kind.Bag) continue;
                // The actor list includes a margin outside the playfield for large models.
                Vector2 p=Project(bag.X,bag.Y);
                if(p.x<left||p.x>=right||p.y<0||p.y>=360) continue;
                int count=0;
                for(int i=8;i<16;i++) if(bag.Stat[i]>=0) count++;
                if(count==0) continue;
                int width=12*Mathf.Min(4,count)+2,height=count>4?26:14;
                float x=Mathf.Clamp(p.x-width/2,left+2,right-width-2),y=p.y-24-height;
                if(y<0) y=p.y+3;
                int at=0;
                for(int i=8;i<16;i++) if(bag.Stat[i]>=0) {
                    c.Icon(bag.Stat[i],x+2+at%4*12,y+2+at/4*12,10);
                    at++;
                }
            }
        }
        void Caption(string text,float x,float y,int tint,int max) {
            c.Text(text,x,y,1,tint,true,max);
        }
        bool Submerged(World w,Actor a) {
            int x=(int)a.X,y=(int)a.Y,ground=w.Ground(x,y);
            if(ground<0 || w.ProtectedFloor(x,y,Kind.StopsSink)) return false;
            Definition def=c.Catalog.Find(-1-ground);
            return def!=null ? def.Sink : types.Water[ground];
        }
        void DrawActor(World w,Actor a,Options opt) {
            Vector2 p=Project(a.X,a.Y);
            int art=a.Kind.Player?types.PlayerArt(a):a.Type;
            Definition d=c.Catalog.Find(art);
            if(art!=a.Type&&(d==null||d.Tiles.Length==0)) { art=a.Type;d=c.Catalog.Find(art); }
            if(a.Type==0x1ca&&a.Stat[34]>0) d=c.Catalog.Find(a.Stat[34])??d;
            if(d==null) {
                int fallback=a==player?C.Fox:a.Kind.Player?C.Friend:a.Kind.Enemy?C.Bug:
                    a.Kind.Portal?C.Gate:a.Kind.Bag?C.Box:a.Kind.Solid?C.Tree:C.Bloom;
                c.Sprite(c.ArtFor(a.Type,fallback),p.x-size*.5f,p.y-size*.7f,size);
                return;
            }
            if(d.Ground) return;
            Frame tile=d.Select(a.Id,art==a.Type?a.Stat[61]:0,Time.time);
            bool drawn=false;
#if !UNITY_XBOX360
            Island testWorld=w as Island;
            if(art==a.Type&&testWorld!=null&&testWorld.Story!=null&&a.Look>=0) {
                tile=Canvas2D.ArtFrame(testWorld.Story,a.Look,Time.time);drawn=true;
            }
#endif
            Canvas2D.ModelVertex[] mesh;
            if(!drawn&&c.Models.TryGetValue(a.Type,out mesh)) { Model(a.X,a.Y,tile,mesh,a.Stat[2]*.01f); return; }
            if(tile.W<=0 || a.Stat[2]==0) return;
            float scale=Mathf.Clamp(a.Stat[2]*.01f,.3f,4)*size*.1f;
            if(drawn)scale*=8f/tile.W;
            if(d.Dye&&tile.W==40) scale*=.2f;
            float fx=a.FaceX*cos-a.FaceY*sin,fy=a.FaceX*sin+a.FaceY*cos;
            a.Orient(fx,fy);
            bool flip;
            Frame f=tile.Animate(a.Facing,a.FacesLeft,a.StepFrame,out flip);
            if(a.Kind.Enemy||a.Kind.Player) a.Palette=c.Catalog.Colors(f,d);
            bool illusion=false;
            if(d.Connected==0&&d.Cap.W==0) {
                int index=types.Hallucination(player,a);
                if(index>=0) {
                    Frame replacement=c.Catalog.IllusionFrame(index);
                    if(replacement.W>0) {
                        if(!a.Kind.Player) scale*=Mathf.Min(1.5f,f.W/(float)replacement.W);
                        f=replacement;flip=false;illusion=true;
                    }
                }
            }
            float sw=f.W*scale,sh=f.H*scale,sx=p.x-sw*.5f;
            if(f.W>tile.W) sx+=(flip?-1:1)*sw*.25f;
            float foot=p.y;
            if(!projecting && a.Kind.Player && f.H>2 && Submerged(w,a)) {
                // Atlas Y starts at the bottom of the sprite.
                f.Y+=2; f.H-=2; sh=f.H*scale;
            }
            if(!drawn&&d.Connected!=0) { ConnectedWall(a,d,f); return; }
            if(!drawn&&d.Cap.W!=0) { Wall(a.X,a.Y,f,d.TopFor(unchecked((int)a.X*7919+(int)a.Y*3137)),Mathf.Max(.4f,a.Stat[2]*.01f),projecting?Connections(a):0,enhanced&&!projecting&&!opt.Values[13]); return; }
            if(!projecting&&a.Kind.Portal&&w is Session)
                portalHits.Add(new PortalHit { Door=a,Bounds=new Rect(sx,foot-sh,sw,sh) });
            // Use the final projected sprite bounds, including zoom, rotation and cloth scaling.
            if(!projecting&&inspectMerchants&&a.Type==0x1ca&&a.Stat[34]>0&&
                new Rect(sx,foot-sh,sw,sh).Contains(merchantPointer)) pointedMerchant=a;
            int alpha=a.Condition(13)?94:255;
            if(a!=player&&a.Kind.Player) alpha=alpha*opt.OtherAlpha/255;
            int first=c.QuadCount;
            bool flashing=opt.Enabled(Options.Flashing);
            // Ordinary Flash hits emit fragments and a number without tinting the enemy.
            c.Outline(f,sx,foot-sh,sw,sh,flip,a.DamageTint(enhanced,flashing)?0xff5959:0xffffff,alpha,4,a.Kind.Player&&a.Stat[59]!=-1);
            if(flashing&&!projecting&&(a.PulseRemaining>0||a.PortalExpiry>0)) {
                bool server=a.PulseRemaining>0;
                float pulse=server?a.PulseStrength:a.PortalWarning(w.PortalClock);
                if(pulse>0) c.Draw(f,sx,foot-sh,sw,sh,-1,flip,server?a.PulseColor:0xffffff,Mathf.RoundToInt(alpha*pulse));
            }
            if(a.Kind.Player) {
                if(!illusion&&art==a.Type) c.Costume(f,sx,foot-sh,scale,flip,a==player?previewClothing:a.Stat[32],a==player?previewTrim:a.Stat[33],alpha);
                if(!projecting&&a.Critical) c.CriticalFrom(first);
            }
            if(projecting) return;
            c.Depth=0;
            int extras=c.QuadCount;
            if(a.Stat[29]!=0) Conditions(a,p.x,foot-sh);
            if(a!=player&&a.Kind.Player) c.FadeFrom(extras,opt.OtherAlpha);
            if(a!=player&&a.Life>0&&a.Stat[0]>0&&
                (a.Kind.Player&&opt.Values[Options.PlayersHP]||a.Kind.Enemy&&opt.Values[Options.EnemiesHP]))
                HealthBar(a,p.x,foot);
        }
        void HealthBar(Actor a,float x,float foot) {
            c.BoxAt(x-10,foot+2,20,4,0x131313);
            c.BoxAt(x-9,foot+3,18f*Mathf.Clamp01((float)a.Life/a.Stat[0]),2,a.Kind.Enemy?0xee3d3d:0x4ad54e);
        }
    }
}
