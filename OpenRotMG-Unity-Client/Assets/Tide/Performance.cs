using UnityEngine;
using Tide.Net;

namespace Tide {
    public sealed partial class Harbour {
        readonly float[] history=new float[100];
        int sample,frames,prevTicks,prevPackets,prevBytes;
        float elapsed,worst,lastTickAt;
        World sampleWorld;
        string fps="...",frameInfo="",stream="",position="",counts="",memory="",view="",zone="";
        void Performance() {
            if(sampleWorld!=world) {
                sampleWorld=world; sample=frames=0;fps="...";
                if(remote!=null) { prevTicks=remote.Ticks;prevPackets=remote.Received;prevBytes=remote.BytesIn; }
                System.Array.Clear(history,0,history.Length);
                elapsed=worst=0;lastTickAt=Time.realtimeSinceStartup;
            }
            float dt=Time.unscaledDeltaTime;
            history[sample]=dt*1000;sample=(sample+1)%history.Length;
            elapsed+=dt;frames++;worst=Mathf.Max(worst,dt);
            if(elapsed>=.4f || frames==1&&fps=="...") {
                float s=Mathf.Max(elapsed,.001f);
                fps=Mathf.RoundToInt(frames/s)+" FPS";
                frameInfo=(s*1000/frames).ToString("0.0")+" ms   /   peak "+(worst*1000).ToString("0.0")+" ms";
                int people=0,mobs=0;
                foreach(Actor a in world.Actors.Values) { if(a.Kind.Player) people++; if(a.Kind.Enemy) mobs++; }
                zone=(localGame?"LOCAL":remote!=null?"ONLINE":"PRACTICE")+"    "+world.Map;
                counts=people+(people==1?" player    ":" players    ")+mobs+(mobs==1?" enemy    ":" enemies    ")+world.Bolts.Count+(world.Bolts.Count==1?" shot":" shots");
                memory=world.Tiles.Count+" tiles    "+c.QuadCount+" quads    "+(System.GC.GetTotalMemory(false)/1048576)+" MB managed";
                position="X "+world.Me.X.ToString("0.00")+"    Y "+world.Me.Y.ToString("0.00")+"    "+world.Actors.Count+(world.Actors.Count==1?" object":" objects");
                view=Mathf.RoundToInt(options.Scale*100/30)+"%    "+Mathf.RoundToInt(Mathf.Repeat(-controls.Rotation*Mathf.Rad2Deg,360))+" deg    "+Screen.width+" x "+Screen.height;
                if(remote!=null) {
                    if(remote.Ticks!=prevTicks) lastTickAt=Time.realtimeSinceStartup;
                    stream=((remote.Ticks-prevTicks)/s).ToString("0.0")+" ticks/s    "+Mathf.RoundToInt((remote.Received-prevPackets)/s)+" pkt/s    "+
                        ((remote.BytesIn-prevBytes)/(1024*s)).ToString("0.0")+" KB/s";
                    prevTicks=remote.Ticks;prevPackets=remote.Received;prevBytes=remote.BytesIn;
                } else stream="Local simulation";
                frames=0;elapsed=worst=0;
            }
            float origin=c.Origin;
            c.Origin=options.Values[1]?0:80;
            const int mint=0x69edbf,faint=0x9eb1c8,ink=0xf3f7fd;
            c.PanelShadow(9,40,260,230);
            c.Bevel(9,40,260,230,0x354959,6);
            c.Bevel(10,41,258,228,0x0c1723,5,248);
            bool stalled=remote!=null&&Time.realtimeSinceStartup-lastTickAt>1.5f;
            c.RectAt(21,53,6,6,stalled?0xff784f:mint);
            c.Label(stalled?"WAITING FOR TICKS":zone,34,49,14,faint,true,false,148,false);
            c.Label(fps,222,46,18,mint,true,true,72,false);
            c.RectAt(21,72,236,48,0x050e17);
            for(int i=0;i<100;i++) {
                float ms=history[(sample+i)%100];
                float h=Mathf.Clamp(ms*.9f,0,46);
                if(h>0) c.RectAt(22+i*2.34f,119-h,1.95f,h,ms>33.8f?0xf47751:ms>18?0xf6c863:0x3dbb9c);
            }
            c.RectAt(21,104,236,1,0xddf5ff,82);c.RectAt(21,89,236,1,0xddf5ff,55);
            c.Label(frameInfo,21,124,14,ink,true,false,236,false);
            c.Label(stream,21,143,14,0x91caff,false,false,236,false);
            c.RectAt(21,165,236,1,0x354959);
            c.Label(position,21,173,14,ink,false,false,236,false);
            c.Label(counts,21,192,14,ink,false,false,236,false);
            c.Label(memory,21,211,14,faint,false,false,236,false);
            c.Label(view,21,235,14,mint,true,false,236,false);
            c.Origin=origin;
        }
    }
}
