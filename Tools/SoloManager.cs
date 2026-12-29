using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Json=System.Collections.Generic.Dictionary<string,object>;
[assembly:System.Reflection.AssemblyVersion("0.6.23.0")]
internal sealed class Manager : Form {
    const string version="0.6.23";
    const string releases="https://github.com/OlivrrM/OpenRotMG-Unity/releases";
    static readonly string root=AppDomain.CurrentDomain.BaseDirectory, data=Path.Combine(root,"data");
    static string dir,backup,db,logPath,loginFile,settings;
    static int population;
    static string mode;
    static readonly object sync=new object();
    static readonly Encoding utf=new UTF8Encoding(false);
    static string Encode(string s) {return Convert.ToBase64String(utf.GetBytes(s));}
    static string PathOf(string file) {return Path.Combine(dir,file);}
    static string Quoted(string value) {
        if(value.Contains("\"")||value.EndsWith("\\"))throw new InvalidDataException();
        return "\""+value+"\"";
    }
    static void Write(string file,string content,bool secure) {
        byte[] b=utf.GetBytes(content);
        if(secure)b=ProtectedData.Protect(b,null,DataProtectionScope.CurrentUser);
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllBytes(tmp,b);
        if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
    }
    static string Unseal(string file) {
        return utf.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser));
    }
    public static string Identity(string name) {
        string file=PathOf(name);
        if(!File.Exists(file))using(var f=new FileStream(file,FileMode.CreateNew,FileAccess.Write))
            using(var writer=new StreamWriter(f,utf))writer.Write(Guid.NewGuid().ToString("N"));
        return Guid.ParseExact(File.ReadAllText(file).Trim(),"N").ToString("N");
    }
    public static void Log(string line) {
        lock(sync) try {
            if(File.Exists(logPath)&&new FileInfo(logPath).Length>1024*1024)File.WriteAllText(logPath,"",utf);
            File.AppendAllText(logPath,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+line+Environment.NewLine,utf);
        } catch(IOException){}
    }
    static void ServerLog(string line) {
        if(String.IsNullOrEmpty(line))return;
        // Keep the engine's event message only, dropping fields like paths, tokens and request data.
        try {
            Json evt=new JavaScriptSerializer().Deserialize<Json>(line);
            string msg=(string)((Json)evt["fields"])["message"];
            if(!System.Text.RegularExpressions.Regex.IsMatch(msg,@"^[\w .,\-()]{1,175}$"))return;
            if(msg=="game audit fact"||msg.Contains("setpiece placed")||msg=="landmark chest rewards created"||msg=="linked Realm site placed")return;
            Log(evt["level"]+"  "+msg);
        } catch {}
    }
    static Process Child(params string[] args) {
        var p=new Process();
        var s=p.StartInfo;
        s.FileName=Path.Combine(root,"OpenRotMG-Local.exe");
        s.WorkingDirectory=root;s.UseShellExecute=false;s.CreateNoWindow=true;
        s.Arguments=String.Join(" ",args.Select(Quoted));
        s.RedirectStandardInput=s.RedirectStandardOutput=s.RedirectStandardError=true;
        s.StandardOutputEncoding=utf;
        s.EnvironmentVariables["RUST_LOG"]="openrotmg=info";
        s.EnvironmentVariables.Remove("UNITY_WORLD_RULES");
        if(args[0]=="--unity-solo")s.EnvironmentVariables["UNITY_WORLD_RULES"]=rules.Arguments();
        p.ErrorDataReceived+=delegate(object sender,DataReceivedEventArgs e){ServerLog(e.Data);};
        p.Start();p.BeginErrorReadLine();
        return p;
    }
    static Json Save(string operation,string secret,params string[] args) {
        using(var p=Child(new[]{"--local-save",operation}.Concat(args).ToArray())) {
            if(secret!=null) {
                var bytes=utf.GetBytes(secret);p.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
                Array.Clear(bytes,0,bytes.Length);
            }
            p.StandardInput.Close();
            string reply=p.StandardOutput.ReadToEnd();p.WaitForExit();
            Json answer=new JavaScriptSerializer().Deserialize<Json>(reply.Trim());
            if(answer==null||p.ExitCode!=0||answer.ContainsKey("error")) {
                Log(operation+" did not complete");
                throw new ApplicationException(answer!=null&&answer.ContainsKey("error")?(string)answer["error"]:"Check local saves before retrying. Close any other singleplayer session first.");
            }
            Log(operation+" completed");return answer;
        }
    }
    static string SnapshotName(string reason) {
        return Path.Combine(backup,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"_"+reason+".sqlite");
    }
    static void Snapshot(string reason) {
        if(!File.Exists(db))throw new ApplicationException("Play once or import an account before backing up.");
        Save("snapshot",null,dir,data,SnapshotName(reason));
    }
    public class Rules {
        public int Players=85,Realms=2,Veterans=0,Min=1800,Max=5400,Keep=10;
        public string Seed="0";
        public bool Auto=true,Logs=false;
        public string Arguments() {
            ulong seed;
            if(!UInt64.TryParse(Seed,out seed)||Min<30||Max>86400||Min>Max||Players<=population||Players>85||
               Realms<1||Realms>8||Veterans<0||Veterans>20||Keep<1||Keep>100)
                throw new ApplicationException("Check the seed and bot times. Leave at least one player slot free for yourself.");
            return String.Join(",",Players,Realms,seed,Veterans,Min,Max);
        }
    }
    static Rules rules;
    static void LogsWindow() {
        Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--logs "+Quoted(dir)+" "+population){UseShellExecute=false});
    }
    static void Ready(string ready,string user,string pass) {
        Console.WriteLine(ready+" "+Encode(user)+" "+(pass.Length==0?"-":Encode(pass)));
        Console.Out.Flush();
        Log("World ready");
        if(rules.Logs)try {LogsWindow();}catch {Log("Could not open separate log window");}
    }
    // Separate log windows can stop the listener without interrupting the owner's game.
    sealed class Hosting : IDisposable {
        readonly System.Threading.EventWaitHandle stop;
        readonly string file;
        readonly System.Threading.Thread thread;
        public Hosting(WorldLink link,string invite) {
            string eventName="Local\\OpenRotMG-"+Guid.NewGuid().ToString("N");
            stop=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,eventName);
            file=PathOf("hosting.bin");
            Write(file,eventName+"\n"+invite,true);
            thread=new System.Threading.Thread(new System.Threading.ThreadStart(delegate {
                stop.WaitOne();link.Dispose();
                try {File.Delete(file);} catch(IOException){}
                Log("Hosting stopped");
            }));
            thread.IsBackground=true;thread.Start();
        }
        public void Dispose(){stop.Set();thread.Join(1000);stop.Dispose();}
    }
    static void Run(string ticket) {
        string invite="",user="",pass="";
        if(ticket!="") {
            string path=PathOf("session-"+Int32.Parse(ticket));
            invite=Unseal(path);File.Delete(path);
        }
        using(var link=new WorldLink()) {
            if(invite.StartsWith("Join ")) {
                Log("Connecting to a LAN world");
                try {
                    string hello=link.Join(invite.Substring(5),out user);
                    Ready(hello,user,"");
                } catch {throw new ApplicationException("World unavailable. Check the invitation, network and host firewall.");}
                Console.ReadLine();return;
            }
            if(File.Exists(loginFile)) {
                var login=Unseal(loginFile).Split('\n');
                user=login[0];pass=login[1];
                if(pass.Length<5)throw new InvalidDataException();
            } else user=Identity("unity.guest");
            Log("Starting local world with "+population+" bots and "+rules.Realms+" initial realms");
            if(File.Exists(db)&&rules.Auto) {
                Snapshot("Before starting");
                foreach(var f in new DirectoryInfo(backup).GetFiles("*_Before starting.sqlite")
                        .Where(f=>System.Text.RegularExpressions.Regex.IsMatch(f.Name,@"^\d{8}-\d{6}-\d{3}_Before starting\.sqlite$"))
                        .OrderByDescending(f=>f.Name).Skip(rules.Keep))
                    try {f.Delete();} catch(IOException){Log("Could not rotate an old automatic backup");}
            }
            using(var p=Child("--unity-solo",dir,population.ToString())) {
                bool ready=false;Hosting hosting=null;
                try {
                    string line;
                    while((line=p.StandardOutput.ReadLine())!=null) {
                        if(!line.StartsWith("UNITY_SOLO ")) {ServerLog(line);continue;}
                        if(invite.StartsWith("Host ")) {
                            try {link.Host(invite.Substring(5),line,Identity("world.id"));}
                            catch {throw new ApplicationException("Cannot host on this adapter. Check the selected address and port.");}
                            hosting=new Hosting(link,invite.Substring(5));
                            Log("LAN invitation active");
                        }
                        Ready(line,user,pass);ready=true;
                        break;
                    }
                    if(!ready)throw new ApplicationException("Server could not start. Check logs and close any other game.");
                    // Do not mix ReadLine and BeginOutputReadLine on one process stream.
                    var reader=new System.Threading.Thread(new System.Threading.ThreadStart(delegate {
                        try {string s;while((s=p.StandardOutput.ReadLine())!=null)ServerLog(s);}
                        catch(IOException) {} catch(ObjectDisposedException) {}
                    }));
                    reader.IsBackground=true;reader.Start();
                    Console.ReadLine();
                } finally {
                    if(hosting!=null)hosting.Dispose();
                    p.StandardInput.Close();
                    p.WaitForExit(5000);
                    Log("Local session closed");
                }
            }
        }
    }
    [STAThread] static int Main(string[] args) {
        if(args.Length<3)return 1;
        mode=args[0];
        try {
            dir=Path.GetFullPath(args[1]);population=Math.Min(20,Math.Max(0,Int32.Parse(args[2])));
            backup=PathOf("Backups");db=PathOf("game.db");settings=PathOf("world.json");
            loginFile=PathOf("local-login.bin");logPath=PathOf("singleplayer.log");
            Directory.CreateDirectory(backup);
            rules=File.Exists(settings)?new JavaScriptSerializer().Deserialize<Rules>(File.ReadAllText(settings)):new Rules();
            if(mode=="--run") {Run(args.Length>3?args[3]:"");return 0;}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            using(var form=new Manager()){Application.Run(form);return form.result;}
        } catch(Exception e) {
            string msg=e is ApplicationException?e.Message:"Cannot open singleplayer. Check the save folder and server files.";
            if(logPath!=null)try {Log(msg+" ("+e.GetType().Name+")");} catch {}
            if(mode=="--run") {Console.WriteLine("FAILED "+msg);Console.Out.Flush();}
            else MessageBox.Show(msg,"OpenRotMG");
            return 1;
        }
    }

    int result=1;
    TabControl tabs=new TabControl();
    Label status;
    NumericUpDown bots,players,realms,veterans,min,max,keep,port;
    TextBox seed,address,search,events;
    CheckBox enable,auto,startLog;
    ComboBox network;
    ListView accounts,backups;
    System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    static Color ink=Color.FromArgb(41,50,63);
    static Color blue=Color.FromArgb(26,82,143);
    static T At<T>(Control page,T obj,int x,int y,int w,int h) where T:Control {
        obj.SetBounds(x,y,w,h);page.Controls.Add(obj);return obj;
    }
    static Label Note(Control page,string text,int x,int y,int w=708,int h=24) {
        return At(page,new Label {Text=text,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true},x,y,w,h);
    }
    static void Title(Control page,string title,int y) {
        var l=Note(page,title,20,y,700,32);l.Font=new Font("Segoe UI",12,FontStyle.Bold);l.ForeColor=blue;
    }
    void Try(Action action) {
        try {UseWaitCursor=true;action();}
        catch(Exception e) {MessageBox.Show(this,e.Message,"OpenRotMG",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        finally {UseWaitCursor=false;}
    }
    Button Btn(Control p,string text,int x,int y,int w,Action action,bool primary=false) {
        var b=At(p,new Button {Text=text,UseMnemonic=false,BackColor=primary?blue:Color.White,ForeColor=primary?Color.White:ink,FlatStyle=FlatStyle.Flat},x,y,w,35);
        b.FlatAppearance.BorderColor=primary?blue:Color.LightSteelBlue;
        b.Click+=delegate {Try(action);};return b;
    }
    TabPage Tab(string text) {
        var page=new TabPage(text){BackColor=Color.White,AutoScroll=true};
        tabs.TabPages.Add(page);return page;
    }
    static NumericUpDown Number(Control p,int x,int y,int lower,int upper,int n) {
        return At(p,new NumericUpDown {Minimum=lower,Maximum=upper,Value=n},x,y,100,30);
    }
    static CheckBox Tick(Control p,string label,int x,int y,bool value) {
        return At(p,new CheckBox {Text=label,Checked=value},x,y,335,30);
    }
    static ListView Table(Control p,int y,int height,params string[] headers) {
        var grid=At(p,new ListView {View=View.Details,FullRowSelect=true,HideSelection=false,MultiSelect=false,BorderStyle=BorderStyle.FixedSingle},20,y,704,height);
        for(int i=0;i<headers.Length;i+=2)grid.Columns.Add(headers[i],Int32.Parse(headers[i+1]));
        return grid;
    }
    static ListViewItem Selected(ListView table) {
        if(table.SelectedItems.Count!=1)throw new ApplicationException("Select a row first.");
        return table.SelectedItems[0];
    }
    bool Confirm(string text) {
        return MessageBox.Show(this,text,"OpenRotMG",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }
    static void Open(string file) { Process.Start(new ProcessStartInfo(file){UseShellExecute=true}); }
    Manager() {
        Icon=System.Drawing.Icon.ExtractAssociatedIcon(typeof(Manager).Assembly.Location);
        Text="OpenRotMG  |  "+(mode=="--logs"?"Server logs":"Singleplayer");
        Font=new Font("Segoe UI",10);ForeColor=ink;BackColor=Color.FromArgb(242,245,249);
        AutoScaleMode=AutoScaleMode.Dpi;
        StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        ClientSize=new Size(780,564);
        At(this,tabs,12,12,756,490);tabs.Padding=new Point(13,8);
        status=Note(this,"",16,511,525,39);
        if(mode=="--logs") {
            Logs(Tab("Live server log"));
            Btn(this,"Close",604,512,154,Close);return;
        }
        Server(Tab("Server"));Worlds(Tab("Multiplayer"));Accounts(Tab("Accounts"));
        Backups(Tab("Backups"));Updates(Tab("Updates"));Logs(Tab("Logs"));
        Btn(this,"Cancel",535,512,85,Close);
        Btn(this,"Apply & close",630,512,136,delegate{Finish("");},true);
        tabs.SelectedIndex=mode=="--worlds"?1:0;
        tabs.SelectedIndexChanged+=delegate {
            if(tabs.SelectedIndex==2)Try(RefreshAccounts);
            if(tabs.SelectedIndex==3)Try(RefreshBackups);
        };
        status.Text="Changes to server settings take effect the next time you play.";
    }
    protected override void Dispose(bool disposing) {if(disposing)timer.Dispose();base.Dispose(disposing);}
    void Server(Control p) {
        Title(p,"Local world",12);
        Note(p,"Player limit (including bots)",20,56,235);players=Number(p,263,56,1,85,rules.Players);
        Note(p,"Starting realms",397,56,203);realms=Number(p,622,56,1,8,rules.Realms);
        Note(p,"Realm seed",20,94,222);seed=At(p,new TextBox{Text=rules.Seed},263,94,230,28);
        Note(p,"Unsigned whole number",505,94,220);
        Title(p,"Adventurers",142);
        enable=Tick(p,"Enable server-side bots",20,181,population>0);
        bots=Number(p,263,183,1,20,Math.Max(1,population));
        Note(p,"Veteran bots",397,183,203);veterans=Number(p,622,183,0,20,rules.Veterans);
        Note(p,"Shortest session (seconds)",20,224,240);min=Number(p,263,224,30,86400,rules.Min);
        Note(p,"Longest session (seconds)",397,224,222);max=Number(p,622,224,30,86400,rules.Max);
        EventHandler toggle=delegate {bots.Enabled=min.Enabled=max.Enabled=veterans.Enabled=enable.Checked;veterans.Maximum=bots.Value;};
        enable.CheckedChanged+=toggle;bots.ValueChanged+=toggle;toggle(null,null);
        Title(p,"Startup",273);
        auto=Tick(p,"Back up before starting",20,312,rules.Auto);
        Note(p,"Automatic copies to keep",397,314,221);keep=Number(p,622,314,1,100,rules.Keep);
        startLog=Tick(p,"Open logs in a separate window",20,353,rules.Logs);
        Note(p,"Manual backups and recovery copies made before changes are kept until you remove them.",20,399);
    }
    void Finish(string request) {
        population=enable.Checked?(int)bots.Value:0;
        var config=new Rules {Auto=auto.Checked,Logs=startLog.Checked,Keep=(int)keep.Value,
            Realms=(int)realms.Value,Players=(int)players.Value,Seed=seed.Text.Trim(),
            Veterans=(int)veterans.Value,Min=(int)min.Value,Max=(int)max.Value};
        config.Arguments();
        Write(settings,new JavaScriptSerializer().Serialize(config),false);
        if(request!="")Write(PathOf("session-"+Process.GetCurrentProcess().Id),request,true);
        result=(request==""?100:200)+population;Close();
    }
    void Worlds(Control p) {
        Title(p,"Host a world",14);
        Note(p,"Invite Windows players over your home network or a private VPN. Only invite trusted friends.\nThe host keeps the world. Leaving singleplayer closes the port and expires the invitation.",20,49,705,57);
        network=At(p,new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList},20,124,235,31);
        network.Items.AddRange(WorldLink.Addresses().Cast<object>().ToArray());
        if(network.Items.Count>0)network.SelectedIndex=0;
        Note(p,"TCP port",275,124,85);port=Number(p,355,124,1024,65535,47833);
        Btn(p,"Host world",535,119,185,delegate {
            if(network.SelectedIndex<0)throw new ApplicationException("Connect to a private Wi-Fi or Ethernet network first.");
            string code=network.Text+":"+port.Value+"/"+Guid.NewGuid().ToString("N");
            if(!Confirm("Start hosting on your home network and copy this invitation to your clipboard?\n\n"+code+"\n\nOnly use a trusted LAN. Traffic stays on this network and is not encrypted by the invitation. Allow private network access if Windows asks."))return;
            Clipboard.SetText(code);Finish("Host "+code);
        },true);
        Note(p,"To copy your invitation again or stop sharing, open Options > Server logs while playing.",20,171);
        Title(p,"Join a friend's world",222);
        Note(p,"Paste the invitation your friend copied when hosting with OpenRotMG-Unity.\nYour local characters stay here. A separate guest character is saved in your friend's world.",20,264,701,55);
        address=At(p,new TextBox(),20,337,502,30);
        Btn(p,"Join world",535,332,185,delegate {string code=address.Text.Trim();
            if(OpenLauncherWorld(code))return;
            WorldLink.Check(code);Finish("Join "+code);},true);
        Note(p,"Original launcher addresses and trycloudflare.com invitations open in your browser.",20,396);
    }
    bool OpenLauncherWorld(string code) {
        Uri uri;
        if(!Uri.TryCreate(code.Contains("://")?code:"http://"+code,UriKind.Absolute,out uri)||
            uri.UserInfo!=""||uri.AbsolutePath!="/"||uri.Query!=""||uri.Fragment!="")return false;
        IPAddress ip;
        bool tunnel=uri.Scheme=="https"&&uri.IsDefaultPort&&uri.Host.EndsWith(".trycloudflare.com",StringComparison.OrdinalIgnoreCase);
        bool lan=uri.Scheme=="http"&&IPAddress.TryParse(uri.Host,out ip)&&WorldLink.Private(ip);
        if(!tunnel&&!lan)return false;
        if(lan&&uri.IsDefaultPort)uri=new UriBuilder(uri){Port=47833}.Uri;
        if(Confirm("Open the original OpenRotMG launcher world at "+uri.AbsoluteUri+" in your browser? Only open a link from a trusted friend. Use a new account for this world."))Open(uri.AbsoluteUri);
        return true;
    }
    void Accounts(Control p) {
        Title(p,"Local accounts",12);
        accounts=Table(p,54,176,"Character name","175","Local login","318","Heroes","73","Selected","97");
        Btn(p,"Use selected",20,244,145,()=>Login(false),true);
        Btn(p,"Edit local login",176,244,153,()=>Login(true));
        Btn(p,"Use original guest",340,244,174,delegate {File.Delete(loginFile);RefreshAccounts();});
        Btn(p,"Refresh accounts",527,244,195,RefreshAccounts);
        Btn(p,"Import account",20,291,174,Import);
        Btn(p,"Export selected",205,291,172,Export);
        Btn(p,"Export live account",388,291,192,()=>Open("https://openrotmg.org/export/"));
        Note(p,"Import a live export or another local account file. Only use a new, local password.\nSelected logins are protected by Windows for your user profile. Switching back to the original guest removes the saved login. Keep exports private. They contain account data.",20,346,708,87);
    }
    void RefreshAccounts() {
        accounts.Items.Clear();
        if(!File.Exists(db)){status.Text="No saves yet. Import an account or press Play.";return;}
        string login=File.Exists(loginFile)?Unseal(loginFile).Split('\n')[0]:"";
        // JavaScriptSerializer can represent nested JSON arrays as ArrayList or object[].
        var rows=Save("accounts",null,dir)["accounts"] as System.Collections.IList;
        if(rows==null) throw new InvalidDataException("The local server returned an invalid account list.");
        foreach(Json a in rows) {
            string email=(string)a["login"];
            var item=new ListViewItem(new[]{(string)a["name"],email==""?"Guest":email,a["heroes"].ToString(),email!=""&&email==login?"Active":""});
            item.Tag=a;accounts.Items.Add(item);
        }
        status.Text=login==""?"Playing as the original guest":"Selected local account: "+login;
    }
    string Prompt(ref string login,bool edit,string heading) {
        using(var f=new Form {Text=heading,Icon=Icon,Font=Font,ClientSize=new Size(478,266),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false}) {
            Note(f,"Local login",14,18,136);Note(f,"Password",14,58,136);
            var name=At(f,new TextBox{Text=login,ReadOnly=!edit||heading.StartsWith("Choose")},157,18,304,29);
            var password=At(f,new TextBox{UseSystemPasswordChar=true},157,58,304,29);
            var confirm=At(f,new TextBox{UseSystemPasswordChar=true,Visible=edit},157,98,304,29);
            if(edit)Note(f,"Confirm",14,98,136);
            Note(f,"Use a local password only. Windows will protect it for this profile.",14,133,446,53);
            var ok=At(f,new Button {Text="Continue",DialogResult=DialogResult.OK},313,205,147,37);
            f.AcceptButton=ok;
            f.Shown+=delegate{password.Focus();};
            if(f.ShowDialog(this)!=DialogResult.OK)return null;
            int n=utf.GetByteCount(password.Text);
            if(!name.Text.Contains("@")||n<5||n>128||edit&&password.Text!=confirm.Text)
                throw new ApplicationException("Check your email and password. Passwords must match and be 5 to 128 bytes.");
            login=name.Text.Trim().ToLowerInvariant();
            return password.Text;
        }
    }
    void Login(bool edit) {
        var a=(Json)Selected(accounts).Tag;
        string prior=(string)a["login"],login=prior;
        if(prior=="")throw new ApplicationException("Use Original Guest for your own guest. To convert a guest, export and import it as a local account.");
        string pass=Prompt(ref login,edit,edit?"Change local login":"Select local account");
        if(pass==null)return;
        if(edit) {
            if(!Confirm("Change this local login and password? A recovery backup will be created."))return;
            Save("account-edit",new JavaScriptSerializer().Serialize(new[]{prior,login,pass}),dir,data,a["id"].ToString(),SnapshotName("Before login change"));
        }
        Write(loginFile,login+"\n"+pass,true);RefreshAccounts();
    }
    void Export() {
        var a=(Json)Selected(accounts).Tag;
        using(var file=new SaveFileDialog {FileName="OpenRotMG-"+a["id"]+".json",Filter="Account (*.json)|*.json"}) {
            if(file.ShowDialog(this)!=DialogResult.OK)return;
            if(File.Exists(file.FileName))throw new ApplicationException("Choose a new filename to protect your previous export.");
            Save("export",null,dir,data,a["id"].ToString(),file.FileName);status.Text="Account exported.";
        }
    }
    void Import() {
        using(var file=new OpenFileDialog {Filter="OpenRotMG exports|*.json;*.openrotmg;*.account|All files|*.*"}) {
            if(file.ShowDialog(this)!=DialogResult.OK)return;
            Json preview=Save("preview",null,dir,data,file.FileName);
            bool replace=(bool)preview["replaced"];
            string login=(string)preview["login"],original=login;
            if(!Confirm((replace?"Replace the matching account with ":"Import ")+preview["name"]+" ("+preview["character_count"]+" characters)?\n\n"+login+"\n\nExisting progress will be backed up first."))return;
            string pass=Prompt(ref login,true,"Choose a new local password");
            if(pass==null)return;
            if(login!=original.ToLowerInvariant())throw new ApplicationException("The import must keep the exported login. Edit it after import.");
            Save(replace?"replace":"import",pass,dir,data,file.FileName,SnapshotName("Before import"),(string)preview["expected"]);
            Write(loginFile,original+"\n"+pass,true);
            RefreshAccounts();
        }
    }

    void Backups(Control p) {
        Title(p,"All local accounts and progress",12);
        backups=Table(p,55,189,"Created","236","Reason","277","Size","146");
        Btn(p,"Back up now",20,259,144,delegate{Snapshot("Manual");RefreshBackups();},true);
        Btn(p,"Restore selected...",175,259,180,delegate {
            string file=(string)Selected(backups).Tag;
            Json preview=Save("verify-snapshot",null,file,data);
            if(!Confirm("Restore "+preview["account_count"]+" accounts and "+preview["character_count"]+" characters from "+File.GetLastWriteTime(file)+"?\n\nThis replaces all current local progress. The server will create a recovery copy first."))return;
            Save("restore",null,dir,data,file,SnapshotName("Before restore"));
            File.Delete(loginFile);RefreshBackups();status.Text="Restored. Select your login again in Accounts.";
        });
        Btn(p,"Refresh",366,259,112,RefreshBackups);
        Btn(p,"Open backup folder",490,259,234,()=>Open(backup));
        Title(p,"Save location",312);Note(p,dir,20,351,701,32);
        Btn(p,"Open save folder",20,395,181,()=>Open(dir));
    }
    void RefreshBackups() {
        backups.Items.Clear();
        foreach(var f in new DirectoryInfo(backup).EnumerateFiles().Where(f=>(f.Extension==".sqlite"||f.Extension==".db")&&!f.Attributes.HasFlag(FileAttributes.ReparsePoint)).OrderByDescending(f=>f.LastWriteTimeUtc)) {
            var item=new ListViewItem(new[]{f.LastWriteTime.ToString(),Path.GetFileNameWithoutExtension(f.Name).Split('_').Last(),(f.Length/1048576d).ToString("0.00")+" MB"});
            item.Tag=f.FullName;backups.Items.Add(item);
        }
        if(backups.Items.Count>0)backups.Items[0].Selected=true;
        status.Text=backups.Items.Count+" backups. Store copies privately.";
    }
    void Logs(Control p) {
        Note(p,"Search",20,21,73);search=At(p,new TextBox(),98,20,300,28);
        var copy=Btn(p,"Copy report",410,15,140,delegate {Clipboard.SetText("OpenRotMG-Unity "+version+Environment.NewLine+events.Text);status.Text="Copied the visible log.";});
        if(mode!="--logs")Btn(p,"Pop out",563,15,160,LogsWindow);
        else if(File.Exists(PathOf("hosting.bin"))) {
            try {
                var details=Unseal(PathOf("hosting.bin")).Split('\n');
                var stop=System.Threading.EventWaitHandle.OpenExisting(details[0]);
                FormClosed+=delegate {stop.Dispose();};
                search.Width=177;copy.Left=287;
                Btn(p,"Copy invite",439,15,133,delegate {
                    if(!stop.WaitOne(0)){Clipboard.SetText(details[1]);status.Text="Invitation copied.";}
                    else status.Text="Hosting has ended.";
                });
                Btn(p,"Stop hosting",583,15,142,delegate {
                    if(Confirm("Disconnect your guests and keep playing locally?")){stop.Set();status.Text="Hosting has ended.";}
                });
            } catch (System.Threading.WaitHandleCannotBeOpenedException) {} catch(IOException) {}
        }
        events=At(p,new TextBox {ReadOnly=true,Multiline=true,WordWrap=false,ScrollBars=ScrollBars.Both,Font=new Font("Consolas",9),BackColor=Color.White},20,65,705,367);
        DateTime seen=DateTime.MinValue;
        EventHandler reload=delegate {
            if(!p.Visible)return;
            try {
                var time=File.GetLastWriteTimeUtc(logPath);
                if(time==seen)return;
                string term=search.Text;
                var lines=File.Exists(logPath)?File.ReadAllLines(logPath):new[]{"No server logs yet."};
                events.Lines=lines.Where(l=>l.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
                events.SelectionStart=events.TextLength;events.ScrollToCaret();seen=time;
            } catch(IOException) {}
        };
        search.TextChanged+=delegate{seen=DateTime.MinValue;reload(null,null);};
        timer.Interval=700;timer.Tick+=reload;timer.Start();
    }
    string latest;
    bool updating;
    void Updates(Control p) {
        Title(p,"OpenRotMG-Unity for Windows",17);
        Note(p,"Installed version  "+version+"\nChecks GitHub for OpenRotMG-Unity, including its launcher and bundled singleplayer server.\nThe standalone OpenRotMG Singleplayer app updates separately.",20,55,708,78);
        var label=Note(p,"Check for a newer Unity release.",20,143,700,42);
        Button download=null;
        Btn(p,"Check for updates",20,207,198,delegate{if(!updating)CheckRelease(label,download,false);},true);
        download=Btn(p,"Install in a new folder",232,207,221,delegate{if(!updating)CheckRelease(label,download,true);});
        download.Enabled=false;
        Btn(p,"View releases",467,207,162,()=>Open(releases));
        Note(p,"Select a parent folder. After verifying the package, the updater creates a new game folder there.\nClose this game, then run Play.cmd from the new folder. Keep the old version until you have tried the update.",20,279,701,101);
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(updating){e.Cancel=true;status.Text="Wait for the update to finish.";}};
    }
    async void CheckRelease(Label label,Button download,bool install) {
        updating=true;download.Enabled=false;label.Text="Contacting GitHub...";
        try {
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            using(var client=new WebClient()) {
                client.Headers["User-Agent"]="OpenRotMG-Unity/"+version;
                if(!install) {
                    string json=await client.DownloadStringTaskAsync("https://api.github.com/repos/OlivrrM/OpenRotMG-Unity/releases/latest");
                    string tag=(string)new JavaScriptSerializer().Deserialize<Json>(json)["tag_name"];
                    if(!System.Text.RegularExpressions.Regex.IsMatch(tag,@"^v\d+\.\d+\.\d+$"))throw new InvalidDataException();
                    latest=new Version(tag.Substring(1))>new Version(version)?tag:null;
                    label.Text=latest==null?"OpenRotMG-Unity is up to date.":"Available: OpenRotMG-Unity "+latest;
                } else using(var folder=new FolderBrowserDialog {Description="Choose where to create the new version folder."}) {
                    if(folder.ShowDialog(this)!=DialogResult.OK){label.Text="Installation cancelled.";return;}
                    string name=Environment.Is64BitOperatingSystem?"OpenRotMG-Unity-Windows64.zip":"OpenRotMG-Unity-Windows.zip";
                    string target=Path.Combine(folder.SelectedPath,"OpenRotMG-Unity-"+latest);
                    if(Directory.Exists(target))throw new ApplicationException("This folder already exists. Select a different location.");
                    string prefix=releases+"/download/"+latest+"/";
                    string hashes=await client.DownloadStringTaskAsync(prefix+"SHA256SUMS.txt");
                    string digest=hashes.Split('\n').Select(l=>l.Split(new[]{' ','\t','\r'},StringSplitOptions.RemoveEmptyEntries))
                        .Single(a=>a.Length==2&&a[1]==name)[0];
                    string path=Path.Combine(folder.SelectedPath,Guid.NewGuid().ToString("N")+".zip");
                    try {
                        client.DownloadProgressChanged+=delegate(object sender,DownloadProgressChangedEventArgs e){label.Text="Downloading "+latest+"   "+e.ProgressPercentage+"%";};
                        await client.DownloadFileTaskAsync(prefix+name,path);
                        label.Text="Verifying and extracting...";
                        await System.Threading.Tasks.Task.Run(delegate{
                            using(var sha=SHA256.Create())using(var input=File.OpenRead(path))
                                if(!String.Equals(BitConverter.ToString(sha.ComputeHash(input)).Replace("-",""),digest,StringComparison.OrdinalIgnoreCase))
                                    throw new InvalidDataException("The release checksum did not match.");
                            ZipFile.ExtractToDirectory(path,target);
                        });
                        label.Text="Installed "+latest+". Quit this game and open Play.cmd in the new folder.";
                        Open(target);
                    } finally {if(File.Exists(path))File.Delete(path);}
                }
            }
        } catch(Exception e) {label.Text="Update failed. "+e.Message;}
        finally {updating=false;download.Enabled=latest!=null;}
    }
}
