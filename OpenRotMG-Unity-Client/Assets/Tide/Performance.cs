using UnityEngine;
using Tide.Net;

namespace Tide {
    public sealed partial class Harbour {
        readonly float[] history=new float[120],sortedFrames=new float[120];
        int sample,frames,valid,prevTicks,prevPackets,prevBytes,prevSent,prevOut;
        float elapsed,worst,networkElapsed;
        World sampleWorld;
        string fps="...",frameInfo="",stream="",traffic="",position="",counts="",memory="",view="",zone="",device="",build="",timing="",age="";
        void NetworkBaseline() {
            networkElapsed=0;
            if(remote==null) return;
            prevTicks=remote.Ticks;prevPackets=remote.Received;prevBytes=remote.BytesIn;
            prevSent=remote.Sent;prevOut=remote.BytesOut;
        }
        void Performance() {
            if(sampleWorld!=world) {
                sampleWorld=world; sample=frames=valid=0;fps="...";
                stream="Sampling network...";traffic=timing=age="";
                NetworkBaseline();
                System.Array.Clear(history,0,history.Length);
                elapsed=worst=0;
                device=SystemInfo.graphicsDeviceName;
                if(device.Length>37) device=device.Substring(0,36)+"...";
                build="v"+Application.version+"    "+Application.platform+"    Unity "+Application.unityVersion;
            }
            float dt=Time.unscaledDeltaTime;
            history[sample]=dt*1000;sample=(sample+1)%history.Length;
            if(valid<history.Length) valid++;
            elapsed+=dt;networkElapsed+=dt;frames++;worst=Mathf.Max(worst,dt);
            if(remote!=null && networkElapsed>=1) {
                float s=networkElapsed;
                stream=((remote.Ticks-prevTicks)/s).ToString("0.0")+" ticks/s    "+Mathf.RoundToInt((remote.Received-prevPackets)/s)+" in    "+
                    Mathf.RoundToInt((remote.Sent-prevSent)/s)+" out  (pkt/s)";
                traffic=((remote.BytesIn-prevBytes)/(1024*s)).ToString("0.0")+" KB/s down    "+((remote.BytesOut-prevOut)/(1024*s)).ToString("0.0")+" KB/s up";
                NetworkBaseline();
            }
            if(elapsed>=.4f || fps=="...") {
                float s=Mathf.Max(elapsed,.001f);
                fps=Mathf.RoundToInt(frames/s)+" FPS";
                System.Array.Copy(history,sortedFrames,valid);
                System.Array.Sort(sortedFrames,0,valid);
                frameInfo=(s*1000/frames).ToString("0.0")+" ms   P95 "+sortedFrames[(valid*95-1)/100].ToString("0.0")+"   Peak "+(worst*1000).ToString("0.0")+" ms";
                int people=0,mobs=0;
                foreach(Actor a in world.Actors.Values) { if(a.Kind.Player) people++; if(a.Kind.Enemy) mobs++; }
                zone=(localGame?"LOCAL":remote!=null?"ONLINE":"OFFLINE")+"    "+world.Map;
                counts=people+(people==1?" player    ":" players    ")+mobs+(mobs==1?" enemy    ":" enemies    ")+world.Bolts.Count+(world.Bolts.Count==1?" shot":" shots");
                memory=world.Tiles.Count+" tiles    "+c.QuadCount+" quads    "+(System.GC.GetTotalMemory(false)/1048576)+" MB managed";
                position="X "+world.Me.X.ToString("0.00")+"    Y "+world.Me.Y.ToString("0.00")+"    "+world.Actors.Count+" objects";
                view=Screen.width+" x "+Screen.height+"    "+Mathf.RoundToInt(options.Scale*100/30)+"%    "+Mathf.RoundToInt(Mathf.Repeat(-controls.Rotation*Mathf.Rad2Deg,360))+" deg    "+(options.Values[0]?"Enhanced":"Classic");
                if(remote!=null) {
                    timing="Tick "+remote.TickPeriod+" ms    Jitter "+Mathf.RoundToInt(remote.TickJitter)+"    Max gap "+remote.LongestGap+" ms";
                    age="Last tick "+(remote.Clock-remote.LastTickAt)+" ms    Packet "+(remote.Clock-remote.LastPacketAt)+" ms";
                }
                frames=0;elapsed=worst=0;
            }
            float origin=c.Origin;
            c.Origin=options.Values[1]?0:80;
            const int mint=0x69edbf,faint=0xb2c4d6,ink=0xf3f7fd,blue=0x91caff;
            int y=remote==null?151:238;
            c.PanelShadow(9,40,286,y+106);
            c.Bevel(9,40,286,y+106,0x354959,6);
            c.Bevel(10,41,284,y+104,0x0c1723,5,248);
            bool stalled=remote!=null&&remote.Clock-remote.LastTickAt>1500;
            c.RectAt(21,53,6,6,stalled?0xff784f:mint);
            c.Label(stalled?"WAITING FOR TICKS":zone,34,49,14,stalled?0xff9569:faint,true,false,165,false);
            c.Label(fps,243,46,18,mint,true,true,80,false);
            c.RectAt(21,72,262,48,0x050e17);
            for(int i=0;i<history.Length;i++) {
                float ms=history[(sample+i)%history.Length];
                float h=Mathf.Clamp(ms*.9f,0,46);
                if(h>0) c.RectAt(22+i*2.17f,119-h,1.9f,h,ms>33.8f?0xf47751:ms>18?0xf6c863:0x3dbb9c);
            }
            c.RectAt(21,104,262,1,0xddf5ff,82);c.RectAt(21,89,262,1,0xddf5ff,55);
            c.Label(frameInfo,21,124,14,ink,true,false,201,false);
            c.Label(Application.targetFrameRate>0?"Cap "+Application.targetFrameRate:"Auto",254,124,14,mint,true,true,57,false);
            if(remote!=null) {
                c.RectAt(21,146,262,1,0x354959);
                c.Label(stream,21,151,14,blue,false,false,262,false);
                c.Label(traffic,21,171,14,blue,false,false,262,false);
                c.Label(timing,21,191,14,ink,false,false,262,false);
                c.Label(age,21,211,14,stalled?0xff9569:ink,false,false,262,false);
            }
            c.RectAt(21,y-5,262,1,0x354959);
            c.Label(position,21,y,14,ink,false,false,262,false);
            c.Label(counts,21,y+19,14,ink,false,false,262,false);
            c.Label(memory,21,y+38,14,faint,false,false,262,false);
            c.Label(view,21,y+62,14,mint,true,false,262,false);
            c.Label(device,21,y+81,13,faint,false,false,262,false);
            c.Label(build,21,y+99,13,faint,false,false,262,false);
            c.Origin=origin;
        }
    }
}
