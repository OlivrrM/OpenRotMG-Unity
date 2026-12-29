using System;
using System.Collections.Generic;

namespace Tide.Net {
    // Cosmetic only. Positions, cooldowns and damage still come from the session.
    public struct SpellPixel {
        public Actor Anchor;
        public int Color;
        public float X,Y,Z,VX,VY,VZ,Age,Life,Size,Arc;
        public bool Shrink;
    }

    public abstract partial class World {
        public readonly List<SpellPixel> SpellPixels=new List<SpellPixel>();
        protected void AdvanceEffects(float dt) {
            int keep=0;
            for(int i=0;i<SpellPixels.Count;i++) {
                SpellPixel p=SpellPixels[i];
                p.Age+=dt;
                if(p.Age<p.Life) SpellPixels[keep++]=p;
            }
            SpellPixels.RemoveRange(keep,SpellPixels.Count-keep);
        }
    }

    public sealed partial class Session {
        readonly Random visualRandom=new Random();
        float UnitRandom() { return (float)visualRandom.NextDouble(); }
        float Spread(float range) { return (2*UnitRandom()-1)*range; }
        void Pixel(float x,float y,float z,float vx,float vy,float vz,float size,int color,float life,
            Actor anchor=null,float arc=0,bool shrink=false,float delay=0) {
            if(SpellPixels.Count>=768) return;
            SpellPixels.Add(new SpellPixel { X=x,Y=y,Z=z,VX=vx,VY=vy,VZ=vz,Color=color,
                Size=size,Life=life,Age=-delay,Anchor=anchor,Arc=arc,Shrink=shrink });
        }
        // Sample the path in game time, independent of rendering frame rate.
        void Trail(float x,float y,float tx,float ty,float life,int color,int size,float arc) {
            float dx=(tx-x)/life,dy=(ty-y)/life;
            if(size>0) Pixel(x,y,0,dx,dy,0,size,color,life,null,arc);
            int steps=(int)(life*30);
            for(int i=1;i<steps;i++) {
                float t=i/30f,z=(float)Math.Sin(t*Math.PI/life)*arc;
                Pixel(x+t*dx,y+t*dy,z,Spread(1),Spread(1),0,100*(1+z),color,arc>0?.4f:.6f,null,0,true,t);
            }
        }
        // Flash pK emits one set of 7c particles. Each travels from the centre to the rim in 200 ms.
        void AreaImpact(float x,float y,float radius) {
            if(!(radius>0&&radius<=64)) return;
            int count=(int)(4+radius*2);
            for(int i=0;i<count;i++) {
                double angle=2*Math.PI*i/count;
                Pixel(x,y,0,(float)Math.Cos(angle)*radius*5,(float)Math.Sin(angle)*radius*5,0,200,0xff0000,.2f);
            }
        }
        void ShowEffect(Reader reader) {
            int kind=reader.Byte(),target=reader.Int();
            float x=reader.Real(),y=reader.Real(),u=reader.Real(),v=reader.Real();
            int color=reader.Int()&0xffffff;
            reader.Done();
            Actor a;
            Actors.TryGetValue(target,out a);
            if(kind==15) {
                if(a!=null&&x>0&&x<=3600&&y>=1&&y<=10000) {
                    // The server knows the real start time, even for late arrivals.
                    if(a.Kind.Portal) a.PortalExpiry=0;
                    a.PulseColor=color;a.PulsePeriod=x;a.PulseRemaining=x*(int)y;
                }
                return;
            }
            // Ground warnings use AreaImpact and are independent of cosmetic ability effects.
            if(!ShowEffects) return;
            if(a==null&&kind!=2&&kind!=4) return;
            float ox=a==null?u:a.X,oy=a==null?v:a.Y;
            const float tau=(float)(Math.PI*2);
            switch(kind) {
                case 1: // Potion, following the player
                    for(int i=0;i<10;i++) {
                        float angle=tau*i/10,r=.3f+.4f*UnitRandom();
                        Pixel(r*(float)Math.Cos(angle),r*(float)Math.Sin(angle),UnitRandom()*.3f,0,0,
                            .8f+UnitRandom()*.8f,20*visualRandom.Next(3,8),color,1,a);
                    }
                    break;
                case 2: // Teleport, at the received position
                    for(int i=0;i<20;i++) {
                        float angle=tau*UnitRandom(),r=.7f*UnitRandom();
                        Pixel(x+r*(float)Math.Cos(angle),y+r*(float)Math.Sin(angle),0,0,0,.8f,50,0x0000ff,
                            visualRandom.Next(500,1500)*.001f);
                    }
                    break;
                case 4: // Poison and traps
                    Trail(ox,oy,x,y,1.5f,color,200,2);
                    break;
                case 5: case 10: // Area nova and outer ring
                    int count=kind==5?Math.Min(64,(int)(4+2*x)):12;
                    for(int i=0;i<count;i++) {
                        float angle=tau*i/count,rx=x*(float)Math.Cos(angle),ry=x*(float)Math.Sin(angle);
                        float offset=kind==5?0:.9f;
                        Trail(ox+offset*rx,oy+offset*ry,ox+rx,oy+ry,.2f,color,kind==5?200:0,0);
                    }
                    break;
                case 6:
                    for(int i=0;i<10;i++) Pixel(ox,oy,.75f,Spread(4),Spread(4),0,100,color,.4f,null,0,true);
                    break;
                case 7: case 11: // Line and lightning segment
                    float distance=(float)Math.Sqrt((ox-x)*(ox-x)+(oy-y)*(oy-y));
                    int n=kind==7?30:Math.Min(120,(int)(3*distance));
                    for(int i=0;i<n;i++) {
                        float t=(float)i/n,jitter=kind==7?0:distance*.005f*Math.Min(i,n-i);
                        Pixel(x+(ox-x)*t+Spread(jitter),y+(oy-y)*t+Spread(jitter),.5f,
                            kind==7?Spread(1):0,kind==7?Spread(1):0,0,
                            kind==7?100:Math.Max(20,Math.Min(500,u)),color,kind==7?.7f:1-.9f*t,null,0,true);
                    }
                    break;
                case 8:
                    float radius=(float)Math.Sqrt((x-u)*(x-u)+(y-v)*(y-v));
                    for(int i=0;i<24;i++) {
                        float angle=tau*i/24;
                        Trail(x,y,x+radius*(float)Math.Cos(angle),y+radius*(float)Math.Sin(angle),.1f+.2f*UnitRandom(),color,100,0);
                    }
                    break;
            }
        }
    }
}
