using UnityEngine;
using System.IO;
using System.Collections.Generic;

namespace Tide {
    // References the source pixels in their original sheet. Top-left in Flash, bottom-left in Unity.
    public struct Frame {
        public int X,Y,W,H,Rows,Poses;
        public Frame(BinaryReader r) {
            X=r.ReadUInt16(); Y=r.ReadUInt16(); W=r.ReadByte(); H=r.ReadByte(); Rows=r.ReadByte();
            Poses=Rows==0?0:r.ReadInt32();
        }
        public Frame Pose(int direction,int step) {
            Frame f=this;
            if(Rows==0) return f;
            int row=Mathf.Min(Rows-1,direction);
            int mask=(Poses>>(7*row))&127;
            if(mask==0) { row=0; mask=Poses&127; }
            if((mask&(1<<step))==0) step=0;
            f.Y-=row*H;
            f.X+=step*W;
            if(step==5 && (mask&64)!=0) f.W*=2;
            return f;
        }
        public Frame Animate(int direction,bool left,int step,out bool flip) {
            flip=false;
            if(Rows==0) return this;
            int row=Mathf.Min(Rows-1,direction);
            bool front=row!=0||(Poses&(1<<24))!=0;
            flip=!front&&left;
            int mask=(Poses>>(7*row))&127;
            if(step>=4) {
                if((mask&48)==0) step-=3;
                else if((mask&(1<<step))==0) step=step==4?5:4;
            }
            if(step==2 && (mask&4)==0 && front) { step=1; flip=true; }
            if(step==1 && (mask&2)==0 && (mask&4)!=0) step=2;
            return Pose(direction,step);
        }
    }
    public sealed class TileScroll {
        public readonly int Kind;
        public readonly float X,Y;
        public TileScroll(BinaryReader r) {
            Kind=r.ReadByte();
            if(Kind!=0) { X=r.ReadSingle(); Y=r.ReadSingle(); }
        }
    }
    public sealed class Sequence {
        readonly float period,chance;
        readonly bool sync;
        readonly Frame[][] choices;
        readonly float[] end;
        public Sequence(BinaryReader r) {
            period=r.ReadSingle();chance=r.ReadSingle();sync=r.ReadBoolean();
            end=new float[r.ReadInt32()];choices=new Frame[end.Length][];
            float total=0;
            for(int i=0;i<end.Length;i++) {
                total+=r.ReadSingle(); end[i]=total;
                Frame[] row=choices[i]=new Frame[r.ReadInt32()];
                for(int j=0;j<row.Length;j++) row[j]=new Frame(r);
            }
            if(period<=0) period=Mathf.Max(.02f,total);
        }
        static int Sample(int value) {
            unchecked { value=(value^(value>>16))*0x45d9f3b; value=(value^(value>>16))*0x45d9f3b; }
            return (value^(value>>16))&0x7fffffff;
        }
        public Frame At(int seed,float time) {
            if(sync) seed=0;
            float cycles=time/period+(sync?0:(Sample(seed)&65535)/65536f);
            int cycle=Mathf.FloorToInt(cycles);
            float age=(cycles-cycle)*period;
            int pick=Sample(unchecked(seed+cycle*13337));
            if(chance<1 && (pick&65535)>=65536*chance) return new Frame();
            for(int i=0;i<end.Length;i++) if(age<end[i]) {
                var row=choices[i];
                if(row.Length!=0) return row[(pick>>8)%row.Length];
                break;
            }
            return new Frame();
        }
    }
    public sealed class Definition {
#if !UNITY_XBOX360
        public Definition Clone(){return (Definition)MemberwiseClone();}
#endif
        public float ProjectileEmission;
        public string Name,Action,Sound,WeaponSound,HitSound,DeathSound;
        public int SoundIndex,BloodColor;
        public float BloodProbability;
        public bool ShowName,Loot,Soulbound,Accessory;
        public int Fabric;
        public string Description;
        public string[] ItemEffects;
        public int[] Palette;
        int accent=-1;
        public void ResetAccent() { accent=-1; }
        // Favor the colored core over a white tip or black border. Reuse the
        // result across a volley without reading the atlas on the render thread.
        public int ShotColor {
            get {
                if(accent>=0) return accent;
                accent=Color; int best=-1;
                if(Palette!=null) foreach(int p in Palette) {
                    int r=(p>>16)&255,g=(p>>8)&255,b=p&255;
                    int high=Mathf.Max(r,Mathf.Max(g,b)),low=Mathf.Min(r,Mathf.Min(g,b));
                    int score=high*3-low*2;
                    if(score<=best) continue;
                    best=score; accent=p;
                }
                return accent;
            }
        }
        public int Size,Tier,Cost,Color=0x555555;
        public float Correction,Rotation;
        public bool Ground,Hidden,Dye,Sink;
        public Frame Cap;
        public Frame[] Tops;
        public Frame TopFor(int seed){return Tops==null?Cap:Tops[(seed&0x7fffffff)%Tops.Length];}
        public Frame[] Tiles,Shapes;
        public Sequence[] Clips;
        public int Connected,Priority,Blend;
        public float Height,BaseRadius,TopRadius,OffsetX,OffsetY;
        public TileScroll Motion,Overlay;
        public bool RandomOffset;
        public Dictionary<int,Frame> Alternatives;
        public int[] Prerequisites;
        public Frame Select(int seed,int alt,float time) {
            Frame t;
            if(alt!=0 && Alternatives!=null && Alternatives.TryGetValue(alt,out t) && t.W!=0) return t;
            if(Clips!=null) for(int i=0;i<Clips.Length;i++) {
                t=Clips[i].At(unchecked(seed+7919*i),time);
                if(t.W!=0) return t;
            }
            return Tiles.Length==0?new Frame():Tiles[(seed&0x7fffffff)%Tiles.Length];
        }
    }

    public sealed partial class RealmArt {
        readonly Dictionary<int,Definition> definitions=new Dictionary<int,Definition>();
        readonly Dictionary<int,int> shots=new Dictionary<int,int>();
        public readonly Vector2[] Masks=new Vector2[5];
        public readonly Dictionary<int,Frame> Cloth=new Dictionary<int,Frame>();
        public Color32[] PlayerMask;
        public int PlayerX,PlayerY;
        public bool Available { get { return definitions.Count!=0; } }
        public IEnumerable<Definition> Definitions { get { return definitions.Values; } }
        public void CompassArt(Frame art) {
            definitions[Tide.Net.Island.Compass]=new Definition { Name="Cinder Compass",Tier=-1,
                Tiles=new Frame[]{art},Description="The needle follows the embers of unsearched camps. After the last camp it points home.",
                ItemEffects=new string[]{"+5 Speed", "+3 Wisdom"},Soulbound=true };
        }
        public Frame Interface(int index) {
            return new Frame { X=uiX+16*(index%16),Y=uiY-16*(index/16),W=uiY==0?0:16,H=16 };
        }
        public Frame ObjectIcon(int index) {
            return new Frame { X=objX+8*(index%16),Y=objTop-8*(1+index/16),W=objTop==0?0:8,H=8 };
        }
        public Frame SmallIcon(int index) {
            return new Frame { X=smallX+8*(index%16),Y=smallY-8*(index/16),W=smallY==0?0:8,H=8 };
        }
        int uiX,uiY,objX,objTop,smallX,smallY;
        public Definition Find(int id) { Definition d; return definitions.TryGetValue(id,out d)?d:null; }
        public string Label(int id) {
            Definition d=Find(id);
            return d==null?"#"+id:d.Name;
        }
        public Definition Projectile(int source,int index) {
            #if !UNITY_XBOX360
            Definition special;
            if(workShots.TryGetValue(source,out special))return special;
#endif
            int n; return shots.TryGetValue(source*256+index,out n)&&n>=0?Find(n):null;
        }
        const float Physical=.20f;
        // Dagger of Sinister Deeds and Wand of Death both use Green Magic.
        // Resolve equipment first. Enemy volleys use the specific attack index
        // returned by Projectile(), since a single enemy can fire blades and spells.
        public static float Emission(int slot,Definition projectile) {
            if(projectile==null||projectile.ProjectileEmission==0) return 0;
            switch(slot) {
                case 1: case 2: case 3: case 5: case 15: // swords, daggers, bows, shields, quivers
                    return Physical;
                case 8: case 11: case 17: // wands, spells, staves
                    return 1;
                default: return projectile.ProjectileEmission;
            }
        }
        // Projectile object IDs from the supplied catalog. Resolve once at import,
        // independent of the projectile's palette or the current language.
        static float AttackEmission(int id) {
            if(id==0x96) return 0; // Invisible
            if(id==0x3b) return .29f; // Pale White Bullet, lofiObj2 frame 0x40
            if((id>=0x02&&id<=0x05) || (id>=0x0e&&id<=0x13) || // magic and elemental bolts
               (id>=0x15&&id<=0x1a) || (id>=0x1c&&id<=0x29) || // stars and magic missiles
               (id>=0x44&&id<=0x4b) || (id>=0x52&&id<=0x59) || // spinners, beams, fire and ice
               (id>=0x61&&id<=0x65) || (id>=0x6d&&id<=0x75) || // Oryx blasts and spirals
               (id>=0x9b&&id<=0xa0) || (id>=0xb2&&id<=0xba) || // masks, specters and stars
               (id>=0xbe&&id<=0xc9) || (id>=0xd2&&id<=0xd6) || // planets, orbs, waves and lasers
               (id>=0xf0&&id<=0xfa)) return 1; // sonic and energy attacks
            switch(id) {
                case 0x2f: case 0x34: case 0x35: case 0x36: case 0x38: case 0x3c:
                case 0x3f: case 0x40: case 0x4e: case 0x5d: case 0x5e: case 0x5f:
                case 0x7a: case 0x85: case 0x86: case 0x88: case 0x89: case 0x8e:
                case 0x8f: case 0x93: case 0x97: case 0x98: case 0x99: case 0xa2:
                case 0xa6: case 0xac: case 0xad: case 0xd9: case 0xda: case 0xdb:
                case 0xde: case 0xe1: case 0xe4: case 0xe7: case 0xe8: case 0xe9:
                case 0xea: case 0xed: return 1;
                default: return Physical;
            }
        }
        // Keep repeated colors. The original effect samples opaque pixels with replacement.
        readonly Dictionary<long,int[]> pixels=new Dictionary<long,int[]>();
        static long FrameKey(Frame f) { return (long)(ushort)f.X|((long)(ushort)f.Y<<16)|((long)f.W<<32)|((long)f.H<<40); }
        int[] ReadColors(Texture2D atlas,Frame f) {
            int[] data;
            long key=FrameKey(f);
            if(pixels.TryGetValue(key,out data)) return data;
            var colors=new List<int>();
            for(int x=0;x<f.W;x++) for(int y=0;y<f.H;y++) {
                Color32 part=atlas.GetPixel(f.X+x,f.Y+y);
                if(part.a!=0) colors.Add((part.r<<16)|(part.g<<8)|part.b);
            }
            return pixels[key]=colors.ToArray();
        }
        public int[] Colors(Frame frame,Definition def) {
            int[] data;
            return pixels.TryGetValue(FrameKey(frame),out data)?data:def.Palette;
        }
        // Derive an ellipse from opaque texels, including diagonal shafts in square frames.
        // Stored in sprite coordinates with Y down, before the projectile's spin is applied.
        public struct Footprint {
            public float Angle,Stretch,X,Y,Pale;
        }
        readonly Dictionary<long,Footprint> emitters=new Dictionary<long,Footprint>();
        public Footprint LightShape(Frame f) {
            Footprint result;
            emitters.TryGetValue(FrameKey(f),out result);
            return result;
        }
        void CacheLight(Texture2D atlas,Frame f) {
            long key=FrameKey(f);
            if(emitters.ContainsKey(key)) return;
            float xx=0,yy=0,xy=0,sum=0,mx=0,my=0,pale=0;
            for(int y=0;y<f.H;y++) for(int x=0;x<f.W;x++) {
                Color texel=atlas.GetPixel(f.X+x,f.Y+f.H-1-y);
                float a=texel.a;
                // Count bright, low-chroma pixels across the visible frame. A
                // white glint on an otherwise saturated shot is not a white shot.
                pale+=a*Mathf.InverseLerp(.58f,.88f,Mathf.Min(texel.r,Mathf.Min(texel.g,texel.b)));
                mx+=a*x;my+=a*y;sum+=a;
                xx+=a*x*x;yy+=a*y*y;xy+=a*x*y;
            }
            if(sum<1) return;
            mx/=sum;my/=sum;
            xx=xx/sum-mx*mx; yy=yy/sum-my*my; xy=xy/sum-mx*my;
            float d=Mathf.Sqrt((xx-yy)*(xx-yy)+4*xy*xy);
            var result=new Footprint();
            result.Pale=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.65f,pale/sum));
            result.Stretch=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.26f,.92f,d/(.4f+xx+yy)))*Mathf.Clamp01(d/3f);
            result.Angle=.5f*Mathf.Atan2(2*xy,xx-yy);
            result.X=(mx+.5f-f.W*.5f)*.1f;
            result.Y=(my+.5f-f.H*.5f)*.1f;
            emitters[key]=result;
        }
        // The last two rows of lofiChar contain eight older four-direction heroes.
        int vintageX,vintageY,charTop;
        internal Frame IllusionFrame(int index) {
            return new Frame { X=vintageX+8*(index%16),Y=charTop-8*(1+index/16),W=charTop==0?0:8,H=8 };
        }
        public Frame VintageHero(int type,int direction,bool left,Frame fallback) {
            if(vintageY==0) return fallback;
            int group;
            switch(type) {
                case 0x307:group=0;break; // archer
                case 0x31d:group=1;break; // Warrior in grey armor
                case 0x30e:group=2;break; // wizard
                case 0x31e: // Knight has a closed visor, unlike the open-faced Warrior.
                case 0x300: // Use the supplied Rogue cloak instead of the old red hood.
                    Definition hero=Find(type);
                    return hero!=null&&hero.Tiles.Length>0?hero.Tiles[0].Pose(direction,0):fallback;
                case 0x31f:group=5;break; // paladin
                case 0x310:group=6;break; // priest
                default:return fallback;
            }
            int face=direction==0?(left?2:0):direction==1?1:3;
            return new Frame { X=vintageX+32*(group%4)+8*face,Y=vintageY-8*(group/4),W=8,H=8 };
        }
        int maskX,maskY;
        public void RefreshColors(Texture2D atlas) {
            pixels.Clear();emitters.Clear();
            foreach(var entry in definitions) {
                int type=entry.Key;
                Definition d=entry.Value;
                if(d.Tiles.Length==0)continue;
                d.ResetAccent();
                Frame tile=d.Tiles[0];
                if(type>=0&&!d.Dye) {
                    d.Palette=ReadColors(atlas,tile.Pose(0,0));
                    foreach(Frame sheet in d.Tiles) {
                        if(sheet.Rows==0) ReadColors(atlas,sheet);
                        else for(int row=0;row<sheet.Rows;row++) for(int pose=0;pose<=5;pose++)
                            if((sheet.Poses&(1<<(7*row+pose)))!=0) ReadColors(atlas,sheet.Pose(row,pose));
                    }
                }
                Color col=Color.black;
                int samples=0;
                for(int u=0;u<tile.W;u++) {
                    Color part=atlas.GetPixel(tile.X+u,tile.Y+(u*3)%tile.H);
                    if(part.a>.1f) { col+=part;samples++; }
                }
                Color32 pixel=col*(1f/Mathf.Max(1,samples));
                d.Color=samples==0?0xbbbbbb:(pixel.r<<16)|(pixel.g<<8)|pixel.b;
            }
            foreach(int type in shots.Values) {
                Definition bolt=type>=0?Find(type):null;
                if(bolt!=null) foreach(Frame f in bolt.Tiles) CacheLight(atlas,f);
            }
            for(int i=0;i<PlayerMask.Length;i++) PlayerMask[i]=atlas.GetPixel(maskX+i%56,maskY+i/56);
        }
        public void Load(Texture2D atlas,TextAsset pack) {
            if(pack==null) return;
            using(var r=new BinaryReader(new MemoryStream(pack.bytes))) {
                if(r.ReadInt32()!=0x5449444d) { Debug.LogWarning("Refresh the local pack with Tools/ImportArt.ps1."); return; }
                int sheets=r.ReadInt32();
                for(int i=0;i<sheets;i++) {
                    int x=r.ReadInt32(),y=r.ReadInt32(),w=r.ReadInt32(),h=r.ReadInt32();
                    if(x<0 || y<0 || w<=0 || h<=0 || w>atlas.width-x || h>atlas.height-y) throw new IOException("Bad sheet");
                    if(w==128&&h==248) { vintageX=x;vintageY=y+8;charTop=y+h; }
                    byte[] data=r.ReadBytes(w*h*4);
                    Color32[] pixels=new Color32[w*h];
                    for(int j=0,k=0;j<pixels.Length;j++,k+=4)
                        pixels[j]=new Color32(data[k],data[k+1],data[k+2],data[k+3]);
                    atlas.SetPixels32(x,y,w,h,pixels,0);
                }
                int records=r.ReadInt32();
                for(int i=0;i<records;i++) {
                    int type=r.ReadInt32();
                    var d=new Definition { ProjectileEmission=AttackEmission(type) };
                    definitions.Add(type,d);
                    d.Name=r.ReadString();
                    d.Tiles=new Frame[r.ReadInt32()];
                    for(int k=0;k<d.Tiles.Length;k++) d.Tiles[k]=new Frame(r);
                    for(int k=r.ReadInt32();k>0;k--) shots[type*256+r.ReadInt32()]=r.ReadInt32();
                    d.Cap=new Frame(r);
                    d.Size=r.ReadInt32(); d.Correction=r.ReadSingle(); d.Rotation=r.ReadSingle(); d.Tier=r.ReadInt32();
                    d.Cost=r.ReadInt32(); d.Action=r.ReadString();
                    // Generator IDs match the companion name, even where several
                    // unrelated Flash DisplayId entries say "Karate Penguin".
                    const string suffix=" Generator";
                    if(d.Action=="PermaPet"&&d.Name.EndsWith(suffix))
                        d.Name=d.Name.Substring(0,d.Name.Length-suffix.Length);
                    d.Description=r.ReadString(); d.Soulbound=r.ReadBoolean();
                    int effects=r.ReadInt32();
                    if(effects>0) {
                        d.ItemEffects=new string[effects];
                        for(int j=0;j<effects;j++) d.ItemEffects[j]=r.ReadString();
                    }
                    d.Sound=r.ReadString(); d.WeaponSound=r.ReadString(); d.SoundIndex=r.ReadInt32();
                    d.HitSound=r.ReadString(); d.DeathSound=r.ReadString();
                    d.Loot=r.ReadBoolean(); d.ShowName=r.ReadBoolean();
                    d.BloodProbability=r.ReadSingle(); d.BloodColor=r.ReadInt32();
                    d.Dye=r.ReadBoolean();
                    if(d.Dye) { d.Accessory=r.ReadBoolean();d.Fabric=r.ReadInt32(); }
                    d.Ground=r.ReadBoolean(); d.Hidden=r.ReadBoolean();
                    int n=r.ReadInt32();
                    if(n>0) d.Alternatives=new Dictionary<int,Frame>();
                    for(int j=0;j<n;j++) d.Alternatives[r.ReadInt32()]=new Frame(r);
                    int clips=r.ReadInt32();
                    if(clips>0) {
                        d.Clips=new Sequence[clips];
                        for(int j=0;j<clips;j++) d.Clips[j]=new Sequence(r);
                    }
                    d.Connected=r.ReadByte();
                    if(d.Connected!=0) {
                        d.Height=r.ReadSingle(); d.BaseRadius=r.ReadSingle(); d.TopRadius=r.ReadSingle();
                        d.Shapes=new Frame[6];
                        for(int j=0;j<6;j++) d.Shapes[j]=new Frame(r);
                    }
                    if(type<0) {
                        d.Priority=r.ReadInt32(); d.Blend=r.ReadInt32(); d.Sink=r.ReadBoolean();
                        d.Motion=new TileScroll(r); d.Overlay=new TileScroll(r);
                        d.OffsetX=r.ReadSingle();d.OffsetY=r.ReadSingle();d.RandomOffset=r.ReadBoolean();
                    }
                    int prereqs=r.ReadInt32();
                    if(prereqs>0) {
                        d.Prerequisites=new int[prereqs*2];
                        for(int j=0;j<prereqs*2;j++) d.Prerequisites[j]=r.ReadInt32();
                    }
                }
                PlayerX=r.ReadInt32();PlayerY=r.ReadInt32();
                maskX=r.ReadInt32();maskY=r.ReadInt32();
                PlayerMask=new Color32[56*360];
                RefreshColors(atlas);
                for(int i=r.ReadInt32();i>0;i--) {
                    int code=r.ReadInt32();
                    Cloth[code]=new Frame { X=r.ReadInt32(),Y=r.ReadInt32(),W=5,H=5 };
                }
                uiX=r.ReadInt32(); uiY=r.ReadInt32();
                objX=r.ReadInt32(); objTop=r.ReadInt32();
                smallX=r.ReadInt32(); smallY=r.ReadInt32();
                for(int j=0;j<Masks.Length;j++) Masks[j]=new Vector2(r.ReadInt32(),r.ReadInt32());
                // Packs from before the Workshop update end just after the masks.
                while(r.BaseStream.Position<r.BaseStream.Length){
                    Definition wall=Find(r.ReadInt32());int count=r.ReadInt32();
                    if(wall==null||count<1||count>256)throw new IOException("Invalid top texture list");
                    wall.Tops=new Frame[count];
                    for(int k=0;k<count;k++)wall.Tops[k]=new Frame(r);
                    wall.Cap=wall.Tops[0];
                }
                Debug.Log("TIDE art: "+sheets+" sheets, "+records+" definitions, "+shots.Count+" projectile references");
            }
        }
    }
}
