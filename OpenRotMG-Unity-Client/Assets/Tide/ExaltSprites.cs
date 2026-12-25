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
            Solo();
            freezeScene=true;
            int[] items={0xa31,0xad7,0xb25,0xc09,0xc1e};
            for(int i=0;i<items.Length;i++)island.Me.Stat[12+i]=items[i];
            yield return null;yield return new WaitForEndOfFrame();Capture("ExaltOff");
            options.Values[Options.Exalt]=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("ExaltOn");
            if(!c.ExaltActive||AtlasFingerprint()==hash)throw new System.InvalidOperationException("Missing sprite changes");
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
