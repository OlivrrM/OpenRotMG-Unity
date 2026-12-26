using UnityEngine;
using System.Collections.Generic;

namespace Tide {
    // 640 x 360 logical pixels. All terrain, actors and interface share one point-filtered atlas.
    public sealed partial class Canvas2D {
        const int Step=20, MaxQuads=12200;
        readonly float unitX,unitY;
        public readonly RealmArt Catalog=new RealmArt();
        readonly Mesh mesh=new Mesh();
        readonly Material mat;
        readonly Texture2D atlas;
        readonly Vector3[] vertices=new Vector3[MaxQuads*4];
        readonly Vector2[] uv=new Vector2[MaxQuads*4], modes=new Vector2[MaxQuads*4];
        readonly Vector2[] origins=new Vector2[MaxQuads*4],spans=new Vector2[MaxQuads*4];
        readonly Color32[] colors=new Color32[MaxQuads*4];
        readonly Dictionary<int,int> replacements=new Dictionary<int,int>();
        int count,last;
        public bool Wide,TouchRails,Compact;
        public int QuadCount { get { return count/4; } }
        public bool HasSurfaceSpace { get { return count<vertices.Length; } }
        public const int Ink=0x101929, Paper=0xfff2cd, Mist=0x95b9c2, Mint=0x60f0cb, Gold=0xffbc60, Coral=0xff7469, Panel=0x182941;
        public const int Fox=100,Bug=101,Wing=102,King=103,Tree=104,Stone=105,Light=106,Bloom=107,
            Gate=108,Box=109,Friend=110,Wall=111,Grass=112,Sand=113,Water=114,Path=115,Pave=116,Orb=117,Star=118;
        public Canvas2D(GameObject root) {
            var pack=Resources.Load<TextAsset>("SuppliedArt");
            var ui=Resources.Load<TextAsset>("SuppliedUI");
            atlas=new Texture2D(pack==null&&ui==null?512:2048,ui!=null?2048:pack==null?512:1024,TextureFormat.RGBA32,false);
            unitX=1f/atlas.width; unitY=1f/atlas.height;
            atlas.filterMode=FilterMode.Bilinear; atlas.wrapMode=TextureWrapMode.Clamp; atlas.anisoLevel=0;
            atlas.SetPixels32(0,0,512,512,new Color32[512*512],0);
            Paint(0,0,0,0xffffff);
            Alphabet(); Art(); FameInsignia();LoadGrave();
            if(pack==null) Packs();
            else {
                Catalog.Load(atlas,pack); Resources.UnloadAsset(pack);
                if(Options.ExaltAvailable) exaltPack=Resources.Load<TextAsset>("SuppliedExalt");
                if(exaltPack!=null&&exaltPack.bytes.Length<=16)exaltPack=null;
            }
            if(ui!=null) { LoadScreen(ui); Resources.UnloadAsset(ui); }
            // An eight-pixel bronze compass with a north-east ember and a turquoise dial.
            string[] dial={"...44...","..43345.",".4311554","43115514","43152114",".452214.","..4334..","...44..."};
            int[] swatch={0,0x153447,0x39c4b5,0xf6b34a,0x874626,0xffec81};
            for(int y=0;y<8;y++) for(int x=0;x<8;x++)
                if(dial[y][x]!='.') Paint(119,x,y,swatch[dial[y][x]-'0']);
            Catalog.CompassArt(new Frame { X=19*Step+2,Y=4*Step+10,W=8,H=8 });
            Shader coast=Resources.Load<Shader>("Tide");
#if UNITY_WEBGL && !UNITY_EDITOR
            // WebGL 1 can run the full shader through extensions even when
            // Unity reports a lower shader level. Let the shader decide.
            Compact=coast==null||!coast.isSupported;
#elif UNITY_ANDROID && !UNITY_EDITOR
            Compact=SystemInfo.graphicsShaderLevel<30||!coast.isSupported;
#elif UNITY_STANDALONE_WIN && !UNITY_EDITOR
            Compact=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-tide-compact")>=0;
#endif
            mat=new Material(Compact?Resources.Load<Shader>("TideCompact"):coast); mat.mainTexture=atlas;
            if(!Compact) BakeSurfaces();
#if UNITY_XBOX360
            atlas.Apply(false,!HasExalt);
#else
            atlas.Apply(false,false);
#endif
            groundPass=new Material(mat);groundPass.EnableKeyword("TIDE_FLOOR");groundPass.renderQueue=2998;
            castPass=new Material(mat);castPass.EnableKeyword("TIDE_CAST");castPass.renderQueue=2999;
            if(!Compact) {
                // Unity 5 material copies omit uniforms outside the Properties block.
                groundPass.SetTexture("_Surface",materialAtlas);
                groundPass.SetFloat("_MaterialScale",atlas.height/(float)materialAtlas.height);
                groundPass.SetTexture("_Bank",bankMap);
                groundPass.SetTexture("_Terrain",waterMask);castPass.SetTexture("_Terrain",waterMask);
                groundPass.SetTexture("_Ripples",ripples);castPass.SetTexture("_Ripples",ripples);
            }
            mesh.MarkDynamic(); mesh.vertices=vertices; mesh.subMeshCount=3;
            root.AddComponent<MeshFilter>().sharedMesh=mesh;
            root.AddComponent<MeshRenderer>().sharedMaterials=new Material[]{groundPass,castPass,mat};
        }
        void Packs() {
            TextAsset manifest=Resources.Load<TextAsset>("ArtPack");
            if(manifest==null) return;
            int slot=140;
            foreach(string row in manifest.text.Split('\n')) {
                string[] cells=row.Trim().Split(',');
                if(cells.Length!=2 || slot>=625) continue;
                int type;
                if(!int.TryParse(cells[0],out type)) continue;
                Texture2D t=Resources.Load<Texture2D>(cells[1]);
                if(t==null || (t.width!=8 && t.width!=16) || t.height!=t.width) continue;
                try {
                    for(int y=0;y<16;y++) for(int x=0;x<16;x++)
                        atlas.SetPixel(slot%25*Step+2+x,slot/25*Step+2+y,t.GetPixel(x*t.width/16,y*t.height/16));
                    replacements[type]=slot++;
                } catch(UnityException) { Debug.LogWarning("Enable Read/Write on "+cells[1]); }
            }
        }
        public int ArtFor(int type,int fallback) { int code; return replacements.TryGetValue(type,out code)?code:fallback; }
        readonly Material groundPass,castPass;
        public void SpriteStyle(bool outlines,bool glow) {
            mat.SetVector("_SpriteOptions",new Vector4(outlines?0:1,glow?0:1,0,0));
        }
        public void FadeFrom(int first,int opacity) {
            if(opacity==255) return;
            for(int j=first*4;j<count;j++) colors[j].a=(byte)(colors[j].a*opacity/255);
        }
        readonly int[][] ranges=new int[3][];
        int groundEnd,effectsEnd;
        public void StartProjection() { groundEnd=count; }
        public void EndProjection() { effectsEnd=count; }
        void Batch(int group,int start,int end) {
            int length=(end-start)/4*6;
            int[] indices=ranges[group];
            if(indices==null||indices.Length<length)
                ranges[group]=indices=new int[Mathf.Max(6,Mathf.NextPowerOfTwo(length/6)*6)];
            for(int b=start,k=0;b<end;b+=4,k+=6) {
                indices[k]=b; indices[k+1]=b+1; indices[k+2]=b+2;
                indices[k+3]=b; indices[k+4]=b+2; indices[k+5]=b+3;
            }
            System.Array.Clear(indices,length,indices.Length-length);
            mesh.SetTriangles(indices,group,false);
        }
        public void Finish(bool lit,Vector4 lamp,Vector4 beacon,Vector4 fire) {
            mat.SetFloat("_StageEdge",Wide||TouchRails?0:80);TouchRails=false;
            if(groundEnd!=0) {
                groundPass.SetFloat("_StageEdge",Wide?0:80);castPass.SetFloat("_StageEdge",Wide?0:80);
                groundPass.mainTexture=selectorFrame?selector:atlas;
                groundPass.SetFloat("_Lit",selectorFrame?0:1);groundPass.SetVector("_Lamp",lamp);
                groundPass.SetVector("_Beacon",beacon);groundPass.SetVector("_Fire",fire);
            }
            for(int i=count;i<last;i++) vertices[i]=Vector3.zero;
            mesh.vertices=vertices; mesh.uv=uv; mesh.uv2=modes; mesh.uv3=origins; mesh.uv4=spans; mesh.colors32=colors;
            Batch(0,0,groundEnd);Batch(1,groundEnd,effectsEnd);Batch(2,effectsEnd,count);
            groundEnd=effectsEnd=0;selectorFrame=false;
            mesh.bounds=new Bounds(new Vector3(320,180,600),new Vector3(700,400,1500));
            mat.SetFloat("_Lit",lit?1:0); mat.SetVector("_Lamp",lamp);
            mat.SetVector("_Beacon",beacon); mat.SetVector("_Fire",fire);
            last=count; count=0;
        }
        public void Dispose() {
            ReleaseSelector();
            Object.Destroy(groundPass);Object.Destroy(castPass);
            if(wakes!=null) Object.Destroy(wakes);
            Object.Destroy(materialAtlas); Object.Destroy(waterMask); Object.Destroy(bankMap); Object.Destroy(ripples);
            if(radar!=null) Object.Destroy(radar);
            Object.Destroy(mesh); Object.Destroy(mat); Object.Destroy(atlas);
        }
        static Color32 ColorOf(int col,int alpha) { return new Color32((byte)(col>>16),(byte)(col>>8),(byte)col,(byte)alpha); }
        void Paint(int slot,int x,int y,int color) {
            atlas.SetPixel(slot%25*Step+x+2,slot/25*Step+2+15-y,ColorOf(color,255));
        }
        public void BoxAt(float x,float y,float w,float h,int color,int alpha=255,int mode=0) {
            Quad(0,x,y,w,h,color,alpha,mode,false,false,1,1);
        }
        public void Sprite(int slot,float x,float y,float size,int mode=4,bool flip=false,int tint=0xffffff,int alpha=255,bool reflect=false) {
            Quad(slot,x,y,size,size,tint,alpha,mode,flip,reflect,16,16);
        }
        void Quad(int slot,float x,float y,float w,float h,int tint,int alpha,int mode,bool flip,bool reflect,int tw,int th) {
            Region(slot%25*Step+2,slot/25*Step+18,tw,th,x,y,w,h,tint,alpha,mode,flip,reflect,0);
        }
        public void Draw(Frame f,float x,float y,float w,float h,int mode=0,bool flip=false,int tint=0xffffff,int alpha=255,bool reflect=false,float rotation=0) {
            if(f.W==0) return;
            Region(f.X,f.Y+f.H,f.W,f.H,x,y,w,h,tint,alpha,mode,flip,reflect,rotation);
        }
        public void Icon(int type,float x,float y,float size,int fallback=Box) {
            Definition d=Catalog.Find(type);
            if(d==null || d.Tiles.Length==0) { Sprite(fallback,x,y,size,0); return; }
            Frame f=ClassFrame(type,d.Tiles[0].Pose(0,0));
            Outline(f,x,y,size,size);
        }
        void Region(int tx,int ty,int tw,int th,float x,float y,float w,float h,int tint,int alpha,int mode,bool flip,bool reflect,float rotation) {
            if(count>=vertices.Length||w<=0||h<=0||x+w<0||x>=640||y+h<0||y>=360) return;
            int i=count; count+=4;
            float l=x,t=360-y,r=l+w,b=t-h;
            vertices[i]=new Vector3(l,t,Depth); vertices[i+1]=new Vector3(r,t,Depth);
            vertices[i+2]=new Vector3(r,b,Depth); vertices[i+3]=new Vector3(l,b,Depth);
            if(rotation!=0) {
                float co=Mathf.Cos(rotation),si=Mathf.Sin(rotation),cx=(l+r)*.5f,cy=(t+b)*.5f;
                for(int k=i;k<i+4;k++) {
                    float dx=vertices[k].x-cx,dy=vertices[k].y-cy;
                    vertices[k]=new Vector3(cx+co*dx+si*dy,cy-si*dx+co*dy,Depth);
                }
            }
            float inset=mode==6?0f:.13f;
            float u=(tx+inset)*unitX,v=(ty-inset)*unitY;
            float du=(tw-inset*2)*unitX,dv=(th-inset*2)*unitY;
            if(flip) { u+=du; du=-du; }
            if(reflect) { v-=dv; dv=-dv; }
            uv[i]=new Vector2(u,v); uv[i+1]=new Vector2(u+du,v);
            uv[i+2]=new Vector2(u+du,v-dv); uv[i+3]=new Vector2(u,v-dv);
            var m=new Vector2(mode,0); var c=ColorOf(tint,alpha);
            for(int k=i;k<i+4;k++) { colors[k]=c; modes[k]=m; }
            if(reflect) {
                modes[i].y=modes[i+3].y=-1;
                modes[i+1].y=modes[i+2].y=1;
            }
        }
        public static int Length(string text,int scale) { return (text.Length*6-1)*scale; }
        void PixelText(string s,float x,float y,int scale,int color,bool center=false,int limit=100) {
            if(s==null) return;
            int n=Mathf.Min(s.Length,limit);
            if(center) x-=(n*6-1)*scale*.5f;
            for(int j=0;j<n;j++) {
                int letter=char.ToUpperInvariant(s[j]);
                if(letter<32||letter>95) letter=63;
                if(letter!=32) Quad(letter,x+j*scale*6,y,5*scale,7*scale,color,255,0,false,false,5,7);
            }
        }
        // Dedicated lower-case shapes for the product name. HUD labels stay uppercase.
        const string Lowercase="penotiy";
        public void Wordmark(float cx,float y) {
            string name=Harbour.GameName;
            const float dx=2.5f,dy=3.5f;
            float start=cx-(name.Length*6-1)*dx*.5f;
            for(int i=0;i<name.Length;i++) {
                int small=Lowercase.IndexOf(name[i]);
                int slot=small<0?(int)name[i]:120+small;
                int color=name[i]=='-'?Gold:i<9?Paper:Mint;
                float px=start+i*6*dx;
                int height=name[i]=='p'||name[i]=='y'?9:7;
                Quad(slot,px,y+3,5*dx,height*dy,0x24415a,255,0,false,false,5,height);
                Quad(slot,px,y,5*dx,height*dy,color,255,0,false,false,5,height);
            }
        }
        void Alphabet() {
            string[] lower={"00001e1111111e1010","00000e111f100e","00001e11111111",
                "00000e1111110e","00081e08080906","04000c0404040e","0000111111110f010e"};
            for(int i=0;i<lower.Length;i++) for(int row=0;row<lower[i].Length/2;row++) {
                int bits=System.Convert.ToInt32(lower[i].Substring(row*2,2),16);
                for(int col=0;col<5;col++) if((bits&(16>>col))!=0) Paint(120+i,col,row,0xffffff);
            }
            const string keys="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.,:!?-+/<>[]()%=#*'_|";
            string[] shapes={
                "0e11111f111111","1e11111e11111e","0f10101010100f","1e11111111111e","1f10101e10101f",
                "1f10101e101010","0f10101311110f","1111111f111111","0e04040404040e","0702020212120c",
                "11121418141211","1010101010101f","111b1515111111","11191915131311","0e11111111110e",
                "1e11111e101010","0e11111115120d","1e11111e141211","0f10100e01011e","1f040404040404",
                "1111111111110e","11111111110a04","1111111515150a","11110a040a1111","11110a04040404","1f01020408101f",
                "0e11131519110e","040c040404040e","0e11010204081f","1e01010601011e","02060a121f0202",
                "1f101e0101011e","0e10101e11110e","1f010204080808","0e11110e11110e","0e11110f01010e",
                "00000000000606","00000000060408","00040400040400","04040404040004","0e110102040004",
                "0000000e000000","0004041f040400","01010204081010","02040810080402","08040201020408",
                "0e08080808080e","0e02020202020e","02040808080402","08040202020408","19190204081313",
                "00001f001f0000","0a0a1f0a1f0a0a","00150e1f0e1500","04040800000000","0000000000001f","04040404040404"
            };
            BuildLetters(keys,shapes);
            for(int i=0;i<keys.Length;i++) for(int y=0;y<7;y++) {
                int bits=System.Convert.ToInt32(shapes[i].Substring(y*2,2),16);
                for(int x=0;x<5;x++) if((bits&(16>>x))!=0) Paint(keys[i],x,y,0xffffff);
            }
        }
        void Stamp(int id,params string[] lines) {
            const string palette="kdswbortyghvmna";
            int[] colors={0x10172b,0x263956,0x56708b,0xfff4cc,0x4ce2d8,0xf19545,0xe75054,0x22838a,0xffcf60,0x408563,0x85ce75,0x78518b,0xcc87ba,0x854454,0xc16237};
            for(int y=0;y<lines.Length;y++) for(int x=0;x<lines[y].Length;x++) {
                int k=palette.IndexOf(lines[y][x]);
                if(k>=0) Paint(id,x,16-lines.Length+y,colors[k]);
            }
        }
        void Art() {
            Stamp(Fox,"...kk......kk","...kok....kok","...kookkkkook","...kaoyyyyoak","..kkooooooook","..kooyoooooyok","..koowkkwwkkwk","..kawwkwwwkwk","...kkwwwwwwk","kkkktbbbbbbtk","kbbtktddbtok","..kkkttdbtok","....kddkkddk","....kkk..kkk");
            Stamp(Bug,".kkk........kkk","krrk........krrk","kork..k..k..krok","knrk.kwk.kwk.krk",".knkkkwkkkwkkknk","..kroooooooorkk",".kkrooryyroork","krrknrrrorrnkrk","knk.kkknnkkk.knk",".k.kak.kk.kak.k");
            Stamp(Wing,"k....k....k....k","kmk..vk..kv..kmk","kvmmkkk..kkkmmvk","kvvmvkkwwkkvmvvk","kddvvkyyyykvvddk",".kddvkykkykvddk","..kvvkkookkvvk","..kmmvkyykvmmk","..kvvk.kk.kvvk","...kk......kk");
            Stamp(King,"...k...kk...k","..kyk.kwwk.kyk","..kooyyyyyyook",".kkvvoooooovvkk","kmvvvmmvvmmvvvmk","kvvnnvvvvvvnnvvk","kvnkkyyvvyykknvk","knnkyyykkyyyknnk","kkvnkkkkkkkknvkk",".kvmvwwwwwwvmvk",".kvvmvnnnnvmvvk","kvmvkkvmmvkkvmvk","kvvk.kvmmvk.kvvk","kkk..kvkkvk..kkk",".....kk..kk");
            Stamp(Tree,".......kk","......khhk",".....khghgk","....khhggtgk","...khhgggtttk","....ktgggttk","...khhgggtttk","..khggghtttdtk","...kgggttttdk","..khggggttttdk",".khggggttttdddk","..kktgttddtdkk","....kkkkkkkk","......kaak","......knak","......kkkk");
            Stamp(Stone,".....kkkkk","...kkwssssk","..ksssssdddk",".ksssdddsdddk",".ksdddsdddddk","..kddddddkkk","...kkkkkk");
            Stamp(Light,".......yy","......ywwy","......kwwk",".....kyooyk","....kodaadok","....kkkkkkkk",".....kywwyk",".....koyyok","....kssssssk","....kkddddkk",".....kswwsk",".....ksrdsk","....ksrrssk","....kswwddsk","...kssddddssk","...kkkkkkkkkk");
            Stamp(Bloom,".....yy...ww","....yyy..wwww",".....g.h..og","....hghhghgg",".....ggggg");
            Stamp(Gate,"......yyyy","....yyobboyy","...yobbbbbboy","..yobtdttdtboy","..obtddbbddtbo","..obtdkwwkdtbo","..obtddbbddtbo","..yobttddttboy","...yobbbbbboy","..kssyyyyyyssk",".kddddddddddddk");
            Stamp(Box,"....kkkkkkkk","...koyyyyyyok","..koaaaaoaaaak","..kyyyyyyyyyyk","..kaaooyyooaak","..kaaaaokaaank","..knnnnnnnnnnk","..kkkkkkkkkkkk");
            Stamp(Friend,"......kkkk",".....kssssk","....kswwssdk","...kswssssdkk","...ksssssssdk","...kkkdbdbdkk","....kdddddkk","...kkrrrorrkk","..ksssdsssdssk","..kkdsdyysddkk","....kddssddk","....kddkkddk","....kkk..kkk");
            Stamp(Wall,".ssssssdsssssss.","sddddddkddddddds","sssssssdsssssssd","dddddddkdddddddk","kkkkkkkkkkkkkkkk","sssdssssssssdsss","dddkddddddddkddd","dddkddddddddkddd","kkkkkkkkkkkkkkkk","sssssssdssssssss","dddddddkdddddddd","dddddddkdddddddd","kkkkkkkkkkkkkkkk");
            Stamp(Orb,".......ww","......wyyw","......wyyw",".......ww");
            Stamp(Star,".......w",".......w",".....wwyww",".......w",".......w");
            int[] baseColor={0x4d986c,0xdba56c,0x256791,0xb58155,0x788686};
            int[] dark={0x42875e,0xc99561,0x205e86,0xa57650,0x627276};
            int[] bright={0x69b26f,0xeab779,0x3e8ca6,0xc79463,0x8e9b92};
            var rng=new System.Random(519);
            for(int i=0;i<5;i++) for(int y=0;y<16;y++) for(int x=0;x<16;x++) {
                int roll=rng.Next(100);
                int col=roll<8?dark[i]:roll<12?bright[i]:baseColor[i];
                if(i==2) col=(y==3&&x>5&&x<11 || y==12&&x<4)?bright[i]:baseColor[i];
                if(i==4 && (y%8==0 || (x+(y/8)*8)%16==0)) col=dark[i];
                Paint(Grass+i,x,y,col);
            }
        }
    }
}
