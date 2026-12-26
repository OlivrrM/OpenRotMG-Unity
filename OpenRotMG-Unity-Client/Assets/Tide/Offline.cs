using UnityEngine;
using System;
using System.Collections;
using System.IO;
using Tide.Net;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Threading;
using Process=System.Diagnostics.Process;
#endif

namespace Tide {
    public sealed partial class Harbour {
        bool localGame,soloReview;
        string localKey;
        int localHttp,localPort;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        const string SoloLabel="Singleplayer";
        const int BotLimit=20;
        const string BotKey="Tide.SoloBots";
        int soloBots;
        Page soloBack;
        void ChoosePopulation() {
            soloBack=page==Page.Online?Page.Online:Page.Title;
            soloBots=Mathf.Clamp(PlayerPrefs.GetInt(BotKey,0),0,BotLimit);
            Go(Page.SoloSettings);selected=1;
        }
        Process preferences;
        string SoloFolder { get { return soloReview?testState:Path.Combine(Application.persistentDataPath,"Singleplayer"); } }
        string AssistantPath {
            get {
#if UNITY_EDITOR
                string root=Path.GetFullPath(Application.dataPath+"/../../Builds/Windows");
#else
                string root=Path.GetDirectoryName(Application.dataPath);
#endif
                return Path.Combine(root,"Singleplayer/OpenRotMG-Manager.exe");
            }
        }
        void OpenManager(string section) {
            try {
                if(preferences!=null&&!preferences.HasExited) return;
                var app=new Process();
                app.StartInfo.FileName=AssistantPath;
                app.StartInfo.WorkingDirectory=Path.GetDirectoryName(AssistantPath);
                app.StartInfo.UseShellExecute=false;
                app.StartInfo.Arguments=section+" \""+SoloFolder+"\" "+soloBots;
                if(!app.Start()) throw new IOException();
                if(section=="--logs") app.Dispose();
                else preferences=app;
            } catch(Exception) { Fail("Cannot open the singleplayer manager. Extract the complete Windows build."); }
        }
        void PlayLocal(string session) {
            if(!review) { PlayerPrefs.SetInt(BotKey,soloBots);PlayerPrefs.Save(); }
            StartLocal(session);
        }
        void SoloSettings() {
            Panel("Singleplayer","Play on your own or invite friends on your local network.");
            if(preferences!=null) {
                if(!preferences.HasExited) {
                    c.Label("Singleplayer settings are open in another window.",400,284,20,Amber,true,true);
                    Hint("Close that window to return to the game.");return;
                }
                int result=preferences.ExitCode;
                string session=preferences.Id.ToString();
                preferences.Dispose();preferences=null;
                if(result>=100&&result<=120||result>=200&&result<=220) {
                    soloBots=result%100;
                    if(result>=200) { PlayLocal(session);return; }
                    PlayerPrefs.SetInt(BotKey,soloBots);PlayerPrefs.Save();
                }
                selected=1;return;
            }
            Move(5);
            bool less=Hover(386,179,56,46),more=Hover(574,179,56,46);
            bool hit=Select(0,Hover(168,179,462,46));
            int delta=Ready&&selected==0?controls.Side:0;
            if(hit) delta=less?-1:more?1:soloBots==0?1:-soloBots;
            if(Ready&&Hover(168,179,462,46)&&Input.mouseScrollDelta.y!=0)
                delta=Input.mouseScrollDelta.y>0?1:-1;
            soloBots=Mathf.Clamp(soloBots+delta,0,BotLimit);
            int ink=selected==0?Amber:0xffffff;
            c.Label("Bots",172,190,24,ink);
            c.Bevel(386,179,56,46,less?0x646464:0x464646,5);
            c.Bevel(574,179,56,46,more?0x646464:0x464646,5);
            c.Label("-",414,188,26,soloBots>0?ink:Silver,true,true);
            c.Label("+",602,188,26,soloBots<BotLimit?ink:Silver,true,true);
            c.Label(soloBots==0?"Off":soloBots.ToString(),508,190,24,ink,true,true);
            c.Label(soloBots==0?"No bots will join.":"Bots explore and fight across the Realms.",400,239,17,Silver,false,true,548);
            if(Row(1,"Play",171,181,278,28)) { PlayLocal("");return; }
            if(Row(2,"Host or join a world",204,181,278,28)) { OpenManager("--worlds");return; }
            if(Row(3,"Settings, accounts and backups",237,181,278,28)) { OpenManager("--manage");return; }
            if(Row(4,"Back",270,181,278,28)||Back) { Go(soloBack);return; }
            Hint(controls.Pad?"D-pad left or right to change the count":"Use the arrows or scroll to choose up to 20 bots.");
        }
        // Only this child can publish a local endpoint. Never take a host from a command line or roster.
        sealed class LocalServer {
            public Process child;
            public volatile string ready;
            public string failure="";
            public void Read() {
                try {
                    string line;
                    while((line=child.StandardOutput.ReadLine())!=null)
                        if(line.StartsWith("UNITY_SOLO ",StringComparison.Ordinal)) ready=line;
                        else if(line.StartsWith("FAILED ",StringComparison.Ordinal)) failure=line.Substring(7);
                } catch(Exception) { }
                if(ready==null) ready="";
            }
        }
        LocalServer server;
        string testState;
        void StartLocal(string session="") {
            Disconnect(); StopLocal(); account=null; password=user=""; localGame=true;
            controls.Rotation=options.CameraAngle; loadingMap="";
            try {
                string exe=AssistantPath,state=SoloFolder;
                if(!File.Exists(exe)) { Fail("Missing Singleplayer folder. Extract the complete Windows build."); return; }
                Directory.CreateDirectory(state);
                Process child=new Process();
                child.StartInfo.FileName=exe;
                child.StartInfo.WorkingDirectory=Path.GetDirectoryName(exe);
                child.StartInfo.Arguments="--run \""+state+"\" "+soloBots+" "+session;
                child.StartInfo.UseShellExecute=false;
                child.StartInfo.CreateNoWindow=true;
                child.StartInfo.RedirectStandardOutput=true;
                child.StartInfo.RedirectStandardInput=true;
                child.StartInfo.EnvironmentVariables["RUST_LOG"]="error";
                if(!child.Start()) throw new IOException();
                server=new LocalServer { child=child };
                Thread reader=new Thread(server.Read);
                reader.IsBackground=true; reader.Start();
                status="Starting singleplayer"; Go(Page.Waiting);
                deadline=Time.realtimeSinceStartup+90;
            } catch(Exception e) {
                if(review) Debug.LogWarning("TIDE solo launch "+e.GetType().Name+" "+e.Message);
                Fail("Cannot start singleplayer. Check the installation and save folder.");
            }
        }
        void PollLocal() {
            string info=server.ready;
            if(info==null) return;
            string[] fields=info.Split(' ');
            if(fields.Length!=6 || !int.TryParse(fields[1],out localHttp)||localHttp<1||localHttp>65535 ||
                !int.TryParse(fields[2],out localPort)||localPort<1||localPort>65535||fields[3].Length!=392) {
                Fail(server.failure!=""?server.failure:"Cannot start singleplayer. Close any other game and check the logs."); return;
            }
            try {
                user=System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(fields[4]));
                password=fields[5]=="-"?"":System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(fields[5]));
                server.ready="";
            } catch(Exception) { Fail("Select a valid local account in singleplayer settings.");return; }
            localKey=fields[3]; SignIn(false);
        }
        void StopLocal() {
            localGame=false; localKey=null;
            if(server==null) return;
            Process child=server.child; server=null;
            try { child.StandardInput.Close(); } catch(Exception) { }
            try { if(child.WaitForExit(6000)) child.Dispose(); } catch(Exception) { }
        }
#else
        const string SoloLabel="Singleplayer";
        void PollLocal() {}
        void StopLocal() {}
#endif
#if UNITY_STANDALONE_WIN
        Vector2 testMotion;
        IEnumerator SoloReview() {
            testState=Path.GetFullPath(Application.dataPath+"/../../../Logs/SoloReview-"+Guid.NewGuid().ToString("N"));
            int saved=0;
            for(int pass=0;pass<2;pass++) {
                Solo();
                while(page==Page.Waiting) yield return null;
                if(page!=Page.Roster || !localGame || (pass==1 && (account.Characters.Count!=1 || account.Characters[0].Id!=saved))) {
                    Debug.LogError("TIDE solo roster failed "+page+" "+error); Application.Quit(); yield break;
                }
                chosenClass=0x30e;
                Connect(saved,-2,0,new byte[0]);
                while(page==Page.Waiting || page==Page.Playing&&remote.Ticks<10&&Time.realtimeSinceStartup<deadline) yield return null;
                if(page!=Page.Playing || island!=null || remote.Ticks<10 || remote.CharacterId<=0) {
                    Debug.LogError("TIDE solo gameplay failed "+page+" "+error); Application.Quit(); yield break;
                }
                saved=remote.CharacterId;
                Debug.Log("TIDE solo world "+remote.Map+" ticks "+remote.Ticks+" tiles "+remote.Tiles.Count);
                yield return new WaitForEndOfFrame(); Capture("Solo"+pass);
                if(pass==1) {
                    showPerformance=true;
                    yield return new WaitForSeconds(1.25f);
                    yield return new WaitForEndOfFrame(); Capture("ServerStats");
                    showPerformance=false;
                    back=Page.Playing;Go(Page.Options);
                    yield return null;yield return new WaitForEndOfFrame();Capture("ServerFooter");
                    Go(Page.Playing);
                    // Walk through the center aisle on the bundled Nexus map using normal input.
                    float limit=Time.realtimeSinceStartup+22;
                    Actor door=null;
                    while(page==Page.Playing&&remote.Map=="Nexus"&&Time.realtimeSinceStartup<limit) {
                        Actor me=remote.Me;
                        Vector2 goal=new Vector2(78,47);
                        if(me.Y<49) foreach(Actor a in remote.Actors.Values)
                            if(a.Type==0x712&&a.Stat[37]!=0) { door=a;goal=new Vector2(a.X,a.Y);break; }
                        Vector2 diff=goal-new Vector2(me.X,me.Y);
                        if(door!=null&&diff.magnitude<.45f) break;
                        testMotion=diff.normalized;
                        yield return null;
                    }
                    testMotion=Vector2.zero;
                    if(page!=Page.Playing||door==null||remote.Near(true)!=door) {
                        Debug.LogError("TIDE solo portal approach failed "+page+" "+error);Application.Quit();yield break;
                    }
                    yield return new WaitForSeconds(.42f);
                    yield return new WaitForEndOfFrame(); Capture("SoloPortal");
                    remote.Enter();
                    limit=Time.realtimeSinceStartup+25;
                    while((page==Page.Waiting||page==Page.Playing&&(remote.Map=="Nexus"||remote.Ticks<6))&&Time.realtimeSinceStartup<limit) yield return null;
                    if(page!=Page.Playing || remote.Map=="Nexus" || remote.Ticks<6) {
                        Debug.LogError("TIDE solo transfer failed "+page+" "+error);Application.Quit();yield break;
                    }
                    Debug.Log("TIDE solo entered "+remote.Map+" tiles "+remote.Tiles.Count);
                    remote.Shoot(0);
                    yield return new WaitForSeconds(.1f);
                    yield return new WaitForEndOfFrame();Capture("SoloRealm");
                    remote.Home();
                    limit=Time.realtimeSinceStartup+22;
                    while((page==Page.Waiting||page==Page.Playing&&(remote.Map!="Nexus"||remote.Ticks<4))&&Time.realtimeSinceStartup<limit) yield return null;
                    if(page!=Page.Playing || remote.Map!="Nexus" || remote.Ticks<4) {
                        Debug.LogError("TIDE solo return failed "+page+" "+error);Application.Quit();yield break;
                    }
                    Debug.Log("TIDE solo returned to Nexus");
                    remote.Chat("/tutorial");
                    limit=Time.realtimeSinceStartup+25;
                    while((page==Page.Waiting||page==Page.Playing&&(remote.Map!="Tutorial"||remote.Ticks<6))&&Time.realtimeSinceStartup<limit) yield return null;
                    if(page!=Page.Playing||remote.Map!="Tutorial"||remote.Me==null) {
                        Debug.LogError("TIDE tutorial entry failed "+page+" "+error);Application.Quit();yield break;
                    }
                    Debug.Log("TIDE tutorial entered "+remote.Tiles.Count+" tiles");
                    yield return new WaitForEndOfFrame(); Capture("Tutorial");
                    // Walk the bends from the actual tutorial spawn, using ordinary movement.
                    Vector2[] path={new Vector2(8.5f,187.5f),new Vector2(8.5f,181.5f),
                        new Vector2(16.5f,181.5f),new Vector2(16.5f,175.5f),new Vector2(12.5f,175.5f),
                        new Vector2(12.5f,169.5f),new Vector2(8.5f,169.5f),new Vector2(8.5f,166.5f),
                        new Vector2(12.5f,166.5f),new Vector2(12.5f,164.5f)};
                    foreach(Vector2 point in path) {
                        limit=Time.realtimeSinceStartup+4;
                        while(page==Page.Playing&&Time.realtimeSinceStartup<limit) {
                            Vector2 v=point-new Vector2(remote.Me.X,remote.Me.Y);
                            if(v.magnitude<.24f) break;
                            testMotion=v.normalized;yield return null;
                        }
                        testMotion=Vector2.zero;
                    }
                    bool minimap=false;
                    foreach(Actor a in remote.Actors.Values) if(a.Type==0x1c9&&a.Distance2(remote.Me.X,remote.Me.Y)<9&&a.Name.Contains("minimap")) minimap=true;
                    if(!minimap) {
                        Debug.LogError("TIDE tutorial sign missing at "+remote.Me.X+" / "+remote.Me.Y);Application.Quit();yield break;
                    }
                    yield return new WaitForEndOfFrame(); Capture("Lesson");
                    Debug.Log("TIDE tutorial minimap sign reached");
                }
                Title();
            }
            Debug.Log("TIDE solo saved, restarted and rejoined");
        }
#endif
    }
}
