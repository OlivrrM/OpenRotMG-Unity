using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Linq;
using System.Text;
using System.Threading;
using System.Collections.Generic;

// A single short-lived invitation on the chosen LAN adapter. The native server
// stays on loopback. Never send the local account or any saved login to a host.
internal sealed class WorldLink : IDisposable {
    readonly HashSet<TcpClient> active=new HashSet<TcpClient>();
    bool closed;
    readonly List<TcpListener> listeners = new List<TcpListener>();
    readonly SemaphoreSlim slots = new SemaphoreSlim(64);
    string key, hello;
    int http, game, port;
    IPAddress address;
    public static bool Private(IPAddress ip) {
        byte[] b=ip.GetAddressBytes();
        return b.Length==4 && (ip.Equals(IPAddress.Loopback) || b[0]==10 || b[0]==100 && b[1]>=64 && b[1]<=127 || b[0]==192 && b[1]==168 || b[0]==172 && b[1]>=16 && b[1]<=31);
    }
    public static IEnumerable<string> Addresses() {
        return NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up)
            .OrderByDescending(n=>n.GetIPProperties().GatewayAddresses.Count>0)
            .SelectMany(n=>n.GetIPProperties().UnicastAddresses).Select(n=>n.Address)
            .Where(Private).Select(ip=>ip.ToString()).Distinct();
    }
    public static void Check(string invite) {
        string[] v=invite.Split(':','/');
        IPAddress ip; int n; Guid g;
        if(v.Length!=3||!IPAddress.TryParse(v[0],out ip)||!Private(ip)||!Int32.TryParse(v[1],out n)||
            n<1024||n>65535||!Guid.TryParseExact(v[2],"N",out g))
            throw new ApplicationException("Paste the entire Windows invitation, including the code after the slash.");
    }
    public void Dispose() {
        lock(active) {
            if(closed)return;
            closed=true;
            foreach(var l in listeners)l.Stop();
            foreach(var c in active)c.Close();
        }
    }
    static void Background(ThreadStart work) {
        new Thread(work) {IsBackground=true}.Start();
    }
    int Listen(IPAddress bind,int p,Action<TcpClient> serve) {
        var listener=new TcpListener(bind,p);
        listener.ExclusiveAddressUse=true;
        listener.Start(12);listeners.Add(listener);
        Background(delegate {
            try {
                while(true) {
                    TcpClient client=listener.AcceptTcpClient();
                    if(!slots.Wait(0)){client.Close();continue;}
                    lock(active) {
                        if(closed){client.Close();slots.Release();return;}
                        active.Add(client);
                    }
                    Background(delegate {
                        using(client) try {
                            client.NoDelay=true;
                            client.ReceiveTimeout=7000;client.SendTimeout=7000;
                            serve(client);
                        } catch(Exception e) { Manager.Log("World connection closed ("+e.GetType().Name+")"); }
                        finally {lock(active)active.Remove(client);slots.Release();}
                    });
                }
            } catch(SocketException) {} catch(ObjectDisposedException) {} catch(InvalidOperationException) {}
        });
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
    static void Pipe(TcpClient source,TcpClient dest) {
        try {
            source.GetStream().CopyTo(dest.GetStream(),16384);
            dest.Client.Shutdown(SocketShutdown.Send);
        } catch(Exception) { source.Close();dest.Close(); }
    }
    static void Relay(TcpClient a,TcpClient b) {
        a.ReceiveTimeout=b.ReceiveTimeout=120000;
        Background(delegate { Pipe(a,b); });
        Pipe(b,a);
    }
    static string Read(TcpClient c,int length) {
        byte[] bytes=new byte[length];int n=0;
        while(n<length) {
            int k=c.GetStream().Read(bytes,n,length-n);
            if(k==0)throw new EndOfStreamException();
            n+=k;
        }
        return Encoding.ASCII.GetString(bytes);
    }
    static void Send(TcpClient c,string s) {
        byte[] b=Encoding.ASCII.GetBytes(s);c.GetStream().Write(b,0,b.Length);
    }
    public void Host(string invite,string ready,string identity) {
        Check(invite);
        string[] v=invite.Split(':','/'), r=ready.Split(' ');
        key=v[2];http=Int32.Parse(r[1]);game=Int32.Parse(r[2]);
        hello=identity+r[3];
        if(hello.Length!=424) throw new IOException("Bad host data");
        Listen(IPAddress.Parse(v[0]),Int32.Parse(v[1]),delegate(TcpClient c) {
            if(!Private(((IPEndPoint)c.Client.RemoteEndPoint).Address)) return;
            string h=Read(c,33);
            if(!h.StartsWith(key,StringComparison.Ordinal))return;
            if(h[32]=='?'){Send(c,hello);return;}
            if(h[32]!='H'&&h[32]!='G')return;
            using(var local=new TcpClient()) {
                local.Connect(IPAddress.Loopback,h[32]=='H'?http:game);local.NoDelay=true;
                Relay(c,local);
            }
        });
    }
    TcpClient Dial(string type) {
        var c=new TcpClient();
        try {
            var connect=c.BeginConnect(address,port,null,null);
            using(var wait=connect.AsyncWaitHandle) if(!wait.WaitOne(6000))throw new TimeoutException();
            c.EndConnect(connect);
            c.NoDelay=true;c.ReceiveTimeout=7000;c.SendTimeout=7000;
            Send(c,key+type);
            return c;
        } catch {c.Close();throw;}
    }
    public string Join(string invite,out string guest) {
        Check(invite);
        string[] v=invite.Split(':','/');
        address=IPAddress.Parse(v[0]);port=Int32.Parse(v[1]);key=v[2];
        using(var c=Dial("?")) hello=Read(c,424);
        string id=Guid.ParseExact(hello.Substring(0,32),"N").ToString("N");
        string publicKey=Convert.ToBase64String(Convert.FromBase64String(hello.Substring(32)));
        if(publicKey.Length!=392)throw new InvalidDataException();
        guest=Manager.Identity("friend-"+id+".guest");
        http=Listen(IPAddress.Loopback,0,delegate(TcpClient c){using(var host=Dial("H")) Relay(c,host);});
        game=Listen(IPAddress.Loopback,0,delegate(TcpClient c){using(var host=Dial("G")) Relay(c,host);});
        return "UNITY_SOLO "+http+" "+game+" "+publicKey;
    }
}
