// Data importer for a user-supplied Flash file. Only reads tagged image/XML resources.
// No ActionScript is executed. Source files and the generated local pack stay out of source releases.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;

partial class ImportArt {
    class Sheet {
        public int Id,W,H,X,Y;
        public byte[] Data;
    }
    class Tile {
        public int X,Y,W,H,Rows,Poses;
        public string Source;
        public int Index;
    }
    static readonly Dictionary<int,Sheet> images=new Dictionary<int,Sheet>();
    static readonly Dictionary<int,string> symbols=new Dictionary<int,string>();
    static readonly Dictionary<string,Sheet> atlas=new Dictionary<string,Sheet>();
    static readonly Dictionary<int,XmlElement> objects=new Dictionary<int,XmlElement>();
    static readonly Dictionary<string,int> byName=new Dictionary<string,int>();
    static readonly List<Sheet> used=new List<Sheet>();
    static readonly Dictionary<int,int> dyed=new Dictionary<int,int>();
    static Sheet dyes;
    static readonly Dictionary<int,Sheet> clothPatterns=new Dictionary<int,Sheet>();
    static readonly Dictionary<int,Tile> swatches=new Dictionary<int,Tile>();
    // The Flash color shader works on a fivefold nearest-neighbor enlargement.
    // Bake the immutable shop and inventory swatches once, including their mask shading.
    static void Swatches() {
        foreach(var pair in objects) if(Text(pair.Value,"Class")=="Dye"&&pair.Value["Mask"]!=null)
            dyed.Add(pair.Key,dyed.Count);
        if(dyed.Count==0) return;
        int solid=0,cloth=0;
        foreach(int key in dyed.Keys) {
            XmlElement e=objects[key];
            int code=Number(Text(e,e["Tex1"]==null?"Tex2":"Tex1"));
            if(code>>24==1) solid++;else cloth++;
        }
        int offset=40*((cloth+31)/32),height=offset+8*((solid+159)/160);
        dyes=new Sheet { Id=-1,W=1280,H=height,Data=new byte[1280*height*4] };
        solid=cloth=0;
        Sheet source=atlas["lofiObj3"];
        foreach(var entry in dyed) {
            XmlElement e=objects[entry.Key];
            int tile=Number(Text(e["Texture"],"Index")),mask=Number(Text(e["Mask"],"Index"));
            bool accessory=e["Tex1"]==null;
            int code=Number(Text(e,accessory?"Tex2":"Tex1")),index=code&0xffffff;
            int repeat=code>>24;
            Sheet material=repeat==1?null:atlas["textile"+repeat+"x"+repeat];
            if(material!=null&&!clothPatterns.ContainsKey(code)) {
                var pattern=new Sheet { Id=-2-clothPatterns.Count,W=14,H=14,Data=new byte[784] };
                for(int y=0;y<14;y++) for(int x=0;x<14;x++) {
                    int pix=((index/16*repeat+y%repeat)*material.W+index%16*repeat+x%repeat)*4;
                    Buffer.BlockCopy(material.Data,pix,pattern.Data,(y*14+x)*4,4);
                }
                clothPatterns.Add(code,pattern); used.Add(pattern);
            }
            int edge=material==null?8:40,mag=edge/8,n=material==null?solid++:cloth++;
            int x0=n%(1280/edge)*edge,y0=n/(1280/edge)*edge+(material==null?offset:0);
            swatches.Add(entry.Key,new Tile { X=x0,Y=height-y0-edge,W=edge,H=edge });
            for(int y=0;y<edge;y++) for(int x=0;x<edge;x++) {
                int at=4*((y+y0)*dyes.W+x+x0);
                int p=4*((tile/16*8+y/mag)*source.W+tile%16*8+x/mag);
                int m=4*((mask/16*8+y/mag)*source.W+mask%16*8+x/mag);
                int shade=source.Data[m+(accessory?2:1)];
                int pat=material==null?0:4*((index/16*repeat+y%repeat)*material.W+index%16*repeat+x%repeat);
                dyes.Data[at]=source.Data[p];
                for(int j=1;j<=3;j++) {
                    int color=material==null?(index>>(8*(3-j)))&255:material.Data[pat+j];
                    dyes.Data[at+j]=shade==0?source.Data[p+j]:(byte)((color*shade+127)/255);
                }
            }
        }
        used.Add(dyes);
    }
    static readonly HashSet<string> missing=new HashSet<string>();
    static int Number(string value) {
        return value.StartsWith("0x",StringComparison.OrdinalIgnoreCase)?
            Convert.ToInt32(value.Substring(2),16):int.Parse(value);
    }
    static string Text(XmlElement e,string tag) { return e[tag]==null?"":e[tag].InnerText.Trim(); }
    static string StatName(string id) {
        switch(id) {
            case "0":return "Max HP"; case "3":return "Max MP";
            case "20":return "Attack"; case "21":return "Defense"; case "22":return "Speed";
            case "26":return "Vitality"; case "27":return "Wisdom"; case "28":return "Dexterity";
            default:return "Stat "+id;
        }
    }
    static void EquipmentInfo(BinaryWriter w,XmlElement item) {
        w.Write(Text(item,"Description"));
        w.Write(item["Soulbound"]!=null);
        var rows=new List<string>();
        foreach(XmlElement e in item.SelectNodes("Activate")) {
            string effect=e.GetAttribute("effect"),amount=e.GetAttribute("amount"),time=e.GetAttribute("duration");
            switch(e.InnerText.Trim()) {
                case "Heal":case "HealNova":rows.Add("Heal: "+amount+" HP"); break;
                case "Magic":case "MagicNova":rows.Add("Magic: "+amount+" MP"); break;
                case "IncrementStat":rows.Add("Permanently increases "+StatName(e.GetAttribute("stat"))+" by "+amount);break;
                case "ConditionEffectSelf":case "ConditionEffectAura":
                    if(effect!="") rows.Add(effect+(time!=""?" for "+time+" seconds":""));break;
                case "StatBoostSelf":case "StatBoostAura":
                    rows.Add("+"+amount+" "+StatName(e.GetAttribute("stat"))+" for "+time+" seconds");break;
            }
        }
        if(item["Cooldown"]!=null) rows.Add("Cooldown: "+Text(item,"Cooldown")+" seconds");
        if(item["ActivateOnEquip"]!=null) {
            rows.Add("On Equip:");
            foreach(XmlElement e in item.SelectNodes("ActivateOnEquip")) {
                string amount=e.GetAttribute("amount");
                rows.Add((amount.StartsWith("-")?"":"+")+amount+" "+StatName(e.GetAttribute("stat")));
            }
        }
        if(item["FameBonus"]!=null) rows.Add("Fame Bonus: "+Text(item,"FameBonus")+"%");
        w.Write(rows.Count); foreach(string line in rows) w.Write(line);
    }
    static byte[] Inflate(byte[] source,int start,int size) {
        if(size<0||size>64000000) throw new InvalidDataException("Resource too large");
        using(var input=new MemoryStream(source,start+2,source.Length-start-2))
        using(var z=new DeflateStream(input,CompressionMode.Decompress)) {
            byte[] buf=new byte[size];
            int at=0;
            while(at<size) {
                int got=z.Read(buf,at,size-at);
                if(got==0) throw new EndOfStreamException();
                at+=got;
            }
            return buf;
        }
    }
    static void Xml(byte[] b) {
        if(b.Length<10) return;
        string xml=Encoding.UTF8.GetString(b,6,b.Length-6).Trim();
        if(!xml.StartsWith("<Objects")&&!xml.StartsWith("<GroundTypes")) return;
        XmlDocument doc=new XmlDocument(); doc.XmlResolver=null;
        using(var reader=XmlReader.Create(new StringReader(xml),new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null }))
            doc.Load(reader);
        foreach(XmlNode child in doc.DocumentElement.ChildNodes) {
            var e=child as XmlElement;
            if(e==null||!e.HasAttribute("type")) continue;
            int type=Number(e.GetAttribute("type"));
            if(e.Name=="Ground") type=-1-type;
            else if(e.Name!="Object") continue;
            objects[type]=e;
            if(type>=0) byName[e.GetAttribute("id")]=type;
        }
    }
    static void Read(string path) {
        var source=File.ReadAllBytes(path);
        string signature=Encoding.ASCII.GetString(source,0,3);
        if(signature!="FWS" && signature!="CWS") throw new InvalidDataException("Expected FWS or CWS");
        using(var stream=signature=="FWS"?new MemoryStream(source,8,source.Length-8):
            new MemoryStream(Inflate(source,8,BitConverter.ToInt32(source,4)-8)))
        using(var r=new BinaryReader(stream)) {
            int first=r.ReadByte();
            stream.Position=((first>>3)*4+12)/8+4;
            while(stream.Position<stream.Length) {
                int tag=r.ReadUInt16(),kind=tag>>6,n=tag&63;
                if(n==63) n=r.ReadInt32();
                if(n<0||n>stream.Length-stream.Position) throw new InvalidDataException("Bad tag");
                if(kind==0) break;
                long end=stream.Position+n;
                if(kind==36) {
                    int id=r.ReadUInt16(), format=r.ReadByte(), w=r.ReadUInt16(), h=r.ReadUInt16();
                    if(format==5 && w>0 && h>0 && w<=2048 && h<=1024) {
                        images.Add(id,new Sheet { Id=id,W=w,H=h,Data=Inflate(r.ReadBytes(n-7),0,w*h*4) });
                    }
                } else if(kind==76) {
                    int count=r.ReadUInt16();
                    while(count-->0) {
                        int id=r.ReadUInt16(),v;
                        var key=new StringBuilder();
                        while((v=r.ReadByte())!=0) key.Append((char)v);
                        symbols[id]=key.ToString();
                    }
                } else if(kind==87) Xml(r.ReadBytes(n));
                stream.Position=end;
            }
        }
        foreach(var pair in symbols) {
            Sheet s;
            if(!images.TryGetValue(pair.Key,out s)||!pair.Value.StartsWith("Embeds_")) continue;
            string name=pair.Value.Substring(7).Replace("Embed_","").TrimEnd('_');
            atlas[name]=s;
        }
        // Anonymous symbol numbers apply only to this native client layout.
        Bind("players",165,56,360); Bind("playerMasks",155,56,360);
        Bind("lofiObjBig",139,256,256); Bind("lofiProjs",128,128,128);
        Bind("lofiProjsBig",47,256,256); Bind("lofiCharBig",57,256,256);
        Bind("lofiInterfaceBig",105,256,256); Bind("lofiInterface2",43,128,128);
        Bind("lofiParts",176,128,128);
        Bind("innerMask",106,4,4); Bind("outerMask",60,4,4); Bind("sidesMask",116,12,4);
        if(!atlas.ContainsKey("lofiEnvironment")||!atlas.ContainsKey("players")||objects.Count<500)
            throw new InvalidDataException("Unexpected source layout");
        used.AddRange(atlas.Values);
        Swatches();
        used.Sort(delegate(Sheet a,Sheet b) { int v=b.H.CompareTo(a.H); return v!=0?v:a.Id.CompareTo(b.Id); });
        int[] skyline=new int[2048];
        for(int i=0;i<512;i++) skyline[i]=144;
        foreach(Sheet s in used) {
            int top=1025,start=0;
            for(int x=0;x+s.W<=2048;x+=4) {
                int y=0;
                for(int j=x;j<x+s.W && y<top;j++) y=Math.Max(y,skyline[j]);
                if(y<top) { top=y; start=x; }
            }
            if(top+s.H>1024) throw new InvalidDataException("Atlas full");
            s.X=start; s.Y=top;
            for(int x=start;x<start+s.W;x++) skyline[x]=top+s.H;
        }
    }
    static void Bind(string key,int id,int w,int h) {
        Sheet s;
        if(images.TryGetValue(id,out s) && s.W==w && s.H==h) atlas[key]=s;
    }
    static Tile Locate(XmlElement e) {
        string file=Text(e,"File");
        if(file==""||file=="invisible"||e["Index"]==null) return null;
        int index=Number(Text(e,"Index")),w=8,h=8,rows=0;
        string key=file;
        if(file=="players") rows=3;
        if(file.StartsWith("chars")) { rows=1; if(file.StartsWith("chars16")) w=16; if(file.StartsWith("chars16x16")) h=16; }
        if(file.StartsWith("lofiChar")&&!file.EndsWith("Big")) {
            key=file.StartsWith("lofiChar2")?"lofiChar2":"lofiChar";
            if(file.EndsWith("16x8")||file.EndsWith("16x16")) w=16;
            if(file.EndsWith("16x16")) h=16;
        }
        if(file.EndsWith("Big")) w=h=16;
        if(file=="lofiObj40x40") w=h=40;
        Sheet s;
        if(!atlas.TryGetValue(key,out s)) { missing.Add(key); return null; }
        int x=rows==0?index%(s.W/w)*w:0, y=rows==0?index/(s.W/w)*h:index*rows*h;
        if(x<0||y<0||x+w>s.W||y+h>s.H) { missing.Add(file+"."+index); return null; }
        var result=new Tile { X=s.X+x,Y=s.Y+s.H-y-h,W=w,H=h,Rows=rows,Source=key,Index=index };
        // Empty columns are meaningful. Flash substitutes a mirrored step or idle pose.
        if(rows>0 && x+7*w<=s.W && y+rows*h<=s.H) {
            if(file.StartsWith("chars8x8d")||file.StartsWith("chars16x8d")||file.StartsWith("chars16x16d")) result.Poses=1<<24;
            for(int row=0;row<rows;row++) for(int col=0;col<7;col++) {
                int flag=1<<(row*7+col);
                for(int v=0;v<h && (result.Poses&flag)==0;v++) for(int u=0;u<w;u++)
                    if(s.Data[4*((y+row*h+v)*s.W+x+col*w+u)]!=0) { result.Poses|=flag; break; }
            }
        }
        return result;
    }
    static void TileData(BinaryWriter w,Tile t) {
        if(t==null) t=new Tile();
        if(t.Source!=null) Referenced(t);
        w.Write((ushort)t.X); w.Write((ushort)t.Y); w.Write((byte)t.W); w.Write((byte)t.H); w.Write((byte)t.Rows);
        if(t.Rows>0) w.Write(t.Poses);
    }
    static float Scalar(string value,float fallback) {
        float n;
        return float.TryParse(value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out n)?n:fallback;
    }
    static void Scroll(BinaryWriter w,XmlElement e) {
        w.Write((byte)(e==null?0:e.InnerText.Trim()=="Flow"?1:2));
        if(e==null) return;
        w.Write(Scalar(e.GetAttribute("dx"),0)); w.Write(Scalar(e.GetAttribute("dy"),0));
    }
    static int Integer(XmlElement e,string key,int fallback) {
        int i; return int.TryParse(Text(e,key),out i)?i:fallback;
    }
    static void Write(string path) {
        int mapped=0,frames=0,projectiles=0;
        using(var output=new MemoryStream())
        using(var w=new BinaryWriter(output)) {
            w.Write(0x5449444d); w.Write(used.Count);
            foreach(Sheet s in used) {
                w.Write(s.X); w.Write(s.Y); w.Write(s.W); w.Write(s.H);
                // Convert Flash premultiplied ARGB to Unity RGBA in bottom-left texture order.
                for(int y=s.H-1;y>=0;y--) for(int x=0;x<s.W;x++) {
                    int i=(y*s.W+x)*4,a=s.Data[i];
                    for(int j=1;j<=3;j++) w.Write((byte)(a==0?0:Math.Min(255,(s.Data[i+j]*255+a/2)/a)));
                    w.Write((byte)a);
                }
            }
            w.Write(objects.Count);
            foreach(var pair in objects) {
                XmlElement e=pair.Value;
                w.Write(pair.Key); w.Write(e.GetAttribute("id"));
                var tiles=new List<Tile>();
                foreach(XmlElement tx in e.SelectNodes("Texture|AnimatedTexture|RandomTexture/Texture|RandomTexture/AnimatedTexture")) {
                    Tile t=Locate(tx);
                    if(t!=null) tiles.Add(t);
                }
                int swatch;
                if(dyed.TryGetValue(pair.Key,out swatch)) {
                    tiles.Clear();
                    Tile sw=swatches[pair.Key];sw.X+=dyes.X;sw.Y+=dyes.Y;tiles.Add(sw);
                }
                if(tiles.Count>0) mapped++;
                w.Write(tiles.Count);
                foreach(Tile t in tiles) {
                    TileData(w,t);
                    frames+=t.Rows==0?1:t.Rows*5;
                }
                var shots=e.SelectNodes("Projectile");
                w.Write(shots.Count);
                foreach(XmlElement p in shots) {
                    int index=p.HasAttribute("id")?Number(p.GetAttribute("id")):0;
                    int id;
                    if(!byName.TryGetValue(Text(p,"ObjectId"),out id)) id=-1;
                    w.Write(index); w.Write(id); projectiles++;
                }
                TileData(w,e["Top"]==null||e["Top"]["Texture"]==null?null:Locate(e["Top"]["Texture"]));
                w.Write(Integer(e,"Size",100)); w.Write(Scalar(Text(e,"AngleCorrection"),0));
                w.Write(Scalar(Text(e,"Rotation"),0)); w.Write(Integer(e,"Tier",-1));
                w.Write(Integer(e,"MpCost",0)); w.Write(Text(e,"Activate"));
                EquipmentInfo(w,e);
                // Sound is an item action or indexed world cue. Projectiles read OldSound.
                w.Write(Text(e,"Sound")); w.Write(Text(e,"OldSound"));
                XmlElement sound=e["Sound"];
                w.Write(sound!=null&&sound.HasAttribute("id")?Number(sound.GetAttribute("id")):-1);
                bool character=Text(e,"Class")=="Character"||Text(e,"Class")=="Player";
                w.Write(character&&e["HitSound"]==null?"monster/default_hit":Text(e,"HitSound"));
                w.Write(character&&e["DeathSound"]==null?"monster/default_death":Text(e,"DeathSound"));
                w.Write(e["Loot"]!=null); w.Write(e["ShowName"]!=null);
                w.Write(Scalar(Text(e,"BloodProb"),0));
                w.Write(e["BloodColor"]==null?0xff0000:Number(Text(e,"BloodColor")));
                w.Write(dyed.ContainsKey(pair.Key));
                if(dyed.ContainsKey(pair.Key)) {
                    w.Write(e["Tex1"]==null);
                    w.Write(Number(Text(e,e["Tex1"]==null?"Tex2":"Tex1")));
                }
                w.Write(e["DrawOnGround"]!=null); w.Write(e["NoMiniMap"]!=null);
                var alts=e.SelectNodes("AltTexture[@id]");
                w.Write(alts.Count);
                foreach(XmlElement a in alts) {
                    w.Write(Number(a.GetAttribute("id")));
                    var tile=a["Texture"]??a["AnimatedTexture"];
                    TileData(w,tile==null?null:Locate(tile));
                }
                var clips=e.SelectNodes("Animation[Frame]");
                w.Write(clips.Count);
                foreach(XmlElement clip in clips) {
                    w.Write(Scalar(clip.GetAttribute("period"),0));
                    w.Write(Scalar(clip.GetAttribute("prob"),1));
                    w.Write(clip.GetAttribute("sync")=="true");
                    var anim=clip.SelectNodes("Frame");
                    w.Write(anim.Count);
                    foreach(XmlElement a in anim) {
                        w.Write(Math.Max(.02f,Scalar(a.GetAttribute("time"),.2f)));
                        var choices=a.SelectNodes("Texture|RandomTexture/Texture");
                        w.Write(choices.Count);
                        foreach(XmlElement item in choices) TileData(w,Locate(item));
                    }
                }
                string kind=Text(e,"Class");
                w.Write((byte)(kind=="ConnectedWall"?1:kind=="CaveWall"?2:0));
                if(kind=="ConnectedWall" || kind=="CaveWall") {
                    w.Write(Scalar(Text(e,"Height"),1));
                    w.Write(.5f-Scalar(Text(e,"BaseIndent"),0));
                    w.Write(.5f-Scalar(Text(e,"TopIndent"),kind=="CaveWall"?0:.25f));
                    foreach(string shape in new[]{"Dot","ShortLine","L","Line","T","Cross"})
                        TileData(w,e[shape+"Texture"]==null?null:Locate(e[shape+"Texture"]));
                }
                if(pair.Key<0) {
                    w.Write(Integer(e,"CompositePriority",0));
                    w.Write(Integer(e,"BlendPriority",-1));
                    w.Write(e["Sink"]!=null);
                    Scroll(w,e["Animate"]); Scroll(w,e["TopAnimate"]);
                    w.Write(Scalar(Text(e,"XOffset"),0)); w.Write(Scalar(Text(e,"YOffset"),0));
                    w.Write(e["RandomOffset"]!=null);
                }
                var locks=e.SelectNodes("UnlockLevel");
                w.Write(locks.Count);
                foreach(XmlElement a in locks) { w.Write(byName[a.InnerText.Trim()]); w.Write(Number(a.GetAttribute("level"))); }
            }
            var players=atlas["players"];var masks=atlas["playerMasks"];
            w.Write(players.X);w.Write(players.Y);
            w.Write(masks.X);w.Write(masks.Y);
            w.Write(clothPatterns.Count);
            foreach(var pair in clothPatterns) { w.Write(pair.Key); w.Write(pair.Value.X);w.Write(pair.Value.Y); }
            var ui=atlas["lofiInterfaceBig"];
            w.Write(ui.X); w.Write(ui.Y+ui.H-16);
            var icons=atlas["lofiObj3"];
            w.Write(icons.X); w.Write(icons.Y+icons.H);
            var small=atlas["lofiInterface2"];
            w.Write(small.X);w.Write(small.Y+small.H-8);
            foreach(string name in new[]{"innerMask","sidesMask","outerMask","innerP1Mask","innerP2Mask"}) {
                Sheet sheet=atlas[name];
                w.Write(sheet.X); w.Write(sheet.Y);
            }
            // Random tops are independent of the side texture (jungle temple).
            foreach(var pair in objects) {
                XmlNodeList tops=pair.Value.SelectNodes("Top/RandomTexture/Texture");
                if(tops.Count==0)continue;
                var choices=new List<Tile>();
                foreach(XmlElement node in tops){Tile t=Locate(node);if(t!=null)choices.Add(t);}
                if(choices.Count==0)throw new InvalidDataException("Missing top for "+pair.Key);
                w.Write(pair.Key);w.Write(choices.Count);
                foreach(var cap in choices)TileData(w,cap);
                Console.WriteLine("Wall {0:X}: {1} tops",pair.Key,choices.Count);
            }
            w.Flush(); File.WriteAllBytes(path,output.ToArray());
        }
        Console.WriteLine("{0} sheets, {1} definitions, {2} visual mappings, {3} frame references, {4} projectiles",
            used.Count,objects.Count,mapped,frames,projectiles);
        Console.WriteLine("{0} masked dye and textile icons",dyed.Count);
        foreach(string s in missing) Console.WriteLine("Unresolved sheet: "+s);
    }
    // Use the same item XML and texture mapping as the game. Centre the visible
    // pixels within each Windows icon size and keep the edges pixel sharp.
    static void ManagerIcon(string path) {
        const string item="Wine Cellar Incantation";
        Tile t=Locate(objects[byName[item]]["Texture"]);
        if(t==null||t.W!=8||t.H!=8) throw new InvalidDataException("Missing item sprite: "+item);
        Sheet s=atlas[t.Source];
        int ox=t.X-s.X,oy=s.H-(t.Y-s.Y)-t.H;
        int l=t.W,r=-1,top=t.H,bottom=-1;
        var pixels=new System.Drawing.Color[t.W,t.H];
        for(int y=0;y<t.H;y++) for(int x=0;x<t.W;x++) {
            int i=4*((oy+y)*s.W+ox+x),a=s.Data[i];
            if(a==0) continue;
            l=Math.Min(l,x);r=Math.Max(r,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);
            pixels[x,y]=System.Drawing.Color.FromArgb(a,s.Data[i+1]*255/a,s.Data[i+2]*255/a,s.Data[i+3]*255/a);
        }
        if(r<l)throw new InvalidDataException("Empty item sprite: "+item);
        int[] sizes={16,24,32,48,64,128,256};
        using(var w=new BinaryWriter(File.Create(path))) {
            w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)sizes.Length);
            int offset=6+16*sizes.Length;
            foreach(int size in sizes) {
                int scale=size/8,mx=(size-(r-l+1)*scale)/2,my=(size-(bottom-top+1)*scale)/2;
                using(var image=new System.Drawing.Bitmap(size,size))
                using(var png=new MemoryStream()) {
                    for(int y=0;y<(bottom-top+1)*scale;y++) for(int x=0;x<(r-l+1)*scale;x++)
                        image.SetPixel(mx+x,my+y,pixels[l+x/scale,top+y/scale]);
                    image.Save(png,System.Drawing.Imaging.ImageFormat.Png);
                    w.Write((byte)(size%256));w.Write((byte)(size%256));w.Write((ushort)0);
                    w.Write((ushort)1);w.Write((ushort)32);w.Write((int)png.Length);w.Write(offset);
                    long next=w.BaseStream.Position;
                    w.BaseStream.Position=offset;w.Write(png.ToArray());
                    offset+=(int)png.Length;w.BaseStream.Position=next;
                }
            }
        }
        Console.WriteLine("Settings icon: {0}, {1} 0x{2:X}",item,t.Source,t.Index);
    }
    static void Main(string[] args) {
        Read(args[0]);
        if(args.Length==3&&args[2]=="--manager-icon") { ManagerIcon(args[1]);return; }
        Write(args[1]);
        if(args.Length==5) WriteExalt(args[2],args[3],args[4]);
    }
}
