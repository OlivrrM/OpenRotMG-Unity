#if (UNITY_XBOX360 && !UNITY_EDITOR) || TIDE_TLS_TEST
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Globalization;

namespace Tide.Net {
    // A single-origin, non-redirecting HTTPS client. Socket work stays off the Unity thread.
    internal sealed class ConsoleRequest : IDisposable {
        [DllImport("TideTls",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr TlsOpen(byte[] random,int days,int seconds);
        [DllImport("TideTls",CallingConvention=CallingConvention.Cdecl)] static extern int TlsState(IntPtr tls);
        [DllImport("TideTls",CallingConvention=CallingConvention.Cdecl)] static extern int TlsRead(IntPtr tls,int app,[Out] byte[] buf,int n);
        [DllImport("TideTls",CallingConvention=CallingConvention.Cdecl)] static extern int TlsWrite(IntPtr tls,int app,byte[] buf,int n);
        [DllImport("TideTls",CallingConvention=CallingConvention.Cdecl)] static extern void TlsRelease(IntPtr tls);
        const string Host="game.openrotmg.org";
        // The IPv4 route may change. Use it only for the TLS connection if the
        // console resolver fails. BearSSL must still authenticate the DNS name.
        static readonly IPAddress bootstrap=new IPAddress(new byte[]{152,53,54,205});
        static volatile IPAddress authenticated;
        // Optional trusted LAN forwarder. Only the TCP destination changes.
        // The origin, HTTP Host and TLS certificate checks stay the same.
        static readonly IPAddress bridge=ReadBridge();
        static IPAddress ReadBridge() {
#if UNITY_XBOX360 && !UNITY_EDITOR
            const string path=@"game:\OpenRotMG.lan";
#elif TIDE_TLS_TEST
            const string path="OpenRotMG.lan";
#endif
            try {
                if(File.Exists(path)) {
                    string value=File.ReadAllText(path).Trim();
                    if(value.Length>15) return null;
                    IPAddress a=IPAddress.Parse(value);
                    byte[] b=a.GetAddressBytes();
                    if(a.ToString()==value&&b.Length==4&&
                        (b[0]==10||b[0]==172&&b[1]>=16&&b[1]<=31||b[0]==192&&b[1]==168)) return a;
                }
            } catch(Exception) {}
            return null;
        }
        internal static int GamePort(int port) {
            return bridge!=null&&port==Account.Port?12050:port;
        }
        internal static IPAddress GameRoute(string host) {
            return String.Equals(host,Host,StringComparison.OrdinalIgnoreCase)?authenticated:null;
        }
        static IPAddress LoginRoute() {
#if TIDE_SIMULATE_DNS_FAILURE
            return bootstrap;
#else
            try {
                // Do not let an unresponsive resolver consume the 18s login deadline.
                IAsyncResult lookup=Dns.BeginGetHostAddresses(Host,null,null);
                if(lookup.AsyncWaitHandle.WaitOne(2500,false)) {
                    foreach(IPAddress ip in Dns.EndGetHostAddresses(lookup)) {
                        if(ip.AddressFamily==AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip) &&
                           !ip.Equals(IPAddress.Any) && !ip.Equals(IPAddress.Broadcast)) return ip;
                    }
                }
            } catch(SocketException) {}
              catch(NotSupportedException) {}
              catch(NotImplementedException) {}
            return authenticated??bootstrap;
#endif
        }
        const int Limit=1048576;
        public volatile bool isDone;
        public volatile string Phase="Starting secure login";
        public string Timeout { get { return Phase+" timed out. "+(Phase.StartsWith("LAN")?"Check the PC bridge and LAN address.":Phase.StartsWith("TLS")?
            "Check the console clock and TLS connection.":"Try the LAN bridge on a trusted PC."); } }
        public string text="",error="";
        volatile bool stopped;
        volatile TcpClient socket;
        byte[] request;
        public ConsoleRequest(string endpoint,byte[] post) {
            Uri u=new Uri(endpoint);
            if(u.Scheme!="https"||u.Host!=Host||u.Port!=443||!u.AbsolutePath.StartsWith("/legacy-api/")||post.Length>(u.AbsolutePath=="/legacy-api/guild/setBoard"?49152:8000))
                throw new ArgumentException();
            byte[] header=Encoding.ASCII.GetBytes("POST "+u.AbsolutePath+" HTTP/1.1\r\nHost: "+Host+
                "\r\nContent-Type: application/x-www-form-urlencoded\r\nAccept-Encoding: identity\r\nConnection: close\r\nContent-Length: "+
                post.Length.ToString(CultureInfo.InvariantCulture)+"\r\n\r\n");
            request=new byte[header.Length+post.Length];
            Buffer.BlockCopy(header,0,request,0,header.Length);
            Buffer.BlockCopy(post,0,request,header.Length,post.Length);
            Thread worker=new Thread(Fetch); worker.IsBackground=true;worker.Start();
        }
        public void Dispose() { stopped=true;Close(); }
        void Close() {
            TcpClient s=socket;
            if(s!=null) try { s.Close(); } catch(Exception) {}
        }
        void Fetch() {
            IntPtr tls=IntPtr.Zero;
            byte[] seed=new byte[48];
            try {
                DateTime now=DateTime.UtcNow;
                if(now.Year<2025) { error="Set the console date and time before signing in."; return; }
                new RNGCryptoServiceProvider().GetBytes(seed);
                tls=TlsOpen(seed,(int)(now.Ticks/TimeSpan.TicksPerDay)+366,(int)now.TimeOfDay.TotalSeconds);
                if(tls==IntPtr.Zero) { error="Unable to start secure login.";return; }
                // A failed DNS request on some releases of Mono can block a worker for
                // longer than the connection deadline. Reuse a verified route first.
                Phase="Login DNS";
                IPAddress route=bridge??authenticated??LoginRoute();
                Phase=bridge==null?"Login TCP 443":"LAN bridge TCP 14443";
                TcpClient s=new TcpClient(AddressFamily.InterNetwork); socket=s;
                if(stopped) return;
                // This is already a dedicated thread. Avoid the old Mono pool's
                // BeginConnect callback and wait handle on the console.
                using(Timer timeout=new Timer(delegate(object unused) {
                    lock(s) {
                        if(stopped||Phase.IndexOf(" TCP ")<0) return;
                        error=Timeout;Close();
                    }
                },null,15000,System.Threading.Timeout.Infinite)) {
                    try { s.Connect(route,bridge==null?443:14443); }
                    catch(Exception) { if(error!=""||stopped) return;throw; }
                    lock(s) {
                        if(error!=""||stopped) return;
                        Phase="TLS handshake";
                    }
                }
                if(stopped) return;
                s.SendTimeout=s.ReceiveTimeout=12000;
                using(NetworkStream stream=s.GetStream()) Exchange(stream,tls);
                if(!stopped&&error==""&&text.Length>0) authenticated=route;
            } catch(SocketException ex) {
                error=Phase+" failed ("+ex.ErrorCode+"). Check console network access.";
            } catch(DllNotFoundException) { error="Missing TideTls. Extract the entire Media folder."; }
              catch(EntryPointNotFoundException) { error="Update both TideTls files in Media/Plugins."; }
              catch(CryptographicException) { error="Secure random source unavailable."; }
              catch(Exception e) { error=Phase+" failed ("+e.GetType().Name+")."; }
            finally {
                Close(); Array.Clear(seed,0,seed.Length);Array.Clear(request,0,request.Length);
                if(tls!=IntPtr.Zero) TlsRelease(tls);
                isDone=true;
            }
        }
        void Exchange(NetworkStream stream,IntPtr tls) {
            byte[] net=new byte[16384],plain=new byte[16384];
            int pending=0;bool sent=false;
            using(MemoryStream reply=new MemoryStream()) {
                while(!stopped) {
                    int state=TlsState(tls);
                    if(state<=0) {
                        if(state==0&&reply.Length>0&&Decode(reply.GetBuffer(),(int)reply.Length,true)) return;
                        error=state<=-32?"Certificate check failed ("+(-state)+"). Check console date and time.":"Secure connection failed (TLS "+(-state)+").";
                        return;
                    }
                    if((state&2)!=0) {
                        int n=TlsRead(tls,0,plain,plain.Length);
                        if(n<=0) throw new IOException();
                        stream.Write(plain,0,n);
                    } else if((state&16)!=0) {
                        int n=TlsRead(tls,1,plain,plain.Length);
                        if(n<=0||reply.Length+n>Limit+32768) throw new IOException();
                        reply.Write(plain,0,n);
                        if(Decode(reply.GetBuffer(),(int)reply.Length,false)) return;
                    } else if((state&8)!=0&&!sent) {
                        if(TlsWrite(tls,1,request,request.Length)!=request.Length) throw new IOException();
                        sent=true;Phase="Roster response";
                    } else if((state&4)!=0) {
                        if(pending==0) pending=stream.Read(net,0,net.Length);
                        if(pending<=0) throw new EndOfStreamException();
                        int n=TlsWrite(tls,0,net,pending);
                        if(n<=0) throw new IOException();
                        pending-=n;
                        if(pending!=0) Buffer.BlockCopy(net,n,net,0,pending);
                    } else throw new IOException();
                }
            }
        }
        static int LineEnd(byte[] a,int start,int end) {
            for(int i=start;i+1<end;i++) if(a[i]==13&&a[i+1]==10) return i;
            return -1;
        }
        bool Decode(byte[] a,int count,bool closed) {
            int p=0,size=-1;bool chunks=false;
            while(true) {
                int e=LineEnd(a,p,count);
                if(e<0) { if(count>16384) throw new IOException();return false; }
                if(e==p) { p+=2;break; }
                string line=Encoding.ASCII.GetString(a,p,e-p);
                if(p==0) {
                    if(!line.StartsWith("HTTP/1.")||line.Length<12) throw new IOException();
                    if(line.Substring(9,3)!="200") { error="Login server returned HTTP "+line.Substring(9,3)+".";return true; }
                } else if(line.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase)) {
                    if(size!=-1||!int.TryParse(line.Substring(15).Trim(),out size)||size<0||size>Limit) throw new IOException();
                } else if(line.StartsWith("Transfer-Encoding:",StringComparison.OrdinalIgnoreCase)) {
                    if(!string.Equals(line.Substring(18).Trim(),"chunked",StringComparison.OrdinalIgnoreCase)) throw new IOException();
                    chunks=true;
                }
                p=e+2;
            }
            if(!chunks) {
                if(size<0&&!closed||count-p<size) return false;
                text=Encoding.UTF8.GetString(a,p,size<0?count-p:size); return true;
            }
            if(size!=-1) throw new IOException();
            using(MemoryStream body=new MemoryStream()) {
                while(true) {
                    int e=LineEnd(a,p,count);if(e<0) return false;
                    int n=int.Parse(Encoding.ASCII.GetString(a,p,e-p).Split(';')[0],NumberStyles.HexNumber,CultureInfo.InvariantCulture);
                    if(n<0||n+body.Length>Limit) throw new IOException();
                    p=e+2;
                    if(count-p<n+2) return false;
                    if(a[p+n]!=13||a[p+n+1]!=10) throw new IOException();
                    if(n==0) { text=Encoding.UTF8.GetString(body.GetBuffer(),0,(int)body.Length);return true; }
                    body.Write(a,p,n);p+=n+2;
                }
            }
        }
    }
}
#endif
