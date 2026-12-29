using System;
using System.Runtime.InteropServices;
using UnityEngine;
using Tide.Net;

namespace Tide {
    public sealed partial class Profile {
#if UNITY_XBOX360 && !UNITY_EDITOR
        const string PrivateKey=@"game:\OpenRotMG.localkey";
        string sealedLogin="";
        public bool CanRemember { get { return !Temporary&&stage!=Stage.Failed&&opened&&System.IO.File.Exists(PrivateKey); } }
        public bool SavedLogin { get { return !Temporary&&sealedLogin.Length!=0; } }
        public bool Login(bool store,ref string user,ref string password) {
            if(!CanRemember) return false;
            try {
                byte[] keys=System.IO.File.ReadAllBytes(PrivateKey);
                try {
                    if(!store) return LoginEnvelope.Open(keys,sealedLogin,out user,out password);
                    sealedLogin=LoginEnvelope.Protect(keys,user,password);
                    Save(); return true;
                } finally { Array.Clear(keys,0,keys.Length); }
            } catch(Exception) { return false; }
        }
        public bool Forget() {
            if(Temporary||!opened) return false;
            sealedLogin=""; Save(); return true;
        }
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        const string Target="OpenRotMG-Unity/game.openrotmg.org";
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Credential {
            public uint flags,type;
            public IntPtr target,comment;
            public uint timeLow,timeHigh,length;
            public IntPtr blob;
            public uint persistence,count;
            public IntPtr attributes,alias,user;
        }
        [DllImport("advapi32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern bool CredReadW(string target,uint type,uint flags,out IntPtr data);
        [DllImport("advapi32.dll",ExactSpelling=true)]
        static extern bool CredWriteW(ref Credential data,uint flags);
        [DllImport("advapi32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
        static extern bool CredDeleteW(string target,uint type,uint flags);
        [DllImport("advapi32.dll")] static extern void CredFree(IntPtr data);
        public bool CanRemember { get { return true; } }
        public bool SavedLogin {
            get {
                try {
                    IntPtr ptr;
                    if(!CredReadW(Target,1,0,out ptr)) return false;
                    CredFree(ptr); return true;
                } catch(Exception) { return false; }
            }
        }
        public bool Login(bool store,ref string user,ref string password) {
            try {
                if(store) {
                    Credential rec=new Credential();
                    rec.type=1; rec.persistence=2;
                    rec.length=(uint)password.Length*2;
                    try {
                        rec.target=Marshal.StringToHGlobalUni(Target);
                        rec.user=Marshal.StringToHGlobalUni(user);
                        rec.blob=Marshal.StringToHGlobalUni(password);
                        return CredWriteW(ref rec,0);
                    } finally {
                        if(rec.blob!=IntPtr.Zero) Marshal.ZeroFreeGlobalAllocUnicode(rec.blob);
                        if(rec.user!=IntPtr.Zero) Marshal.FreeHGlobal(rec.user);
                        if(rec.target!=IntPtr.Zero) Marshal.FreeHGlobal(rec.target);
                    }
                }
                IntPtr ptr;
                if(!CredReadW(Target,1,0,out ptr)) return false;
                try {
                    Credential rec=(Credential)Marshal.PtrToStructure(ptr,typeof(Credential));
                    if(rec.length<2||rec.length>256||rec.length%2!=0||rec.user==IntPtr.Zero||rec.blob==IntPtr.Zero) return false;
                    user=Marshal.PtrToStringUni(rec.user);
                    password=Marshal.PtrToStringUni(rec.blob,(int)rec.length/2);
                    return !String.IsNullOrEmpty(user)&&!String.IsNullOrEmpty(password);
                } finally { CredFree(ptr); }
            } catch(Exception) { return false; }
        }
        public bool Forget() {
            try { return CredDeleteW(Target,1,0)||Marshal.GetLastWin32Error()==1168; }
            catch(Exception) { return false; }
        }
#else
        public bool CanRemember { get { return false; } }
        public bool SavedLogin { get { return false; } }
        public bool Login(bool store,ref string user,ref string password) { return false; }
        public bool Forget() { return true; }
#endif
    }
    public sealed partial class Harbour {
        bool remember,stored,canStore;
        string loginNote="";
        void LoginChoice() {
            RememberAccountOrigin();
            field=0; symbols=uppercase=false; remember=false; loginNote="";
            stored=!review&&profile.SavedLogin;
            canStore=!review&&profile.CanRemember;
            if(!canStore&&!stored) OpenAccount(AccountView.SignIn);
            else Go(Page.LoginChoice);
        }
        void LoginPicker() {
            Panel("Sign In","OpenRotMG.org");
            int count=(stored?2:0)+(canStore?1:0)+2;
            Move(count);
            int i=0;
            if(stored) {
                if(Row(i++,"Use saved login",117)) {
                    string name="",secret="";
                    if(profile.Login(false,ref name,ref secret)) {
                        OpenAccount(AccountView.SignIn,name);loginFields[1]=secret;SubmitAccount();
                    }
                    else loginNote="Cannot unlock this login. Check your installation key.";
                    return;
                }
            }
            if(Row(i,"Sign in once",117+32*i)) { OpenAccount(AccountView.SignIn); return; }
            i++;
            if(canStore) {
                if(Row(i,stored?"Replace saved login":"Sign in and remember me",117+32*i)) { OpenAccount(AccountView.SignIn);remember=true;return; }
                i++;
            }
            if(stored) {
                if(Row(i,"Forget saved login",117+32*i)) {
                    if(profile.Forget()) { LoginChoice();loginNote="Saved login removed."; }
                    else loginNote="Could not remove saved login.";
                    return;
                }
                i++;
            }
            if(Row(i,"Back",117+32*i)||Back) { remember=false; Go(accountOrigin);return; }
            Hint(loginNote!=""?loginNote:TouchDeck.Mobile?"This device only keeps your password for the session.":canStore?"Only remember your login on a private profile.":"For saved login, run PrepareLogin.ps1 beside the XEX first.");
        }
    }
}
