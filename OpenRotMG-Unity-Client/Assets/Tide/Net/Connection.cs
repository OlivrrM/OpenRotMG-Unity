#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Threading;
using System.IO;

namespace Tide.Net {
    // One reader and one writer. Unity only sees complete messages on its main thread.
    public sealed class Connection : IDisposable {
        readonly Queue<Packet> input=new Queue<Packet>();
        readonly Queue<Packet> output=new Queue<Packet>();
        readonly TcpClient socket=new TcpClient();
        readonly Wire wire=new Wire(false);
        readonly string host;
        readonly int port;
        int pending;
        volatile bool stopped;
        volatile string error;
        public string Error { get { return error; } }
        public volatile string Phase="Connecting to game server";

        public Connection(string address,int number,Packet hello) {
            host=address; port=number;
            output.Enqueue(hello);
            Start(Receive);
        }

        static void Start(ThreadStart run) {
            Thread t=new Thread(run);
            t.IsBackground=true;
            t.Start();
        }
        public Packet Poll() {
            lock(input) {
                if(input.Count==0) return null;
                Packet p=input.Dequeue();
                pending-=p.Body.Length;
                return p;
            }
        }
        public void Send(Packet packet) {
            lock(output) {
                if(stopped) return;
                if(output.Count>=1024) { Fail("Network send backlog"); return; }
                output.Enqueue(packet);
                Monitor.Pulse(output);
            }
        }
        void Receive() {
            try {
                Phase="Realm TCP "+port;
#if (UNITY_XBOX360 && !UNITY_EDITOR) || TIDE_TLS_TEST
                // Reuse only a route authenticated by the roster service for this exact host.
                System.Net.IPAddress gameRoute=ConsoleRequest.GameRoute(host);
                if(gameRoute!=null) socket.Connect(gameRoute,ConsoleRequest.GamePort(port));
                else
#endif
                socket.Connect(host,port);
                if(stopped) { socket.Close(); return; }
                Phase="Realm handshake";
                socket.NoDelay=true;
                socket.ReceiveTimeout=30000; socket.SendTimeout=8000;
                var stream=socket.GetStream();
                Start(Transmit);
                while(!stopped) {
                    Packet p=wire.Read(stream);
                    Phase="Loading map";
                    lock(input) {
                        pending+=p.Body.Length;
                        if(input.Count>=2048 || pending>4*Wire.Limit) throw new IOException();
                        input.Enqueue(p);
                    }
                }
            } catch(SocketException e) { Fail(Phase+" failed ("+e.ErrorCode+")."); }
              catch(EndOfStreamException) { Fail("The server closed the connection."); }
              catch(Exception e) { Fail("Connection failed ("+e.GetType().Name+")."); }
        }
        void Transmit() {
            try {
                var stream=socket.GetStream();
                while(!stopped) {
                    Packet p;
                    lock(output) {
                        while(!stopped && output.Count==0) Monitor.Wait(output);
                        if(stopped) return;
                        p=output.Dequeue();
                    }
                    byte[] data=wire.Encode(p);
                    stream.Write(data,0,data.Length);
                }
            } catch(Exception) { Fail("Network write failed."); }
        }
        void Fail(string message) {
            if(stopped) return;
            error=message;
            Dispose();
        }
        public void Dispose() {
            stopped=true;
            lock(output) Monitor.PulseAll(output);
            try { socket.Close(); } catch(SocketException) {}
        }
    }
}
#endif
