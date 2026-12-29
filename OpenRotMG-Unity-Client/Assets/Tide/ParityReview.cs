#if UNITY_STANDALONE_WIN
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Tide.Net;

namespace Tide {
    public sealed partial class Harbour {
        Color32[] BoltPixels(float y) {
            Vector2 offset=Controls.Rotate(new Vector2(2,y),controls.Rotation)*options.Scale;
            Texture2D t=new Texture2D(14,14,TextureFormat.RGB24,false);
            t.ReadPixels(new Rect(Mathf.Round(2*(260+offset.x))-7,Screen.height-Mathf.Round(2*(controls.CenterY+offset.y))-7,14,14),0,0,false);
            t.Apply();
            Color32[] pixels=t.GetPixels32();Destroy(t);
            return pixels;
        }
        int WallFootGaps() {
            // At the 1280x720 review resolution sample the wall edge to the right
            // of the impact. The black outlines on individual sparks are deliberate.
            Vector2 offset=Controls.Rotate(new Vector2(2,0),controls.Rotation)*options.Scale;
            Texture2D patch=new Texture2D(22,29,TextureFormat.RGB24,false);
            patch.ReadPixels(new Rect(Mathf.Round(2*(260+offset.x))+8,Screen.height-Mathf.Round(2*(controls.CenterY+offset.y))-48,22,29),0,0,false);
            patch.Apply();
            int gaps=0;
            foreach(Color32 color in patch.GetPixels32())
                if(color.r<60&&color.g<60&&color.b<60) gaps++;
            Destroy(patch);
            return gaps;
        }
        IEnumerator ReviewBarsAndBubbles() {
            // Put the same speech at both clamped positions and in the middle.
            Actor me=world.Me;
            float rate=Time.timeScale;
            Time.timeScale=0;
            int[] stats=(int[])me.Stat.Clone();
            me.Stat[0]=me.Stat[3]=100;me.Life=72;me.Mana=53;
            options.Values[3]=options.Values[17]=true;
            for(int y=40;y<=60;y++) for(int x=40;x<=60;x++) world.Tiles[World.Cell(x,y)]=0xb9;
            for(int i=0;i<3;i++) {
                Actor shop=new Actor(71+i,0x1ca,types.Get(0x1ca));
                shop.Stat[34]=0xa22;shop.Stat[44]=25;
                shop.Place(me.X+(i-1)*5.6f,me.Y-2.25f);world.Actors.Add(shop.Id,shop);
            }
            Actor other=new Actor(74,0x30e,types.Get(0x30e));
            other.Stat[0]=100;other.Life=40;
            other.Place(me.X+2,me.Y);world.Actors.Add(other.Id,other);
            world.Launch(2,0,me.X,me.Y+.2f,0,new Tide.Net.Motion { Speed=0,Life=10 },true,false,0xd50,0);
            yield return null;yield return null;yield return new WaitForEndOfFrame();Capture("BarsAndBubbles");
            me.Life=100;
            yield return null;yield return new WaitForEndOfFrame();Capture("FullHealth");
            for(int id=71;id<=74;id++) world.Actors.Remove(id);
            world.Bolts.Clear();stats.CopyTo(me.Stat,0);
            options.Values[3]=options.Values[17]=false;Time.timeScale=rate;
        }
        IEnumerator ReviewSnow() {
            int[] ground={0x81,0xb9,0x80,0x56,0x01};
            int[] source={0x917,0x651,0xd50,0x1740,0xa3c};
            int[] index={1,0,0,6,0};
            float rate=Time.timeScale;
            Time.timeScale=0;controls.Rotation=0;
            options.Values[1]=true;options.ZoomSteps=2;
            // ProjectileGlow stores an opt-out bit.
            bool priorGlow=options.Values[Options.ProjectileGlow];
            options.Values[0]=true;options.Values[Options.ProjectileGlow]=false;
            for(int y=38;y<=62;y++) for(int x=38;x<=62;x++)
                world.Tiles[World.Cell(x,y)]=ground[Mathf.Clamp((x-43)/3,0,4)];
            world.Bolts.Clear();
            float[] weights=new float[source.Length];
            for(int row=0;row<source.Length;row++) {
                Definition d=c.Catalog.Projectile(source[row],index[row]);
                if(d==null||d.Tiles.Length==0) throw new InvalidOperationException("Missing snow test shot");
                Frame f=d.Select(0,0,Time.time);
                weights[row]=c.Catalog.LightShape(f).Pale;
                Debug.Log("TIDE snow shot "+d.Name+" pale="+weights[row]+" ground="+painter.BrightGround(world,44.5f+3*row,50.5f));
                for(int col=0;col<5;col++) {
                    world.Launch(2,0,44.5f+col*3,45.8f+row*1.3f+(row<3?0:1.7f),.62f,new Tide.Net.Motion { Speed=0,Life=10 },true,false,source[row],index[row]);
                    world.Bolts[world.Bolts.Count-1].Age=1;
                }
            }
            if(painter.BrightGround(world,44.5f,50.5f)<.6f||painter.BrightGround(world,53.5f,50.5f)>0||
                painter.BrightGround(world,56.5f,50.5f)>0||weights[0]<.2f)
                throw new InvalidOperationException("Projectile contrast or terrain thresholds");
            yield return null;yield return null;yield return new WaitForEndOfFrame();Capture("SnowShots");
            options.Values[Options.ProjectileGlow]=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("SnowNoGlow");
            options.Values[0]=false;
            yield return null;yield return new WaitForEndOfFrame();Capture("SnowClassic");
            options.Values[1]=false;options.ZoomSteps=0;options.Values[Options.ProjectileGlow]=priorGlow;
            world.Bolts.Clear();Time.timeScale=rate;
        }
        // A shot crossing a billboard must pass as a whole. Watch the same
        // centre patch on opposite sides of the sprite's depth threshold.
        Color32[] CentrePatch(float x,float y) {
            Texture2D patch=new Texture2D(18,18,TextureFormat.RGB24,false);
            patch.ReadPixels(new Rect(Mathf.Round(2*(260+x*options.Scale))-9,
                Screen.height-Mathf.Round(2*(controls.CenterY+y*options.Scale))-9,18,18),0,0,false);
            patch.Apply();
            Color32[] result=patch.GetPixels32();Destroy(patch);
            return result;
        }
        int BallPixels(float x,float y) {
            int count=0;
            foreach(Color32 pixel in CentrePatch(x,y))
                if(pixel.r>197&&pixel.g>217&&pixel.b>229) count++;
            return count;
        }
        IEnumerator ReviewBallOverlap() {
            float saved=Time.timeScale;
            Time.timeScale=0;
            int[] kinds={0x107,0x31d,0x654};
            for(int y=42;y<=58;y++) for(int x=42;x<=58;x++) world.Tiles[World.Cell(x,y)]=0x56;
            for(int pass=0;pass<2;pass++) {
                options.Values[0]=pass==1;
                controls.Rotation=pass==0?0:Mathf.PI*.25f;
                for(int i=0;i<6;i++) {
                    int kind=kinds[i%3];
                    var actor=new Actor(210+i,kind,types.Get(kind));
                    Vector2 delta=Controls.Rotate(new Vector2((i%3-1)*2.3f,i<3?-1.6f:2.1f),-controls.Rotation);
                    actor.Place(50.5f+delta.x,50.5f+delta.y);world.Actors[actor.Id]=actor;
                    float dy=i<3?-.23f:-.11f;
                    Vector2 shift=Controls.Rotate(new Vector2(0,dy),-controls.Rotation);
                    world.Launch(50,20+i,actor.X+shift.x,actor.Y+shift.y,.37f,
                        new Tide.Net.Motion { Speed=0,Life=10 },true,false,0x1740,6);
                }
                yield return null;yield return null;yield return new WaitForEndOfFrame();
                Capture("BallOverlap"+pass);
                for(int col=0;col<3;col++) {
                    float x=(col-1)*2.3f;
                    int rear=BallPixels(x,-1.83f),front=BallPixels(x,1.99f);
                    Debug.Log("TIDE ball overlap "+pass+"/"+col+" rear="+rear+" front="+front);
                    // Behind, small gaps between feet are allowed. In front,
                    // the entire 18x18 centre of the white ball must be visible.
                    if(rear>65||front<315) {
                        Application.Quit(); throw new InvalidOperationException("Projectile crossing sprite");
                    }
                }
                for(int i=0;i<6;i++) world.Actors.Remove(210+i);
                world.Bolts.Clear();
            }
            controls.Rotation=0;options.Values[0]=false;
            options.Values[1]=true;
            for(int i=0;i<2;i++) {
                var bag=new Actor(230+i,0x500,types.Get(0x500));
                bag.Place(50.5f+(i==0?11:-14),50.5f);
                bag.Stat[8]=0xb3e;world.Actors[bag.Id]=bag;
            }
            yield return null;yield return null;yield return new WaitForEndOfFrame();
            Color32[] distant=CentrePatch(11,-1.5f),outside=CentrePatch(-12.55f,-1.5f);
            options.Values[18]=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("FarLoot");
            int items=PoseDifference(distant,CentrePatch(11,-1.5f));
            int edge=PoseDifference(outside,CentrePatch(-12.55f,-1.5f));
            Debug.Log("TIDE distant loot pixels at 11 tiles="+items+" offscreen="+edge);
            if(items<45||edge!=0) {
                Application.Quit(); throw new InvalidOperationException("Loot preview range");
            }
            world.Actors.Remove(230);world.Actors.Remove(231);
            options.Values[18]=options.Values[1]=false;Time.timeScale=saved;
        }
        IEnumerator ReviewDepth() {
            // Two fixed bolts straddling a wall. Turning the camera must swap which one is visible.
            for(int i=0;i<3;i++) {
                var wall=new Actor(100+i,0x120,types.Get(0x120));
                wall.Place(51.5f+i,50.5f);world.Actors.Add(wall.Id,wall);
            }
            for(int y=47;y<=54;y++) for(int x=46;x<=55;x++) world.Tiles[World.Cell(x,y)]=0x74;
            float savedTimeScale=Time.timeScale;
            Time.timeScale=0;
            bool passed=true;
            for(int pass=0;pass<2;pass++) {
                options.Values[0]=pass==1;
                for(int view=0;view<3;view++) {
                    controls.Rotation=view==0?0:view==1?Mathf.PI:-Mathf.PI/4;
                    float front=view==1?-.8f:.8f;
                    world.Bolts.Clear();
                    // Let the camera settle after changing the post-processing pass.
                    yield return null;yield return null;yield return new WaitForEndOfFrame();
                    Color32[] near=BoltPixels(front),far=BoltPixels(-front);
                    for(int side=-1;side<=1;side+=2) {
                        world.Launch(1,side+2,52.5f,50.5f+front*side,0,new Tide.Net.Motion { Flags=1,Speed=0,Life=10 },false,true,0xa97);
                        // Sample after the 650 ms launch light. A nearby shot can
                        // illuminate the wall even when the sprite is occluded.
                        world.Bolts[world.Bolts.Count-1].Age=1;
                    }
                    yield return null;yield return new WaitForEndOfFrame();
                    int visible=PoseDifference(near,BoltPixels(front)),hidden=PoseDifference(far,BoltPixels(-front));
                    Debug.Log("TIDE shot depth "+pass+"/"+view+" near="+visible+" far="+hidden);
                    Capture("Depth"+pass+view);
                    if(visible<20||hidden>12) passed=false;
                }
            }
            // Nexus walls can have no terrain underneath. Exercise a pair of shots
            // with one striking the wall and the next one's light reaching its foot.
            for(int i=0;i<3;i++) world.Actors.Remove(100+i);
            remote.Accept(new Writer().Short(0).Short(1).Short(0x1c5).Int(120).Real(52.5f).Real(50.5f).Short(0).Short(0).End(26));
            world.Tiles.Remove(World.Cell(52,50));
            for(int pass=0;pass<2;pass++) for(int view=0;view<2;view++) {
                controls.Rotation=view*Mathf.PI/4;
                options.Values[0]=pass==1;
                world.Bolts.Clear();world.Impacts.Clear();
                world.Launch(1,5,52.4f,51.09f,-Mathf.PI/2,new Tide.Net.Motion { Speed=12 },false,true,0xa99);
                world.Step(.01f,0,0);
                world.Launch(1,6,52.5f,51.02f,-Mathf.PI/2,new Tide.Net.Motion { Speed=0 },false,true,0xa99);
                yield return null;yield return new WaitForEndOfFrame();
                int gaps=WallFootGaps();
                Debug.Log("TIDE white wall impact "+pass+"/"+view+" gaps="+gaps);
                Capture("WallImpact"+pass+view);
                if(gaps!=0||world.Impacts.Count!=1||world.Bolts.Count!=1) passed=false;
            }
            world.Impacts.Clear();
            Time.timeScale=savedTimeScale;
            world.Bolts.Clear();
            options.Values[0]=false;
            if(!passed) {
                Application.Quit();
                throw new InvalidOperationException("Projectile depth");
            }
        }
        IEnumerator ReviewPortalCalls(List<Packet> sent,Actor cave) {
            Vector2 saved=controls.Pointer;
            float rotation=controls.Rotation;
            int zoom=options.ZoomSteps;
            bool wide=options.Values[1];
            controls.Rotation=.57f;options.Values[1]=true;options.ZoomSteps=2;
            for(int i=0;i<3;i++) {
                int type=i==2?0x718:0x71a;
                Actor door=new Actor(401+i,type,types.Get(type));
                Vector2 d=Controls.Rotate(new Vector2(3*(i-1),-2),-controls.Rotation);
                door.Place(world.Me.X+d.x,world.Me.Y+d.y);
                door.Name="/untrusted";
                world.Actors.Add(door.Id,door);
            }
            yield return null;yield return new WaitForEndOfFrame();
            int first=sent.Count,labels=world.Labels.Count;
            controls.Click=true;
            for(int i=0;i<3;i++) {
                controls.Shoot=true;
                controls.Pointer=new Vector2(260+3*(i-1)*options.Scale,controls.CenterY-2.32f*options.Scale);
                PointerActions(true,100f);
                if(controls.Shoot||sent.Count!=first+i+1||sent[first+i].Id!=69||
                   new Reader(sent[first+i].Body).Text()!=(i==2?"snake here":"UDL here")) {
                    Application.Quit();throw new InvalidOperationException("Dungeon call "+i);
                }
            }
            PointerActions(true,109.99f);
            bool blocked=sent.Count==first+3&&world.Labels.Count==labels+1;
            PointerActions(true,110f);
            bool expired=sent.Count==first+4&&sent[first+3].Id==69;
            world.Actors.Remove(403);
            PointerActions(true,120f);
            bool stale=sent.Count==first+4;
            controls.Pointer=new Vector2(520+160*.6f,516*.6f);
            PointerActions(true,120f);PointerActions(true,121f);
            if(!blocked||!expired||!stale||cave.NextPortalCall!=130f||sent.Count!=first+5||
               sent[first+4].Id!=69||new Reader(sent[first+4].Body).Text()!="pc here"||
               PortalCall(0x712,"Nexus","Djinn")!=null||PortalCall(0x700,"Realm","")!=null) {
                Application.Quit();throw new InvalidOperationException("Dungeon cooldown or shared Enter");
            }
            world.Labels.RemoveRange(labels,world.Labels.Count-labels);
            controls.Click=controls.Shoot=false;controls.Pointer=saved;
            world.Actors.Remove(401);world.Actors.Remove(402);
            controls.Rotation=rotation;options.Values[1]=wide;options.ZoomSteps=zoom;
            Debug.Log("TIDE three portal calls, per-drop cooldown and overlapping loot OK");
        }

        IEnumerator ParityReview() {
            Title(); controls.Pad=false;
            controls.Bind(-1,KeyCode.None,false);
            controls.Bind(24,KeyCode.F3,false);
            if(controls.Keys[33]!=KeyCode.None||controls.Keys[24]!=KeyCode.F3) throw new InvalidOperationException("Key conflict");
            controls.Bind(-1,KeyCode.None,false);
            options.ZoomCamera(100); if(options.Scale!=50) throw new InvalidOperationException("Zoom in");
            options.ZoomCamera(-100); if(options.Scale!=20) throw new InvalidOperationException("Zoom out");
            options.ZoomSteps=0;
            bool previousServer=offline;
            Go(Page.Servers);offline=false;
            yield return null;yield return new WaitForEndOfFrame();Capture("ServerColumns");
            offline=true;options.Values[Options.Legacy]=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("ServerColumnsLegacy");
            options.Values[Options.Legacy]=false;offline=previousServer;
            Go(Page.SoloSettings);selected=1;
            soloBots=0;
            yield return null;yield return new WaitForEndOfFrame();Capture("SoloEmpty");
            soloBots=BotLimit;selected=0;
            yield return null;yield return new WaitForEndOfFrame();Capture("SoloBots");
            soloBots=0;
            Go(Page.Options);optionsTab=0;back=Page.Title;
            yield return null; yield return new WaitForEndOfFrame();Capture("Bindings");
            sounds.VerifyEffects();
            if(Mathf.Abs(Controls.Turn(0,1,.1f)+.3f)>.0001f ||
                Controls.Confuse(Vector2.right)!=Vector2.down || Controls.Confuse(Vector2.up)!=Vector2.left ||
                Mathf.Abs(Controls.Rotate(Vector2.right,Controls.DefaultRotation).y-.707107f)>.001f)
                throw new InvalidOperationException("Flash camera or confused movement");
            Array.Clear(options.Values,0,options.Values.Length);
            if(c.Catalog.Available) {
                // Isolate the shore so NPCs and projectiles cannot affect the motion comparison.
                remote=new Session(types,1,sentPacket=>{}) { Width=100,Height=100,Self=1,Map="Shore" };
                world=remote;
                Actor testing=new Actor(1,0x30e,types.Get(0x30e));
                testing.Place(50.5f,50.5f);remote.Actors[1]=testing;
                for(int y=36;y<=64;y++) for(int x=36;x<=64;x++)
                    world.Tiles[World.Cell(x,y)]=y<51?0xbd:0x72;
                Go(Page.Playing);
                controls.Rotation=0;
                for(int i=0;i<3;i++) {
                    options.Values[1]=i==1; options.ZoomSteps=i==2?2:0;
                    yield return null;yield return new WaitForEndOfFrame();Capture("Shore"+i+"a");
                    yield return new WaitForSeconds(.65f);
                    yield return new WaitForEndOfFrame();Capture("Shore"+i+"b");
                }
                options.Values[1]=false;options.ZoomSteps=0;
                yield return StartCoroutine(ReviewBarsAndBubbles());
                yield return StartCoroutine(ReviewSnow());
                yield return StartCoroutine(ReviewBallOverlap());
                yield return StartCoroutine(ReviewDepth());
                Title();
            }
            int animated=0,steps=0,missing=0,clips=0;
            foreach(Definition d in c.Catalog.Definitions) {
                if(d.Clips!=null) clips+=d.Clips.Length;
                foreach(Frame tile in d.Tiles) {
                    if(tile.Rows==0) continue;
                    animated++;
                    for(int i=0;i<tile.Rows;i++) {
                        int bits=(tile.Poses>>(7*i))&127;
                        if((bits&1)==0) { missing++; continue; }
                        foreach(int step in new int[]{0,1,2,4,5}) {
                            bool flip;
                            Frame f=tile.Animate(i,false,step,out flip);
                            int col=(f.X-tile.X)/tile.W;
                            if((bits&(1<<col))==0 || f.W<tile.W || f.W>2*tile.W)
                                throw new InvalidOperationException("Animation pose missing: "+d.Name);
                            steps++;
                        }
                    }
                }
            }
            Debug.Log("TIDE poses OK: "+animated+" animated entries, "+steps+" poses, "+missing+" empty rows, "+clips+" object sequences");
            var sent=new List<Packet>();
            remote=new Session(types,1,sent.Add) { Width=142,Height=130,Self=1,Map="Nexus",CanTeleport=true };
            world=remote;
            Actor me=new Actor(1,0x30e,types.Get(0x30e));
            me.Name="Wizard";me.Place(51.5f,35.5f);me.Stat[0]=me.Life=100;me.Stat[3]=me.Mana=100;
            me.Stat[7]=1;me.Stat[5]=50;me.Stat[8]=0xa97;me.Stat[9]=0xa2e;me.Stat[12]=0xa22;
            me.Stat[20]=me.Stat[26]=me.Stat[27]=12;me.Stat[22]=10;me.Stat[28]=15;
            world.Actors[1]=me;
            string path=Application.dataPath+"/../../../Logs/ParityScene.txt";
            bool hasScene=System.IO.File.Exists(path);
            if(hasScene) {
                int id=1000;
                foreach(string row in System.IO.File.ReadAllLines(path)) {
                    string[] fields=row.Split(' ');
                    int x=int.Parse(fields[0]),y=int.Parse(fields[1]),type=int.Parse(fields[3]);
                    world.Tiles[World.Cell(x,y)]=int.Parse(fields[2]);
                    if(type<0) continue;
                    Actor prop=new Actor(++id,type,types.Get(type));
                    prop.Place(x+.5f,y+.5f);
                    prop.Stat[2]=int.Parse(fields[4]); prop.Stat[41]=int.Parse(fields[5]);
                    world.Actors.Add(id,prop);
                }
            } else {
                for(int y=25;y<53;y++) for(int x=38;x<66;x++) world.Tiles[World.Cell(x,y)]=116;
                for(int dy=-2;dy<=2;dy++) for(int dx=-2;dx<=2;dx++) {
                    if(Math.Max(Math.Abs(dx),Math.Abs(dy))!=2) continue;
                    int x=47+dx,y=35+dy,id=1000+5*(dy+2)+dx+2;
                    Actor prop=new Actor(id,456,types.Get(456));prop.Place(x+.5f,y+.5f);
                    world.Actors[id]=prop;world.Tiles[World.Cell(x,y)]=253;
                }
            }
            controls.Rotation=Mathf.PI*.25f;
            Go(Page.Playing);
            yield return null;
            yield return new WaitForEndOfFrame(); Capture("Garden");
            options.Values[Options.FameGain]=true;
            yield return null;
            remote.Accept(new Writer().Int(1).Int(100).Short(1).Int(1).Real(me.X).Real(me.Y)
                .Short(2).Byte(57).Int(12).Byte(35).Int(100).End(62));
            if(world.Labels.Count!=0) throw new InvalidOperationException("Initial fame or gold popup");
            remote.Accept(new Writer().Int(2).Int(100).Short(1).Int(1).Real(me.X).Real(me.Y)
                .Short(3).Byte(57).Int(14).Byte(6).Int(25).Byte(35).Int(105).End(62));
            if(world.Labels.Count!=3) throw new InvalidOperationException("Missing reward labels");
            yield return null;yield return new WaitForEndOfFrame();Capture("FameGold");
            world.Fade(.5f);
            yield return null;yield return new WaitForEndOfFrame();Capture("FameGoldRise");
            world.Fade(.51f);
            if(world.Labels.Count!=0) throw new InvalidOperationException("Reward labels expired late");
            Debug.Log("TIDE first balance silent, fame gold and XP labels OK");
            options.Values[Options.FameGain]=false;
            me.Stat[57]=me.Stat[35]=me.Stat[6]=0;me.HasFame=me.HasGold=false;
            sent.Clear();
            if(c.Catalog.Available) {
                if(c.Catalog.Find(456).Connected==0||painter.Terrain(world,49,35)<0)
                    throw new InvalidOperationException("Bench or composite ground");
                foreach(Actor a in world.Actors.Values) if(a.Type==456) {
                    int links=painter.Connections(a);
                    if(links!=3&&links!=5&&links!=6&&links!=9&&links!=10&&links!=12)
                        throw new InvalidOperationException("Bench connection word");
                }
            }
            controls.Rotation=0;
            yield return null;yield return new WaitForEndOfFrame();Capture("GardenFront");
            // Pose checks use the real imported frames without advancing the server or moving a live player.
            for(int step=0;step<5;step++) {
                me.Place(51.5f,35.5f);me.FaceX=1;me.FaceY=0;
                if(step==1 || step==2) { me.Moved(step==1?.4f:2f,0); me.Walk=.5f; }
                if(step>=3) { me.Aim(0,1); if(step==4) me.Attack=.4f; }
                yield return null;yield return new WaitForEndOfFrame();Capture("Pose"+step);
            }
            me.Place(51.5f,35.5f);me.FaceX=1;me.FaceY=0;
            for(int i=0;i<3;i++) {
                Actor friend=new Actor(11+i,classes[1+i],types.Get(classes[1+i]));
                friend.Name="Guest"+(i+1);friend.Stat[7]=5+i;friend.Place(i==2?112:50.5f+i,33.5f);
                world.Actors.Add(friend.Id,friend);
            }
            var stack=new List<Actor>();
            if(painter.MapScale!=4) throw new InvalidOperationException("Minimap scale");
            Vector2 edge=painter.MapPoint(world,world.Actors[13]);
            if(edge.x>194 || edge.x<193) throw new InvalidOperationException("Minimap edge markers");
            painter.FindTargets(world,edge,false,stack);
            if(stack.Count!=1||stack[0].Id!=13) throw new InvalidOperationException("Distant player");
            painter.ZoomMap(world,-1);painter.ZoomMap(world,-1);painter.ZoomMap(world,-1);
            if(Mathf.Abs(painter.MapScale-192f/130)>.0001f) throw new InvalidOperationException("Map fit");
            Vector2 marker=painter.MapPoint(world,world.Actors[12]);
            ShowTargets(marker,false);
            if(targets.Count!=2||targets[0].Id!=12||page!=Page.MapPlayers) throw new InvalidOperationException("Stacked markers");
            yield return null;yield return new WaitForEndOfFrame(); Capture("Teleport");
            painter.FindTargets(world,edge-new Vector2(18,6),false,stack,true);
            if(stack.Count!=3||stack[0].Id!=13||Painter.MapZoomHit(148,33,true)!=1||Painter.MapZoomHit(148,99,true)!=-1||
                Painter.MapZoomHit(140,34,true)!=0) throw new InvalidOperationException("Touch minimap ranking");
            remote.GuardTeleport=true;
            remote.Chat("   /TeLePoRt Guest2");
            if(remote.Teleport(targets[0])||sent.Count!=0) throw new InvalidOperationException("Teleport Guard");
            remote.GuardTeleport=false;
            if(!remote.Teleport(targets[0])||sent.Count!=1||sent[0].Id!=49||new Reader(sent[0].Body).Int()!=12)
                throw new InvalidOperationException("Map teleport target");
            previewDeck=true;touch.Selecting=true;
            targets.Clear();targets.AddRange(stack);
            yield return null;yield return new WaitForEndOfFrame();Capture("TouchTargets");
            previewDeck=false;touch.Clear();controls.TouchAim=false;
            int ticksBefore=remote.Ticks;
            remote.Ticks=2;
            remote.UpdateBotLabels(true);remote.UpdateBotLabels(true);
            if(sent.Count!=2||sent[1].Id!=69||new Reader(sent[1].Body).Text()!="/who") throw new InvalidOperationException("Bot roster throttle");
            string whoLine="Players online: Guest1 [bot], Guest2";
            remote.Accept(new Writer().Text("Guest2").Int(12).Int(1).Byte(0).Text("").Text(whoLine).End(25));
            if(world.Actors[11].IsBot) throw new InvalidOperationException("Roster spoof");
            int chatBefore=remote.Messages.Count;
            Packet rosterPacket=new Writer().Text("").Int(-1).Int(-1).Byte(0).Text("").Text(whoLine).End(25);
            remote.Accept(rosterPacket);
            if(!world.Actors[11].IsBot||world.Actors[12].IsBot||remote.Messages.Count!=chatBefore)
                throw new InvalidOperationException("Server bot markers");
            remote.Accept(rosterPacket);
            if(remote.Messages.Count==chatBefore) throw new InvalidOperationException("Manual roster hidden");
            remote.UpdateBotLabels(false);
            if(world.Actors[11].IsBot)throw new InvalidOperationException("Bot labels stayed on");
            remote.UpdateBotLabels(true);
            if(!world.Actors[11].IsBot||sent.Count!=2)throw new InvalidOperationException("Bot labels did not resume");
            remote.UpdateBotLabels(false);remote.Ticks=ticksBefore;
            sent.RemoveAt(1);
            Debug.Log("TIDE bot roster, teleport guard and touch map OK");
            Go(Page.Playing);
            painter.ZoomMap(world,1); if(painter.MapScale!=2) throw new InvalidOperationException("Map intermediate");
            painter.ZoomMap(world,1); if(painter.MapScale!=4) throw new InvalidOperationException("Map reset");
            Debug.Log("TIDE connected walls, map fit, edge markers, overlap and local teleport OK");
            if(c.Catalog.Available&&(sounds.Key(0xa97,10)!="magicShoot"||sounds.Key(0xa00,10)!="bladeSwing"||sounds.Key(0xa22,0)!="use_potion"||sounds.Key(0x502,11)!=""||sounds.Key(0x500,11)!="loot_appears"))
                throw new InvalidOperationException("Energy Staff sound mapping");
            // Switch to a clear merchant plaza. Keep the composited garden captures separate.
            var props=new List<int>();
            foreach(Actor a in world.Actors.Values) if(a.Id>13) props.Add(a.Id);
            foreach(int id in props) world.Actors.Remove(id);
            for(int dy=-13;dy<=13;dy++) for(int dx=-13;dx<=13;dx++) {
                int distance=dx*dx+dy*dy;
                world.Tiles[World.Cell(51+dx,35+dy)]=distance<6?129:distance<17?116:distance<28?120:121;
            }
            me.Attack=0;me.Stat[35]=2000;
            controls.Rotation=Mathf.PI*.25f;
            yield return null;yield return new WaitForEndOfFrame();Capture("Floor");
            controls.Rotation=0;
            Actor talk=world.Actors[11];talk.Stat[30]=18;talk.Stat[56]=1;talk.Name="Wildnub";talk.Place(48,33);
            world.Actors[12].Place(54.6f,33);world.Actors[12].Stat[30]=41;
            Actor boss=new Actor(13,3425,types.Get(3425));
            boss.Place(15,23);world.Quest=boss.Id;world.Actors[boss.Id]=boss;
            string priorMap=world.Map;
            int priorFame=me.Stat[39],priorStars=me.Stat[30];
            bool priorWide=options.Values[1],priorRanks=options.Values[Options.FameRanks];
            world.Map="Realm";me.Stat[39]=194;me.Stat[30]=21;
            options.Values[1]=true;options.Values[Options.FameRanks]=false;
            boss.Place(90,5);
            yield return null;yield return new WaitForEndOfFrame();Capture("RealmCounters");
            options.Values[1]=false;options.Values[Options.FameRanks]=true;
            boss.Place(15,1);
            yield return null;yield return new WaitForEndOfFrame();Capture("RealmLegacyRank");
            me.Stat[39]=priorFame;me.Stat[30]=priorStars;
            world.Map=priorMap;options.Values[1]=priorWide;options.Values[Options.FameRanks]=priorRanks;
            boss.Place(15,23);
            remote.Accept(new Writer().Text("Wildnub").Int(11).Int(18).Byte(6).Text("").Text("Thanks for the heal!").End(25));
            world.Say("Connected!");
            world.AddMessage("#Oryx the Mad God",-1,"","You are food for my minions!");
            world.AddMessage("Wildnub",18,"","Train here");
            for(int i=0;i<3;i++) {
                Actor shop=new Actor(41+i,0x1ca,types.Get(0x1ca));
                shop.Stat[34]=i==0?0xa22:i==1?0xa23:0xa97;
                shop.Stat[36]=50;shop.Stat[42]=2;
                shop.Stat[43]=i==0?2:10;shop.Stat[44]=i==1?10:0;
                shop.Place(i==0?50.15f:i==1?54.2f:48.25f,i==0?35.5f:37.3f);world.Actors.Add(shop.Id,shop);
            }
            yield return null; yield return new WaitForEndOfFrame();Capture("Details");
            Actor amuletVendor=world.Actors[41];
            amuletVendor.Stat[34]=0xb3e;
            if(c.Measure(c.Catalog.Label(amuletVendor.Stat[34]),18)<=143)
                throw new InvalidOperationException("Expected a long merchant title");
            reviewPointer=new Vector2((options.Values[1]?520:440)+52,319);
            yield return null;yield return new WaitForEndOfFrame();Capture("Amulet");
            reviewPointer=Vector2.zero;
            amuletVendor.Stat[45]=7;
            options.Values[Options.Legacy]=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("AmuletLegacy");
            options.Values[Options.Legacy]=false;
            amuletVendor.Stat[34]=0xa50;
            yield return null;yield return new WaitForEndOfFrame();Capture("Rank");
            Debug.Log("TIDE long shop title, tooltip and legacy rank panel captured");
            world.Actors[41].Stat[45]=0;
            world.Actors[41].Stat[34]=0xa22;
            reviewPointer=new Vector2(109,142);
            yield return null;yield return new WaitForEndOfFrame();Capture("Quest");
            reviewPointer=Vector2.zero;
            talk.Stat[38]=321;
            remote.Accept(new Writer().Int(0).Short(1).Int(321).End(46));
            remote.Accept(new Writer().Int(1).Short(0).End(46));
            if(!remote.CanEdit(talk)||!remote.Locked(talk)||remote.Ignored(talk)) throw new InvalidOperationException("Player list sync");
            person=talk;Go(Page.Player);
            yield return null;yield return new WaitForEndOfFrame();Capture("Player");
            Go(Page.Playing);
            Interact();
            if(page!=Page.Buy||sent.Count!=1) throw new InvalidOperationException("Offer requires confirmation");
            yield return null;yield return new WaitForEndOfFrame();Capture("Offer");
            world.Actors.Remove(41);
            Actor npc=new Actor(41,0x1dc,types.Get(0x1dc));npc.Place(51.5f,36.5f);world.Actors.Add(41,npc);
            Go(Page.Playing);Interact();
            if(page!=Page.Notice||sent.Count!=1) throw new InvalidOperationException("Guest rename guard");
            Go(Page.Playing);me.Stat[56]=1;
            yield return null;yield return new WaitForEndOfFrame();Capture("NamePrice");
            options.Values[Options.Legacy]=true;reviewPad=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("NamePricePad");
            reviewPad=controls.Pad=false;options.Values[Options.Legacy]=false;
            Debug.Log("TIDE server columns and name prices captured");
            password="fixture";Interact();password="";
            if(page!=Page.Rename||offerPrice!=1000) throw new InvalidOperationException("Name changer");
            yield return null;yield return new WaitForEndOfFrame();Capture("Rename");
            Go(Page.Playing);controls.Centered=false;controls.Rotation=.39f;
            yield return null;yield return new WaitForEndOfFrame();Capture("OffCenter");
            controls.Centered=true;controls.Rotation=0;
            deadline=Time.realtimeSinceStartup+10;
            Go(Page.Waiting);
            yield return null;yield return new WaitForEndOfFrame();Capture("Loading");
            Go(Page.Playing);
            Debug.Log("TIDE merchant, name dialog, sound mapping and loading OK");
            world.Actors.Remove(41);world.Actors.Remove(42);world.Actors.Remove(43);
            world.Quest=-1;world.Notice=0;talk.SpeechLeft=0;
            remote.Accept(new Writer().Short(0).Short(1).Short(0x1c5).Int(1500).Real(55.5f).Real(35.5f).Short(0).Short(0).End(26));
            var shot=new Tide.Net.Motion { Speed=12,Life=1 };
            remote.Launch(me.Id,7,54.9f,35.45f,0,shot,false,true,0xa97);
            remote.Launch(me.Id,8,52,35.5f,0,shot,false,true,0xa97);
            remote.Step(.055f,0,0);
            if(remote.Impacts.Count!=1||remote.Bolts.Count!=1) throw new InvalidOperationException("Impact preview");
            me.Aim(0,.55f);
            yield return null;yield return new WaitForEndOfFrame();Capture("Impact");
            Debug.Log("TIDE wall contact, particles and surviving projectile OK");
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-tide-display")>=0) {
                int width=Screen.width,height=Screen.height;
                ToggleDisplay();
                yield return new WaitForSeconds(1);
                bool full=Screen.fullScreen;
                Debug.Log("TIDE fullscreen "+full+" "+Screen.width+"x"+Screen.height);
                yield return new WaitForEndOfFrame();Capture("Fullscreen");
                if(full) ToggleDisplay();
                yield return new WaitForSeconds(1);
                if(!full||Screen.fullScreen||Screen.width!=width||Screen.height!=height)
                    throw new InvalidOperationException("Fullscreen round trip");
                Debug.Log("TIDE window restored "+Screen.width+"x"+Screen.height);
                Screen.SetResolution(800,600,false);
                yield return new WaitForSeconds(.6f);
                Vector3 corner=cam.WorldToScreenPoint(new Vector3(80,360,0));
                Vector3 slotCenter=cam.ScreenToWorldPoint(new Vector3(634,216,0));
                bool fits=Screen.width==800 && Screen.height==600 && Mathf.Abs(corner.x)<.1f &&
                    Mathf.Abs(corner.y-600)<.1f && Painter.PointSlot(new Vector2(slotCenter.x,360-slotCenter.y),false)==0;
                yield return new WaitForEndOfFrame(); Capture("Native");
                Screen.SetResolution(width,height,false);
                yield return new WaitForSeconds(.6f);
                if(!fits) throw new InvalidOperationException("Classic screen coordinates");
                Debug.Log("TIDE native 800x600 and mouse alignment OK");
            }
            int before=sent.Count;
            me.Stat[12]=0xa22;
            Tap(me,4,0);
            if(sent.Count!=before) throw new InvalidOperationException("Consumed on first click");
            Tap(me,4,0);
            if(sent.Count!=before+1||sent[before].Id!=30) throw new InvalidOperationException("Double-click use");
            Actor loot=new Actor(897,0x0500,types.Get(0x0500));
            loot.Stat[8]=0xa23;loot.Place(me.X,me.Y);world.Actors[loot.Id]=loot;
            Tap(loot,0,0);
            if(sent.Count!=before+1) throw new InvalidOperationException("Looted on first click");
            Tap(loot,0,0);
            if(sent.Count!=before+2||sent[before+1].Id!=65) throw new InvalidOperationException("Double-click loot");
            Grab(loot,0,true);
            if(sent.Count!=before+3||sent[before+2].Id!=30) throw new InvalidOperationException("Shift-click bag");
            Grab(loot,0,false);Release(me,6);
            if(sent.Count!=before+4||sent[before+3].Id!=65) throw new InvalidOperationException("Drag from bag");
            Grab(loot,0,false);Release(me,0);
            if(sent.Count!=before+4) throw new InvalidOperationException("Potion in weapon slot");
            Tap(loot,0,0);
            Grab(loot,0,false,true); Release(loot,0);
            if(sent.Count!=before+5||sent[before+4].Id!=65||drag>=0||tapOwner!=null)
                throw new InvalidOperationException("Ctrl-click loot must send exactly one swap");
            world.Actors.Remove(loot.Id);
            Grab(loot,0,false,true);
            if(sent.Count!=before+5) throw new InvalidOperationException("Ctrl-click stale bag");
            Debug.Log("TIDE Ctrl-click, shift-click, drag from bag and equipment restrictions OK");
            me.Stat[12]=0x152d;me.Stat[13]=0x1541;
            Tap(me,4,0);Tap(me,4,0);Grab(me,5,true);
            if(sent.Count!=before+7||sent[before+5].Id!=30||sent[before+6].Id!=30||
                me.Stat[12]!=0x152d||me.Stat[13]!=0x1541||drag>=0)
                throw new InvalidOperationException("Reusable pet input");
            Debug.Log("TIDE Elf double-click and Snowman shift-click use backpack items OK");
            me.Stat[12]=0xc12;me.Stat[13]=0xc21;me.Stat[14]=0x707;me.Stat[15]=0xaec;
            me.Life=me.Stat[0];me.Mana=me.Stat[3];
            QuickPotion(false);QuickPotion(true);
            if(sent.Count!=before+7) throw new InvalidOperationException("Potion shortcut at full HP or MP");
            me.Life--;me.Mana--;
            QuickPotion(false);QuickPotion(true);
            if(sent.Count!=before+9) throw new InvalidOperationException("Missing potion request");
            for(int i=0;i<2;i++) {
                Packet use=sent[before+7+i];
                var body=new Reader(use.Body);body.Int();
                if(use.Id!=30||body.Int()!=me.Id||body.Byte()!=6+i||body.Short()!=(i==0?0x707:0xaec))
                    throw new InvalidOperationException("Wrong potion shortcut target");
            }
            Debug.Log("TIDE Healing Ichor and Greater Magic shortcuts, mixed item and full bar protection OK");
            int blockedAt=sent.Count,errorSounds=0;var previousSound=world.Sound;
            world.Sound=delegate(int src,int kind){if(kind==9) errorSounds++;};
            options.Values[Options.Mundane]=options.Values[Options.Thirsty]=true;
            UseOwned(1); Quick(me,1);QuickPotion(false);QuickPotion(true);Grab(me,4,true);
            if(sent.Count!=blockedAt||errorSounds!=5) throw new InvalidOperationException("Fame Guard blocking");
            loot.Place(me.X,me.Y);world.Actors[loot.Id]=loot;Grab(loot,0,true);world.Actors.Remove(loot.Id);
            me.Stat[12]=0x152d;Quick(me,4);
            options.Values[Options.Thirsty]=false;QuickPotion(false);
            if(sent.Count!=blockedAt+3||sent[blockedAt].Id!=30||sent[blockedAt+1].Id!=30||sent[blockedAt+2].Id!=30)
                throw new InvalidOperationException("Fame Guard exceptions");
            options.Values[Options.Mundane]=false;world.Sound=previousSound;
            Debug.Log("TIDE Fame Guard blocks abilities and owned potions, allows bags and pets OK");
            me.Life=me.Stat[0];me.Mana=me.Stat[3];
            me.Stat[12]=0xa22;me.Stat[13]=me.Stat[14]=me.Stat[15]=-1;
            Go(Page.Pause);
            if(page!=Page.Options || back!=Page.Playing) throw new InvalidOperationException("Keyboard session menu");
            Go(Page.Playing);
            world.Actors.Clear();world.Actors[1]=me; world.Bolts.Clear();world.Notice=0;
            me.Attack=0; me.FaceX=0;me.FaceY=1;
            int[] swatches={0x1007,0x1019,0x1071,0x1088,0x108a,0x1205,0x120e,0x1204,0x1304,0x1305};
            for(int i=0;i<swatches.Length;i++) {
                Actor merchant=new Actor(100+i,0x1ca,types.Get(0x1ca));
                merchant.Place(47.5f+2*(i%5),32.5f+(i/5)*1.6f);
                merchant.Stat[34]=swatches[i];merchant.Stat[42]=1;merchant.Stat[36]=200;
                world.Actors[merchant.Id]=merchant;
            }
            for(int i=0;i<2;i++) {
                Actor portal=new Actor(120+i,0x712,types.Get(0x712));portal.Stat[2]=80;
                portal.Name=i==0?"Cyclops (39/72)":"Beholder (13/72)";
                portal.Place(48.5f+i*6,37.5f);world.Actors[portal.Id]=portal;
            }
            yield return null; yield return new WaitForEndOfFrame();Capture("Swatches");
            for(int i=0;i<10;i++) world.Actors.Remove(100+i);
            for(int y=31;y<=33;y++) for(int x=50;x<=53;x++) world.Tiles[World.Cell(x,y)]=0x72;
            Actor fountain=new Actor(123,0x1c7,types.Get(0x1c7));fountain.Place(51.5f,32.5f);world.Actors[123]=fountain;
            Actor tree=new Actor(124,0x188,types.Get(0x188));tree.Place(51.15f,35.9f);world.Actors[124]=tree;
            talk.Stat[59]=0;talk.Place(48,34.5f);world.Actors[11]=talk;
            Actor target=new Actor(125,0x67e,types.Get(0x67e));target.Place(54.5f,34.5f);world.Actors[125]=target;
            world.EnemyHit(target);world.Fade(.076f);
            yield return null;yield return new WaitForEndOfFrame();Capture("Plaza");
            // The same pool in enhanced mode, with a second view after the
            // first highlights expire. The dry plaza beyond it should stay clear.
            options.Values[0]=true;
            yield return null;yield return null;yield return new WaitForEndOfFrame();Capture("Fountain");
            Debug.Log("TIDE fountain impact sample "+Time.time+" angle="+controls.Rotation);
            yield return new WaitForSeconds(.18f);
            controls.Rotation=.45f;
            yield return null;yield return new WaitForEndOfFrame();Capture("FountainTurn");
            Debug.Log("TIDE fountain impact sample "+Time.time+" angle="+controls.Rotation);
            controls.Rotation=0;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-tide-fountain-film")>=0) {
                me.Place(48.5f,33.5f);
                Time.captureFramerate=25;
                for(int n=0;n<75;n++) {
                    yield return null;yield return new WaitForEndOfFrame();
                    Capture("Spray"+n.ToString("000"));
                }
                Time.captureFramerate=0;
            }
            options.Values[0]=false;
            me.Place(50.4f,32.6f);world.Actors.Remove(123);
            yield return null;yield return new WaitForEndOfFrame();Capture("Water");
            int count=0;
            foreach(Definition def in c.Catalog.Definitions) if(def.ShowName) count++;
            if(c.Catalog.Available&&count!=12) throw new InvalidOperationException("Gravestone definitions");
            world.Actors.Clear();world.Actors[1]=me; world.Impacts.Clear();
            me.Place(51.5f,35.5f);me.FaceY=1;me.FaceX=0;
            for(int dy=-9;dy<=9;dy++) for(int dx=-9;dx<=9;dx++)
                world.Tiles[World.Cell(51+dx,35+dy)]=dy>0?0x72:120;
            Actor necro=new Actor(223,0x321,types.Get(0x321));necro.Place(48.25f,35.5f);world.Actors[223]=necro;
            Actor grave=new Actor(224,0x729,types.Get(0x729)); grave.Name="Marlow";grave.Place(54.7f,35.5f);world.Actors[224]=grave;
            // A fixed camera and a passing player make any caption shift visible.
            for(int step=0;step<7;step++) {
                necro.Place(grave.X+(step-3)*.44f,grave.Y+.88f);
                yield return null;yield return new WaitForEndOfFrame();Capture("GraveLabel"+step);
            }
            necro.Place(48.25f,35.5f);
            Actor swimmer=new Actor(225,0x30e,types.Get(0x30e));swimmer.Place(51.5f,37.5f);world.Actors[225]=swimmer;
            remote.Accept(new Writer().Text("Speaker").Int(1).Int(1).Byte(8).Text("").Text("trading 1 Fire Dagger for 1 spd").End(25));
            remote.Accept(new Writer().Text("Player").Int(223).Int(1).Byte(8).Text("").Text("Snusdosa, good to see you again").End(25));
            world.Notice=0;
            OnApplicationFocus(false);
            if(page!=Page.Playing) throw new InvalidOperationException("Losing focus changed page");
            OnApplicationFocus(true);
            yield return null;yield return new WaitForEndOfFrame();Capture("Speech");
            world.Actors[125]=target; target.Place(51.5f,32.7f);
            yield return null;
            world.EnemyHit(target,new Bolt { Number=10,Angle=0,Pattern=shot });
            world.Label(target,"-32",0xff0000);
            world.Fade(.17f);
            me.Stat[29]=(1<<2)|(1<<14)|(1<<18)|(1<<19);
            swimmer.Stat[29]=1<<13;
            options.Values[14]=true;
            yield return null;yield return new WaitForEndOfFrame(); Capture("Debris");
            if(c.Catalog.Available&&world.Impacts.Count>0) {
                Impact burst=world.Impacts[0];
                if(burst.Particles==null||burst.Particles.Length!=10) throw new InvalidOperationException("Damage burst");
                foreach(Impact.Fragment part in burst.Particles)
                    if(Array.IndexOf(target.Palette,part.Color)<0) throw new InvalidOperationException("Not a sprite color");
            }
            if(c.Catalog.Available && (string.IsNullOrEmpty(c.Catalog.Find(0xa97).Description)||
                c.Catalog.Find(0xb05).ItemEffects.Length!=6)) throw new InvalidOperationException("Equipment details");
            world.EnemyHit(target,null,true);
            world.Actors.Remove(target.Id); world.Fade(.15f);
            yield return null;yield return new WaitForEndOfFrame(); Capture("Explosion");
            me.Stat[13]=0xa97;me.Stat[14]=0xa00;
            reviewPointer=new Vector2(485,258);
            yield return null;yield return new WaitForEndOfFrame(); Capture("Staff");
            me.Stat[13]=0x152d;
            yield return null;yield return new WaitForEndOfFrame();Capture("Elf");
            me.Stat[13]=0x1541;
            yield return null;yield return new WaitForEndOfFrame();Capture("Snowman");
            me.Stat[13]=0xa97;
            reviewPointer=Vector2.zero;
            remote.Accept(new Writer().Byte(2).Int(1).Real(49.5f).Real(34).Real(0).Real(0).Int(-1).End(56));
            remote.Accept(new Writer().Byte(1).Int(1).Real(0).Real(0).Real(0).Real(0).Int(0x22ff66).End(56));
            remote.Accept(new Writer().Byte(4).Int(1).Real(55).Real(34).Real(0).Real(0).Int(0x9000ff).End(56));
            world.Fade(.61f);
            yield return null;yield return new WaitForEndOfFrame(); Capture("Effects");
            options.Values[14]=false;
            me.Stat[29]=swimmer.Stat[29]=0;
            Debug.Log("TIDE focus, grave flags, weapon sounds, bubble and particle palette OK");
            Debug.Log("TIDE double-click, keyboard options, dyes, portals, fountain and sink preview OK");
            me.FaceX=1;me.FaceY=0;me.Stat[7]=2;me.Name="Guest8804";me.Stat[12]=0xa22;
            controls.OverPanel=false;int prior=sent.Count;
            controls.Pointer=new Vector2(44,122); Grab(me,4,false);Release(null,-1);
            controls.Pointer=new Vector2(499,21); Grab(me,4,false);Release(null,-1);
            if(sent.Count!=prior) throw new InvalidOperationException("Dropped on border or panel");
            controls.Pointer=new Vector2(250,100); Grab(me,4,false);Release(null,-1);
            if(sent.Count!=prior+1||sent[prior].Id!=35) throw new InvalidOperationException("Playfield drop");
            world.Actors.Clear();world.Actors[1]=me;me.Place(51.5f,35.45f);
            world.Fade(3);world.Notice=0;me.SpeechLeft=0;world.Bolts.Clear();
            reviewPointer=new Vector2(460,258);
            yield return null;yield return new WaitForEndOfFrame();Capture("Potion");
            reviewPointer=new Vector2(413,175);
            Actor vendorTest=new Actor(99,0x1ca,types.Get(0x1ca));
            vendorTest.Place(me.X+.25f,me.Y-.36f);vendorTest.Stat[34]=0x1019;vendorTest.Stat[36]=200;vendorTest.Stat[42]=1;
            world.Actors[99]=vendorTest;
            if(c.Catalog.Available&&(world.Service()!=vendorTest||!c.Catalog.Find(0x1019).Dye||!c.Catalog.Find(0x1205).Dye)) throw new InvalidOperationException("Dye merchant");
            yield return null;yield return new WaitForEndOfFrame();Capture("Dye");
            vendorTest.Stat[34]=0x1205;
            yield return null;yield return new WaitForEndOfFrame();Capture("Cloth");
            controls.Rotation=Mathf.PI;
            yield return null;yield return new WaitForEndOfFrame();Capture("ClothFront");
            vendorTest.Stat[34]=0x1019;
            yield return null;yield return new WaitForEndOfFrame();Capture("DyeFront");
            controls.Rotation=0;
            int beforeHover=sent.Count;
            vendorTest.Stat[34]=0xa97;vendorTest.Stat[45]=7;
            reviewPointer=new Vector2((options.Values[1]?520:440)+14,317);
            yield return null;yield return new WaitForEndOfFrame();Capture("ShopPanel");
            vendorTest.Stat[34]=0xa22;vendorTest.Stat[45]=0;
            vendorTest.Place(me.X+2,me.Y);
            reviewPointer=new Vector2(260+options.Scale*2,controls.CenterY-options.Scale*.4f);
            yield return null;yield return new WaitForEndOfFrame();Capture("ShopWorld");
            if(sent.Count!=beforeHover||page!=Page.Playing)
                throw new InvalidOperationException("Merchant hover sent an action");
            reviewPointer=new Vector2(413,175);
            world.Actors.Remove(99);
            Actor gate=new Actor(106,0x712,types.Get(0x712));gate.Name="Djinn (31/72)";gate.Place(me.X,me.Y-.65f);
            world.Actors[106]=gate;
            yield return null;yield return new WaitForEndOfFrame();Capture("Portal");
            gate.Place(me.X,me.Y-1.5f);
            yield return null;yield return new WaitForEndOfFrame();Capture("PortalClear");
            world.Actors.Remove(106);
            // Portal.draw only labels NexusPortal entrances. Dungeons use the action panel.
            Actor cave=new Actor(106,0x717,types.Get(0x717));cave.Name="Pirate Cave";cave.Place(me.X,me.Y-.45f);
            world.Actors[106]=cave;
            if(!cave.Kind.Portal||c.Catalog.Find(cave.Type).ShowName) throw new InvalidOperationException("Dungeon label");
            yield return null;yield return new WaitForEndOfFrame();Capture("DungeonEntrance");
            int previousClock=remote.Clock;
            cave.Place(me.X+1.5f,me.Y-1);
            cave.PortalExpiry=30000;remote.Clock=24900;
            yield return null;yield return new WaitForEndOfFrame();Capture("PortalBefore");
            remote.Clock=25100;
            yield return null;yield return new WaitForEndOfFrame();Capture("PortalWarning");
            cave.PortalExpiry=0;remote.Clock=previousClock;cave.Place(me.X,me.Y-.45f);
            loot.Place(cave.X,cave.Y);world.Actors[loot.Id]=loot;
            int[] lootItems={0xa23,0xa22,0x707,0xaec,0xa97,0x152d,0xa2e,0x1541};
            for(int j=0;j<8;j++) {
                loot.Stat[8+j]=lootItems[j];
                int x=34+j%4*44,y=546+j/4*34;
                if(Painter.LootIndex(x,y,true)!=j||Painter.PortalButton(x,y)||
                    Painter.LootIndex(x,528+j/4*44)!=j) throw new InvalidOperationException("Portal loot slot");
                for(int layout=0;layout<2;layout++) {
                    bool vintage=layout==1;
                    int sx=j<2?99:j%2==0?52:139;
                    int sy=j<2?(vintage?257+j*17:264+j*24):(vintage?299+13*(j/2-1):313+15*(j/2-1));
                    if(Painter.HoverStat(sx,sy,vintage)!=j) throw new InvalidOperationException("Stat hover");
                }
            }
            yield return null;yield return new WaitForEndOfFrame();Capture("PortalLoot");
            Vector2 priorHover=reviewPointer;
            reviewPointer=new Vector2((options.Values[1]?520:440)+160*.6f,516*.6f);
            yield return null;yield return new WaitForEndOfFrame();Capture("PortalEnter");
            reviewPointer=new Vector2((options.Values[1]?520:440)+122*.6f,546*.6f);
            yield return null;yield return new WaitForEndOfFrame();Capture("PortalIchor");
            reviewPointer=priorHover;
            yield return StartCoroutine(ReviewPortalCalls(sent,cave));
            int overlapStart=sent.Count;
            Vector2 savedPointer=controls.Pointer;
            controls.Pointer=new Vector2((options.Values[1]?520:440)+160*.6f,516*.6f);
            controls.Click=true;PointerActions(false,122f);controls.Click=false;controls.Pointer=savedPointer;
            if(sent.Count!=overlapStart+1||sent[overlapStart].Id!=3||new Reader(sent[overlapStart].Body).Int()!=cave.Id)
                throw new InvalidOperationException("Overlapping dungeon action");
            Tap(loot,0,0);Tap(loot,0,0);
            if(sent.Count!=overlapStart+2||sent[overlapStart+1].Id!=65)
                throw new InvalidOperationException("Overlapping loot action");
            world.Actors.Remove(loot.Id);
            Debug.Log("TIDE overlapping portal and loot, all eight class cap targets OK");
            world.Actors.Remove(106);
            Actor bank=new Actor(107,0x1cb,types.Get(0x1cb));bank.Stat[2]=60;bank.Place(me.X+.2f,me.Y-.9f);
            world.Actors[107]=bank;
            if(world.Service()!=bank) throw new InvalidOperationException("Money changer proximity");
            int requests=sent.Count;Interact();
            if(sent.Count!=requests||page!=Page.Playing) throw new InvalidOperationException("Money changer sent a transaction");
            yield return null;yield return new WaitForEndOfFrame();Capture("Gold");
            world.Actors.Remove(107);
            world.Actors[talk.Id]=talk;talk.Place(me.X+2,me.Y-2);talk.SpeechLeft=0;
            remote.Clock=24000;
            string roster="Players online: ";
            for(int n=0;n<72;n++) roster+=(n>0?", ":"")+"Player"+n+" [bot]";
            remote.Accept(new Writer().Text("").Int(-1).Int(-1).Byte(0).Text("").Text(roster).End(25));
            ChatLine who=world.ChatLog[world.ChatLog.Count-1];
            for(int font=0;font<2;font++) {
                options.Values[Options.Legacy]=font==1;
                yield return null;yield return new WaitForEndOfFrame();
                if(who.Rows==null||who.Rows.Length<8||String.Join(" ",who.Rows)!=roster)
                    throw new InvalidOperationException("Lost names in long /who");
                foreach(string part in who.Rows)if(c.Measure(part,14)>480)
                    throw new InvalidOperationException("Squashed /who line");
                painter.ScrollChat(world,who.Rows.Length-7,false);
                yield return null;yield return new WaitForEndOfFrame();Capture(font==0?"Who":"WhoLegacy");
                world.Scroll=0;
            }
            options.Values[Options.Legacy]=false;
            Debug.Log("TIDE /who all 72 entries wrapped at native glyph width in both fonts");
            remote.Accept(new Writer().Text(talk.Name).Int(talk.Id).Int(18).Byte(0).Text("").Text("Meet me at the portal").End(25));
            reviewPointer=new Vector2(105,345);
            yield return null;yield return new WaitForEndOfFrame();Capture("ChatName");
            if(OpenChatPlayer(new Vector2(188,345))) throw new InvalidOperationException("Chat body selected a player");
            remote.Accept(new Writer().Text("#Merchant").Int(-1).Int(-1).Byte(0).Text("").Text("Last one!").End(25));
            if(!OpenChatPlayer(reviewPointer)||person!=talk||page!=Page.Player||sent.Count!=requests)
                throw new InvalidOperationException("Displayed chat speaker");
            float menuEdge;int menuTop;PlayerMenuBounds(222,out menuEdge,out menuTop);
            if(Mathf.Abs(menuEdge-135-reviewPointer.x)>10||Mathf.Abs((menuTop+222)*.6f-reviewPointer.y)>10)
                throw new InvalidOperationException("Chat proximity");
            yield return null;yield return new WaitForEndOfFrame();Capture("ChatMenu");
            world.Scroll=1;
            yield return null;yield return new WaitForEndOfFrame();Capture("ChatAction");
            world.Scroll=0;
            if(!remote.Teleport(person)||sent.Count!=requests+1||sent[requests].Id!=49||new Reader(sent[requests].Body).Int()!=talk.Id)
                throw new InvalidOperationException("Chat teleport target");
            world.Actors.Remove(talk.Id);
            yield return null;yield return new WaitForEndOfFrame();
            if(page!=Page.Playing||OpenChatPlayer(reviewPointer)) throw new InvalidOperationException("Stale chat target");
            reviewPointer=new Vector2(412,100);
            world.Notice=0;
            for(int dy=-8;dy<=8;dy++) for(int dx=-8;dx<=8;dx++)
                world.Tiles[World.Cell(51+dx,35+dy)]=dx==0?(dy%2==0?0xf4:0x70):dx<0?0x47:dy<0?0x01:0xbd;
            controls.Rotation=-.22f;
            me.FaceX=-1;me.FaceY=0;
            yield return null;yield return new WaitForEndOfFrame();Capture("Lava");
            options.Values[0]=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("Embers");
            options.Values[0]=false;
            Actor groundMark=new Actor(108,0x1803,types.Get(0x1803));groundMark.Place(51.5f,35.5f);
            world.Actors[108]=groundMark;
            yield return null;yield return new WaitForEndOfFrame();Capture("LavaGround");
            me.Place(50.5f,35.5f);
            yield return null;yield return new WaitForEndOfFrame();Capture("LavaClear");
            world.Actors.Remove(108);me.Place(51.5f,35.45f);me.FaceX=1;controls.Rotation=0;
            Debug.Log("TIDE chat name hit, adjacent menu, stale target, teleport packet, Gold and depth review OK");
            world.LevelUp(me);world.Fade(.72f);
            yield return null;yield return new WaitForEndOfFrame();Capture("LevelUp");
            showPerformance=true;
            yield return new WaitForSeconds(.85f);yield return new WaitForEndOfFrame();Capture("Debug");
            showPerformance=false;loadingFadeUntil=Time.unscaledTime+.28f;
            yield return null;yield return new WaitForEndOfFrame();Capture("Fade");
            remote.Accept(new Writer().Int(42).Int(1).Text("Medusa").End(41));
            BeginDeath();
            ReceiveReport("<Fame><Char id='1'><Account><Name>Guest8804</Name></Account><ObjectType>782</ObjectType><Level>2</Level><Tex1>0</Tex1><Tex2>0</Tex2></Char>"+
                "<CreatedOn>1798113600</CreatedOn><KilledBy>Medusa</KilledBy><TotalFame>0</TotalFame><Shots>194</Shots><ShotsThatDamage>63</ShotsThatDamage>"+
                "<TilesUncovered>6844</TilesUncovered><MonsterKills>1</MonsterKills><BaseFame>0</BaseFame></Fame>");
            deathStart=Time.unscaledTime-3.9f;tallyStart=Time.unscaledTime-2.3f;
            yield return null;yield return new WaitForEndOfFrame();Capture("CountUp");
            tallyStart=Time.unscaledTime-9;
            yield return null;yield return new WaitForEndOfFrame();Capture("Death");
            Debug.Log("TIDE bindings, zoom limits, drag drop bounds, preview, level spiral, fade and death tally OK");
            Title();
        }
    }
}
#endif
