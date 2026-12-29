using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using System.Security.Cryptography;

namespace Tide.Net {
    public sealed class Character {
        public int Id, Type, Level, Fame,Tex1,Tex2;
    }

    public sealed class Account {
        public const string Api = "https://game.openrotmg.org/legacy-api/native-char/list";
        public const int Port = 2050;
        public const string Version = "123.5.1";
        public const string RegisterPath="account/register";
        public const string VerifyPath="account/verify",EmailPath="account/sendVerifyEmail";
        public const string ChangePath="account/changePassword",ForgotPath="account/forgotPassword";
        public const string TermsUrl="https://www.realmofthemadgod.com/TermsofUse.html";
        public static string EmailError(string email) {
            int at=email.IndexOf('@');
            if(at<1||at>64||email.Length>245||email.LastIndexOf('@')!=at||
               email.IndexOf('.',at)<at+2||email.EndsWith(".")||email.StartsWith(".")||
               email.Contains("..")||email.Contains(".@")) return "Enter a valid email address.";
            for(int i=0;i<email.Length;i++) {
                char ch=email[i];
                if(i!=at&&!(ch>='a'&&ch<='z'||ch>='A'&&ch<='Z'||ch>='0'&&ch<='9'||
                    ch=='-'||ch=='.'||i<at&&(ch=='_'||ch=='+'))) return "Enter a valid email address.";
            }
            foreach(string label in email.Substring(at+1).Split('.'))
                if(label.Length==0||label.Length>63||label[0]=='-'||label[label.Length-1]=='-')
                    return "Enter a valid email address.";
            return "";
        }
        public static string PasswordError(string password) {
            if(password.Length<5) return "Password too short";
            if(Encoding.UTF8.GetByteCount(password)>128) return "Password too long";
            foreach(char ch in password) if(char.IsControl(ch)) return "Remove control characters from your password.";
            return "";
        }
        public static string RegistrationError(string email,string password,string repeat,bool agreed) {
            string error=EmailError(email);
            if(error!="")return error;
            error=PasswordError(password);
            if(error!="")return error;
            if(password!=repeat)return "Password does not match";
            return agreed?"":"Must agree to register";
        }
        public static Dictionary<string,string> RegistrationForm(string guest,string email,string password) {
            return new Dictionary<string,string> {{"guid",guest},{"newGUID",email},{"newPassword",password},{"entrytag",""}};
        }
        public static Dictionary<string,string> AccountForm(string action,string email,string password,string replacement) {
            var fields=new Dictionary<string,string> {{"guid",email}};
            if(action==ForgotPath) return fields;
            if(action!=VerifyPath&&action!=EmailPath&&action!=ChangePath) throw new ArgumentException("Unknown account operation");
            fields.Add("password",password);
            if(action==ChangePath) fields.Add("newPassword",replacement);
            return fields;
        }
        // A successful credential check returns Account XML. VerifiedEmail is a
        // direct child whose presence alone matters, even if its text is empty.
        public static bool TryVerify(string reply,out bool verified) {
            verified=false;
            if(String.IsNullOrEmpty(reply)||reply.Length>1048576)return false;
            try {
                XmlElement root=ReadRoot(reply);
                if(root==null||root.Name!="Account")return false;
                verified=root["VerifiedEmail"]!=null;
                return true;
            } catch(XmlException) { return false; }
        }
        public static bool Succeeded(string reply) {
            if(reply==null)return false;
            string xml=reply.Trim();
            return xml=="<Success/>"||xml=="<Success />";
        }
        // Never display a response body that might contain credentials.
        public static bool GuestConverted(string body) {
            return body!=null&&body.Contains("guest identity has been converted");
        }
        public static string RegistrationReply(string body) {
            string reply=body==null?"":body.Trim();
            if(Succeeded(reply)) return "";
            if(reply.Contains("email already registered")) return "Email already registered. Choose Sign in.";
            if(reply.Contains("invalid email")) return "Enter a valid email address.";
            if(GuestConverted(reply)) return "Guest already registered. Choose Sign in.";
            if(reply.Contains("busy")) return "Account service busy. Try again shortly.";
            return "Registration declined. Check your details and retry.";
        }
        // Public SubjectPublicKeyInfo from the official 123.5.1 native distribution.
        const string PublishedKey =
            "MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEAtLKKp3QmwJ4vZ1OAMbJ1"+
            "TZfeLlYad/O5153x2Kp6engYP1a8iZd8yPuDna5+AbtY2pMDD8QKJaj956iWbDoB"+
            "zYqW0Yd/L9Z/l8O1MuRqT/eAeWjgN04Cz3c6p3kGIMtnQ/lhMwKjv1beUQu7vPzr"+
            "qIW0x/t3OE8Y6oPpI0X2YWtxzbHjiydr2STpboBfhdvMVYUqqwFqDqGvf8K54yUM"+
            "nPGrtcvLLvikAJhcmQleUsHYoGb27ZFQZKLaTMdmS5gpVqkbTktzdne+j3XibPVE"+
            "xU1hgMVnmwPlHBuqPLt4Ww3FItS9ccXbqR1xMw5C4aBw+804mL4UanPodD1p53uHdQIDAQAB";
        public readonly List<Character> Characters = new List<Character>();
        public string Host, Name;
        public int Capacity;
        public int OwnedRows { get { return Math.Max(Characters.Count,Math.Min(14,Capacity)); } }
        public int RosterRows { get { return OwnedRows+(SlotPrice>0&&OwnedRows<14?1:0); } }
        public string NextSlotName {
            get {
                int slot=OwnedRows+1;
                return "Buy "+slot+(slot==2?"nd":slot==3?"rd":"th")+" Character Slot";
            }
        }
        public int Fame,Credits,SlotPrice,Stars;
        public readonly Dictionary<int,int> BestFame=new Dictionary<int,int>();
        public readonly List<string> Tags=new List<string>(),Icons=new List<string>();
        public readonly List<int> Dates=new List<int>();
        public static readonly int[] Goals={20,150,400,800,2000};
        public static int NextFameGoal(int fame) {
            foreach(int goal in Goals) if(fame<goal) return goal;
            return -1; // All class quests complete, as reported by the server.
        }
        public readonly List<string> News=new List<string>();
        static int Value(XmlNode root,string field) {
            XmlNode item=root.SelectSingleNode(field); int result;
            return item!=null&&int.TryParse(item.InnerText,out result)?result:0;
        }
        public readonly Dictionary<int,int> BestLevel=new Dictionary<int,int>();
        public int Best(int type) {
            int value;
            return BestLevel.TryGetValue(type,out value)?value:0;
        }

        static XmlElement ReadRoot(string reply) {
            XmlReaderSettings settings=new XmlReaderSettings();
            settings.ProhibitDtd=true;
            settings.XmlResolver=null;
            XmlDocument doc=new XmlDocument();
            doc.XmlResolver=null;
            using (XmlReader r=XmlReader.Create(new StringReader(reply),settings)) doc.Load(r);
            return doc.DocumentElement;
        }
        public static Account Parse(string reply,bool local=false) {
            if (String.IsNullOrEmpty(reply) || reply.Length>1048576) throw new IOException("Invalid roster");
            XmlElement root=ReadRoot(reply);
            if(root.Name!="Chars") throw new IOException("Sign-in declined. Check account details.");
            var account=new Account();
            account.Capacity=Int32.Parse(root.GetAttribute("maxNumChars"));
            account.Name=root.SelectSingleNode("Account/Name").InnerText;
            account.Fame=Value(root,"Account/Stats/Fame"); account.Credits=Value(root,"Account/Credits");
            account.SlotPrice=Value(root,"Account/NextCharSlotPrice");
            foreach(XmlNode news in root.SelectNodes("News/Item")) {
                if(news["Title"]==null) continue;
                account.News.Add(news["Title"].InnerText);
                account.Tags.Add(news["TagLine"]==null?"":news["TagLine"].InnerText);
                account.Icons.Add(news["Icon"]==null?"":news["Icon"].InnerText);
                account.Dates.Add(Value(news,"Date"));
            }
            account.Host=root.SelectSingleNode("Servers/Server/DNS").InnerText.Trim().ToLowerInvariant();
            if(local ? account.Host!="127.0.0.1" : !account.Host.EndsWith(".openrotmg.org",StringComparison.Ordinal) || Uri.CheckHostName(account.Host)!=UriHostNameType.Dns)
                throw new IOException("Unexpected game host");
            foreach(XmlElement c in root.SelectNodes("Account/Stats/ClassStats")) {
                string raw=c.GetAttribute("objectType");
                int type=raw.StartsWith("0x",StringComparison.OrdinalIgnoreCase)?Convert.ToInt32(raw,16):Int32.Parse(raw);
                account.BestLevel[type]=Int32.Parse(c["BestLevel"].InnerText);
                int fame=Value(c,"BestFame");
                account.BestFame[type]=fame;
                foreach(int goal in Goals) if(fame>=goal) account.Stars++;
            }
            foreach(XmlElement c in root.SelectNodes("Char")) {
                int id=Int32.Parse(c.GetAttribute("id"));
                // Zero is the create-new sentinel. Never turn a broken saved ID into a create.
                if(id<=0) throw new IOException("Invalid saved character ID");
                account.Characters.Add(new Character { Id=id, Fame=Value(c,"CurrentFame"),Tex1=Value(c,"Tex1"),Tex2=Value(c,"Tex2"),
                    Level=Int32.Parse(c["Level"].InnerText), Type=Int32.Parse(c["ObjectType"].InnerText) });
            }
            return account;
        }

        static string Seal(RSACryptoServiceProvider rsa,string s) {
            if(String.IsNullOrEmpty(s)) return "";
            return Convert.ToBase64String(rsa.Encrypt(Encoding.UTF8.GetBytes(s),false));
        }
        public static Packet Hello(string user,string pass,int destination,int stamp,byte[] transfer,string localKey=null) {
            if(transfer.Length!=0 && transfer.Length!=16) throw new IOException("Invalid transfer");
#if UNITY_WEBGL && !UNITY_EDITOR
            if(localKey!=null) throw new IOException("Unsupported browser host");
            return Handshake(destination,stamp,transfer,WebTransport.Seal(PublishedKey,user),WebTransport.Seal(PublishedKey,pass));
#else
            byte[] der=Convert.FromBase64String(localKey??PublishedKey);
            if(der.Length!=294) throw new IOException("Invalid public key format");
            RSAParameters parameters=new RSAParameters();
            parameters.Modulus=new byte[256]; parameters.Exponent=new byte[3];
            Array.Copy(der,33,parameters.Modulus,0,256);
            Array.Copy(der,291,parameters.Exponent,0,3);
            using(var rsa=new RSACryptoServiceProvider()) {
                rsa.PersistKeyInCsp=false;
                rsa.ImportParameters(parameters);
                return Handshake(destination,stamp,transfer,Seal(rsa,user),Seal(rsa,pass));
            }
#endif
        }
        static Packet Handshake(int destination,int stamp,byte[] transfer,string guid,string password) {
            return new Writer().Text(Version).Int(destination).Text(guid).Text(password).Text("")
                    .Int(stamp).Short(transfer.Length).Bytes(transfer).Int(0)
                    .Text("").Text("").Text("").Text("OpenRotMG-Unity").End(17);
        }
    }
}
