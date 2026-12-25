#if !UNITY_XBOX360
using System;
using System.Collections.Generic;
using UnityEngine;
using Tide.Net;
using Stamp=Tide.Net.Adventure.Stamp;
using Zone=Tide.Net.Adventure.Zone;
using Design=Tide.Net.Adventure.Design;
using Artwork=Tide.Net.Adventure.Artwork;
namespace Tide {
    internal sealed partial class Studio {
        const int TransferMax=Adventure.MaxBytes;
        string folder { get{return System.IO.Path.Combine(Application.persistentDataPath,"Workshop");}}
        string[] files=new string[0];
        int fileStart;
        bool images;
        static string SafeName(string s){
            var name="";foreach(char c in s)if(name.Length<48&&(Char.IsLetterOrDigit(c)||c=='-'||c=='_'))name+=c;
            return "Map-"+(name.Length>0?name:"Untitled");
        }
        void Write(string name,string ext,byte[] bytes){
            string file=SafeName(name)+ext;
#if UNITY_WEBGL && !UNITY_EDITOR
            Application.ExternalCall("workshopStart",file);
            for(int i=0;i<bytes.Length;i+=12288)
                Application.ExternalCall("workshopPart",Convert.ToBase64String(bytes,i,Math.Min(12288,bytes.Length-i)));
            Application.ExternalCall("workshopEnd");
            Notify("Download requested for "+file);
#else
            System.IO.Directory.CreateDirectory(folder);
            var path=System.IO.Path.Combine(folder,file);
            for(int n=2;System.IO.File.Exists(path);n++)
                path=System.IO.Path.Combine(folder,SafeName(name)+"-"+n+ext);
            using(var stream=System.IO.File.Open(path,System.IO.FileMode.CreateNew,System.IO.FileAccess.Write))stream.Write(bytes,0,bytes.Length);
            Refresh(ext==".png");
            Notify("Saved "+System.IO.Path.GetFileName(path)+" in Workshop.");
#endif
        }
        void Png(){
            try{
                var temp=new Texture2D(A.Side,A.Side,TextureFormat.RGBA32,false);
                try{temp.SetPixels32(Canvas2D.ColorsOf(A.Frames[frame],A.Side));temp.Apply();Write(A.Name,".png",temp.EncodeToPNG());}
                finally{UnityEngine.Object.Destroy(temp);}
            }catch(Exception e){Notify(e.Message);}
        }
        void SaveBundle(){
            try{byte[] bytes=Doc.Encode();Adventure.Decode(bytes);Write(Doc.Name,".realm",bytes);}catch(Exception e){Notify(e.Message);}
        }
        public void Read(byte[] bytes,bool png){
            try{
                if(png){
                    if(bytes.Length<33||bytes.Length>131072||Doc.Art.Count>=Adventure.MaxArt)throw new FormatException("Use a small PNG and a free drawing slot.");
                    for(int i=0;i<16;i++)if(bytes[i]!=new byte[]{137,80,78,71,13,10,26,10,0,0,0,13,73,72,68,82}[i])throw new FormatException("Choose a PNG.");
                    int n=bytes[19];if(bytes[16]+bytes[17]+bytes[18]+bytes[20]+bytes[21]+bytes[22]!=0||bytes[23]!=n||Array.IndexOf(sideOptions,n)<0||mode==1&&n!=8)
                        throw new FormatException("Use a square PNG, 4, 8, 16 or 32 pixels. Tiles must be 8 px.");
                    var t=new Texture2D(2,2,TextureFormat.RGBA32,false);
                    try{
                        if(!t.LoadImage(bytes)||t.width!=n||t.height!=n)throw new FormatException("Cannot read PNG.");
                        var p=t.GetPixels32();NewArt(mode,n);
                        for(int i=0;i<p.Length;i++)if(p[i].a>=128)A.Frames[0][i%n+(n-1-i/n)*n]=1+p[i].r*65536+p[i].g*256+p[i].b;
                        Page(1);
                    }finally{UnityEngine.Object.Destroy(t);}
                }else{
                    Adventure a=Adventure.Decode(bytes);
                    Remember();Doc=a;room=Doc.Start;ResetSelection();Page(0);Center();
                    Notify("Loaded "+a.Name+". Press F5 to play.");
                }
            }catch(Exception e){Notify("Import failed. "+e.Message);}
        }
        void Refresh(bool png){
            images=png;fileStart=0;
#if !UNITY_WEBGL || UNITY_EDITOR
            try{
                System.IO.Directory.CreateDirectory(folder);files=System.IO.Directory.GetFiles(folder,png?"*.png":"*.realm");
                Array.Sort(files,(a,b)=>System.IO.File.GetLastWriteTimeUtc(b).CompareTo(System.IO.File.GetLastWriteTimeUtc(a)));
            }catch(Exception ex){Notify(ex.Message);}
#endif
        }
        void Browse(bool png){
#if UNITY_WEBGL && !UNITY_EDITOR
            Application.ExternalCall("workshopOpen",png?1:0);
#else
            Page(4);Refresh(png);
#endif
        }
        void Files(){
            Box(23,86,566,575,Panel);Box(603,86,652,575,Panel);
            Heading(50,105,"SHARE AN ADVENTURE");T(50,147,494,Doc.Name,Ink,23,true);
            T(50,192,500,Doc.Rooms.Count+" rooms    /    "+Doc.Art.Count+" drawings    /    "+Doc.Designs.Count+" designs",Muted);
            if(Btn(50,238,507,48,"Export everything   .realm",On))SaveBundle();
            T(50,299,517,"Send this file to a friend. They can open it in Files and",Muted);
            T(50,324,517,"press F5 to play, or change anything in the project.",Muted);
            Heading(50,384,"SERVER MAP   /   "+Z.Name);
            if(Btn(50,426,507,44,"Export current room   .wmap")){
                try{Write(Z.Name,".wmap",Doc.MapBytes(room,art.Label));}catch(Exception e){Notify(e.Message);}
            }
            T(50,492,510,"Includes terrain, spawn and one object per cell.",Muted);
            T(50,517,510,"Encounters take priority over scenery. Custom art and",Muted);
            T(50,542,510,"designs use their base IDs. Scripts, loot and portal links",Muted);
            T(50,567,510,"only travel in a .realm file.",Muted);
            Heading(631,105,"OPEN OR CREATE");
            if(Btn(631,148,187,41,"Open .realm",On))Browse(false);
            if(Btn(826,148,188,41,"Blank project")){
                Remember();Doc=new Adventure{Name="Untitled"};Doc.Rooms.Add(Adventure.Generate("Meadow",48,40,0,0));room=0;ResetSelection();Center();Page(0);
            }
            if(Btn(1022,148,201,41,"Example adventure")){Remember();Doc=Adventure.Showcase();room=0;ResetSelection();Center();Page(0);}
#if UNITY_WEBGL && !UNITY_EDITOR
            T(631,241,570,"Open a file from your computer. Export before leaving this page.",Muted);
            T(631,285,570,"PNG import and export are available under Pixels.",Muted);
#else
            T(631,203,570,"Copy files here, then press Open .realm or Load PNG to refresh.",Muted);
            T(631,234,586,folder,Gold,13);
#if UNITY_STANDALONE
            if(Btn(631,273,210,37,"Open folder"))Application.OpenURL(new Uri(folder).AbsoluteUri);
#endif
            if(Btn(850,273,191,37,"Refresh list"))Refresh(images);
            Heading(1058,277,images?"PNG IMAGES":"ADVENTURES");
            for(int i=0;i<6&&fileStart+i<files.Length;i++){
                string path=files[fileStart+i];
                if(Btn(631,325+i*44,591,39,System.IO.Path.GetFileName(path),BG)){
                    try{
                        if(new System.IO.FileInfo(path).Length>(images?131072:TransferMax))throw new FormatException("File too large.");
                        Read(System.IO.File.ReadAllBytes(path),images);return;
                    }catch(Exception e){Notify(e.Message);}
                }
            }
            fileStart=Pager(632,610,590,fileStart,files.Length,6,true);
#endif
        }
    }
}
#endif
