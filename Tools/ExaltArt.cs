// Produce a reversible overlay for the existing world atlas. Only serialized frames
// and the few icons addressed directly by the renderer can contribute pixels.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

partial class ImportArt {
    static readonly SortedDictionary<string,Tile> frames=new SortedDictionary<string,Tile>(StringComparer.Ordinal);
    static void Referenced(Tile t) {
        frames[t.Source+"/"+t.W+"/"+t.H+"/"+t.Index]=t;
    }
    static void Icons(string key,int side,params int[] indices) {
        foreach(int index in indices) Referenced(new Tile { Source=key,W=side,H=side,Index=index });
    }
    sealed class Grid {
        public string Name;
        public int Width,Height;
        public int[] Pixels;
        public Grid(string name,int width,int height) {
            Name=name;Width=width;Height=height;Pixels=new int[width*height];
        }
        public int At(int x,int y) { return Pixels[y*Width+x]; }
        public static Grid Read(string path) {
            using(var b=new Bitmap(path)) {
                if(b.RawFormat.Guid!=ImageFormat.Png.Guid||b.Width>8192||b.Height>8192||b.Width*b.Height>8388608)
                    throw new InvalidDataException("Unexpected image format or size in "+path);
                var g=new Grid(Path.GetFileNameWithoutExtension(path),b.Width,b.Height);
                for(int y=0;y<b.Height;y++) for(int x=0;x<b.Width;x++) {
                    Color c=b.GetPixel(x,y);
                    if(c.A!=0) g.Pixels[y*b.Width+x]=c.ToArgb();
                }
                return g;
            }
        }
        public static Grid Classic(string key) {
            Sheet s=atlas[key];
            var g=new Grid(key,s.W,s.H);
            for(int j=0;j<g.Pixels.Length;j++) {
                int at=j*4,a=s.Data[at],v=a;
                if(a==0) continue;
                for(int k=1;k<4;k++) v=(v<<8)|Math.Min(255,(s.Data[at+k]*255+a/2)/a);
                g.Pixels[j]=v;
            }
            return g;
        }
        public void Preview(string dir) {
            using(var b=new Bitmap(Width,Height,PixelFormat.Format32bppArgb)) {
                for(int i=0;i<Pixels.Length;i++) b.SetPixel(i%Width,i/Width,Color.FromArgb(Pixels[i]));
                b.Save(Path.Combine(dir,Name+".png"),ImageFormat.Png);
            }
        }
    }

    // A character is a 7 by 3 block of 8px poses. Match the entire block,
    // never a single similar portrait. The two walk columns and long attack
    // are especially important for distinguishing NPCs and costumes from classes.
    static void FindPlayers(Dictionary<string,Grid> sources,Dictionary<int,Grid> found,
                            Dictionary<int,Point> offsets) {
        Grid hero=Grid.Classic("players");
        var best=new int[13];
        for(int i=0;i<best.Length;i++) best[i]=115;
        foreach(Grid g in sources.Values) {
            if(g.Name.IndexOf("mask",StringComparison.OrdinalIgnoreCase)>=0) continue;
            for(int sy=0;sy+24<=g.Height;sy+=8) for(int sx=0;sx+56<=g.Width;sx+=8) {
                for(int id=0;id<13;id++) {
                    int score=0;
                    for(int y=0;y<24&&score<best[id];y++) for(int x=0;x<56;x++) {
                        int a=hero.At(x,id*24+y),b=g.At(sx+x,sy+y);
                        if(a==b)continue;
                        if(a==0||b==0)score+=3;
                        else if(Math.Abs(((a>>16)&255)-((b>>16)&255))+Math.Abs(((a>>8)&255)-((b>>8)&255))+
                                Math.Abs((a&255)-(b&255))>75)score++;
                        if(score>=best[id])break;
                    }
                    if(score<best[id]) {
                        best[id]=score;found[id]=g;offsets[id]=new Point(sx,sy);
                    }
                }
            }
        }
        Console.WriteLine("Complete player animations matched: {0}/13",found.Count);
    }

    // Copy an occupied pose or a static tile. A missing pose preserves its
    // original pixels. A wide attack is always copied as a single rectangle.
    static int CopyFrame(Grid dst,int dx,int dy,Grid src,int sx,int sy,int w,int h) {
        if(dx+w>dst.Width||dy+h>dst.Height||sx+w>src.Width||sy+h>src.Height)return -1;
        bool visible=false;
        for(int y=0;y<h&&!visible;y++)for(int x=0;x<w;x++) if(src.At(sx+x,sy+y)!=0){visible=true;break;}
        if(!visible)return -1;
        int changes=0;
        for(int y=0;y<h;y++)for(int x=0;x<w;x++) {
            int j=(dy+y)*dst.Width+dx+x,p=src.At(sx+x,sy+y);
            if(dst.Pixels[j]!=p){dst.Pixels[j]=p;changes++;}
        }
        return changes;
    }

    static void WriteExalt(string folder,string path,string preview) {
        var sources=new Dictionary<string,Grid>(StringComparer.OrdinalIgnoreCase);
        string[] paths=Directory.Exists(folder)?Directory.GetFiles(folder,"*.png"):new string[0];
        Array.Sort(paths,StringComparer.OrdinalIgnoreCase);
        foreach(string file in paths) {
            Grid g=Grid.Read(file);
            sources.Add(g.Name,g);
        }
        var players=new Dictionary<int,Grid>();
        var offsets=new Dictionary<int,Point>();
        var aligned=new SortedDictionary<string,Grid>(StringComparer.Ordinal);
        var usedSources=new HashSet<string>();
        string chartPath=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(folder)),"Exalt-Classes.png");
        int charts=0;
        if(File.Exists(chartPath)) {
            Grid masks=Grid.Classic("playerMasks");
            string knightPath=Path.Combine(Path.GetDirectoryName(chartPath),"Exalt-Knight.png");
            Grid knight=File.Exists(knightPath)?Grid.Read(knightPath):null;
            Grid body=ClassPoses(chartPath,masks,knight);
            aligned["playerMasks"]=masks;
            for(int id=0;id<13;id++) {
                players[id]=body;
                offsets[id]=new Point(0,id*24);
            }
            charts=knight==null?1:2;
        } else FindPlayers(sources,players,offsets);
        Icons("lofiInterfaceBig",16,3,4,5,6,7,8,9);
        Icons("lofiInterface2",8,0,1,2,4,5,6,16,17,32,34,39,41,42,43,44,45,46,47,49,50,53,55);
        Icons("lofiObj3",8,224,225,423,504,505,506,507);
        for(int i=0;i<32;i++)Icons("lofiChar",8,464+i);
        var report=new List<string>{"destination,index,pose,width,height,source,x,y,result"};
        int equal=0,changed=0,missingPoses=0;
        foreach(Tile t in frames.Values) {
            Grid src,dst;
            int w=t.W,h=t.H;
            Sheet sheet=atlas[t.Source];
            int dx=t.Rows>0?0:t.Index%(sheet.W/w)*w,dy=t.Rows>0?t.Index*t.Rows*h:t.Index/(sheet.W/w)*h;
            int sx,sy;
            if(t.Source=="players") {
                if(!players.TryGetValue(t.Index,out src))continue;
                sx=offsets[t.Index].X;sy=offsets[t.Index].Y;
            } else if(t.Source=="lofiChar2"&&((w==8&&h==8&&t.Index>=108&&t.Index<=111)||
                    (w==16&&h==16&&(t.Index>=19&&t.Index<=23||t.Index==39||t.Index==61)))&&
                    sources.TryGetValue("lofiGravestone",out src)) {
                // Modern grave tiers live in a separate sheet. The first four
                // are packed in one 16px square, then seven full-size graves.
                sx=w==8?(t.Index-108)%2*8:(t.Index==61?7:t.Index==39?6:t.Index-18)*16;
                sy=w==8?(t.Index-108)/2*8:0;
            } else {
                if(!sources.TryGetValue(t.Source,out src)||src.Width<w)continue;
                sx=t.Rows>0?0:t.Index%(src.Width/w)*w;
                sy=t.Rows>0?t.Index*t.Rows*h:t.Index/(src.Width/w)*h;
            }
            if(!aligned.TryGetValue(t.Source,out dst))aligned[t.Source]=dst=Grid.Classic(t.Source);
            for(int row=0;row<Math.Max(1,t.Rows);row++) {
                int mask=t.Rows==0?1:(t.Poses>>(row*7))&127;
                for(int step=0;step<=5;step++) {
                    if((mask&(1<<step))==0)continue;
                    int width=step==5&&(mask&64)!=0?2*w:w;
                    int x=sx+step*w,y=sy+row*h;
                    string sourceName=charts==2&&t.Source=="players"&&t.Index==5?"Exalt-Knight":src.Name;
                    int delta=CopyFrame(dst,dx+step*w,dy+row*h,src,x,y,width,h);
                    if(delta<0)missingPoses++;
                    else if(delta==0)equal++;
                    else {changed++;usedSources.Add(sourceName);}
                    report.Add(string.Join(",",t.Source,t.Index,row*7+step,width,h,sourceName,x,y,
                        delta<0?"fallback":delta==0?"identical":"changed"));
                }
            }
        }
        Directory.CreateDirectory(preview);
        File.WriteAllLines(Path.Combine(preview,"frames.csv"),report.ToArray());
        // XOR is symmetric. The runtime can restore every original byte without
        // retaining a second atlas. Only changed runs are included in Resources.
        int[] diff=new int[2048*1024],basePixels=new int[2048*1024];
        int pixels=0,sheets=0;
        foreach(Grid g in aligned.Values) {
            Sheet s=atlas[g.Name]; Grid original=Grid.Classic(g.Name);
            int count=0;
            for(int i=0;i<g.Pixels.Length;i++) {
                int v=g.Pixels[i]^original.Pixels[i];
                if(v==0)continue;
                int at=(s.Y+g.Height-1-i/g.Width)*2048+s.X+i%g.Width;
                if(diff[at]!=0)throw new InvalidDataException("Overlapping atlas regions");
                diff[at]=v;basePixels[at]=original.Pixels[i];count++;
            }
            if(count==0)continue;
            g.Preview(preview);pixels+=count;sheets++;
            Console.WriteLine("  {0}: {1} changed pixels",g.Name,count);
        }
        using(var output=new BinaryWriter(File.Create(path))) {
            uint classicHash=2166136261,exaltHash=2166136261;
            unchecked {
                for(int i=0;i<diff.Length;i++) if(diff[i]!=0) {
                    classicHash=(classicHash^(uint)basePixels[i])*16777619;
                    exaltHash=(exaltHash^(uint)(basePixels[i]^diff[i]))*16777619;
                }
            }
            output.Write(0x31545845);output.Write(pixels);
            output.Write(classicHash);output.Write(exaltHash);
            for(int i=0;i<diff.Length;) {
                if(diff[i]==0){i++;continue;}
                int start=i;
                while(i<diff.Length&&diff[i]!=0&&i-start<65535)i++;
                output.Write(start);output.Write((ushort)(i-start));
                for(int j=start;j<i;j++)output.Write(diff[j]);
            }
        }
        Console.WriteLine("Exalt: {0}/{1} PNGs contributed, {2} aligned sheets, {3} changed frames, {4} identical, {5} empty poses retained, {6} changed pixels.",
            usedSources.Count,paths.Length+charts,sheets,changed,equal,missingPoses,pixels);
    }
}
