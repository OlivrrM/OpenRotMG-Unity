using System.IO;
using UnityEngine;

namespace Tide {
#if UNITY_STANDALONE_WIN
    public sealed partial class Harbour {
        uint AtlasFingerprint() {
            uint value=2166136261;
            unchecked {
                foreach(Color32 p in c.Sheet.GetPixels32())value=(value^(uint)(p.a<<24|p.r<<16|p.g<<8|p.b))*16777619;
            }
            return value;
        }
        uint[] PlayerFrames() {
            var hashes=new System.Collections.Generic.List<uint>();
            foreach(int type in classes) {
                Frame sheet=c.Catalog.Find(type).Tiles[0];
                for(int dir=0;dir<3;dir++)for(int step=0;step<=5;step++) {
                    if((sheet.Poses&(1<<(dir*7+step)))==0)continue;
                    Frame f=sheet.Pose(dir,step);
                    uint hash=2166136261;
                    for(int y=0;y<f.H;y++)for(int x=0;x<f.W;x++) {
                        Color32 pixel=c.Sheet.GetPixel(f.X+x,f.Y+y);
                        unchecked {hash=(hash^(uint)(pixel.a<<24|pixel.r<<16|pixel.g<<8|pixel.b))*16777619;}
                    }
                    hashes.Add(hash);
                }
            }
            return hashes.ToArray();
        }
        System.Collections.IEnumerator ReviewExalt() {
            var p=new Profile {Temporary=true};
            if(!Profile.ReadFlags("-2147483648",out p.Flags)||new Options(p).Enabled(Options.Exalt))
                throw new System.InvalidOperationException("Old menu bit leaked into Exalt Sprites");
            var o=new Options(p);
            o.Toggle(Options.Exalt);
            if(!Profile.ReadFlags(p.Flags.ToString(),out p.Flags)||!new Options(p).Enabled(Options.Exalt)||
                !new Options(p).Enabled(Options.LegacyMenus)||new Options(p).Enabled(0))
                throw new System.InvalidOperationException("Sprite setting did not round-trip independently");
            yield return null;
            uint hash=AtlasFingerprint();
            uint[] classic=PlayerFrames();
            Solo();
            freezeScene=true;
            int[] items={0xa31,0xad7,0xb25,0xc09,0xc1e};
            for(int i=0;i<items.Length;i++)island.Me.Stat[12+i]=items[i];
            yield return null;yield return new WaitForEndOfFrame();Capture("ExaltOff");
            options.Values[Options.Exalt]=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("ExaltOn");
            if(!c.ExaltActive||AtlasFingerprint()==hash)throw new System.InvalidOperationException("Missing sprite changes");
            uint[] swapped=PlayerFrames();
            int changed=0;
            for(int i=0;i<swapped.Length;i++)if(swapped[i]!=classic[i])changed++;
            Debug.Log("TIDE Exalt player frames "+changed+"/"+classic.Length);
            // Exercise the normal world renderer, including mirrored long weapons and dyes.
            var hero=island.Me;
            island.Actors.Clear();island.Actors.Add(hero.Id,hero);island.Quest=-1;
            controls.Rotation=0;
            for(int j=0;j<classes.Length;j++) {
                var a=new Net.Actor(4000+j,classes[j],types.Get(classes[j]));
                a.Place(hero.X+2*(j%5-2)+(j>=10?2:0),hero.Y+(j/5-1)*2.1f-1);
                a.FaceX=1;island.Actors.Add(a.Id,a);
            }
            yield return null;yield return new WaitForEndOfFrame();Capture("ExaltClasses");
            foreach(var a in island.Actors.Values) {
                a.Aim(Mathf.PI,.4f);a.Attack=.1f;
                if(a!=hero){a.Stat[32]=0x0143bcae;a.Stat[33]=0x01e1682d;}
            }
            yield return null;yield return new WaitForEndOfFrame();Capture("ExaltDyes");
            options.Values[0]=!c.Compact;
            Go(Page.Options);optionsTab=3;selected=System.Array.IndexOf(rows[3],-1-Options.Exalt);
            yield return null;yield return new WaitForEndOfFrame();Capture("ExaltOptions");
            options.Values[Options.Exalt]=false;
            yield return null;
            if(c.ExaltActive||AtlasFingerprint()!=hash)throw new System.InvalidOperationException("Classic atlas changed");
            options.Values[0]=false;optionsTab=0;freezeScene=false;Title();
            Debug.Log("TIDE Exalt atlas restored and profile checks passed");
        }
    }
#endif
    public sealed partial class Canvas2D {
        TextAsset exaltPack;
        public bool HasExalt { get { return exaltPack!=null; } }
        public bool ExaltActive { get; private set; }

        // Apply the same sparse difference in either direction. Work on a copy
        // and check both ends before uploading, so a stale import can't corrupt
        // a world in progress. No second atlas is retained between switches.
        internal static int SwapPixels(byte[] bytes,Color32[] buffer,bool enable) {
            using(var r=new BinaryReader(new MemoryStream(bytes))) {
                if(r.ReadInt32()!=0x31545845)throw new IOException("Unknown sprite pack");
                int total=r.ReadInt32(),remaining=total,end=0;
                uint classic=r.ReadUInt32(),exalt=r.ReadUInt32();
                uint from=2166136261,to=2166136261;
                if(total<=0||total>2048*1024||buffer.Length<2048*1024)throw new IOException("Invalid sprite pack size");
                while(remaining>0) {
                    int start=r.ReadInt32(),length=r.ReadUInt16();
                    if(start<end||length==0||length>remaining||start>2048*1024-length)
                        throw new IOException("Invalid sprite region");
                    end=start+length;
                    remaining-=length;
                    unchecked {
                        for(int i=start;i<end;i++) {
                            Color32 c=buffer[i];
                            uint before=(uint)(c.a<<24|c.r<<16|c.g<<8|c.b),after=before^r.ReadUInt32();
                            from=(from^before)*16777619;
                            to=(to^after)*16777619;
                            buffer[i]=new Color32((byte)(after>>16),(byte)(after>>8),(byte)after,(byte)(after>>24));
                        }
                    }
                }
                if(r.BaseStream.Position!=bytes.Length||from!=(enable?classic:exalt)||to!=(enable?exalt:classic))
                    throw new IOException("Sprite pack does not match the current atlas");
                return total;
            }
        }

        public void SetExalt(bool enable) {
            if(ExaltActive==enable||!HasExalt)return;
            Color32[] data=atlas.GetPixels32();
            int changed;
            try {
                changed=SwapPixels(exaltPack.bytes,data,enable);
            } catch(IOException error) {
                Debug.LogWarning("Exalt Sprites unavailable. "+error.Message);
                exaltPack=null;
                return;
            }
            atlas.SetPixels32(data);
            Catalog.RefreshColors(atlas);
            if(!Compact) BakeMaterials(data);
            atlas.Apply(false,false);
            ExaltActive=enable;
            Debug.Log("TIDE Exalt Sprites "+(enable?"on":"off")+" ("+changed+" pixels)");
        }
    }
}
