#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;

namespace Tide.Net {
    // WebGL has no blocking sockets or managed worker threads. Pump complete frames
    // from the browser in the usual Harbour.Network loop, including world transfers.
    internal static class WebTransport {
        [DllImport("__Internal")] internal static extern int RM_Available();
        [DllImport("__Internal")] internal static extern int RM_Post(string url,byte[] form,int size);
        [DllImport("__Internal")] internal static extern int RM_Open();
        [DllImport("__Internal")] internal static extern int RM_Length(int id);
        [DllImport("__Internal")] internal static extern int RM_Read(int id,[Out] byte[] bytes,int size);
        [DllImport("__Internal")] internal static extern int RM_Send(int id,byte[] bytes,int size);
        [DllImport("__Internal")] internal static extern void RM_Close(int id);
        [DllImport("__Internal")] static extern int RM_Seal(string key,string value,[Out] byte[] result);
        [DllImport("__Internal")] static extern int RM_Random([Out] byte[] result);

        internal static string Seal(string key,string value) {
            if(string.IsNullOrEmpty(value)) return "";
            byte[] data=new byte[344];
            if(RM_Seal(key,value,data)!=data.Length) throw new IOException("Browser encryption unavailable");
            return Encoding.ASCII.GetString(data);
        }
        internal static string NewId() {
            byte[] id=new byte[16];
            if(RM_Random(id)!=1) throw new IOException("Secure browser random source unavailable");
            return new Guid(id).ToString("N");
        }
    }
    internal sealed class BrowserRequest : IDisposable {
        int id;
        public string error,text;
        public const string Failure="Could not reach OpenRotMG. Check your connection and reopen the browser launcher.";
        public string Phase { get { return "Contacting OpenRotMG"; } }
        public string Timeout { get { return "OpenRotMG login timed out. Check your connection."; } }
        public BrowserRequest(string url,byte[] form) {
            id=WebTransport.RM_Post(url,form,form.Length);
            if(id<=0) throw new IOException(Failure);
        }
        public bool isDone {
            get {
                if(id==0) return true;
                int length=WebTransport.RM_Length(id);
                if(length==0) return false;
                if(length<0||length>4194304) error=Failure;
                else {
                    // The browser prefixes the response with a success byte so
                    // an empty guild board is distinguishable from a pending POST.
                    byte[] data=new byte[length];
                    if(WebTransport.RM_Read(id,data,length)!=1) error=Failure;
                    else text=Encoding.UTF8.GetString(data,1,length-1);
                }
                Dispose();
                return true;
            }
        }
        public void Abort() { Dispose(); }
        public void Dispose() { if(id>0) WebTransport.RM_Close(id); id=0; }
    }
    public sealed class Connection : IDisposable {
        readonly Wire wire=new Wire(false);
        int id;
        public string Error { get; private set; }
        public string Phase="Connecting to OpenRotMG";
        public Connection(string address,int port,Packet hello) {
            if(address!="game.openrotmg.org"||port!=Account.Port) throw new IOException("Unexpected game server");
            id=WebTransport.RM_Open();
            if(id<=0) throw new IOException("WebSocket unavailable");
            Send(hello);
        }
        public Packet Poll() {
            if(id<=0) return null;
            int size=WebTransport.RM_Length(id);
            if(size==0) return null;
            if(size<5||size>Wire.Limit) { Fail("Realm connection closed. Check the browser launcher and try again."); return null; }
            try {
                var bytes=new byte[size];
                if(WebTransport.RM_Read(id,bytes,size)!=1) throw new IOException();
                Phase="Entering realm";
                return wire.Read(new MemoryStream(bytes,false));
            } catch(Exception) { Fail("Invalid realm packet."); return null; }
        }
        public void Send(Packet packet) {
            if(id<=0) return;
            try {
                var data=wire.Encode(packet);
                if(WebTransport.RM_Send(id,data,data.Length)!=1) Fail("Could not send to the realm.");
            } catch(Exception) { Fail("Unable to send realm packet."); }
        }
        void Fail(string reason) { Error=reason; Dispose(); }
        public void Dispose() { if(id>0) WebTransport.RM_Close(id); id=0; }
    }
}
#endif
