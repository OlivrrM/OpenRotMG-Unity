// Build-time pixel rigs for the supplied five-column class reference.
// Output uses the same facing, cadence, pivots and wide poses as Frame.Animate.
using System;
using System.Collections.Generic;
using System.IO;

partial class ImportArt {
    sealed class ClassRig {
        const int Rogue=0,Archer=1,Wizard=2,Priest=3,Warrior=4,Knight=5,Paladin=6,
                  Assassin=7,Necromancer=8,Huntress=9,Mystic=10,Trickster=11,Sorcerer=12;
        const int Empty=-1;
        readonly int id;
        readonly int[] colors=new int[64],dye=new int[64];
        readonly int[] pose=new int[128];
        bool Bow { get { return id==Archer||id==Huntress; } }
        bool Robe { get { return id==Wizard||id==Priest||id==Necromancer||id==Mystic||id==Sorcerer; } }
        bool LongStaff { get { return id==Wizard||id==Necromancer||id==Mystic; } }
        bool Hair { get { return id==Huntress||id==Mystic||id==Trickster; } }
        bool Scarf { get { return id==Rogue||id==Assassin; } }

        // All parts are indices into this class's own 8x8 standing pose.
        // In particular, the same part always carries its own cloth channel.
        static int At(int x,int y) {return x+y*8;}
        static int Lift(int argb,int amount) {
            if((argb&0xffffff)==0)return argb;
            int result=255;
            for(int s=16;s>=0;s-=8)result=(result<<8)|Math.Min(255,((argb>>s)&255)+amount);
            return result;
        }
        public ClassRig(Grid chart,int id,Grid knight) {
            this.id=id;
            bool corrected=id==Knight&&knight!=null;
            int[] shade={0,0,0,0,2,9,15,21};
            for(int y=0;y<8;y++)for(int x=0;x<8;x++) {
                // The separate Knight has a three-pixel border, 23px cells
                // and flat colors. Sample the centers to exclude its outline.
                if(corrected) {
                    colors[At(x,y)]=knight.At(14+x*23,14+y*23);
                    continue;
                }
                // Each cell has seven pixels of gutter and five pixels per texel.
                // Skip the non-opaque drop shadow. The shader adds its own gradient.
                int p=chart.At((id%5)*54+9+x*5,(id/5)*54+9+y*5);
                if((uint)p>>24!=255)continue;
                colors[At(x,y)]=Lift(p,shade[y]);
            }
            if(colors[At(3,0)]==0||colors[At(3,2)]==0||colors[At(7,4)]==0||
               colors[At(1,6)]==0||colors[At(7,7)]!=0&&!LongStaff)
                throw new InvalidDataException("Unexpected Exalt class cell "+id);
            for(int y=0;y<8;y++)for(int x=0;x<8;x++) {
                if(colors[At(x,y)]==0||x==7||Bow&&x==6&&(y==0||y==7))continue;
                int channel=0;
                if(y<4) {
                    if(Scarf&&y==3)channel=2;
                    else if(id==Rogue||id==Priest)channel=0;
                    else if(id==Knight)channel=y==0||x==1&&!corrected?1:0;
                    else if(id==Paladin&&(x==0||x==6))channel=0;
                    else if(y<2||Hair&&(x==1||x==2||id==Mystic&&y==3&&x==0)||
                            y==2&&x==1&&id!=Archer||y==3&&x==1&&(id==Sorcerer||id==Necromancer))
                        channel=id==Assassin?1:2;
                } else if(id==Knight&&x<3&&y<7)channel=2;
                else if(y==4)channel=Scarf&&x>=3&&x<=5?2:Hair&&x==3?0:1;
                else if(y==5)channel=Scarf&&x==4||id==Priest&&x>0?2:Hair&&x>=2&&x<=4?1:0;
                else if(y==6||Robe&&(id==Priest||id==Mystic||id==Necromancer||x!=1&&x!=5))channel=1;
                if(channel==0)continue;
                int shadeValue=(y==0&&x>=2&&x<=3||y==1&&x>=2&&x<=4||
                    y==4&&x>=3&&x<=4||y==6&&x>=3&&x<=4&&(id==Priest||id==Mystic||id==Necromancer))?255:217;
                dye[At(x,y)]=unchecked((int)0xff000000)|(shadeValue<<(channel==1?16:8));
            }
        }
        void Put(int x,int y,int part) {pose[y*16+x]=part;}
        void Copy(int x,int y,int u,int v) {Put(x,y,At(u,v));}
        int Hand { get { return At(7,4); } }
        int FreeHand { get { return id==Knight?Hand:At(0,5); } }

        // Face and back silhouettes. h/H are light and shadow on the headdress,
        // f/s are face tones, e is an eye or visor, t/T are scarf or hair.
        static readonly string[] Front={
            "..hhh.. .HfffH. .fefef. .TtttT.",
            "..hhh.. .HhhhH. .fefef. .sfffs.",
            "..hhh.. .HhhhH. .fefef. .sfffs.",
            "..hhh.. .HHhhH. .fefef. .sfffs.",
            "..hhh.. .HhhhH. .fefef. .sfffs.",
            ".HhhhH. .sfffs. .seees. .ssess.",
            "w.hhh.w wHhhhHw .fefef. .sfffs.",
            "..hhh.. .HhhhH. .fefef. .TtttT.",
            "..HhH.. .HhhhH. .seses. .sfffs.",
            "hHhhH.. HThhhH. .HefeH. .HfffH.",
            "..hhh.. .HhhhH. .HefeH. HHfffHH",
            "..hhh.. .HhhhH. .HefeH. .HfffH.",
            "..hhh.. .HhhhH. .fefef. .ftttf."
        };
        static readonly string[] Back={
            "..hhh.. .HhhhH. .HHhHH. .TtttT.",
            "..hhh.. .HhhhH. .HHhHH. .HhhhH.",
            "..hhh.. .HhhhH. .HHhHH. .sfffs.",
            "..hhh.. .HhhhH. .HHHHH. .sfffs.",
            "..hhh.. .HhhhH. .HHHHH. .sfffs.",
            ".HhhhH. .HhhhH. .HHhHH. .HHHHH.",
            "w.hhh.w wHhhhHw .HHHHH. .sfffs.",
            "..hhh.. .HhhhH. .HHhHH. .TtttT.",
            "..hhh.. .HhhhH. .HHhHH. .HsssH.",
            "..HhhHh .HhhhTH .HhhhH. .HHhHH.",
            "..hhh.. .HhhhH. .HhhhH. HHhhhHH",
            "..hhh.. .HhhhH. .HhhhH. .HHhHH.",
            "..hhh.. .HhhhH. .HHhHH. .HHHHH."
        };
        int HeadPart(char part) {
            switch(part) {
                case 'h':return At(3,0);
                case 'H':return id==Knight?At(1,0):id==Huntress?At(0,1):At(1,1);
                case 'w':return At(0,0);
                case 'f':return id==Knight?At(3,1):Scarf||id==Sorcerer?At(2,2):At(3,3);
                case 's':return id==Knight?At(5,1):id==Necromancer?At(2,2):id==Archer?At(4,2):At(1,3);
                case 'e':return At(3,2);
                case 't':return At(3,3);
                case 'T':return id==Huntress?At(1,1):At(1,3);
                default:return Empty;
            }
        }
        void Head(int dir) {
            if(dir==0) {
                for(int y=0;y<4;y++)for(int x=0;x<7;x++)
                    if(!(Bow&&x==6&&y==0))Copy(x,y,x,y);
                return;
            }
            string design=(dir==1?Front:Back)[id];
            if(design.Length!=31)throw new InvalidDataException("Class silhouette "+id);
            for(int y=0;y<4;y++)for(int x=0;x<7;x++)Put(x+(dir==2?1:0),y,HeadPart(design[y*8+x]));
        }
        void Body(int dir,int step) {
            int offset=dir==2?1:0;
            bool walk=step==1||step==2;
            for(int x=0;x<7;x++) {
                int shoulder=x;
                if(dir==1&&x==2&&!Hair&&id!=Knight)shoulder=3;
                if(dir==1&&x==5&&Scarf)shoulder=6;
                if(dir==2)shoulder=id==Knight?Math.Max(3,x):Scarf?0:Hair?x>=2&&x<=4?2:0:x;
                Copy(offset+x,4,shoulder,4);
                int belt=x;
                if(dir==1&&x==3&&!Hair&&id!=Knight)belt=4;
                if(dir==1&&x==4&&!Hair&&id!=Knight)belt=3;
                if(dir==2)belt=id==Knight?5:Hair?x==1||x==5?6:3:Scarf?1:x==4?3:x;
                if(x>=1&&x<=5)Copy(offset+x,5,belt,5);
                if(x>=1&&x<=5)Copy(offset+x,6,dir==2&&id==Knight?3:x,6);
            }
            if(id==Knight&&dir!=2) {
                for(int y=4;y<=6;y++)for(int x=0;x<3;x++)Copy(x,y,x,y);
            } else Put(dir==2?7:0,5,FreeHand);
            if(id==Knight&&dir==2)for(int y=4;y<=6;y++)Copy(7,y,0,y);
            if(Robe) {
                for(int x=0;x<7;x++) {
                    if(walk&&(x==(step==1?6:0)))continue;
                    int source=x;
                    if(id==Sorcerer&&x==6)source=0;
                    if(x==6&&dir==0&&id!=Priest&&id!=Necromancer&&id!=Mystic)continue;
                    if(walk&&(id==Wizard||id==Sorcerer))
                        source=(x==(dir==0?2:step==1?2:4)||dir==0&&x==4)?1:3;
                    Put(x+offset,7,At(source,7));
                }
            } else if(walk) {
                if(dir==0)for(int x=2;x<=4;x++)Copy(x,7,1,7);
                else Copy(offset+(step==1?2:4),7,1,7);
            } else {
                Copy(offset+(dir==0&&step==5&&!Bow?0:1),7,1,7);
                Copy(offset+(dir==0&&step==4&&!Bow?6:5),7,5,7);
            }
        }
        void Carry(int dir,int step) {
            bool back=dir==2,walk=step==1||step==2;
            int edge=back?0:7,inward=back?1:-1;
            int handY=step==2?5:4;
            bool tuck=step==1&&(!Bow||dir==0);
            int handX=edge+(tuck?inward:0);
            if(walk) {
                if(!back&&id!=Knight) {
                    Put(0,4,Empty);Put(0,5,Empty);
                    if(dir==0||step==2)Put(1,5,FreeHand);
                    else Put(0,5,FreeHand);
                }
                if(back&&id!=Knight)Put(7,4,Empty);
                if(step==2)Copy(edge+inward,5,back?0:6,4);
            }
            for(int y=0;y<8;y++) {
                int src=y-(handY-4);
                if(src<0)continue;
                bool end=Bow&&(src==0||src==7);
                int part=At(end?6:7,src);
                if(colors[part]==0)continue;
                Put(handX+(end?inward:0),y,part);
            }
        }
        void ShootBow(int dir,int step) {
            if(dir==0) {
                Carry(0,0);
                if(step==4) {
                    for(int x=3;x<=6;x++)Copy(x,4,7,3);
                    Put(2,4,FreeHand);
                } else Put(1,4,FreeHand);
                Put(0,5,Empty);
            } else if(dir==1) {
                for(int y=0;y<8;y++)Copy(y==0||y==7?4:5,y,7,2);
                Put(5,4,Hand);
                Put(step==4?2:0,4,FreeHand);Put(0,5,Empty);
                if(step==4)Copy(3,4,7,3);
            } else {
                Copy(2,0,7,2);
                Put(step==4?6:7,4,FreeHand);
                Put(7,5,Empty);
                if(step==5)Put(1,3,Hand);
            }
        }
        void Strike(int dir,int step) {
            bool back=dir==2;
            int x=back?0:7,reach=id==Warrior||id==Knight||id==Paladin||id==Necromancer?4:3;
            int tip=colors[At(7,0)]!=0?0:1;
            if(step==4) {
                // Pull the weapon up into the wind-up, keeping its bright tip visible.
                for(int y=0;y<3;y++)Copy(x,y,7,y==0?tip:2);
                Put(x,3,Hand);
                Copy(back?1:6,3,6,4);
                if(LongStaff||id==Sorcerer||id==Priest)Copy(x,4,7,5);
                if(LongStaff){Copy(x,5,7,5);Copy(x,6,7,6);}
                return;
            }
            if(dir==0) {
                Put(7,4,Hand);
                for(int i=0;i<reach;i++)Copy(8+i,4,7,i==reach-1?tip:2);
                if(id!=Knight) {Put(0,5,Empty);Put(0,LongStaff?4:3,FreeHand);}
            } else if(back) {
                // The arm and staff go behind the shoulder instead of through the face.
                Put(1,4,Hand);
                for(int y=0;y<4;y++)Copy(1,y,7,y==0?tip:2);
                if(id!=Knight){Put(7,5,Empty);Put(7,4,FreeHand);}
            } else {
                Put(6,5,Hand);
                for(int y=6;y<=7;y++)Copy(6,y,7,y==7?tip:2);
                if(LongStaff)for(int y=2;y<=4;y++)Copy(6,y,7,3);
                if(id!=Knight){Put(0,5,Empty);Put(0,4,FreeHand);}
            }
        }
        public void Draw(Grid body,Grid masks,int dir,int step,int width) {
            for(int i=0;i<pose.Length;i++)pose[i]=Empty;
            Head(dir);Body(dir,step);
            if(step<4)Carry(dir,step);
            else if(Bow)ShootBow(dir,step);
            else Strike(dir,step);
            int visible=0;
            for(int y=0;y<8;y++)for(int x=0;x<width;x++) {
                int p=pose[16*y+x],j=(24*id+8*dir+y)*56+8*step+x;
                body.Pixels[j]=p==Empty?0:colors[p];
                masks.Pixels[j]=p==Empty?0:dye[p];
                if(body.Pixels[j]!=0)visible++;
                if(dir==0&&step==0&&body.Pixels[j]!=colors[At(x,y)])
                    throw new InvalidDataException("Standing pose mismatch "+id+" at "+x+","+y);
            }
            if(visible<24)throw new InvalidDataException("Missing animation for class "+id);
        }
    }
    static Grid ClassPoses(string chartPath,Grid masks,Grid knight) {
        var chart=Grid.Read(chartPath);
        if(knight!=null&&(knight.Width!=190||knight.Height!=190))
            throw new InvalidDataException("Expected the supplied 190 x 190 Knight reference");
        if(chart.Width!=270||chart.Height!=216)throw new InvalidDataException("Expected the supplied 270 x 216 Exalt class chart");
        Grid body=Grid.Classic("players");
        body.Name=chart.Name;
        var classes=new HashSet<int>();
        int count=0;
        foreach(Tile t in frames.Values) {
            if(t.Source!="players"||t.Index<0||t.Index>=13)continue;
            if(t.Rows!=3||t.W!=8||t.H!=8||!classes.Add(t.Index))
                throw new InvalidDataException("Unexpected player grid");
            var rig=new ClassRig(chart,t.Index,knight);
            for(int row=0;row<3;row++) {
                int mask=(t.Poses>>(row*7))&127;
                for(int step=0;step<=5;step++)if((mask&(1<<step))!=0) {
                    rig.Draw(body,masks,row,step,step==5&&(mask&64)!=0?16:8);
                    count++;
                }
            }
        }
        if(classes.Count!=13||count!=182)throw new InvalidDataException("Unexpected roster size");
        Console.WriteLine("Exalt class chart: {0} classes, {1} directional poses",classes.Count,count);
        return body;
    }
}
