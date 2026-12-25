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
        void SoloSettings() {
            Panel("Singleplayer","Play on your own or add adventurers to your local world.");
            Move(3);
            bool less=Hover(386,218,56,50),more=Hover(574,218,56,50);
            bool hit=Select(0,Hover(168,218,462,50));
            int delta=Ready&&selected==0?controls.Side:0;
            if(hit) delta=less?-1:more?1:soloBots==0?1:-soloBots;
            if(Ready&&Hover(168,218,462,50)&&Input.mouseScrollDelta.y!=0)
                delta=Input.mouseScrollDelta.y>0?1:-1;
            soloBots=Mathf.Clamp(soloBots+delta,0,BotLimit);
            int ink=selected==0?Amber:0xffffff;
            c.Label("Bots",172,231,24,ink);
            c.Bevel(386,218,56,50,less?0x646464:0x464646,5);
            c.Bevel(574,218,56,50,more?0x646464:0x464646,5);
            c.Label("-",414,229,26,soloBots>0?ink:Silver,true,true);
            c.Label("+",602,229,26,soloBots<BotLimit?ink:Silver,true,true);
            c.Label(soloBots==0?"Off":soloBots.ToString(),508,231,24,ink,true,true);
            c.Label(soloBots==0?"No bots will join.":"Bots explore and fight across the Realms.",400,291,18,Silver,false,true,548);
            if(Row(1,"Play",219,181,278,32)) {
                PlayerPrefs.SetInt(BotKey,soloBots);PlayerPrefs.Save();
                StartLocal();return;
            }
            if(Row(2,"Back",257,181,278,32)||Back) { Go(soloBack);return; }
            Hint(controls.Pad?"D-pad left or right to change the count":"Use the arrows or scroll to choose up to 20 bots.");
        }
        // Only this child can publish a local endpoint. Never take a host from a command line or roster.
        sealed class LocalServer {
            public Process child;
            public volatile string ready;
            public void Read() {
                try {
                    string line;
                    while((line=child.StandardOutput.ReadLine())!=null)
                        if(line.StartsWith("UNITY_SOLO ",StringComparison.Ordinal)) ready=line;
                } catch(Exception) { }
                if(ready==null) ready="";
            }
        }
        LocalServer server;
        string testState;
        void StartLocal() {
            Disconnect(); StopLocal(); account=null; password=user=""; localGame=true;
            controls.Rotation=Controls.DefaultRotation; loadingMap="";
            try {
#if UNITY_EDITOR
                string basePath=Path.GetFullPath(Application.dataPath+"/../../Builds/Windows");
#else
                string basePath=Path.GetDirectoryName(Application.dataPath);
#endif
                string exe=Path.Combine(basePath,"Singleplayer/OpenRotMG-Local.exe");
                if(!File.Exists(exe)) { Fail("Missing Singleplayer folder. Extract the complete Windows build."); return; }
                string state=soloReview?testState:Path.Combine(Application.persistentDataPath,"Singleplayer");
                Directory.CreateDirectory(state);
                string guestFile=Path.Combine(state,"unity.guest");
                if(!File.Exists(guestFile)) {
                    using(FileStream output=new FileStream(guestFile,FileMode.CreateNew,FileAccess.Write))
                    using(StreamWriter writer=new StreamWriter(output)) writer.Write(Guid.NewGuid().ToString("N"));
                }
                user=File.ReadAllText(guestFile).Trim();
                if(user.Length!=32||new Guid(user).ToString("N")!=user) throw new IOException();
                Process child=new Process();
                child.StartInfo.FileName=exe;
                child.StartInfo.WorkingDirectory=Path.GetDirectoryName(exe);
                child.StartInfo.Arguments="--unity-solo \""+state+"\" "+soloBots;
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
            if(fields.Length!=4 || !int.TryParse(fields[1],out localHttp)||localHttp<1||localHttp>65535 ||
                !int.TryParse(fields[2],out localPort)||localPort<1||localPort>65535||fields[3].Length!=392) {
                Fail("Local server could not start. Check for an open game or missing data."); return;
            }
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
