#if !UNITY_XBOX360
using System;
using System.Text;
using System.IO;
using System.Collections.Generic;

namespace Tide.Net {
    // No executable content, paths or external asset references. All IDs are data.
    public sealed partial class Adventure {
        public string Name="Ember Coast";
        public int Hero=0x30e, Level=5, Cloth=-1, Trim=-1, Start=0;
        public int[] Gear={-1,-1,-1,-1,0xa22,0xa23,-1,-1,-1,-1,-1,-1};
        public readonly List<Zone> Rooms=new List<Zone>();
        public readonly List<Artwork> Art=new List<Artwork>();
        public const int MaxBytes=8388608,MaxArt=34,MaxRooms=16;
        public const int Object=1,Enemy=2,Bag=3,Portal=4,Rule=5;
        public static readonly string[] Triggers={"Walk near","On start","After seconds","After kills","All defeated","On signal","Every N sec","Below HP %","Has item","On equip","Level reached","Signal absent"};
        public static readonly string[] Actions={"Message","Spawn enemies","Give item","Heal HP","Damage HP","Teleport","Open gate","Send signal","Finish","Mana","Change floor","Loot chest","Clear signal","Inflict status","Fire volley","Switch enemy AI","Take item","Set checkpoint"};
        public static readonly string[] Patterns={"Default AI","Chase","Guard","Orbit","Turret","Retreat","Patrol"};
        public static readonly string[] Styles={"Sprite","Tile","Cloth"};
        public sealed class Stamp {
            public int Category,Type,Art=-1,Scale=100,HP,Defense=-1,AI,Damage,Count=1,Delay=15,Speed=20,Spread=20;
            public int Destination,Signal,Radius=2,When,Action,Amount=1,TX,TY;
            public string Text="";
            public int[] Items={-1,-1,-1,-1,-1,-1,-1,-1};
            public Stamp(int cat,int type) {Category=cat;Type=type;}
            public Stamp Copy() {Stamp t=(Stamp)MemberwiseClone();t.Items=(int[])Items.Clone();return t;}
        }
        public sealed class Artwork {
            public string Name="New sprite";
            public int Style,Side=8,Base=72,Fps=5;
            public List<int[]> Frames=new List<int[]>();
            public Artwork(int style,int side) {Style=style;Side=side;Frames.Add(new int[side*side]);}
            public int Index(float t) {return (int)(t*Fps)%Frames.Count;}
            public int Code(int slot) {return (Side<<24)|0x00f10000|slot;}
        }
        public sealed class Zone {
            public int Width,Height,X,Y;
            public string Name;
            public int[] Floor;
            public Dictionary<int,Stamp> Marks=new Dictionary<int,Stamp>();
            public Zone(string name,int w,int h,int ground) {
                Width=w;Height=h;X=w/2;Y=h/2;Name=name;Floor=new int[w*h];
                for(int i=0;i<Floor.Length;i++) Floor[i]=ground;
            }
            public bool Inside(int x,int y) {return x>=0&&y>=0&&x<Width&&y<Height;}
            public int Key(int index,int layer) {return layer*65536+index;}
            public Stamp At(int index,int layer) { Stamp s;Marks.TryGetValue(Key(index,layer),out s);return s; }
            public void Set(int index,int layer,Stamp t) {
                int k=Key(index,layer);
                if(t==null) Marks.Remove(k);
                else if(Marks.Count<3000||Marks.ContainsKey(k)) Marks[k]=t.Copy();
            }
            public void Put(int x,int y,Stamp s) {
                if(Inside(x,y)) Set(x+y*Width,s.Category==Object?1:s.Category==Rule?3:2,s);
            }
            public Zone Copy(){
                Zone r=new Zone(Name,Width,Height,0);r.Floor=(int[])Floor.Clone();r.X=X;r.Y=Y;
                foreach(var pair in Marks) r.Marks[pair.Key]=pair.Value.Copy();return r;
            }
        }
        public static Zone Generate(string name,int width,int height,int shape,int seed) {
            var z=new Zone(name,width,height,72);var rng=new Random(seed);
            if(shape==0) return z;
            for(int i=0;i<z.Floor.Length;i++){
                int x=i%width,y=i/width;double a=x-z.X,b=y-z.Y;
                if(shape==1){
                    double t=Math.Sqrt(a*a*4/(width*width)+b*b*4/(height*height))+.05*Math.Sin(.7*x)+.03*Math.Cos(.77*y);
                    z.Floor[i]=t>=.91?114:t>=.79?115:t>.63?189:Math.Abs(a-Math.Round(Math.Sin(y*.5)))<1.35?28:rng.Next(5)==0?70:72;
                    if(t<.77&&Math.Abs(a)>3&&Math.Abs(b)>2&&rng.Next(10)==0)z.Put(x,y,new Stamp(Object,rng.Next(4)==0?273:398));
                } else {
                    z.Floor[i]=shape==2?24:26;
                    if(x==0||x==width-1||y==0||y==height-1||
                        (x%9==0&&y%8>1&&Math.Abs(y-z.Y)>1&&Math.Abs(x-z.X)>1))
                        z.Put(x,y,new Stamp(Object,shape==2?288:304));
                }
            }
            return z;
        }
        static Artwork Sprite(string name,params string[] rows){
            var sprite=new Artwork(0,8){Name=name};
            int[] colors={0,0x211830,0x813255,0xed5138,0xffb438,0xfff5ac,0x613643,0x79e6db};
            for(int j=0;j<8;j++)for(int i=0;i<8;i++){
                int n=rows[j][i]-'0';if(n>0)sprite.Frames[0][i+8*j]=colors[n]+1;
            }
            return sprite;
        }
        public static Adventure Showcase(){
            var a=Example();
            var bat=Sprite("Cinderwing","00100100","10122101","21233212","32144123","41255214","01233210","00144100","00011000");
            bat.Frames.Add(Sprite("","00100100","00122100","00133100","11144111","21255212","32233223","41144114","10011001").Frames[0]);
            a.Art.Add(bat);
            a.Art.Add(Sprite("Sunspike","00000110","00001451","00012341","00016210","00146100","01611000","16100000","41000000"));
            var foe=new Design{Monster=true,Source=0x60a,Name="Cinderwing",Art=0,Info="Circles the beach before firing a spiral."};
            foe.Values[13]=115;foe.Values[0]=9;foe.Values[2]=95;foe.Values[19]=25;foe.Values[16]=50;
            var staff=new Design{Source=0xa97,Name="Sunspike",Art=1,Info="A splinter of the sun. Casts a fan of three shots."};
            staff.Values[0]=35;staff.Values[22]=3;staff.Values[5]=2;staff.Values[12]=3;
            a.Designs.Add(foe);a.Designs.Add(staff);a.Gear[0]=First+1;
            var s=foe.Place(First);s.Scale=135;s.Items[0]=0xa22;s.Items[1]=First+1;
            a.Rooms[0].Put(16,18,s);a.Rooms[0].Put(24,19,s);
            return a;
        }
        public static Adventure Example(){
            var a=new Adventure();Zone z=Generate("Ember Coast",40,32,1,301);a.Rooms.Add(z);
            for(int x=14;x<=26;x++) {
                if(Math.Abs(x-20)>1) z.Put(x,12,new Stamp(Object,x==18||x==22?289:288));
                for(int y=13;y<=14;y++) z.Floor[x+y*40]=24;
            }
            z.Put(20,11,new Stamp(Portal,0x717){Destination=1,Text="The Keep"});
            z.Put(22,16,new Stamp(Bag,0x500){Items=new int[]{0xa22,0xa23,0xa98,0xa24,-1,-1,-1,-1}});
            z.Put(20,16,new Stamp(Rule,0){When=1,Text="Enter the northern cave and defeat the captain."});
            z.Put(16,18,new Stamp(Enemy,0x60a){AI=3,Damage=10,Count=3});
            z.Put(24,19,new Stamp(Enemy,0x60a));
            var r=Generate("The Keep",23,23,2,77);a.Rooms.Add(r);r.X=11;r.Y=18;
            r.Put(11,19,new Stamp(Portal,0x704){Text="Ember Coast"});
            r.Put(11,8,new Stamp(Enemy,0x927){Text="Captain",Scale=150,HP=420,Damage=18,Count=8,Spread=360,AI=2,Delay=13});
            r.Put(11,10,new Stamp(Rule,0){When=4,Action=8,Text="The keep is yours!"});
            return a;
        }
        static void Check(bool ok){ if(!ok) throw new InvalidDataException("Invalid or unsupported adventure data."); }
        static int Number(BinaryReader r,int lo,int hi) {int v=r.ReadInt32();Check(v>=lo&&v<=hi);return v;}
        static void Text(BinaryWriter w,string value){
            byte[] b=Encoding.UTF8.GetBytes(value);Check(b.Length<=512);w.Write((ushort)b.Length);w.Write(b);
        }
        static string Text(BinaryReader r){
            int n=r.ReadUInt16();Check(n<=512);byte[] b=r.ReadBytes(n);Check(b.Length==n);
            string s=new UTF8Encoding(false,true).GetString(b);
            foreach(char c in s) Check(!Char.IsControl(c));return s;
        }
        static uint Sum(byte[] bytes,int n){
            uint sum=2166136261u;for(int i=0;i<n;i++)sum=unchecked((sum^bytes[i])*16777619u);return sum;
        }
        public byte[] Encode(){
            using(var m=new MemoryStream()) using(var w=new BinaryWriter(m)){
                w.Write(0x314d524f);Text(w,Name);w.Write(Hero);w.Write(Level);w.Write(Cloth);w.Write(Trim);w.Write(Start);
                foreach(int item in Gear) w.Write(item);
                w.Write(Art.Count);
                foreach(var a in Art){
                    Text(w,a.Name);w.Write(a.Style);w.Write(a.Side);w.Write(a.Base);w.Write(a.Fps);w.Write(a.Frames.Count);
                    foreach(var f in a.Frames) foreach(int p in f) w.Write(p);
                }
                w.Write(Designs.Count);
                foreach(var d in Designs){
                    Text(w,d.Name);Text(w,d.Info);w.Write(d.Source);w.Write(d.Art);w.Write(d.Monster);
                    foreach(int value in d.Values) w.Write(value);
                }
                w.Write(Rooms.Count);
                foreach(var z in Rooms){
                    Text(w,z.Name);w.Write(z.Width);w.Write(z.Height);w.Write(z.X);w.Write(z.Y);
                    for(int i=0;i<z.Floor.Length;){
                        int j=i+1;while(j<z.Floor.Length&&j-i<65535&&z.Floor[j]==z.Floor[i]) j++;
                        w.Write((ushort)z.Floor[i]);w.Write((ushort)(j-i));i=j;
                    }
                    w.Write(z.Marks.Count);
                    foreach(var p in z.Marks){
                        Stamp t=p.Value;w.Write(p.Key);w.Write(t.Category);w.Write(t.Type);w.Write(t.Art);w.Write(t.Scale);
                        w.Write(t.HP);w.Write(t.Defense);w.Write(t.AI);w.Write(t.Damage);w.Write(t.Count);w.Write(t.Delay);w.Write(t.Speed);w.Write(t.Spread);
                        w.Write(t.Destination);w.Write(t.Signal);w.Write(t.Radius);w.Write(t.When);w.Write(t.Action);w.Write(t.Amount);w.Write(t.TX);w.Write(t.TY);
                        Text(w,t.Text);foreach(int item in t.Items) w.Write(item);
                    }
                }
                Check(m.Length<=MaxBytes-4);w.Write(Sum(m.GetBuffer(),(int)m.Length));return m.ToArray();
            }
        }
        public static Adventure Decode(byte[] b){
            Check(b!=null&&b.Length>=16&&b.Length<=MaxBytes);
            using(var m=new MemoryStream(b))using(var r=new BinaryReader(m)){
                m.Position=b.Length-4;Check(r.ReadUInt32()==Sum(b,b.Length-4));m.Position=0;
                Check(r.ReadInt32()==0x314d524f);var a=new Adventure();a.Name=Text(r);a.Hero=Number(r,0,65535);
                a.Level=Number(r,1,20);a.Cloth=Number(r,-1,MaxArt-1);a.Trim=Number(r,-1,MaxArt-1);a.Start=Number(r,0,MaxRooms-1);
                for(int i=0;i<12;i++) a.Gear[i]=Number(r,-1,65535);
                for(int k=Number(r,0,MaxArt);k>0;k--){
                    string name=Text(r);int style=Number(r,0,2),side=Number(r,4,32);
                    Check((side==8||side==16||side==32||side==4)&&(style!=1||side==8));
                    var f=new Artwork(style,side);f.Name=name;f.Base=Number(r,0,252);f.Fps=Number(r,1,24);
                    f.Frames.Clear();
                    for(int n=Number(r,1,side>16?1:4);n>0;n--){
                        int[] frame=new int[side*side];for(int j=0;j<frame.Length;j++) frame[j]=Number(r,0,16777216);
                        f.Frames.Add(frame);
                    }
                    a.Art.Add(f);
                }
                Check(a.Cloth<a.Art.Count&&a.Trim<a.Art.Count);
                Check((a.Cloth<0||a.Art[a.Cloth].Style==2)&&(a.Trim<0||a.Art[a.Trim].Style==2));
                for(int k=Number(r,0,128);k>0;k--){
                    Design d=new Design();d.Name=Text(r);d.Info=Text(r);d.Source=Number(r,0,First-1);d.Art=Number(r,-1,a.Art.Count-1);
                    d.Monster=r.ReadBoolean();
                    for(int j=0;j<d.Values.Length;j++)d.Values[j]=Number(r,Min[j],Max[j]);
                    Check(d.Values[23]<a.Art.Count);a.Designs.Add(d);
                }
                int rooms=Number(r,1,MaxRooms);Check(a.Start<rooms);
                for(int k=0;k<rooms;k++){
                    string name=Text(r);int width=Number(r,8,256),height=Number(r,8,256);
                    Zone z=new Zone(name,width,height,0);z.X=Number(r,0,width-1);z.Y=Number(r,0,height-1);
                    for(int i=0;i<z.Floor.Length;){
                        int id=r.ReadUInt16(),run=r.ReadUInt16();Check(run>0&&run<=z.Floor.Length-i&&(id<=252||id>=256&&id<256+a.Art.Count&&a.Art[id-256].Style==1));
                        while(run-->0)z.Floor[i++]=id;
                    }
                    for(int n=Number(r,0,3000);n>0;n--){
                        int key=Number(r,65536,262143);Check((key&65535)<z.Floor.Length&&!z.Marks.ContainsKey(key));
                        var t=new Stamp(Number(r,1,5),Number(r,0,65535));Check((key>>16)==(t.Category==Object?1:t.Category==Rule?3:2));
                        t.Art=Number(r,-1,a.Art.Count-1);t.Scale=Number(r,25,400);t.HP=Number(r,0,999999);t.Defense=Number(r,-1,500);
                        t.AI=Number(r,0,Patterns.Length-1);t.Damage=Number(r,0,999);t.Count=Number(r,1,24);t.Delay=Number(r,2,600);
                        t.Speed=Number(r,0,150);t.Spread=Number(r,0,360);t.Destination=Number(r,0,rooms-1);t.Signal=Number(r,0,99);
                        t.Radius=Number(r,0,255);t.When=Number(r,0,Triggers.Length-1);t.Action=Number(r,0,Actions.Length-1);
                        t.Amount=Number(r,0,9999);t.TX=Number(r,0,255);t.TY=Number(r,0,255);t.Text=Text(r);
                        for(int i=0;i<8;i++)t.Items[i]=Number(r,-1,65535);
                        if(t.Category==Rule&&t.Action==10)Check(t.Type<=252||t.Type>=256&&t.Type-256<a.Art.Count&&a.Art[t.Type-256].Style==1);
                        z.Marks.Add(key,t);
                    }
                    a.Rooms.Add(z);
                }
                Check(m.Position==m.Length-4);return a;
            }
        }
    }
}
#endif
