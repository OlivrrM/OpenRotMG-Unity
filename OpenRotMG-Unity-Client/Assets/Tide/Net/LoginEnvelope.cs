using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Tide.Net {
    // Two independent 256-bit keys, provisioned once per private console installation.
    // Only the authenticated envelope goes in the player-owned save.
    public static class LoginEnvelope {
        static byte[] Part(byte[] data,int offset,int length) {
            byte[] part=new byte[length];
            Buffer.BlockCopy(data,offset,part,0,length);
            return part;
        }
        static byte[] Mac(byte[] keys,byte[] data,int n) {
            using(var mac=new HMACSHA256(Part(keys,32,32))) return mac.ComputeHash(data,0,n);
        }
        static RijndaelManaged Cipher(byte[] keys) {
            var aes=new RijndaelManaged();
            aes.BlockSize=128; aes.Mode=CipherMode.CBC; aes.Padding=PaddingMode.PKCS7;
            aes.Key=Part(keys,0,32);
            return aes;
        }
        public static string Protect(byte[] keys,string user,string pass) {
            if(keys.Length!=64||user.Length==0||pass.Length==0||user.IndexOf('\0')>=0||pass.IndexOf('\0')>=0)
                throw new InvalidDataException();
            byte[] plain=Encoding.UTF8.GetBytes(user+"\0"+pass);
            try {
                using(var aes=Cipher(keys)) {
                    aes.GenerateIV();
                    using(var enc=aes.CreateEncryptor()) {
                        byte[] encrypted=enc.TransformFinalBlock(plain,0,plain.Length);
                        int n=17+encrypted.Length;
                        byte[] result=new byte[n+32];
                        result[0]=1;
                        Buffer.BlockCopy(aes.IV,0,result,1,16);
                        Buffer.BlockCopy(encrypted,0,result,17,encrypted.Length);
                        Buffer.BlockCopy(Mac(keys,result,n),0,result,n,32);
                        return Convert.ToBase64String(result);
                    }
                }
            } finally { Array.Clear(plain,0,plain.Length); }
        }
        public static bool Open(byte[] keys,string envelope,out string user,out string pass) {
            user=pass="";
            try {
                if(keys.Length!=64||envelope.Length>2500) return false;
                byte[] data=Convert.FromBase64String(envelope);
                int n=data.Length-32;
                if(n<33||data[0]!=1||(n-17)%16!=0) return false;
                byte[] tag=Mac(keys,data,n);
                int diff=0;
                for(int i=0;i<32;i++) diff|=tag[i]^data[n+i];
                if(diff!=0) return false;
                using(var aes=Cipher(keys)) {
                    aes.IV=Part(data,1,16);
                    using(var dec=aes.CreateDecryptor()) {
                        byte[] plain=dec.TransformFinalBlock(data,17,n-17);
                        try {
                            int pos=Array.IndexOf(plain,(byte)0);
                            if(pos<=0||pos>=plain.Length-1) return false;
                            user=Encoding.UTF8.GetString(plain,0,pos);
                            pass=Encoding.UTF8.GetString(plain,pos+1,plain.Length-pos-1);
                            return true;
                        } finally { Array.Clear(plain,0,plain.Length); }
                    }
                }
            } catch(Exception) { user=pass=""; return false; }
        }
    }
}
