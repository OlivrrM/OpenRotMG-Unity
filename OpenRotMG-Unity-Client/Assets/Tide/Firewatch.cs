using UnityEngine;
using Tide.Net;
using System.Collections.Generic;

namespace Tide {
    // Optional, map-local exploration on the offline server and in Practice.
    // No extra object IDs, packets or profile changes reach the public server.
    public sealed partial class Painter {
        public bool OfflineWorld;
#if UNITY_STANDALONE_WIN
        public int LitHearths { get { return litCount; } }
        public Vector2 NextHearth { get { return placed>litCount?beacons[litCount]:Vector2.zero; } }
#endif
        World watchWorld;
        string watchMap;
        readonly Vector2[] beacons=new Vector2[3];
        int litCount,placed;
        float seekAt;
        readonly Queue<int> search=new Queue<int>();
        readonly HashSet<int> path=new HashSet<int>();
        static readonly int[] compassX={1,0,-1,0},compassY={0,1,0,-1};
        bool FindHearth(World w) {
            // Only choose reachable ground that has already arrived from the server.
            search.Clear();path.Clear();
            foreach(Actor a in visible) if(a.Kind.Solid||a.Kind.Portal||a.Kind.Bag)
                path.Add(World.Cell((int)a.X,(int)a.Y));
            int origin=World.Cell((int)player.X,(int)player.Y);
            search.Enqueue(origin);path.Add(origin);
            float best=1000;
            while(search.Count>0&&path.Count<260) {
                int cell=search.Dequeue(),x=cell&65535,y=cell>>16;
                for(int i=0;i<4;i++) {
                    int tx=x+compassX[i],ty=y+compassY[i],k=World.Cell(tx,ty);
                    int ground=w.Ground(tx,ty);
                    if(ground<0||ground>=253||types.Speed[ground]<=0||types.Hazard[ground]||!path.Add(k)) continue;
                    float d=player.Distance2(tx+.5f,ty+.5f);
                    if(d>70) continue;
                    search.Enqueue(k);
                    if(d<16||IsWater(ground)||IsLava(ground)) continue;
                    Vector2 spot=new Vector2(tx+.5f,ty+.5f);
                    bool fresh=true;
                    for(int n=0;n<placed;n++) if((beacons[n]-spot).sqrMagnitude<20) fresh=false;
                    if(!fresh) continue;
                    float score=Mathf.Abs(d-33)+(tx-player.X)*compassX[placed]+(ty-player.Y)*compassY[placed];
                    if(score<best) { best=score;beacons[placed]=spot; }
                }
            }
            return best<1000;
        }
        void Firewatch(World w) {
            bool allowed=OfflineWorld&&w.Map!="Nexus"&&w.Map!="Vault"&&w.Map!="Tutorial";
            if(!allowed) { watchWorld=null;return; }
            if(watchWorld!=w||watchMap!=w.Map) {
                watchWorld=w;watchMap=w.Map;litCount=placed=0;seekAt=0;
            }
            if(litCount<3&&placed==litCount&&Time.time>=seekAt) {
                seekAt=Time.time+.7f;
                if(FindHearth(w)) {
                    if(placed++==0) w.Say("Firewatch  /  Walk up to three unlit braziers to kindle them.");
                }
            }
            if(placed>litCount&&player.Distance2(beacons[litCount].x,beacons[litCount].y)<1.56f) {
                litCount++;
                w.Label(player,litCount==3?"Firewatch complete!":"Firewatch "+litCount+" / 3",0xffcc68);
                if(litCount==3) w.Say("All three fires are burning. A wisp will follow you in this area.");
            }
            for(int i=0;i<placed;i++) {
                Vector2 spot=beacons[i],p=Project(spot.x,spot.y);
                bool lit=i<litCount;
                float r=size*.82f;
                // These cells in the supplied lofiObj3 sheet are absent from the object table.
                c.Soft(p.x,p.y-r*.42f,r*1.6f,r*1.6f,lit?103:48,0xff971c);
                c.Outline(c.Catalog.ObjectIcon(lit?504+((int)(Time.time*7)&3):423),p.x-r*.5f,p.y-r,r,r);
                if(!lit) {
                    float y=p.y-r-5+Mathf.Sin(Time.time*3)*1.5f;
                    c.Pointer(new Vector2(p.x,y),new Vector2(p.x,y-6),4,0xffcc68);
                }
            }
            if(litCount==3) {
                Vector2 q=new Vector2(FocusX+size*.67f*Mathf.Cos(Time.time*2),focusY-size*(.93f+.13f*Mathf.Sin(Time.time*3)));
                c.Soft(q.x,q.y,19,19,138,0xffb32c);c.BoxAt(q.x-1.5f,q.y-1.5f,3,3,0xffef98);
            }
        }
    }
}
