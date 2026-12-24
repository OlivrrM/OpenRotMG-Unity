using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;

namespace Tide.Net {
    // Network order on both Xenon's PowerPC and Windows. The length includes itself and the opcode.
    [StructLayout(LayoutKind.Explicit)]
    struct FloatBits {
        [FieldOffset(0)] public float Value;
        [FieldOffset(0)] public int Bits;
    }

    public sealed class Packet {
        public readonly byte Id;
        public readonly byte[] Body;
        public Packet(byte id, byte[] body) { Id=id; Body=body; }
    }

    public sealed class Reader {
        readonly byte[] data;
        int cursor;
        static readonly Encoding Utf8 = new UTF8Encoding(false,true);
        public Reader(byte[] bytes) { data=bytes; }
        public int Left { get { return data.Length-cursor; } }
        public int Byte() {
            if (Left == 0) throw new IOException("Truncated packet");
            return data[cursor++];
        }
        public int Short() { return (Byte()<<8)|Byte(); }
        public int Int() { return (Short()<<16)|Short(); }
        public float Real() {
            float v = new FloatBits { Bits=Int() }.Value;
            if (Single.IsNaN(v) || Single.IsInfinity(v)) throw new IOException("Invalid coordinate");
            return v;
        }
        public byte[] Bytes(int size) {
            if (size<0 || size>Left) throw new IOException("Invalid data length");
            byte[] result = new byte[size];
            Buffer.BlockCopy(data,cursor,result,0,size);
            cursor+=size;
            return result;
        }
        public string Text() { return Utf8.GetString(Bytes(Short())); }
        public int Count(int minSize) {
            int count=Short();
            if (count>32767 || count>Left/minSize) throw new IOException("Invalid record count");
            return count;
        }
        public void Done() { if (Left!=0) throw new IOException("Unexpected packet fields"); }
    }

    public sealed class Writer {
        readonly MemoryStream stream = new MemoryStream(32);
        public Writer Byte(int value) { stream.WriteByte((byte)value); return this; }
        public Writer Short(int value) { return Byte(value>>8).Byte(value); }
        public Writer Int(int value) { return Short(value>>16).Short(value); }
        public Writer Real(float value) { return Int(new FloatBits { Value=value }.Bits); }
        public Writer Bytes(byte[] bytes) { stream.Write(bytes,0,bytes.Length); return this; }
        public Writer Text(string value) {
            byte[] bytes=Encoding.UTF8.GetBytes(value);
            if (bytes.Length>65535) throw new IOException("String too long");
            return Short(bytes.Length).Bytes(bytes);
        }
        public Packet End(byte id) { return new Packet(id, stream.ToArray()); }
    }

    // Legacy protocol compatibility only. Each direction has independent, continuous state.
    sealed class LegacyStream {
        readonly byte[] table = new byte[256];
        int x,y;
        public LegacyStream(byte[] key) {
            for (int i=0; i<256; i++) table[i]=(byte)i;
            int j=0;
            for (int i=0; i<256; i++) { j=(j+table[i]+key[i%key.Length])&255; Swap(i,j); }
        }
        void Swap(int i,int j) { byte t=table[i]; table[i]=table[j]; table[j]=t; }
        public void Transform(byte[] data,int offset) {
            for(int k=offset;k<data.Length;k++) {
                x=(x+1)&255; y=(y+table[x])&255; Swap(x,y);
                data[k]^=table[(table[x]+table[y])&255];
            }
        }
    }

    public sealed class Wire {
        public const int Limit=1048576;
        static readonly byte[] ToServer={49,31,128,105,20,81,199,27,9,161,58,42,110};
        static readonly byte[] FromServer={114,197,88,60,175,182,129,137,149,203,215,75,128};
        readonly LegacyStream tx,rx;
        public Wire(bool server) {
            tx=new LegacyStream(server ? FromServer : ToServer);
            rx=new LegacyStream(server ? ToServer : FromServer);
        }
        public byte[] Encode(Packet p) {
            int n=5+p.Body.Length;
            if(n>Limit) throw new IOException("Packet too large");
            byte[] frame=new byte[n];
            for(int i=0;i<4;i++) frame[i]=(byte)(n>>(24-i*8));
            frame[4]=p.Id;
            Buffer.BlockCopy(p.Body,0,frame,5,n-5);
            tx.Transform(frame,5);
            return frame;
        }
        static void Fill(Stream stream, byte[] target) {
            int pos=0;
            while(pos<target.Length) {
                int n=stream.Read(target,pos,target.Length-pos);
                if(n<=0) throw new EndOfStreamException();
                pos+=n;
            }
        }
        readonly byte[] header=new byte[5];
        public Packet Read(Stream stream) {
            Fill(stream,header);
            int n=new Reader(header).Int();
            if(n<5 || n>Limit) throw new IOException("Invalid packet length");
            byte[] body=new byte[n-5];
            Fill(stream,body); rx.Transform(body,0);
            return new Packet(header[4],body);
        }
    }
}
