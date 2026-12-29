using System;
using UnityEngine;

namespace Tide {
    // The guest key never enters a diagnostic message or a character save.
    public sealed partial class Profile {
        public string Guest="",Character="";
        public int Best;
        public long Flags;
        internal static bool ReadFlags(string value,out long flags) {
            if(!long.TryParse(value,out flags)||flags<int.MinValue||flags>=(1L<<Options.Count))return false;
            // Old LT3 profiles serialized bit 31 (Legacy Menus) as a negative Int32.
            if(flags<0)flags&=0xffffffffL;
            return true;
        }
        public int MenuParts=15,Choices;
        // Last audible levels. The original option bits still store mute state.
        public readonly int[] Levels={30,100,75};
        public void ResetLevels() { Levels[0]=30;Levels[1]=100;Levels[2]=75; }
        public readonly PadLayout Buttons=new PadLayout();
        public bool Loading,Temporary,Saving,UserChanged;
#if UNITY_XBOX360 && !UNITY_EDITOR
        const string Mount="ormg",FileName="OpenRotMG-Unity",PreviousFile="LanternTide";
        bool opened,dirty;
        float deadline;
        byte[] writing;
        X360PlayerId owner;
        enum Stage { Idle,Select,Opening,Read,Reading,Ready,Writing,Failed }
        Stage stage;
        public void Begin() {
            if(!X360Core.IsUserSignedIn(0,false)) { Fail(); return; }
            owner=X360Core.GetUserLocalPlayerId(0);
            Loading=true; deadline=Time.realtimeSinceStartup+30;
            stage=Stage.Select;
            if(X360Storage.GetUserStorageStatus(0)!=X360UserStorageStatus.Ready &&
                !X360Storage.SelectSaveGameStorageDeviceForUser(0,false,1024*128)) Fail();
        }
        void Fail() { Temporary=true; Saving=Loading=false; stage=Stage.Failed; }
        public void Tick() {
            if(stage==Stage.Failed&&!opened) return;
            if(!X360Core.IsUserSignedIn(0,false)||!owner.Equals(X360Core.GetUserLocalPlayerId(0))) {
                Buttons.Load(null);ResetLevels();Choices=0;MenuParts=15;UserChanged=true; Guest=Character=sealedLogin=""; opened=false; Flags=Best=0; Fail(); return;
            }
            if(X360Storage.IsStorageUIVisible()) { deadline=Time.realtimeSinceStartup+5; return; }
            if(X360Storage.IsStorageOpActive()) return;
            if(stage==Stage.Select) {
                if(X360Storage.GetUserStorageStatus(0)!=X360UserStorageStatus.Ready) {
                    if(Time.realtimeSinceStartup>deadline) Fail();
                    return;
                }
                for(uint i=0;i<X360Storage.GetSaveGameCount(0);i++) {
                    X360SaveGame desc=X360Storage.GetSaveGameDesc(0,i);
                    if((desc.FileName!=FileName && desc.FileName!=PreviousFile)||!desc.IsCreator(0)) continue;
                    stage=Stage.Opening;
                    if(!desc.Open(Mount,Opened)) Fail();
                    return;
                }
                stage=Stage.Opening;
                if(!X360Storage.CreateSaveGame(0,Harbour.GameName,FileName,Mount,Created)) Fail();
            } else if(stage==Stage.Read) {
                stage=Stage.Reading;
                if(!X360Storage.ReadBuffer(Mount,Loaded)) Fail();
            } else if(stage==Stage.Ready && dirty) {
                writing=System.Text.Encoding.UTF8.GetBytes("LT6|"+Flags+"|"+Best+"|"+Guest+"|"+Character+"|"+sealedLogin+"|"+MenuParts+"|"+Choices+"|"+Buttons.Code+"|"+Levels[0]+"|"+Levels[1]+"|"+Levels[2]);
                dirty=false; Saving=true; stage=Stage.Writing;
                if(!X360Storage.WriteBuffer(Mount,writing,Written)) Fail();
            }
        }
        void Created(X360StorageOpResult result,uint error,byte[] buffer) {
            if(stage!=Stage.Opening||result!=X360StorageOpResult.Success) { Fail(); return; }
            opened=dirty=true; Loading=false; stage=Stage.Ready;
        }
        void Opened(X360StorageOpResult result,uint error,byte[] buffer) {
            if(stage!=Stage.Opening||result!=X360StorageOpResult.Success) { Fail(); return; }
            opened=true; stage=Stage.Read;
        }
        void Loaded(X360StorageOpResult result,uint error,byte[] buffer) {
            if(stage!=Stage.Reading||result!=X360StorageOpResult.Success||buffer==null||buffer.Length>4096) { Fail(); return; }
            string[] f=System.Text.Encoding.UTF8.GetString(buffer).Split('|');
            if(!(f.Length==5&&f[0]=="LT1"||f.Length==6&&f[0]=="LT2"||f.Length==7&&f[0]=="LT3"||f.Length==8&&f[0]=="LT4"||f.Length==9&&f[0]=="LT5"||f.Length==12&&f[0]=="LT6")||!ReadFlags(f[1],out Flags)||!int.TryParse(f[2],out Best)) { Fail(); return; }
            if(f.Length==12) for(int i=0;i<3;i++) {
                int v;
                if(int.TryParse(f[9+i],out v)&&v>0&&v<=100) Levels[i]=v;
            }
            else if((Flags&(1L<<7))!=0) Flags|=1L<<10;
            if(f.Length<8&&(Flags&8)!=0) Flags|=(1L<<Options.PlayersHP)|(1L<<Options.EnemiesHP);
            if(f.Length>=8&&(!int.TryParse(f[7],out Choices)||Choices<0||Choices>262143)) Choices=0;
            Buttons.Load(f.Length>=9?f[8]:null);
            if(f.Length<9) Flags&=~(1L<<20); // formerly the guide brightness bit
            if(f.Length>=7&&(!int.TryParse(f[6],out MenuParts)||MenuParts<1||MenuParts>15)) MenuParts=15;
            Guest=f[3]; Character=f[4];sealedLogin=f.Length>=6?f[5]:""; Loading=false; stage=Stage.Ready;
        }
        void Written(X360StorageOpResult result,uint error,byte[] buffer) {
            writing=null; Saving=false;
            if(stage!=Stage.Writing||result!=X360StorageOpResult.Success) Fail();
            else stage=Stage.Ready;
        }
        public void Save() { dirty=true; }
        public void Close() { if(opened && !X360Storage.IsStorageOpActive()) X360Storage.Unmount(Mount); }
#else
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // Unity keys Windows PlayerPrefs by company and product. Read only this game's
        // previous fields until a new profile has been written under the new name.
        static object OldValue(Microsoft.Win32.RegistryKey key,string field) {
            foreach(string name in key.GetValueNames())
                if(name==field||name.StartsWith(field+"_h",StringComparison.Ordinal)) return key.GetValue(name);
            return null;
        }
        static string OldString(Microsoft.Win32.RegistryKey key,string field) {
            object value=OldValue(key,field);
            byte[] bytes=value as byte[];
            if(bytes!=null) return System.Text.Encoding.UTF8.GetString(bytes).TrimEnd('\0');
            return (value as string)??"";
        }
        void LoadPrevious() {
            if(PlayerPrefs.HasKey("Tide.Guest")||PlayerPrefs.HasKey("Tide.Character")||PlayerPrefs.HasKey("Tide.Best")) return;
            try {
                using(var previous=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Lantern Tide\Lantern Tide",false)) {
                    if(previous==null) return;
                    Guest=OldString(previous,"Tide.Guest");
                    Character=OldString(previous,"Tide.Character");
                    object score=OldValue(previous,"Tide.Best");
                    if(score is int) Best=(int)score;
                    for(int i=0;i<8;i++)
                        if(object.Equals(OldValue(previous,"Tide.Option."+i),1)) Flags|=1L<<i;
                }
            } catch(Exception) { Debug.LogWarning("Previous profile unavailable."); }
        }
#endif
        public void Begin() {
            try {
                Guest=PlayerPrefs.GetString("Tide.Guest","");
                Character=PlayerPrefs.GetString("Tide.Character","");
                Best=PlayerPrefs.GetInt("Tide.Best",0);
                Choices=PlayerPrefs.GetInt("Tide.Choices",0)&262143;
                for(int i=0;i<3;i++) Levels[i]=Mathf.Clamp(PlayerPrefs.GetInt("Tide.Volume."+i,Levels[i]),1,100);
                Buttons.Load(PlayerPrefs.GetString("Tide.Buttons",""));
                MenuParts=PlayerPrefs.GetInt("Tide.MenuParts",15);
                if(MenuParts<1||MenuParts>15) MenuParts=15;
                for(int i=0;i<Options.Count;i++) if(PlayerPrefs.GetInt("Tide.Option."+i,i==8&&!TouchDeck.Mobile||(i==Options.PlayersHP||i==Options.EnemiesHP)&&(Flags&8)!=0?1:0)!=0) Flags|=1L<<i;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                LoadPrevious();
#endif
                if(!PlayerPrefs.HasKey("Tide.Buttons")) Flags&=~(1L<<20);
                if(!PlayerPrefs.HasKey("Tide.Volume.0")&&(Flags&(1L<<7))!=0) Flags|=1L<<10;
            } catch(Exception) { Temporary=true; }
        }
        public void Tick() {}
        public void Save() {
            if(Temporary) return;
            try {
                PlayerPrefs.SetString("Tide.Guest",Guest);
                PlayerPrefs.SetString("Tide.Character",Character);
                PlayerPrefs.SetInt("Tide.Best",Best);
                PlayerPrefs.SetInt("Tide.Choices",Choices);
                for(int i=0;i<3;i++) PlayerPrefs.SetInt("Tide.Volume."+i,Levels[i]);
                PlayerPrefs.SetString("Tide.Buttons",Buttons.Code);
                PlayerPrefs.SetInt("Tide.MenuParts",MenuParts);
                for(int i=0;i<Options.Count;i++) PlayerPrefs.SetInt("Tide.Option."+i,(int)((Flags>>i)&1));
                PlayerPrefs.Save();
            } catch(Exception) { Temporary=true; }
        }
        public void Close() {}
#endif
    }
}
