#if !UNITY_XBOX360
using UnityEngine;
using System;
using System.Collections.Generic;
using Tide.Net;
using Types=Tide.Net.Types;
namespace Tide {
    public sealed partial class Canvas2D {
        public Texture2D Sheet { get{return atlas;} }
        // The last two empty rows below the interface sheets hold 34 independent 34px cells.
        static Frame Region(int slot,int side,int frame) {
            return new Frame{X=slot*36+1+(frame%2)*17,Y=986+(frame/2)*17,W=side,H=side};
        }
        public static Frame ArtFrame(Adventure a,int index,float clock) {
            var f=a.Art[index];return Region(index,f.Side,f.Index(clock));
        }
        public static Color32[] ColorsOf(int[] pixels,int n){
            var result=new Color32[n*n];
            for(int i=0;i<result.Length;i++) {
                int v=pixels[i]-1;
                if(v>=0)result[i%n+(n-1-i/n)*n]=new Color32((byte)(v>>16),(byte)(v>>8),(byte)v,255);
            }
            return result;
        }
        public void Upload(Adventure a) {
            if(atlas.width<1280)throw new FormatException("Install the supplied game art to play custom maps.");
            for(int i=0;i<a.Art.Count;i++){
                var f=a.Art[i];
                for(int j=0;j<f.Frames.Count;j++){
                    var r=Region(i,f.Side,j);
                    atlas.SetPixels32(r.X,r.Y,r.W,r.H,ColorsOf(f.Frames[j],r.W),0);
                }
            }
            if(a.Art.Count>0)atlas.Apply(false,false);
        }
    }
    public sealed partial class RealmArt {
        readonly Dictionary<int,Definition> workShots=new Dictionary<int,Definition>();
        public IEnumerable<int> WorkshopIds {get{return definitions.Keys;}}
        public void Install(Adventure a,bool add) {
            workShots.Clear();
            for(int i=0;i<a.Art.Count;i++){
                var f=a.Art[i];if(f.Style!=2)continue;
                if(add) Cloth[f.Code(i)]=Canvas2D.ArtFrame(a,i,0);
                else Cloth.Remove(f.Code(i));
            }
            for(int i=0;i<a.Designs.Count;i++){
                var p=a.Designs[i];int id=Adventure.First+i;
                if(!add){definitions.Remove(id);continue;}
                var d=Find(p.Source).Clone();d.Name=p.Name;d.Description=p.Info;
                d.Tier=p.Values[22];d.Cost=p.Values[7];
                d.ItemEffects=new string[]{"Damage: "+p.Values[0],"Shots: "+p.Values[1],Adventure.Effects[p.Values[9]]};
                if(p.Art>=0) {d.Clips=null;d.Tiles=new Frame[]{Canvas2D.ArtFrame(a,p.Art,0)};d.Alternatives=null;}
                definitions.Add(id,d);
                var missile=Projectile(p.Source,0);
                if(p.Values[23]>=0){
                    missile=new Definition {Tiles=new Frame[]{Canvas2D.ArtFrame(a,p.Values[23],0)},Size=100,Color=0xffcc66};
                }
                workShots[id]=missile;
            }
        }
    }
    public sealed partial class Harbour {
        Studio studio;
        bool testing,editingMap;
        Types liveTypes;
        Painter livePainter;
        void OpenStudio(){
            if(studio==null)studio=new Studio(c,types);
#if UNITY_WEBGL && !UNITY_EDITOR
            Application.ExternalCall("workshopTarget",gameObject.name);
#endif
            editingMap=true;c.Sheet.filterMode=FilterMode.Point;Cursor.visible=true;
        }
        void EndTest(string message){
            Disconnect();StopLocal();
            c.Catalog.Install(studio.Doc,false);
            painter=livePainter;types=liveTypes;testing=false;
            Go(Page.Title);OpenStudio();studio.Notify(message);
        }
        bool WorkshopUpdate(){
            if(testing){
                if(Input.GetKeyDown(KeyCode.F5)||page==Page.Title||Input.GetKeyDown(KeyCode.Escape)&&page==Page.Playing){
                    EndTest("Back in the editor. Playtest changes were discarded.");return true;
                }
                return false;
            }
            if(!editingMap&&page==Page.Title&&!review&&Input.GetKeyDown(KeyCode.F2))OpenStudio();
            if(!editingMap)return false;
            if(studio.Close){
                studio.Close=false;editingMap=false;c.Sheet.filterMode=FilterMode.Bilinear;Go(Page.Title);return true;
            }
            if(studio.RunRoom>=0){
                int start=studio.RunRoom;studio.RunRoom=-1;
                liveTypes=types;livePainter=painter;
                try {
                    var doc=Adventure.Decode(studio.Doc.Encode());
                    var data=new WorldPack(Resources.Load<TextAsset>("PortableWorld").bytes);
                    var sandbox=new Types(Resources.Load<TextAsset>("Types").bytes);
                    sandbox.Custom(doc,data);
                    var test=new Island(sandbox,data,doc,start);
                    Disconnect();StopLocal();types=sandbox;
                    c.Upload(doc);c.Catalog.Install(doc,true);c.Sheet.filterMode=FilterMode.Bilinear;
                    painter=new Painter(c,types);world=island=test;world.Sound=sounds.Cue;
                    testing=true;editingMap=false;Go(Page.Playing);
                }catch(Exception ex){EndTest("Cannot play. "+ex.Message);}
            }
            return true;
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        System.IO.MemoryStream incoming;
        bool imageImport;
        [UnityEngine.Scripting.Preserve]
        public void WorkshopRead(string chunk){
            if(!editingMap)return;
            try{
                if(chunk=="png"||chunk=="realm"){incoming=new System.IO.MemoryStream();imageImport=chunk=="png";return;}
                if(incoming==null)return;
                if(chunk=="end"){studio.Read(incoming.ToArray(),imageImport);incoming.Dispose();incoming=null;return;}
                byte[] bytes=Convert.FromBase64String(chunk);
                if(incoming.Length+bytes.Length>Adventure.MaxBytes)throw new FormatException();
                incoming.Write(bytes,0,bytes.Length);
            }catch(Exception){incoming=null;studio.Notify("File too large or invalid.");}
        }
#endif
        void OnGUI(){
            if(c==null||!editingMap&&(review||page!=Page.Title||testing||profile.Loading))return;
            var old=GUI.matrix;
            float k=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            if(editingMap&&Event.current.type==EventType.Repaint)Studio.Box(0,0,Screen.width,Screen.height,0x171717);
            GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1280*k)*.5f,(Screen.height-720*k)*.5f,0),Quaternion.identity,Vector3.one*k);
            Studio.Display=c;
            if(editingMap)studio.Draw();
            else if(Studio.Btn(1124,12,144,38,"Workshop   F2",0x363636))OpenStudio();
            GUI.matrix=old;
        }
    }
}
#endif
