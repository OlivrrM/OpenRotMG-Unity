using System;
namespace Tide.Net {
    // Damped finite-difference wave equation, four samples per tile. The ring
    // buffer is addressed in map coordinates. Dry cells reflect the incoming
    // front and a dry divider completely separates neighbouring bodies.
    public sealed class WaveField {
        public const int N=128,Span=N/4;
        public const float Tick=1f/30;
        public readonly float[] Height=new float[N*N];
        readonly float[] velocity=new float[N*N];
        readonly byte[] kind=new byte[N*N];
        readonly int[] tags=new int[Span*Span];
        public static int At(int x,int y) { return (x&127)+((y&127)<<7); }
        public void Reset() {
            Array.Clear(kind,0,kind.Length); Array.Clear(velocity,0,velocity.Length);
            Array.Clear(Height,0,Height.Length);
        }
        public void Tile(int x,int y,int type) {
            int index=(x&31)+((y&31)<<5),tag=World.Cell(x,y),start=At(x*4,y*4);
            if(tags[index]==tag&&kind[start]==type) return;
            tags[index]=tag;
            for(int dy=0;dy<4;dy++) for(int dx=0;dx<4;dx++) {
                int i=start+dy*N+dx;
                kind[i]=(byte)type; Height[i]=velocity[i]=0;
            }
        }
        public void Push(float x,float y,float force) {
            int k=At((int)Math.Floor(x*4),(int)Math.Floor(y*4));
            if(kind[k]!=0) velocity[k]=Math.Max(-.6f,Math.Min(.6f,velocity[k]+force));
        }
        float Sample(int other,byte material,float h) {
            return kind[other]==material?Height[other]:h*.83f;
        }
        public void Advance() {
            for(int k=0;k<Height.Length;k++) {
                byte b=kind[k]; if(b==0) continue;
                int x=k&127,y=k>>7;
                float h=Height[k];
                float laplace=Sample(At(x-1,y),b,h)+Sample(At(x+1,y),b,h)
                    +Sample(At(x,y-1),b,h)+Sample(At(x,y+1),b,h)-4*h;
                // Courant number stays below 1/sqrt(2) for both materials.
                velocity[k]=(velocity[k]+laplace*(b==1?.14f:.115f)-.015f*h)*(b==1?.936f:.84f);
            }
            for(int i=0;i<Height.Length;i++) Height[i]+=velocity[i];
        }
    }
}
