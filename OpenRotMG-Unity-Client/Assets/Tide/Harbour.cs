#if UNITY_WEBGL && !UNITY_EDITOR
using ConsoleRequest = Tide.Net.BrowserRequest;
#endif
using UnityEngine;
using UnityEngine.Networking;
using Tide.Net;
using System;
using System.Collections;
using System.Collections.Generic;
using C = Tide.Canvas2D;
using Types = Tide.Net.Types;

namespace Tide {
    public sealed partial class Harbour : MonoBehaviour {
        public const string GameName="OpenRotMG-Unity";
        enum Page { Title, Online, LoginChoice, Login, Waiting, Roster, Classes, Playing, Pause, Options, Finish, Failure, Bag, Chat, Guild, GuildInput, Rename, ConfirmName, Buy, BuySlot, Notice, Delete,
            Players, Player, Trade, ConfirmTrade, Drop, Servers, Credits, Legends, Quit, MapPlayers, SoloSettings }
        Page page,back;
        Options options;
        readonly Profile profile=new Profile();
        int chosenClass=0x30e,drag=-1;
        float nextSave;
        void Store(bool force) {
#if !UNITY_XBOX360
            if(island!=null&&island.Story!=null)return;
#endif
            if(island==null||island.Survival||island.Tutorial||review||!island.Dirty||profile.UserChanged) return;
            if(!force && Time.unscaledTime<nextSave) return;
            nextSave=Time.unscaledTime+3;
            profile.Character=island.Save();
            profile.Best=best=Math.Max(best,island.Score);
            profile.Save(); island.Dirty=false;
        }
        Controls controls;
        Sounds sounds;
        Camera cam;
        FinishPass post;
        C c;
        Painter painter;
        Types types;
        World world;
        Island island;
        Session remote;
        Account account;
        Connection link;
#if (UNITY_XBOX360 || UNITY_WEBGL) && !UNITY_EDITOR
        ConsoleRequest request;
#else
        UnityWebRequest request;
#endif
        string user="",password="",line="",status="",error="";
        float deadline,epoch;
        int selected,best,slot=-1,field;
        Actor holder;
        bool blocked,review=false,localFailure;
        Vector2 oldPointer;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        int windowWidth=1280,windowHeight=720;
        float nextDisplay=0;
#endif
        bool showPerformance;

        void ToggleDisplay() {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if(Time.unscaledTime<nextDisplay) return;
            nextDisplay=Time.unscaledTime+.35f;
            if(!Screen.fullScreen) {
                windowWidth=Screen.width; windowHeight=Screen.height;
                Resolution desktop=Screen.currentResolution;
                Screen.SetResolution(desktop.width,desktop.height,true);
            } else Screen.SetResolution(windowWidth,windowHeight,false);
#endif
        }

        void Awake() {
#if UNITY_WEBGL && !UNITY_EDITOR
            offline=WebTransport.RM_Available()==0;
            WebGLInput.captureAllKeyboardInput=false;
#endif
#if UNITY_WEBGL && !UNITY_EDITOR
            Application.targetFrameRate=-1;
#else
            Application.targetFrameRate=60;
#endif
#if UNITY_ANDROID && !UNITY_EDITOR
            Input.simulateMouseWithTouches=false;
            Input.multiTouchEnabled=true;
            Screen.sleepTimeout=SleepTimeout.NeverSleep;
#endif
            Application.runInBackground=true;
#if UNITY_XBOX360 || UNITY_WEBGL
            QualitySettings.vSyncCount=1;
#else
            QualitySettings.vSyncCount=0;
#endif
            // Sampling across a sprite-sheet boundary at a partially covered pixel leaks adjacent tiles.
            QualitySettings.antiAliasing=0;
            cam=gameObject.AddComponent<Camera>();
            cam.transform.position=new Vector3(320,180,-10);
            cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=Color.black;
            cam.orthographic=true; cam.orthographicSize=180; cam.farClipPlane=1800;
            gameObject.AddComponent<AudioListener>();
            profile.Begin(); controls=new Controls(profile.Buttons); options=new Options(profile);
            controls.Centered=options.Enabled(Options.Center);controls.Rotation=options.CameraAngle;
            types=new Types(Resources.Load<TextAsset>("Types").bytes);
            c=new C(new GameObject("Coast"));
            sounds=new Sounds(gameObject,c.Catalog,types);
            painter=new Painter(c,types);
            post=gameObject.AddComponent<FinishPass>();post.Setup(c.Compact);
            best=profile.Best;
#if UNITY_STANDALONE_WIN
            review=Array.IndexOf(Environment.GetCommandLineArgs(),"-tide-review")>=0;
            soloReview=review&&Array.IndexOf(Environment.GetCommandLineArgs(),"-tide-solo-review")>=0;
            if(review) StartCoroutine(Review());
#endif
        }
        void QuickPotion(bool mana) {
            Actor hero=world.Me;
            int slot=types.Potions(hero,mana).Slot;
            if(slot>=0) Quick(hero,slot);
        }
        void Go(Page destination) {
            FinishAudioDrag();
            if(page==Page.Login&&destination!=Page.Login) ClearAccountForm();
#if UNITY_WEBGL && !UNITY_EDITOR
            if(destination==Page.Quit||destination==Page.Servers||offline&&(destination==Page.Online||destination==Page.LoginChoice||destination==Page.Login))
                destination=Page.Title;
#endif
            if(destination!=Page.Guild) CloseGuildRequest();
            touch.Clear();
#if UNITY_ANDROID && !UNITY_EDITOR
            if(input!=null) { input.active=false;input=null; }
#endif
            fromChat=false;
            if(destination==Page.Online) remember=false;
            if(destination==Page.Pause&&!controls.Pad) { back=Page.Playing; destination=Page.Options; }
            editing=padEditing=-1; tapOwner=null;
            drag=-1; dragOwner=null; holder=null; page=destination; selected=destination==Page.Classes?2:0; blocked=true; slot=-1; changed=Time.frameCount;
            legacySettings=menuDetails=false;
            if(page==Page.Title) moreTitle=false;
            if(page==Page.Roster) { manageRoster=false;poseStart=-1; }
            if(page==Page.Roster) legacySlot=Mathf.Max(0,lastHero);
            if(page==Page.Classes&&options.Early(Options.CreateMenu)) BeginSelector();
            if(destination==Page.Bag&&world!=null&&world.Me!=null) OpenInventory();
            if(destination!=Page.Playing) Cursor.visible=true;
        }
        void Disconnect() {
            CloseGuildRequest();guildBoard="";guildRoll=null;
            choosingLocal=false;remember=false; loadingFadeUntil=0;accountAction="";report=null;sampleWorld=null;
            Store(true);
            controls.AutoFire=false;
            if(link!=null) { link.Dispose(); link=null; }
            if(request!=null) {
#if !UNITY_XBOX360 || UNITY_EDITOR
                request.Abort();
#endif
                request.Dispose(); request=null;
            }
            remote=null; world=null; island=null;
        }
        void Title() {
            Disconnect(); StopLocal(); account=null; user=password=line=""; Go(Page.Title);
        }
        void Fail(string message) {
            localFailure=localGame; Disconnect(); StopLocal(); user=password=""; error=message; Go(Page.Failure);
        }
        void StartSurvival(int seed=0) {
            Disconnect();StopLocal();user=password="";account=null;controls.Rotation=options.CameraAngle;
            world=island=new Island(types,"",seed,true); world.Sound=sounds.Cue; Go(Page.Playing);
        }
        bool choosingLocal;
        WorldPack portableData;
        void BeginPortable(bool training) {
            Disconnect();StopLocal();user=password="";account=new Account();browseClasses=false;
            if(training) { StartPortable(0x30e,true);return; }
            int type=Island.LocalRoster(profile.Character,account);
            if(System.Array.IndexOf(classes,type)>=0) StartPortable(type,false);
            else { choosingLocal=true;Go(Page.Classes); }
        }
        void StartPortable(int type,bool training) {
            try {
                if(portableData==null) {
                    TextAsset asset=Resources.Load<TextAsset>("PortableWorld");
                    portableData=new WorldPack(asset.bytes);
                    Resources.UnloadAsset(asset);
                }
                controls.Rotation=options.CameraAngle;
                world=island=new Island(types,portableData,review?"":profile.Character,type,training,review?100:0);
                world.Sound=sounds.Cue;account=null;choosingLocal=false;Go(Page.Playing);
            } catch(Exception e) { Fail("Cannot load offline data ("+e.GetType().Name+")."); }
        }
        void Solo() {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if(!review) { ChoosePopulation(); return; }
            if(soloReview) { StartLocal(); return; }
#else
            if(!review) {BeginPortable(false);return;}
#endif
            Disconnect(); controls.Rotation=options.CameraAngle;
            island=new Island(types,review?"":profile.Character,review?3107:0); world=island;world.Sound=sounds.Cue; Go(Page.Playing);
        }
        string GuestId() {
            if(profile.Guest.Length==0) {
#if UNITY_WEBGL && !UNITY_EDITOR
                profile.Guest=WebTransport.NewId();
#else
                profile.Guest=Guid.NewGuid().ToString("N");
#endif
                profile.Save();
            }
            return profile.Guest;
        }
        void SignIn(bool guest) {
            if(guest) {
                remember=false;
                user=GuestId();
                password="";
            }
            AccountRequest("");
        }
        string accountAction="";
        void AccountRequest(string action,Dictionary<string,string> fields=null) {
            if(request!=null) return;
            bool dialog=fields!=null;
            if(dialog&&(localGame||review||page!=Page.Login)) return;
            accountAction=action;
            status=action==""?"Requesting character list":"Updating character list";
            string endpoint=action==""?Account.Api:"https://game.openrotmg.org/legacy-api/"+action;
            if(localGame) {
                if(localKey==null || action!=""&&action!="native-char/delete") { Fail("Unsupported singleplayer request."); return; }
                endpoint="http://127.0.0.1:"+localHttp+"/legacy-api/"+(action==""?"native-char/list":action);
            }
            if(!dialog) fields=new Dictionary<string,string> {{"guid",user},{"password",password}};
            if(action=="account/purchaseCharSlot") fields.Add("ignore",Guid.NewGuid().GetHashCode().ToString());
            else if(action=="native-char/delete") fields.Add("charId",deleting.Id.ToString());
            if(!dialog) Go(Page.Waiting);
            try {
#if (UNITY_XBOX360 || UNITY_WEBGL) && !UNITY_EDITOR
                WWWForm form=new WWWForm();
                foreach(var pair in fields) form.AddField(pair.Key,pair.Value);
                request=new ConsoleRequest(endpoint,form.data);
#else
                request=UnityWebRequest.Post(endpoint,fields);
                request.redirectLimit=0;
                request.Send();
#endif
#if (UNITY_XBOX360 || UNITY_WEBGL) && !UNITY_EDITOR
                deadline=Time.realtimeSinceStartup+35;
#else
                deadline=Time.realtimeSinceStartup+18;
#endif
            } catch(Exception) {
                if(dialog) AccountTransportError();
                else Fail(localGame?"Cannot contact the local server.":"HTTPS is unavailable on this device.");
            }
        }
        void Connect(int id,int destination,int stamp,byte[] ticket) {
            if(remote==null) loadingClass=chosenClass;
            if(remote==null||loadingMap=="") loadingMap=destination==-2?"Nexus":"Realm";
            foreach(Character ch in account.Characters) if(ch.Id==id) loadingClass=ch.Type;
            if(link!=null) link.Dispose();
            status=ticket.Length==0?(localGame?"Joining singleplayer":"Connecting to OpenRotMG"):"Entering another world";
            Go(Page.Waiting); epoch=Time.realtimeSinceStartup; deadline=epoch+18;
            try {
                Packet hello=Account.Hello(user,password,destination,stamp,ticket,localKey);
                link=new Connection(localGame?"127.0.0.1":account.Host,localGame?localPort:Account.Port,hello);
                remote=new Session(types,id,link.Send); remote.ClassId=chosenClass; world=remote;world.Sound=sounds.Cue;
            } catch(Exception e) { Fail("Cannot start the game connection. "+e.GetType().Name); }
        }
        void Network() {
            if(page==Page.Finish) { PollReport(); return; }
            if(page==Page.Login&&request!=null&&!request.isDone&&Time.realtimeSinceStartup>deadline) {
                AccountTransportError();return;
            }
            if(page==Page.Waiting) {
#if (UNITY_XBOX360 || UNITY_WEBGL) && !UNITY_EDITOR
                if(request!=null) status=request.Phase;
#endif
                if(link!=null) status=link.Phase;
                if(Time.realtimeSinceStartup>deadline&&(request==null||!request.isDone)) {
#if (UNITY_XBOX360 || UNITY_WEBGL) && !UNITY_EDITOR
                    if(request!=null) { Fail(request.Timeout);return; }
#endif
                    Fail(status+" timed out. Check your connection."); return;
                }
            }
            if(localGame&&localKey==null) { PollLocal(); return; }
            if(request!=null && request.isDone) {
#if (UNITY_XBOX360 || UNITY_WEBGL) && !UNITY_EDITOR
                if(!string.IsNullOrEmpty(request.error)) {
                    if(page==Page.Login) { AccountTransportError();return; }
                    Fail(request.error);return;
                }
#else
                if(request.isError || request.responseCode!=200) {
                    if(page==Page.Login) { AccountTransportError();return; }
                    Fail(localGame?"Local character list unavailable.":"Character list unavailable. Check HTTPS access."); return;
                }
#endif
                try {
#if (UNITY_XBOX360 || UNITY_WEBGL) && !UNITY_EDITOR
                    string body=request.text;
#else
                    string body=request.downloadHandler.text;
#endif
                    if(page==Page.Login) {
                        string operation=accountAction;
                        request.Dispose();request=null;accountAction="";
                        AccountResponse(operation,body);return;
                    }
                    if(accountAction!="") {
                        request.Dispose(); request=null;accountAction="";
                        if(body.Trim()=="<Success/>") SignIn(false);
                        else Notify("The server declined this request. Check your character list.");
                        return;
                    }
                    account=Account.Parse(body,localGame); if(localGame) account.SlotPrice=0; newsOffset=lastHero=rosterTop=0;
                }
                catch(Exception) {
                    if(page==Page.Login) { AccountTransportError();return; }
                    Fail("Could not read roster. Check your sign-in."); return;
                }
                request.Dispose(); request=null; loadingFadeUntil=Time.unscaledTime+.5f; Go(Page.Roster);
                if(remember&&!review&&!localGame&&password.Length>0&&!profile.Login(true,ref user,ref password))
                    {
                    account.News.Insert(0,"Login could not be saved.");
                    account.Tags.Insert(0,"Sign in again next time."); account.Icons.Insert(0,""); account.Dates.Insert(0,0);
                }
                remember=false;
                return;
            }
            if(link==null) return;
            remote.Clock=Mathf.Max(1,(int)((Time.realtimeSinceStartup-epoch)*1000));
            for(int i=0;i<512;i++) {
                Packet p=link.Poll();
                if(p==null) { if(link.Error!=null) Fail(link.Error); break; }
                try { remote.Accept(p); }
                catch(Exception e) { Fail("Packet "+p.Id+"  "+e.GetType().Name); return; }
                if(remote.Problem!=null) { Fail(remote.Problem); return; }
                if(remote.Ended) { link.Dispose(); link=null; BeginDeath(); return; }
                if(remote.Deal==null && (page==Page.Trade||page==Page.ConfirmTrade)) Go(Page.Playing);
                else if(remote.Deal!=null && page!=Page.Trade && page!=Page.ConfirmTrade) Go(Page.Trade);
                else if(page==Page.ConfirmTrade && remote.Deal!=null && !remote.Deal.Ready(remote.Clock)) Go(Page.Trade);
                if(remote.Transfer!=null) {
                    loadingMap=remote.NextMap;
                    Connect(remote.CharacterId,remote.Destination,remote.Stamp,remote.Transfer); return;
                }
                if(page==Page.Waiting && remote.Me!=null) {
                    loadingFadeUntil=Time.unscaledTime+.5f;
#if UNITY_WEBGL && !UNITY_EDITOR
                    Debug.Log("TIDE WebGL entered official world");
#endif
                    Go(Page.Playing);
                }
            }
        }
        void Update() {
            float aspect=Screen.width/(float)Mathf.Max(1,Screen.height);
            cam.aspect=aspect;
            if(TouchDeck.Mobile) { options.Values[1]=false; if(c.Compact) options.Values[0]=false; }
            FitStage(aspect);
            if(!review && editing<0 && (controls.Keys[23]==KeyCode.F11 || page!=Page.Login&&page!=Page.Chat&&page!=Page.GuildInput&&page!=Page.Rename)
                && controls.Press(23))
                ToggleDisplay();
            c.Legacy=options.Values[Options.Legacy];
            bool waiting=profile.Loading;
            profile.Tick();
            if(profile.Loading) {
                painter.Title(); Panel("Storage","Loading profile..."); painter.Finish(); return;
            }
            if(waiting) { options.Reload();controls.Centered=options.Enabled(Options.Center);controls.Rotation=options.CameraAngle; best=profile.Best; }
            if(profile.UserChanged) {
                Title(); profile.UserChanged=false; options.Reload(); best=0;
                controls.Centered=options.Enabled(Options.Center);controls.Rotation=options.CameraAngle;
            }
            if(c.HasExalt)c.SetExalt(options.Enabled(Options.Exalt));
#if !UNITY_XBOX360
            if(WorkshopUpdate())return;
#endif
            if(page==Page.Playing&&focused&&!review) options.ZoomCamera((controls.Press(34)?1:0)-(controls.Press(35)?1:0));
            controls.RightCast=options.Enabled(Options.RightClick);
            controls.ResetAngle=options.CameraAngle;
            bool centeredBefore=controls.Centered;
#if !UNITY_WEBGL && !UNITY_XBOX360
            if(!review&&Application.targetFrameRate!=options.FrameRate) Application.targetFrameRate=options.FrameRate;
#endif
            controls.Read(cam,options.Scale,options.Values[5],options.Values[6],page==Page.Playing&&focused&&!review,options.Values[1],options.Values[8],
                world!=null&&world.Me!=null&&world.Me.Condition(11));
#if UNITY_STANDALONE_WIN
            if(review) {
                controls.Pad=reviewPad;controls.Precision=reviewAbility;
                if(reviewAim) { controls.ScreenAim=new Vector2(.85f,.53f).normalized; controls.Reach=5; }
                if(previewDeck) touch.Apply(controls,options,true,false,.016f);
                if(!previewDeck&&reviewPointer!=Vector2.zero) controls.Pointer=reviewPointer;
            }
#endif
#if UNITY_ANDROID && !UNITY_EDITOR
            ReadMobile();
#endif
            options.MouseCursor=!controls.Pad&&!TouchDeck.Mobile&&!previewDeck;
            if(!review&&centeredBefore!=controls.Centered&&controls.Centered!=options.Enabled(Options.Center)) options.Toggle(Options.Center);
            sounds.Settings(options,review);
            if(world!=null) world.ShowFameGain=options.Enabled(Options.FameGain);
            if(world!=null) {
                world.DamageColours=options.Enabled(Options.DamageColours);
                world.ShowEffects=options.Enabled(Options.Effects);
            }
            if(remote!=null) {
                remote.GuardTeleport=options.Enabled(Options.TeleportGuard);
                remote.ShowTips=options.Enabled(Options.Tips);
            }
            Network();
            if(remote!=null&&page==Page.Playing&&!review) remote.UpdateBotLabels(options.Enabled(Options.MarkBots));
            float dt=Mathf.Min(.1f,Time.unscaledDeltaTime);
            bool accepting=focused&&!review;
            if(accepting && page==Page.Playing && controls.Lost) { controls.AutoFire=false;Go(Page.Pause); }
            if(accepting && page==Page.Playing && controls.Pause) { back=Page.Playing; Go(Page.Options); }
            if(accepting && page==Page.Playing && controls.Bag) Go(Page.Bag);
            if(page==Page.Playing && remote!=null && accepting && (Input.GetKeyDown(KeyCode.P)||controls.People))
                OpenPlayers();
            if(page==Page.Playing && remote!=null && accepting && controls.MapPeople) ShowTargets(Vector2.zero,true);
            if(accepting && page==Page.Playing && remote!=null && (touch.Chat||controls.Press(20)||controls.Press(28)||controls.Press(29)||controls.Press(30)||controls.ChatButton)) {
                line=controls.Press(28)?"/":controls.Press(29)?"/tell ":controls.Press(30)?"/guild ":""; Go(Page.Chat);
            }
            if(page==Page.Playing && accepting && world!=null && world.Me!=null) {
                if(controls.Press(33)) { showPerformance=!showPerformance;sampleWorld=null; }
                if(controls.Press(31)||controls.Press(32)) {
                    painter.ScrollChat(world,controls.Press(31)?5:-5,options.Enabled(Options.ClassicChat));
                    world.Notice=12;
                }
                if(controls.Zoom!=0) painter.ZoomMap(world,controls.Zoom);
                if(!controls.Pad) PointerActions();
                else { drag=-1;dragOwner=tapOwner=null; }
                if(world==null) return;
            }
            bool active=page==Page.Playing && accepting;
            Cursor.visible=!controls.Pad && (!active || controls.OverPanel || !options.Values[9]&&painter.ChatTarget(remote,controls.Pointer)!=null);
            if(accepting && remote!=null && page!=Page.Playing && page!=Page.Waiting && page!=Page.Chat && page!=Page.GuildInput && page!=Page.Rename &&
                page!=Page.Finish && editing<0 && controls.Home) {
                if(remote.Deal!=null) remote.CancelTrade();
                remote.Home(); Go(Page.Playing);
            }
            if(active && !controls.Shoot && !controls.Ok && !controls.Interact) blocked=false;
            if(world!=null && world.Me!=null && !world.Ended && (active||remote!=null||review&&!freezeScene)) {
                Vector2 v=active?controls.Move:(page==Page.MapPlayers||page==Page.Player&&fromChat)&&accepting?controls.KeyboardMove:Vector2.zero;
#if UNITY_STANDALONE_WIN
                if(soloReview&&localGame&&page==Page.Playing) v=testMotion;
#endif
                float angle=Mathf.Atan2(controls.Aim.y,controls.Aim.x);
                if(active && !blocked && drag<0) {
                    if(controls.Shoot||controls.AutoFire&&!(controls.TouchAim&&controls.OverPanel)) world.Shoot(angle);
                    if(controls.Cast) {
                        UseOwned(1);
                    }
                    if(controls.Interact) { Interact(); if(world==null) return; }
                    if(controls.QuickSlot>=0) Quick(world.Me,controls.QuickSlot);
                    if(controls.Quick||controls.QuickMana) QuickPotion(!controls.Quick);
                    if(controls.Home) world.Home();
                }
                int steps=Mathf.Max(1,Mathf.CeilToInt(dt*60));
                for(int i=0;i<steps;i++) world.Step(dt/steps,v.x,v.y);
                if(island!=null) {
                    if(island.TutorialDone) { Title();return; }
                    Store(island.Ended);
#if !UNITY_XBOX360
                    if(island.Ended&&testing){EndTest(island.Result.Length>0?island.Result:"Playtest ended");return;}
#endif
                    if(island.Ended) BeginDeath();
                }
            }
            if(page==Page.Bag&&world!=null&&world.Me!=null) Inventory();
            painter.InventoryIndex=page==Page.Bag?selected:-1;
            painter.MapHover=page==Page.Playing;
            c.FameRanks=options.Enabled(Options.FameRanks);
            c.BotMarks=options.Enabled(Options.MarkBots);
#if UNITY_STANDALONE_WIN
            if(painter.LiquidProbe) painter.MapHover=false;
#endif
            painter.HeldIndex=page==Page.Bag&&slot>=0?slot+(holder==world.Me?0:12):-1;
            if(page==Page.Finish) DeathBackdrop();
            else if(page!=Page.Waiting && world!=null && world.Me!=null) painter.WorldView(world,options,controls);
            else painter.Title(page==Page.Title,UsesSunset);
            if(page!=Page.Playing) Menu();
            if(drag>=0 && world!=null && world.Me!=null)
                c.Icon(dragItem,controls.Pointer.x-12,controls.Pointer.y-12,24);
            if(showPerformance&&page==Page.Playing&&world!=null&&world.Me!=null) Performance();
            if((page==Page.Playing||page==Page.Roster)&&Time.unscaledTime<loadingFadeUntil) Loading(Mathf.SmoothStep(0,1,(loadingFadeUntil-Time.unscaledTime)*2));
            if(OnTouch&&TouchPlay&&world!=null&&world.Me!=null) touch.Draw(c,types,world.Me,remote!=null||previewDeck);
            if(profile.Saving) c.Text("SAVING",5,5,1,C.Gold);
            if(page==Page.Title && profile.Temporary) c.Text("TEMPORARY SESSION  /  SAVES UNAVAILABLE",280,339,1,C.Gold);
            // Draw over health bars, loot previews, chat and the performance panel.
            if(page==Page.Playing&&painter.MapHover&&world!=null&&world.Me!=null&&controls.Pad&&!controls.TouchAim) {
                float previousDepth=c.Depth;c.Depth=-2;
                c.Reticle(painter.AimTarget,options.Reticle,options.Values[4],controls.Precision);
                c.Depth=previousDepth;
            }
#if UNITY_STANDALONE_WIN
            if(reviewContrast) {
                for(int row=0;row<2;row++) {
                    c.BoxAt(170,130+row*50,300,50,row==0?0xf5f6ff:0x1d2026);
                    for(int style=0;style<5;style++)
                        c.Reticle(new Vector2(200+style*60,155+row*50),style,false,true);
                }
            }
#endif
            post.Select(cam,page==Page.Playing&&world!=null&&world.Me!=null&&options.Values[0],c.Wide);
            painter.Finish();
            oldPointer=controls.Pointer;
        }
        bool previewDeck,freezeScene=false;
        bool focused=true;
        void OnApplicationFocus(bool focus) {
            focused=focus;
            if(focus) return;
            FinishAudioDrag();
            touch.Clear();
            drag=-1; dragOwner=tapOwner=null; blocked=true;
            if(controls!=null) controls.AutoFire=false;
            Cursor.visible=true;
        }
        void OnDestroy() {
            Disconnect(); StopLocal(); profile.Close();
            if(sounds!=null) sounds.Dispose();
            if(c!=null) c.Dispose();
        }

#if UNITY_STANDALONE_WIN
        bool reviewPad,reviewAim,reviewAbility,reviewContrast;
        Vector2 reviewPointer;
        void ReviewMapGestures() {
            foreach(bool vertical in new bool[]{false,true}) {
                var deck=new TouchDeck();
                var pad=new Controls();
                deck.Layout(vertical,vertical?853:360);
                Vector2 stick=deck.StickPoint(true,Vector2.zero);
                bool centered=pad.Centered;
                deck.Begin(pad);
                deck.FingerAt(2,vertical?new Vector2(320,564):new Vector2(600,166),TouchPhase.Began,true,pad,0);
                if(centered==pad.Centered) throw new InvalidOperationException("Camera control placement");
                pad.Rotation=1.7f;
                deck.FingerAt(3,vertical?new Vector2(246,687):new Vector2(40,122),TouchPhase.Began,true,pad,0);
                deck.Apply(pad,options,true,false,.016f);
                if(centered==pad.Centered||pad.Rotation!=options.CameraAngle) throw new InvalidOperationException("Reset control placement");
                // Reach the minimap, lift, then steer back into the world with a fresh thumb.
                deck.Begin(pad);
                deck.FingerAt(4,stick,TouchPhase.Began,true,pad,0);
                deck.Begin(pad);
                Vector2 map=stick+new Vector2(160,-90);
                deck.FingerAt(4,map,TouchPhase.Moved,true,pad,.3f);
                deck.FingerAt(4,map,TouchPhase.Ended,true,pad,.31f);
                deck.Apply(pad,options,true,false,.016f);
                if(pad.Click||pad.Pointer!=new Vector2(500,60)||pad.Shoot)throw new InvalidOperationException("Map arrival");
                deck.Begin(pad);
                deck.FingerAt(5,stick,TouchPhase.Began,true,pad,1);
                if(pad.Click)throw new InvalidOperationException("Map opened on thumb down");
                Vector2 away=stick+Vector2.left*60;
                deck.FingerAt(5,away,TouchPhase.Moved,true,pad,1.08f);
                deck.Apply(pad,options,true,false,.016f);
                if(pad.Click||pad.OverPanel||!pad.Shoot||pad.Pointer.x!=410)throw new InvalidOperationException("Map cursor trapped");
                deck.FingerAt(5,away,TouchPhase.Ended,true,pad,1.11f);
                if(pad.Click||pad.TouchPointer) throw new InvalidOperationException("Map swipe clicked");
                foreach(Vector2 target in new Vector2[]{new Vector2(500,60),new Vector2(543,22),new Vector2(505,321),new Vector2(548,127),new Vector2(320,310)}) {
                    deck.Selecting=target.x<440;
                    deck.Begin(pad);
                    deck.FingerAt(6,target,TouchPhase.Began,true,pad,2);
                    if(!pad.Click) throw new InvalidOperationException("Direct map tap delayed");
                    deck.FingerAt(6,target,TouchPhase.Ended,true,pad,2.1f);
                    deck.Begin(pad);
                    deck.FingerAt(7,stick,TouchPhase.Began,true,pad,3);
                    if(pad.Click)throw new InvalidOperationException("Premature map click");
                    deck.FingerAt(7,stick,TouchPhase.Ended,true,pad,3.1f);
                    deck.Apply(pad,options,true,false,.016f);
                    if(!pad.Click||pad.Pointer!=target||pad.Shoot)throw new InvalidOperationException("Map tap missed");
                    deck.Begin(pad);
                    deck.FingerAt(8,stick,TouchPhase.Began,true,pad,4);
                    deck.FingerAt(8,stick,TouchPhase.Canceled,true,pad,4.1f);
                    if(pad.Click||!deck.Aborted)throw new InvalidOperationException("Canceled map tap");
                    deck.Begin(pad);
                    deck.FingerAt(9,stick,TouchPhase.Began,true,pad,5);
                    deck.FingerAt(9,away,TouchPhase.Moved,true,pad,5.06f);
                    deck.FingerAt(9,away,TouchPhase.Ended,true,pad,5.09f);
                    if(pad.Click||pad.Pointer!=target+Vector2.left*90) throw new InvalidOperationException("HUD swipe clicked or stuck");
                }
                deck.Selecting=false;
                deck.Begin(pad);
                deck.FingerAt(2,new Vector2(459,255),TouchPhase.Began,true,pad,6);
                deck.FingerAt(2,new Vector2(459,255),TouchPhase.Ended,true,pad,6.02f);
                deck.DraggableItem=true;
                deck.Begin(pad);
                deck.FingerAt(10,stick,TouchPhase.Began,true,pad,7);
                if(!pad.Click||!pad.TouchPointer) throw new InvalidOperationException("Item drag suppressed");
                deck.FingerAt(10,away,TouchPhase.Moved,true,pad,7.2f);
                deck.FingerAt(10,away,TouchPhase.Ended,true,pad,7.3f);
                if(pad.TouchPointer||pad.Pointer.x!=369) throw new InvalidOperationException("Item release stuck");
            }
            Debug.Log("TIDE minimap, player list and HUD stick escape, tap, item drag, zoom, cancel and both camera layouts OK");
        }
        IEnumerator Review() {
            yield return new WaitForSeconds(.6f);
            if(Controls.Stick(new Vector2(.1f,.1f),.19f)!=Vector2.zero ||
                Mathf.Abs(Controls.Stick(new Vector2(1,1),.19f).magnitude-1)>.001f)
                throw new InvalidOperationException("Stick test failed");
            Controls testPad=new Controls();
            testPad.AimStick(Vector2.right,false,.016f,30,false);
            float before=testPad.Reach;
            testPad.AimStick(Vector2.right*.2f,false,.016f,30,false);
            if(testPad.Reach!=before) throw new InvalidOperationException("Aim drift on stick return");
            testPad.AimStick(Vector2.left,true,.05f,30,false);
            if(testPad.Reach>=before || testPad.Reach<before-1) throw new InvalidOperationException("Precision speed");
            testPad.AimStick(Vector2.right,false,.05f,12,true);
            if(testPad.Reach!=9) throw new InvalidOperationException("Normal stick range");
            for(int j=0;j<40;j++) testPad.AimStick(Vector2.right,true,.05f,12,true);
            if(Mathf.Abs(testPad.Reach*12-246)>.1f) throw new InvalidOperationException("Full width cast");
            Debug.Log("TIDE stick tests OK");
            foreach(int scale in new int[]{20,30,40}) for(int i=0;i<360;i++) {
                Vector2 dir=Controls.Rotate(Vector2.right,i*Mathf.Deg2Rad);
                Vector2 delta=dir*Controls.AimLimit(dir,scale,scale==20)*scale;
                if(Mathf.Abs(delta.x)>(scale==20?246.1f:166.1f)||Painter.FocusY+delta.y<13.9f||Painter.FocusY+delta.y>346.1f)
                    throw new InvalidOperationException("Gamepad aim outside playfield");
            }
            Debug.Log("TIDE 1080 controller aim limits OK");
            Array.Clear(options.Values,0,options.Values.Length);
            if(c.HasExalt) yield return StartCoroutine(ReviewExalt());
            if(!c.Legacy) {
                if(Mathf.Abs(c.Measure("Paladin",15)-c.Measure("Paladin",16)*15/16)>.01f||
                    Mathf.Abs(c.Measure("25",17)-c.Measure("25",18)*17/18)>.01f)
                    throw new InvalidOperationException("Classic font sizing");
                Debug.Log("TIDE intermediate sizes use the normal font OK");
            }
            if(!Options.ExaltAvailable) {
                var saved=new Profile {Temporary=true, Flags=(1L<<Options.Exalt)|(1L<<Options.LegacyMenus)|1L};
                var restored=new Options(saved);
                restored.Toggle(Options.Exalt);
                if(restored.Enabled(Options.Exalt)||!restored.Enabled(0)||!restored.Enabled(Options.LegacyMenus)||
                        c.HasExalt||System.Array.IndexOf(rows[3],-1-Options.Exalt)>=0)
                    throw new InvalidOperationException("Disabled graphics option or old profile flags");
                Debug.Log("TIDE classic sprites and v0.6.3 options migration OK");
            }
            if(c.Compact) {
                Solo(); previewDeck=true;
                yield return new WaitForSeconds(.3f);
                yield return new WaitForEndOfFrame();Capture("Compact");
                if(island.Me==null||!previewDeck) throw new InvalidOperationException("Compact layout");
                Debug.Log("TIDE compact renderer and touch layout OK");
                Debug.Log("TIDE review complete"); Application.Quit(); yield break;
            }
            if(soloReview) {
                yield return StartCoroutine(SoloReview());
                Debug.Log("TIDE review complete"); Application.Quit(); yield break;
            }
            string guest=Environment.GetEnvironmentVariable("TIDE_LIVE_GUEST");
            if(!string.IsNullOrEmpty(guest)) {
                user=guest;
                SignIn(false);
                while(page==Page.Waiting) yield return null;
                if(page==Page.Roster && account.Characters.Count>0) {
                    Connect(account.Characters[0].Id,-2,0,new byte[0]);
                    while(page==Page.Waiting || (page==Page.Playing && remote.Ticks<12 && Time.realtimeSinceStartup<deadline))
                        yield return null;
                }
                if(remote!=null && remote.Ticks>=12) {
                    int others=0,portals=0,withFame=0;
                    foreach(Actor a in remote.Actors.Values) {
                        if(a.Kind.Player) {
                            if(a.Id!=remote.Self) { others++; if(a.HasFame) withFame++; a.Name="Guest"+others; }
                            else a.Name="Guest";
                        }
                        if(a.Type==0x712 && a.Name.Length>0) portals++;
                    }
                    Debug.Log("TIDE live OK. Ticks "+remote.Ticks+" tiles "+remote.Tiles.Count+" actors "+remote.Actors.Count+
                        " other players "+others+" with fame "+withFame+" realm portals "+portals);
                    remote.Notice=0;
                    int merchants=0,renderable=0;
                    foreach(Actor actor in remote.Actors.Values) {
                        actor.SpeechLeft=0;
                        if(actor.Type!=0x1ca||actor.Stat[34]<=0) continue;
                        merchants++;
                        Definition item=c.Catalog.Find(actor.Stat[34]);
                        if(item!=null&&item.Tiles.Length>0) renderable++;
                    }
                    Debug.Log("TIDE live merchant graphics "+renderable+" of "+merchants);
                    int snow=0;
                    foreach(int tile in remote.Tiles.Values) if(tile==129) snow++;
                    Debug.Log("TIDE winter paving tiles "+snow);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Capture("Online");
                }
                else Debug.LogWarning("TIDE live failed. "+page+" "+error);
                Title();
            }
            for(int i=0;i<18;i++) {
                if(i==1) { Go(Page.Options); optionsTab=0; back=Page.Title; }
                if(i==2) {
                    Solo(); options.Values[0]=false;
                    for(int j=0;j<53;j++) island.Step(1/60f,0,0);
                    island.Shoot(-1.9f);
                    for(int j=0;j<6;j++) island.Step(1/60f,0,0);
                }
                if(i==3) { options.Values[0]=true; }
                if(i==4) Go(Page.Bag);
                if(i==5) { Title(); account=new Account { Stars=1,Fame=22,Credits=100,Capacity=1 }; account.BestFame[0x30e]=22; Go(Page.Classes); }
                if(i==6) {
                    Solo(); controls.Rotation=.45f; options.Values[1]=true;
                    island.Me.Place(24.5f,43.5f); island.Use(1,24,40);
                    for(int k=0;k<11;k++) island.Step(1f/60,-.4f,.5f);
                }
                if(i==7) {
                    controls.Rotation=0; options.Values[1]=false; options.ZoomSteps=2;
                    island.Me.Place(24.5f,45.1f);
                }
                if(i==8) {
                    options.Values[0]=false;options.ZoomSteps=0;
                    island.Home();
                    island.Me.Place(13.5f,15.5f);
                    for(int j=0;j<6;j++) {
                        Actor a=new Actor(4000+j,classes[j+1],types.Get(classes[j+1]));
                        a.Name="Guest"+(j+1); a.Place(10.5f+j,12.5f); a.Stat[56]=j%2;a.Stat[30]=j*13;
                        island.Actors.Add(a.Id,a);
                    }
                    int[] stats=island.Me.Stat; stats[7]=20; stats[57]=43; stats[58]=100;
                    stats[20]=46; stats[48]=1;stats[21]=9;stats[49]=8;stats[22]=36;
                    stats[26]=18; stats[27]=49;stats[52]=4;stats[28]=45;
                    stats[10]=0xa5d;stats[11]=0xa25;stats[12]=-1;stats[16]=0xa23;
                    for(int j=0;j<4;j++) {
                        Actor a=new Actor(5000+j,0x120,types.Get(0x120));
                        a.Place(11.5f+j,17.5f); island.Actors.Add(a.Id,a);
                    }
                }
                if(i==9) controls.Rotation=.65f;
                if(i==10) { Title(); Go(Page.Online); }
                if(i==11) {
                    account=new Account { Name="Guest",Capacity=2,Stars=5,Credits=200,Fame=194,SlotPrice=800 };
                    account.Characters.Add(new Character { Type=0x30e, Level=20,Fame=172 });
                    for(int j=0;j<10;j++) {
                        account.News.Add(j==0?"News from OpenRotMG":"Your "+c.Catalog.Label(classes[j])+" died at level "+(20-j));
                        account.Icons.Add(j==0?"news":"fame");
                        account.Tags.Add(j==0?"Welcome to the Nexus!":"You earned "+(40-j)+" glorious Fame");
                        account.Dates.Add((int)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalSeconds-86400*(7+j));
                    }
                    Go(Page.Roster);
                }
                if(i==12) { Go(Page.Options);optionsTab=1; }
                if(i==13) { OpenAccount(AccountView.SignIn); }
                if(i==14) { Go(Page.Servers); }
                if(i==15) { Go(Page.Credits); }
                if(i==16) { Go(Page.Options);optionsTab=3; }
                if(i==17) { OpenAccount(AccountView.SignIn);reviewPad=true; }
                yield return null;
                yield return new WaitForEndOfFrame();
                Capture(i.ToString());
            }
            Go(Page.Options);optionsTab=0;
            yield return null;yield return new WaitForEndOfFrame();Capture("Controller");
            reviewPad=false;
            var audioProfile=new Profile();
            var mixer=new Options(audioProfile);
            if(mixer.Volume(0)!=30||mixer.Volume(1)!=100||mixer.Volume(2)!=75)
                throw new InvalidOperationException("Unexpected channel defaults");
            mixer.SetVolume(0,140,false);mixer.SetVolume(1,0,false);mixer.SetVolume(2,51,false);
            if(mixer.Volume(0)!=100||mixer.Volume(1)!=0||mixer.Volume(2)!=51||audioProfile.Levels[1]!=100)
                throw new InvalidOperationException("Independent volumes or mute restore level");
            Debug.Log("TIDE independent volume controls OK");
            optionsTab=4;selected=0;
            yield return null;yield return new WaitForEndOfFrame();Capture("SoundSliders");
            Go(Page.Online);
            yield return null;yield return new WaitForEndOfFrame();Capture("RegisterChoice");
            StartRegistration();
            yield return null;yield return new WaitForEndOfFrame();Capture("RegisterForm");
            if(agreed) throw new InvalidOperationException("Consent must start unchecked");
            agreed=true;loginFields[0]="mage@example.org";loginFields[1]=loginFields[2]="demo-only";
            yield return null;yield return new WaitForEndOfFrame();Capture("RegisterReady");
            AccountResponse(Account.RegisterPath,"<Success/>");
            if(accountView!=AccountView.Current||agreed||loginFields[2]!="") throw new InvalidOperationException("Registration transition");
            AccountResponse(Account.VerifyPath,"<Account/>");
            yield return null;yield return new WaitForEndOfFrame();Capture("CurrentAccount");
            AccountResponse(Account.EmailPath,"<Error>Unavailable</Error>");
            if(mailSent||accountMessage=="")throw new InvalidOperationException("Mail rejection");
            AccountResponse(Account.EmailPath,"<Success/>");
            yield return null;yield return new WaitForEndOfFrame();Capture("VerifySent");
            OpenAccount(AccountView.Change);
            yield return null;yield return new WaitForEndOfFrame();Capture("ChangePassword");
            loginFields[1]="new-demo";
            AccountResponse(Account.ChangePath,"<Error>Incorrect password</Error>");
            if(password!="demo-only"||accountView!=AccountView.Change)throw new InvalidOperationException("Rejected password change");
            AccountResponse(Account.ChangePath,"<Success/>");
            AccountResponse(Account.VerifyPath,"<Account><VerifiedEmail/></Account>");
            if(!verified||password!="new-demo"||accountView!=AccountView.Current)throw new InvalidOperationException("Password change");
            yield return null;yield return new WaitForEndOfFrame();Capture("AccountVerified");
            SignedOut();
            if(user!=""||password!=""||accountView!=AccountView.SignIn)throw new InvalidOperationException("Account switch");
            yield return null;yield return new WaitForEndOfFrame();Capture("AccountSignIn");
            OpenAccount(AccountView.Forgot);
            yield return null;yield return new WaitForEndOfFrame();Capture("ForgotPassword");
            AccountResponse(Account.ForgotPath,"<Success/>");
            if(!resetSent)throw new InvalidOperationException("Reset acknowledgement");
            Debug.Log("TIDE registration, current account, email, change, switch and recovery OK");
            Go(Page.Options);optionsTab=0;
            if(c.Catalog.Find(0x30e)!=null && (c.Catalog.Projectile(0xa97,0)==null||
                c.Catalog.Find(0x30e).Tiles[0].Rows<3 || c.Catalog.Find(0x310).Prerequisites.Length<2))
                throw new InvalidOperationException("Missing animation, projectile or class data");
            Vector2 test=Controls.Rotate(Controls.Rotate(new Vector2(1,0),.93f),-.93f);
            if((test-Vector2.right).sqrMagnitude>.00001f || Painter.PointSlot(new Vector2(452,248),false)!=4||
                Painter.PointSlot(new Vector2(612,280),true)!=11) throw new InvalidOperationException("Camera or inventory targeting");
            Debug.Log("TIDE camera and inventory tests OK");
            if(Controls.Turn(0,1,.1f)>=0 || Controls.Turn(0,-1,.1f)<=0)
                throw new InvalidOperationException("Camera rotation direction");
            foreach(bool wide in new bool[]{true,false}) for(int slotIndex=0;slotIndex<12;slotIndex++) {
                Vector2 p=new Vector2((wide?520:440)+.6f*(34+44*(slotIndex%4)),.6f*(384+44*(slotIndex/4)));
                if(Painter.PointSlot(p,wide)!=slotIndex) throw new InvalidOperationException("Misaligned slot");
            }
            Debug.Log("TIDE classic HUD and Q/E tests OK");
            yield return StartCoroutine(ParityReview());
            Title();
            yield return StartCoroutine(ReviewPortable());
            StartSurvival(528);
            options.Values[0]=options.Values[1]=options.Values[16]=options.Values[17]=options.Values[18]=true;
            reviewPad=true;reviewPointer=Vector2.zero;controls.ScreenAim=Vector2.right;controls.Reach=4;
            yield return null; yield return new WaitForEndOfFrame(); Capture("Salvage");
            if(island.Near(false).Stat[8]==Island.Compass) throw new InvalidOperationException("Free compass");
            for(int j=0;j<3;j++) {
                int camp=island.CompassGoal;
                island.Me.Place((camp&65535)+.5f,(camp>>16)+.5f);
                island.Step(.016f,0,0);
            }
            island.Swap(island.Near(false),4,island.Me,3);
            if(island.Me.Stat[11]!=Island.Compass) throw new InvalidOperationException("Camp reward");
            island.Me.Place(44.5f,44.5f);island.Labels.Clear();
            yield return null; yield return new WaitForEndOfFrame(); Capture("Survival");
            Title(); Solo(); island.Labels.Clear(); island.Notice=0;
            Go(Page.Options); optionsTab=5;selected=rows[5].Length-1;
            yield return null; yield return new WaitForEndOfFrame(); Capture("Quality");
            Go(Page.Playing); showPerformance=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("Performance");
            showPerformance=false;
            reviewPad=false;options.Values[1]=false;island.Notice=0;
            island.Width=island.Height=89; island.Map="Vault"; island.Tiles.Clear();
            island.Me.Place(44.5f,44.5f);
            Actor playerFixture=island.Me; island.Actors.Clear();island.Actors.Add(1,playerFixture);
            for(int y=34;y<55;y++) for(int x=34;x<55;x++) island.Tiles[World.Cell(x,y)]=y>44?(y==45?0x73:0x72):0x48;
            for(int x=40;x<=48;x+=2) {
                if(x==44) continue;
                var tree=new Actor(10000+x,x==46?0x120:0x18e,types.Get(x==46?0x120:0x18e));
                tree.Place(x+.5f,44.8f);island.Actors[tree.Id]=tree;
            }
            controls.Rotation=0;
            painter.LiquidProbe=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("Lagoon");
            painter.LiquidProbe=false;
            controls.Rotation=.61f; reviewPad=reviewAim=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("Rotated");
            reviewAbility=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("AbilityAim");
            options.Values[4]=options.Values[20]=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("AbilityLarge");
            options.Values[4]=options.Values[20]=false;
            reviewContrast=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("AimContrast");
            reviewContrast=reviewPad=reviewAim=reviewAbility=false;
            previewDeck=true;
            touch.Begin(controls);
            touch.Finger(7,new Vector2(55,234),TouchPhase.Began,true,controls,options);
            touch.Finger(3,new Vector2(618,235),TouchPhase.Began,true,controls,options);
            touch.Apply(controls,options,true,false,.016f);
            if(!controls.Shoot||controls.Move.magnitude<.2f) throw new InvalidOperationException("Dual stick touch");
            yield return null;yield return new WaitForEndOfFrame();Capture("Mobile");
            touch.Finger(3,new Vector2(618,235),TouchPhase.Ended,true,controls,options);
            touch.Finger(9,new Vector2(600,320),TouchPhase.Began,true,controls,options);
            touch.Finger(9,new Vector2(578,241),TouchPhase.Moved,true,controls,options);
            touch.Apply(controls,options,true,false,.016f);
            if(!touch.AimingAbility||!controls.Precision||controls.Cast) throw new InvalidOperationException("Touch ability preview");
            yield return null;yield return new WaitForEndOfFrame();Capture("TouchAbility");
            touch.Finger(9,new Vector2(578,241),TouchPhase.Ended,true,controls,options);
            touch.Apply(controls,options,true,false,.016f);
            if(touch.AimingAbility||!controls.Cast||controls.Shoot||controls.ScreenAim.x>=0) throw new InvalidOperationException("Touch cast target");
            touch.Begin(controls);
            touch.Finger(9,new Vector2(603,319),TouchPhase.Began,true,controls,options);
            touch.Finger(9,new Vector2(618,250),TouchPhase.Moved,true,controls,options);
            touch.Finger(9,new Vector2(601,326),TouchPhase.Moved,true,controls,options);
            if(touch.AimingAbility) throw new InvalidOperationException("Touch cancel still showing ability aim");
            touch.Finger(9,new Vector2(601,326),TouchPhase.Ended,true,controls,options);
            touch.Apply(controls,options,true,false,.016f);
            if(controls.Cast||controls.Move.sqrMagnitude==0) throw new InvalidOperationException("Touch cancel while moving");
            controls.Quick=controls.QuickMana=false;
            touch.Finger(1,new Vector2(618,65),TouchPhase.Began,true,controls,options);
            if(!controls.QuickMana||controls.Quick) throw new InvalidOperationException("Touch MP");
            controls.QuickMana=false;
            touch.Finger(2,new Vector2(580,65),TouchPhase.Began,true,controls,options);
            if(!controls.Quick||controls.QuickMana) throw new InvalidOperationException("Touch HP");
            controls.Quick=false;
            bool oldCenter=controls.Centered;
            touch.Finger(17,new Vector2(600,164),TouchPhase.Began,true,controls,options);
            if(oldCenter==controls.Centered)throw new InvalidOperationException("Touch camera centering");
            controls.Centered=oldCenter;
            touch.Clear();
            touch.Begin(controls);
            Vector2 startPad=touch.StickPoint(true,Vector2.zero);
            Vector2 beforeTouch=touch.Cursor;
            touch.FingerAt(3,startPad,TouchPhase.Began,true,controls,0);
            if(!controls.Click||!controls.TouchPointer) throw new InvalidOperationException("Right pad mouse down");
            touch.Begin(controls);
            touch.FingerAt(3,startPad+Vector2.right*10,TouchPhase.Moved,true,controls,.1f);
            if(touch.Cursor!=beforeTouch) throw new InvalidOperationException("Touch moved during tap");
            touch.FingerAt(3,startPad+Vector2.right*30,TouchPhase.Moved,true,controls,.2f);
            if(touch.Cursor!=beforeTouch+Vector2.right*30) throw new InvalidOperationException("Relative aim ratio");
            Vector2 stopped=touch.Cursor;
            for(int j=0;j<25;j++) touch.Apply(controls,options,true,false,.05f);
            if(touch.Cursor!=stopped||!controls.TouchPointer||controls.Click) throw new InvalidOperationException("Held thumb drift");
            touch.FingerAt(3,startPad+Vector2.right*300,TouchPhase.Moved,true,controls,.3f);
            touch.Apply(controls,options,true,false,.01f);
            if(controls.Shoot||!controls.OverPanel||controls.Pointer.x<440) throw new InvalidOperationException("Cursor HUD");
            stopped=touch.Cursor;
            touch.Finger(3,startPad,TouchPhase.Ended,true,controls,options);
            if(controls.TouchPointer) throw new InvalidOperationException("Stick release");
            touch.Begin(controls);
            touch.Finger(5,startPad,TouchPhase.Began,true,controls,options);
            touch.Finger(5,startPad,TouchPhase.Ended,true,controls,options);
            touch.Apply(controls,options,true,false,.02f);
            if(!controls.Click||touch.Cursor!=stopped||controls.Pointer!=stopped) throw new InvalidOperationException("Cursor HUD click");
            touch.Layout(true,853);
            touch.Begin(controls);
            startPad=touch.StickPoint(true,Vector2.zero);
            touch.FingerAt(3,startPad,TouchPhase.Began,true,controls,0);
            touch.FingerAt(3,startPad+Vector2.left*100,TouchPhase.Moved,true,controls,.2f);
            touch.Finger(7,touch.StickPoint(false,Vector2.up),TouchPhase.Began,true,controls,options);
            touch.Apply(controls,options,true,false,.05f);
            if(!controls.Shoot||controls.Move.magnitude<.5f||controls.Pointer.x>=440) throw new InvalidOperationException("Portrait sticks");
            touch.FingerAt(3,startPad,TouchPhase.Canceled,true,controls,.4f);
            if(!touch.Aborted||controls.TouchPointer||controls.Click) throw new InvalidOperationException("Canceled cursor drag");
            touch.Layout(false,360);
            touch.Begin(controls);
            touch.Apply(controls,options,true,false,.016f);
            if(controls.Shoot||controls.Move.sqrMagnitude!=0) throw new InvalidOperationException("Rotation released sticks");
            if(NextSetting(1,19,true,1,0)!=3||NextSetting(0,19,true,-1,0)!=19||NextSetting(19,19,false,0,1)!=21||NextSetting(19,19,true,0,1)!=22||NextSetting(22,19,true,0,1)!=21)
                throw new InvalidOperationException("Options navigation");
            ReviewMapGestures();
            Debug.Log("TIDE cursor, portrait, rotation and options grid OK");
            Debug.Log("TIDE separate potion targets and touch cast cancel OK");
            Debug.Log("TIDE touch move, fire, release to cast and precision stick OK");
            touch.Clear();controls.TouchAim=previewDeck=false;
            controls.Rotation=0;
            island.Me.Place(44.5f,46.5f);
            yield return new WaitForSeconds(.25f);
            island.Me.Place(45.1f,46.5f);
            yield return new WaitForSeconds(.16f);
            yield return new WaitForEndOfFrame(); Capture("Wake");
            island.Me.Place(44.5f,44.5f);
            for(int x=34;x<55;x++) for(int y=34;y<=44;y++) island.Tiles[World.Cell(x,y)]=0xbd;
            for(int x=39;x<=49;x++) {
                Actor wall=new Actor(21000+x,0x120,types.Get(0x120));
                wall.Place(x+.5f,42.5f);island.Actors.Add(wall.Id,wall);
            }
            for(int y=39;y<=43;y++) for(int x=34;x<55;x++) island.Tiles[World.Cell(x,y)]=0x81;
            yield return null;yield return new WaitForEndOfFrame();Capture("Wall");
            for(int y=39;y<=43;y++) for(int x=34;x<55;x++) island.Tiles[World.Cell(x,y)]=0xbd;
            yield return null;yield return new WaitForEndOfFrame(); Capture("Shore");
            controls.Rotation=-.38f;
            yield return null;yield return new WaitForEndOfFrame(); Capture("SoftShadow");
            controls.Rotation=0;
            if(post.Available&&!post.enabled) throw new InvalidOperationException("Enhanced options");
            island.ApplyConditions(island.Me,island.Me.Stat[29]|1<<10);
            island.Fade(.6f);
            yield return null;yield return new WaitForEndOfFrame();Capture("Confused");
            island.Me.Stat[29]&=~(1<<10);
            Go(Page.Options);optionsTab=3;
            yield return null;yield return new WaitForEndOfFrame();Capture("Graphics");
            Go(Page.Playing);options.Values[0]=false;
            yield return null;yield return new WaitForEndOfFrame();
            if(post.enabled) throw new InvalidOperationException("Enhanced reset");
            options.Values[0]=true;
            Debug.Log("TIDE integrated color grading and wall fixture OK");
            island.Actors.Clear();island.Actors.Add(1,playerFixture);
            foreach(int form in types.Hexable) {
                Definition look=c.Catalog.Find(form);
                if(look==null||look.Tiles.Length==0||look.Tiles[0].W==0)
                    throw new InvalidOperationException("Missing Hexed sprite "+form);
            }
            for(int y=32;y<=56;y++) for(int x=32;x<=56;x++) {
                int dx=Mathf.Abs(x-44),dy=Mathf.Abs(y-44);
                bool vat=dx>=1&&dx<=5&&dy<=3&&dx+dy<8;
                island.Tiles[World.Cell(x,y)]=vat?(x<44?(dx==3?0x82:0xa9):(dx==3?0x83:0xa7)):0xd3;
            }
            controls.Rotation=.4f;
            island.Labels.Clear();
            island.ApplyConditions(playerFixture,(1<<27)|(1<<14)|(1<<6));
            island.Fade(1.5f);
            yield return null;yield return new WaitForEndOfFrame();Capture("LabConditions");
            island.ApplyConditions(playerFixture,0);
            island.Labels.Clear();
            island.ApplyConditions(playerFixture,1<<27);
            island.Fade(.8f);
            yield return null;yield return new WaitForEndOfFrame();Capture("MadLab");
            int hexArt=playerFixture.HexForm;
            if(hexArt==0) throw new InvalidOperationException("Hexed form not drawn");
            options.Values[0]=false;
            yield return null;yield return new WaitForEndOfFrame();Capture("MadLabClassic");
            if(playerFixture.HexForm!=hexArt) throw new InvalidOperationException("Hexed form changed on graphics toggle");
            island.ApplyConditions(playerFixture,0);
            island.Fade(3.1f);
            options.Values[0]=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("MadLabClear");
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-tide-display")>=0) {
                // Sample the actual shader clock at a fixed rate, independent of PNG encoding time.
                int oldRate=Time.captureFramerate;
                bool oldMana=options.Values[17];
                controls.Rotation=.16f;options.Values[17]=false;
                Time.captureFramerate=20;
                for(int frame=0;frame<100;frame++) {
                    yield return new WaitForEndOfFrame();
                    Capture("Vats"+frame.ToString("D3"));
                }
                Time.captureFramerate=oldRate;options.Values[17]=oldMana;
            }
            if(playerFixture.HexForm!=0) throw new InvalidOperationException("Hexed form stuck");
            Debug.Log("TIDE Hexed sprite group and restoration, Mad Lab vat fixture OK");
            // A broad pool and a thin channel exercise opposite banks and inner corners.
            for(int y=32;y<=56;y++) for(int x=32;x<=56;x++) {
                int dx=x-44,dy=y-50;
                bool pool=dx*dx+dy*dy<24 || (x==47&&y>=40);
                island.Tiles[World.Cell(x,y)]=pool?0x70:0x01;
            }
            controls.Rotation=0;
            painter.LiquidProbe=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("Caldera");
            painter.LiquidProbe=false;
            island.Me.Place(47.5f,45.5f);
            yield return new WaitForSeconds(.25f); yield return new WaitForEndOfFrame(); Capture("Spatter");
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-tide-film")>=0) {
                Time.captureFramerate=24;
                controls.Rotation=.31f;
                for(int n=0;n<96;n++) {
                    float t=n/24f;
                    island.Me.Place(46.2f+1.85f*Mathf.Sin(t*1.57f),45.7f+1.37f*Mathf.Sin(t*1.57f));
                    yield return null;yield return new WaitForEndOfFrame();Capture("Flow"+n.ToString("000"));
                }
                Time.captureFramerate=0;
            }
            yield return StartCoroutine(ReviewLighting());
            Title();
            OpenStudio();
            foreach(int section in new int[]{0,1,2,3,4}) {
                studio.ReviewPage(section);
                yield return null;yield return new WaitForEndOfFrame();Capture("Studio"+section);
            }
            studio.RunRoom=0;
            yield return null;yield return null;
            if(!testing||!island.Story.Designs[0].Monster||world.Me.Stat[8]!=Adventure.First+1)
                throw new InvalidOperationException("Playtest failed");
            System.IO.File.WriteAllBytes(Application.dataPath+"/../../../Logs/Workshop.wmap",studio.Doc.MapBytes(0,c.Catalog.Label));
            System.IO.File.WriteAllBytes(Application.dataPath+"/../../../Logs/Workshop.realm",studio.Doc.Encode());
            world.Shoot(.6f);
            for(int frame=0;frame<5;frame++){
                yield return new WaitForSeconds(.09f);yield return new WaitForEndOfFrame();Capture("StudioPlay"+frame);
            }
            EndTest("Review complete");
            if(types.Get(Adventure.First).Enemy||c.Catalog.Find(Adventure.First)!=null)
                throw new InvalidOperationException("Workshop leaked into normal game");
            Debug.Log("TIDE Workshop edits, exports, play and teardown OK");
            Debug.Log("TIDE review complete"); Application.Quit();
        }
        IEnumerator ReviewPortable() {
            Title();reviewPad=controls.Pad=true;
            Go(Page.Online);
            selected=2;yield return null;yield return new WaitForEndOfFrame();Capture("PlayMenu");
            reviewPad=controls.Pad=false;reviewPointer=new Vector2(570,42);
            BeginPortable(true);
            if(island==null||world.Map!="Tutorial") throw new InvalidOperationException("Portable tutorial "+error);
            yield return null;yield return new WaitForEndOfFrame();Capture("Training");
            world.Me.Place(15.21f,180.14f);world.Step(.01f,0,0);
            controls.Rotation=Mathf.PI/4;
            yield return null;yield return new WaitForEndOfFrame();Capture("TrainingSign");
            Title();StartPortable(0x30e,false);
            if(island==null||world.Map!="Nexus") throw new InvalidOperationException("Portable Nexus");
            yield return null;yield return new WaitForEndOfFrame();Capture("LocalNexus");
            world.Me.Place(77.5f,68.5f);world.Enter();
            if(world.Map!="Realm") throw new InvalidOperationException("Portable Realm entrance");
            controls.Rotation=.65f;
            yield return null;yield return new WaitForEndOfFrame();Capture("LocalRealm");
            // Frame the densest nearby group of monsters from this seeded Realm.
            // Only the local review player ever moves to a fixture location.
            Actor group=null;int most=0;
            foreach(Actor enemy in world.Actors.Values) if(enemy.Kind.Enemy) {
                int density=0;
                foreach(Actor other in world.Actors.Values)
                    if(other.Kind.Enemy&&enemy.Distance2(other.X,other.Y)<30) density++;
                if(density>most) { most=density;group=enemy; }
            }
            if(group!=null) {
                world.Me.Place(group.X+2.1f,group.Y+2.8f);
                // Keep the Singleplayer preview representative of the default game.
                options.Values[0]=false;
                island.Shoot(-2.21f);
                island.Use(1,group.X,group.Y);
                for(int tick=0;tick<6;tick++) world.Step(.016f,0,0);
                world.Notice=0;
                yield return null;yield return new WaitForEndOfFrame();
                if(post.enabled||options.Enabled(0)) throw new InvalidOperationException("Classic battle preview");
                Capture("LocalBattle");
            }
            reviewPad=controls.Pad=true;reviewPointer=Vector2.zero;
            Actor loot=new Actor(390000,0x500,types.Get(0x500));
            loot.Place(world.Me.X+.46f,world.Me.Y+.54f);
            loot.Stat[10]=0xa23;loot.Stat[12]=0xa98;loot.Stat[13]=0xa24;world.Actors.Add(loot.Id,loot);
            Go(Page.Bag);
            if(selected!=14||GridMove(12,20,-1,0)!=15||GridMove(3,20,1,0)!=0||GridMove(2,20,0,-1)!=18)
                throw new InvalidOperationException("Controller bag entry or wrapping");
            yield return null;yield return new WaitForEndOfFrame();Capture("Loot");
            TakeSelection(loot,2,loot);
            Inventory();
            if(selected!=16||world.Me.Stat[13]!=0xa23) throw new InvalidOperationException("Controller take");
            yield return null;yield return new WaitForEndOfFrame();Capture("LootTaken");
            world.Actors.Remove(loot.Id); Inventory();
            if(selected!=5) throw new InvalidOperationException("Return to received item");
            Debug.Log("TIDE controller bag selection, take, portable tutorial and Realm OK");
            Title();reviewPad=controls.Pad=false;
        }
        float EmissionFor(int source,int index=0) {
            return RealmArt.Emission(types.Get(source).Slot,c.Catalog.Projectile(source,index));
        }
        Color32[] ReviewPose() {
            // Sample only the player, independently of the HUD, at the review resolution.
            Texture2D t=new Texture2D(108,68,TextureFormat.RGB24,false);
            t.ReadPixels(new Rect(466,Screen.height-2*controls.CenterY-4,108,68),0,0,false);
            t.Apply();
            Color32[] pixels=t.GetPixels32(); Destroy(t);
            return pixels;
        }
        static int PoseDifference(Color32[] a,Color32[] b) {
            int n=0;
            for(int j=0;j<a.Length;j++) {
                if(Math.Abs(a[j].r-b[j].r)>1||Math.Abs(a[j].g-b[j].g)>1||Math.Abs(a[j].b-b[j].b)>1) n++;
            }
            return n;
        }
        float previewTurn=-1;
        IEnumerator ReviewLighting() {
            island.Me.Place(44.5f,44.5f);
            island.Map="Vault";
            island.Bolts.Clear();
            controls.Rotation=.24f;
            options.Values[17]=false;
            island.Notice=0;island.Labels.Clear();
            for(int y=32;y<=56;y++) for(int x=32;x<=56;x++) {
                int tile=y>=47?0xb2:y==46?0xb3:y==45?0xbd:0x48;
                if(y<44&&x<47) tile=(x-42)*(x-42)+(y-40)*(y-40)<10?0x70:0x01;
                island.Tiles[World.Cell(x,y)]=tile;
            }
            foreach(int x in new int[]{42,47}) {
                var palm=new Actor(29000+x,0x18e,types.Get(0x18e));
                palm.Place(x+.5f,x==42?45.2f:43.5f); island.Actors.Add(palm.Id,palm);
            }
            yield return null;
            island.Notice=0;options.Values[9]=true;
            freezeScene=true;Time.timeScale=0;
            for(int j=0;j<6;j++) {
                int item=j<2?0xa1c:j<4?0xa97:0xa04;
                var motion=types.Shot(item,0);
                island.Launch(1,j,44.5f,44.5f,-2.51f+j*.48f,motion,false,true,item);
                island.Bolts[j].Advance((1.62f+.55f*(j%2))/Mathf.Max(1,motion.Speed));
            }
            options.Values[1]=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("Shots");
            if(!c.Wide) throw new InvalidOperationException("Wide graphics preview");
            if(!options.Enabled(Options.ProjectileGlow)||GraphicsCount()!=rows[3].Length)
                throw new InvalidOperationException("Default projectile glow");
            if(EmissionFor(0xa00)!=.2f||EmissionFor(0xa08)!=.2f||EmissionFor(0xb00)!=.2f||
                EmissionFor(0xa07)!=1||EmissionFor(0xa97)!=1||EmissionFor(0xa2e)!=1||
                EmissionFor(0xa1c)!=.2f||EmissionFor(0xa04)!=1||EmissionFor(0xdf0)!=0||
                EmissionFor(0x932,0)!=1||EmissionFor(0x932,2)!=.2f||EmissionFor(0x932,4)!=1)
                throw new InvalidOperationException("Projectile light by weapon and enemy attack");
            options.Values[Options.ProjectileGlow]=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("NoGlow");
            options.Values[Options.ProjectileGlow]=false;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-tide-display")>=0) {
                // Real gameplay renderer with a repeatable moving showcase for the README.
                Time.timeScale=1;Time.captureFramerate=18;
                for(int frameIndex=0;frameIndex<36;frameIndex++) {
                    float phase=frameIndex*Mathf.PI/18;
                    controls.Rotation=.24f+Mathf.Sin(phase)*.18f;
                    for(int k=0;k<island.Bolts.Count;k++) {
                        Bolt b=island.Bolts[k];
                        b.Age=0;
                        b.Advance((.58f+((frameIndex+3*(k%2))%18)*.32f)/Mathf.Max(1,b.Pattern.Speed));
                    }
                    yield return null;yield return new WaitForEndOfFrame();Capture("Coast"+frameIndex);
                }
                Time.captureFramerate=0;Time.timeScale=0;
            }
            options.Values[1]=false;
            options.Values[Options.ProjectileGlow]=false;
            if(post.Available&&!post.enabled) throw new InvalidOperationException("Missing color grading");
            Definition arrow=c.Catalog.Projectile(0xa1c,0);
            if(arrow==null||arrow.Tiles.Length==0||c.Catalog.LightShape(arrow.Tiles[0]).Stretch<=0)
                throw new InvalidOperationException("No directional arrow light");
            if(EmissionFor(0x917,1)!=.29f) throw new InvalidOperationException("White Bullet glow");
            Debug.Log("TIDE directional arrow light OK");
            options.Values[0]=options.Values[9]=options.Values[16]=options.Values[18]=false;
            options.Values[Options.Legacy]=true;
            if(options.Names.Length!=Options.Count||options.Help.Length!=Options.Count)
                throw new InvalidOperationException("Incomplete settings");
            var migration=new Profile { Flags=(1<<22)|(1<<23)|(1<<24), Temporary=true };
            var oldOptions=new Options(migration);
            for(int guard=0;guard<8;guard++) {
                migration.Flags=((long)(guard&3)<<Options.Mundane)|((long)(guard>>2)<<Options.TeleportGuard);
                oldOptions.Reload();
                if(oldOptions.Enabled(Options.Mundane)!=((guard&1)!=0)||oldOptions.Enabled(Options.Thirsty)!=((guard&2)!=0)||
                    oldOptions.Enabled(Options.TeleportGuard)!=(guard>3)) throw new InvalidOperationException("Independent guards");
            }
            oldOptions.Defaults(false);
            if(oldOptions.Reticle!=0) throw new InvalidOperationException("Controller cursor default");
            oldOptions.MouseCursor=true;
            if(oldOptions.Reticle!=1) throw new InvalidOperationException("Mouse cursor default");
            oldOptions.Toggle(Options.CursorStyle);
            oldOptions.MouseCursor=false;
            if(oldOptions.Reticle!=0) throw new InvalidOperationException("Mouse changed controller cursor");
            oldOptions.Defaults(false);
            if(oldOptions.CameraAngle!=Controls.DefaultRotation||oldOptions.Display(Options.Angle)!="45 deg")
                throw new InvalidOperationException("Initial camera angle");
            oldOptions.Toggle(Options.Angle);
            if(new Options(migration).CameraAngle!=0) throw new InvalidOperationException("Zero camera angle");
            oldOptions.Toggle(Options.Angle);
            for(int choice=Options.ZoomOut;choice<Options.Count;choice++) {
                string beforeChoice=oldOptions.Display(choice);
                oldOptions.Toggle(choice);
                if(oldOptions.Display(choice)==beforeChoice||oldOptions.Display(choice)!=new Options(migration).Display(choice))
                    throw new InvalidOperationException("Saved settings choices");
            }
            oldOptions.Defaults(false);
            if(oldOptions.Enabled(Options.FameGain)) throw new InvalidOperationException("Fame gain default");
            oldOptions.Toggle(Options.FameGain);
            if(!Profile.ReadFlags(migration.Flags.ToString(),out migration.Flags)||!new Options(migration).Enabled(Options.FameGain))
                throw new InvalidOperationException("Fame gain preference");
            oldOptions.Toggle(Options.FameGain);
            if(oldOptions.Values[Options.Legacy]||oldOptions.Values[0]||oldOptions.Values[Options.Maxed]||
                oldOptions.Values[Options.ClassicChat]||oldOptions.Values[Options.FameRanks])
                throw new InvalidOperationException("Retired graphics preferences");
            var layoutTest=new PadLayout();
            layoutTest.Assign(2,15);
            if(layoutTest.Physical(2)!=15||layoutTest.Physical(15)!=2||!oldOptions.Enabled(20)) throw new InvalidOperationException("Controller defaults");
            oldOptions.Toggle(20);
            if(oldOptions.Enabled(20)) throw new InvalidOperationException("Aim guide off");
            oldOptions.Toggle(20);
            for(int j=0;j<128;j++) if(Canvas2D.TerrainIndex(44,j)!=44+128*j)
                throw new InvalidOperationException("Terrain occlusion address");
            if(!oldOptions.Enabled(Options.ProjectileGlow)||GraphicsCount()!=rows[3].Length-1)
                throw new InvalidOperationException("Glow preference migration or visibility");
            oldOptions.Toggle(Options.ProjectileGlow);
            oldOptions.Toggle(Options.LegacyMenus);
            if(oldOptions.EarlyMenus) throw new InvalidOperationException("Menu dependency");
            oldOptions.Toggle(Options.Legacy);oldOptions.Toggle(Options.LegacySounds);
            Options savedEarly=new Options(migration);
            if(!savedEarly.EarlyMenus||!savedEarly.Enabled(Options.LegacySounds))
                throw new InvalidOperationException("Saved legacy options");
            oldOptions.ChangeMenu(Options.CreateMenu);
            savedEarly=new Options(migration);
            if(!savedEarly.Mixed||savedEarly.Early(Options.CreateMenu)||!savedEarly.Early(Options.HomeMenu)
                ||!savedEarly.Early(Options.DeathMenu)||!savedEarly.Early(Options.SelectMenu))
                throw new InvalidOperationException("Independent menu choices");
            oldOptions.Toggle(Options.LegacyMenus);
            oldOptions.Toggle(Options.LegacyMenus);
            if(!oldOptions.Early(Options.CreateMenu)||oldOptions.Mixed)
                throw new InvalidOperationException("Menu group reset");
            oldOptions.Toggle(0);
            if(new Options(migration).Enabled(Options.ProjectileGlow))
                throw new InvalidOperationException("Glow disabled preference");
            island.Map="Nexus";
            island.Bolts.Clear();island.ChatLog.Clear();island.Messages.Clear();island.Say("Rodce has joined the game");
            controls.Rotation=0;
            var hero=island.Me;
            hero.Type=0x31f;hero.Kind=types.Get(hero.Type);
            hero.Stat[8]=0xa00;hero.Stat[9]=0xa52;
            island.Actors.Clear();
            island.Actors[hero.Id]=hero;
            hero.Name="Tyrop";hero.Stat[7]=20;hero.Stat[57]=40;hero.Stat[58]=40;
            hero.Stat[30]=21;hero.Stat[39]=194;hero.Stat[35]=200;
            hero.Stat[20]=50;hero.Stat[21]=45;hero.Stat[22]=50;hero.Stat[28]=40;hero.Stat[26]=38;hero.Stat[27]=50;
            hero.Stat[10]=0xa5f;hero.Stat[11]=0xa25;
            hero.Stat[13]=0xa23;
            for(int y=20;y<69;y++) for(int x=20;x<69;x++) {
                int d=(x-44)*(x-44)+(y-44)*(y-44);
                island.Tiles[World.Cell(x,y)]=d>530?0x72:d>415?0x73:d>350?0x1c:d>47?0x56:0x48;
            }
            int[] oldTypes={0x307,0x31e,0x31d,0x300,0x31f,0x310,0x1ff,0x18e};
            for(int k=0;k<oldTypes.Length;k++) {
                int id=oldTypes[k];
                var hero2=new Actor(1900+k,id,types.Get(id));
                float angle=k*.785398f+.17f;
                float radius=2.4f+(k*7%5)*.53f;
                hero2.Place(44.5f+Mathf.Cos(angle)*radius,44.5f+Mathf.Sin(angle)*radius);
                hero2.FaceX=-Mathf.Cos(angle);hero2.FaceY=-Mathf.Sin(angle);
                island.Actors[hero2.Id]=hero2;
                if(k==0) {
                    hero2.Name="Wildnub";hero2.Stat[30]=18;hero2.Stat[56]=1;
                    island.AddMessage(hero2.Name,18,"","Hi!",hero2);
                }
                if(k<6&&c.Catalog.VintageHero(id,0,false,new Frame()).W!=8)
                    throw new InvalidOperationException("Legacy class art");
            }
            foreach(bool wide in new bool[]{false,true}) for(int k=0;k<12;k++) {
                Vector2 p=new Vector2((wide?520:440)+.6f*(34+44*(k%4)),.6f*(363+48*(k/4)));
                if(Painter.PointSlot(p,wide,true)!=k||Painter.PointSlot(p+Vector2.up*13,wide,true)!=-1)
                    throw new InvalidOperationException("Legacy inventory alignment");
            }
            options.Values[Options.FameRanks]=true;
            island.Actors[1900].HasFame=true;island.Actors[1900].Stat[57]=12939;
            hero.HasFame=true;hero.Stat[57]=190;hero.Stat[58]=400;
            yield return null;yield return new WaitForEndOfFrame();Capture("Legacy");
            if(post.enabled||!c.Legacy) throw new InvalidOperationException("Legacy interface");
            int savedClass=hero.Type;
            Frame warrior=c.Catalog.VintageHero(0x31d,0,false,new Frame());
            Frame knight=c.Catalog.VintageHero(0x31e,0,false,new Frame());
            Frame archer=c.Catalog.VintageHero(0x307,0,false,new Frame());
            if(warrior.X!=archer.X+32||warrior.Y!=archer.Y||warrior.X==knight.X&&warrior.Y==knight.Y)
                throw new InvalidOperationException("Wrong Warrior or Knight portrait");
            hero.Type=0x31d;hero.Kind=types.Get(hero.Type);
            yield return null;yield return new WaitForEndOfFrame();Capture("LegacyWarrior");
            hero.Type=0x31e;hero.Kind=types.Get(hero.Type);
            yield return null;yield return new WaitForEndOfFrame();Capture("LegacyKnight");
            hero.Type=savedClass;hero.Kind=types.Get(hero.Type);
            Vector2 oldHover=reviewPointer;
            reviewPointer=new Vector2(512,155);
            yield return null;yield return new WaitForEndOfFrame();Capture("LegacyHP");
            reviewPointer=new Vector2(512,164);
            yield return null;yield return new WaitForEndOfFrame();Capture("LegacyMP");
            reviewPointer=oldHover;
            Color32[] walk=null;
            hero.FaceX=1;hero.FaceY=0;hero.Walk=1;hero.Stride=.15f;hero.AttackPeriod=1;
            for(int pose=0;pose<2;pose++) {
                hero.Attack=pose==0?0:.2f;
                options.Values[Options.Legacy]=false;
                yield return null;yield return new WaitForEndOfFrame();
                Color32[] normal=ReviewPose();
                options.Values[Options.Legacy]=true;
                yield return null;yield return new WaitForEndOfFrame();
                if(PoseDifference(normal,ReviewPose())!=0) throw new InvalidOperationException("Legacy changed player pose");
                if(pose==0) walk=normal;
                else if(PoseDifference(walk,normal)<80) throw new InvalidOperationException("Missing attack pose");
            }
            hero.Walk=hero.Attack=0;
            options.Values[Options.Legacy]=false;options.Values[Options.Maxed]=true;
            options.Values[Options.FameRanks]=options.Values[Options.ClassicChat]=true;
            hero.Stat[0]=770;hero.Stat[3]=230;hero.Stat[49]=20;hero.Life=95;
            yield return null;yield return new WaitForEndOfFrame();Capture("Maxed");
            bool priorPad=reviewPad;Vector2 priorPoint=reviewPointer;
            reviewPad=false;
            reviewPointer=new Vector2((options.Values[1]?520:440)+144*.6f,313*.6f);
            yield return null;yield return new WaitForEndOfFrame();Capture("StatCap");
            if(WorldPack.BaseStat(hero.Stat,3)!=25||hero.Stat[21]!=45)
                throw new InvalidOperationException("Expected 25 base DEF with +20 equipment");
            reviewPointer=new Vector2(reviewPointer.x,343*.6f);
            yield return null;yield return new WaitForEndOfFrame();Capture("StatCapPartial");
            int priorHP=hero.Stat[0],priorMP=hero.Stat[3];
            hero.Stat[0]=719;hero.Stat[3]=211;
            reviewPointer=new Vector2(reviewPointer.x,262*.6f);
            yield return null;yield return new WaitForEndOfFrame();Capture("StatCapHP");
            reviewPointer=new Vector2(reviewPointer.x,288*.6f);
            yield return null;yield return new WaitForEndOfFrame();Capture("StatCapMP");
            hero.Stat[0]=priorHP;hero.Stat[3]=priorMP;
            reviewPointer=new Vector2(reviewPointer.x,313*.6f);
            options.Values[Options.Maxed]=false;
            yield return null;yield return new WaitForEndOfFrame();Capture("StatCapOff");
            options.Values[Options.Maxed]=true;
            reviewPointer=priorPoint;reviewPad=priorPad;
            options.Values[Options.Legacy]=true;
            var caps=portableData.Heroes[hero.Type];
            for(int i=0;i<8;i++) hero.Stat[WorldPack.Stats[i]]=caps.Limit[i]+hero.Stat[WorldPack.Boosts[i]];
            hero.Stat[57]=387561;
            yield return null;yield return new WaitForEndOfFrame();Capture("MaxedLegacy");
            reviewPad=false;
            reviewPointer=new Vector2((options.Values[1]?520:440)+144*.6f,311*.6f);
            yield return null;yield return new WaitForEndOfFrame();Capture("StatCapLegacy");
            reviewPointer=new Vector2(reviewPointer.x,257*.6f);
            yield return null;yield return new WaitForEndOfFrame();Capture("StatCapLegacyHP");
            Debug.Log("TIDE base stat hover, +20 DEF and class limits OK");
            options.Values[Options.Legacy]=false;
            reviewPointer=Vector2.zero;
            island.Labels.Clear();
            yield return null;yield return new WaitForEndOfFrame();Capture("ClearSight");
            island.ApplyConditions(hero,1<<8);
            island.Fade(.8f);
            yield return null;yield return new WaitForEndOfFrame();Capture("Hallucinating");
            int look=hero.Illusion,friend=island.Actors[1900].Illusion;
            if(look<0||friend<0||c.Catalog.IllusionFrame(look).W==0)
                throw new InvalidOperationException("Hallucinating failed to replace both sprites");
            yield return null;yield return new WaitForEndOfFrame();
            if(hero.Illusion!=look||island.Actors[1900].Illusion!=friend)
                throw new InvalidOperationException("Unstable hallucination");
            island.ApplyConditions(hero,0);island.Labels.Clear();
            yield return null;yield return new WaitForEndOfFrame();Capture("SightRestored");
            Debug.Log("TIDE Hallucinating on player and nearby sprites OK");
            reviewPointer=priorPoint;reviewPad=priorPad;
            options.Values[Options.FameRanks]=options.Values[Options.ClassicChat]=false;
            options.Values[Options.Maxed]=false;options.Values[Options.Legacy]=true;
            Debug.Log("TIDE legacy walking and shooting match normal world frames");
            hero.Stat[57]=0;island.Map="Vault";options.Values[Options.FameRanks]=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("Unranked");
            options.Values[Options.FameRanks]=false;
            options.Values[Options.LegacyMenus]=true;
            hero.Type=0x307;hero.Kind=types.Get(0x307);hero.Name="Rob";hero.Stat[7]=1;hero.Stat[8]=0xa04;
            hero.Stat[9]=hero.Stat[10]=hero.Stat[11]=-1;
            for(int pos=12;pos<20;pos++) hero.Stat[pos]=-1;
            controls.Rotation=.33f;island.ChatLog.Clear();island.Messages.Clear();
            BeginDeath();report.Killer="Black Bat";
            yield return null;yield return new WaitForEndOfFrame();Capture("EarlyDeath");
            Title();Go(Page.Options);optionsTab=3;selected=Array.IndexOf(rows[3],-99);
            yield return null;yield return new WaitForEndOfFrame();Capture("LegacyOptions");
            legacySettings=true;selected=4;
            yield return null;yield return new WaitForEndOfFrame();Capture("LegacySettings");
            menuDetails=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("MenuDetails");
            Title();
            yield return null;yield return new WaitForEndOfFrame();Capture("LegacyTitle");
            account=new Account {Name="Hi",Capacity=1};
            account.Characters.Add(new Character {Type=0x30e,Level=1,Id=7});
            Go(Page.Roster);
            yield return null;yield return new WaitForEndOfFrame();Capture("EarlyRoster");
            poseStart=Time.unscaledTime-.36f;poseLeft=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("RosterAttack");
            poseStart=-1;
            account.Characters[0].Type=0x300;
            options.Values[Options.FameRanks]=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("EarlyRogue");
            Frame cloak=c.Catalog.Find(0x300).Tiles[0].Pose(0,0);
            Frame portrait=c.Catalog.VintageHero(0x300,0,false,new Frame());
            if(portrait.X!=cloak.X||portrait.Y!=cloak.Y) throw new InvalidOperationException("Rogue class portrait");
            manageRoster=true;
            yield return null;yield return new WaitForEndOfFrame();Capture("RosterRogue");
            options.Values[Options.FameRanks]=false;
            foreach(int id in new int[]{0x300,0x307,0x30e,0x310,0x31e}) account.BestLevel[id]=20;
            choosingLocal=false;browseClasses=false;Go(Page.Classes);heroName="Hi";
            yield return null;yield return new WaitForEndOfFrame();Capture("LegacyClasses");
            if(!c.LoadSelector()||selected!=2) throw new InvalidOperationException("Legacy class selection");
            int frame=0;
            foreach(int dir in new int[]{1,-1}) {
                TurnSelector(dir);
                for(int step=1;step<=10;step++) {
                    previewTurn=step/10f;
                    yield return null;yield return new WaitForEndOfFrame();Capture("Carousel"+(++frame));
                }
                if(selected!=(dir==1?3:2)) throw new InvalidOperationException("Legacy rotation");
            }
            previewTurn=-1;
            TurnSelector(-1);turnStarted=Time.unscaledTime-.51f;
            yield return null;yield return new WaitForEndOfFrame();
            if(selected!=1) throw new InvalidOperationException("Legacy animation clock");
            for(int i=0;i<classes.Length;i++) {
                int current=selected;
                TurnSelector(1);turnStarted=Time.unscaledTime-.51f;
                yield return null;yield return new WaitForEndOfFrame();
                if(current==selected||i<12&&selected==1) throw new InvalidOperationException("Carousel skipped class");
            }
            if(selected!=1) throw new InvalidOperationException("Carousel wrap");
            Debug.Log("TIDE legacy class rotation and 13 classes OK");
            Title();
            options.Values[Options.Legacy]=false;
            Debug.Log("TIDE legacy sprites, font and inventory layout OK");
            freezeScene=false;Time.timeScale=1;options.Values[9]=false;
        }
        // Sample inside several adjacent art pixels away from shadows and the HUD.
        // A flat fallback texture and smooth screen-space noise must both fail.
        void CheckLiquid(Texture2D shot,string name) {
            if(shot.width!=1280||shot.height!=720||options.Scale!=30) return;
            int uniform=0,distinct=0,correct=0,count=0;
            for(int y=24;y<34;y++) for(int x=-10;x<10;x++) {
                Vector2 p=new Vector2(520,390)+Controls.Rotate(new Vector2(x+.5f,y+.5f)*7.5f,controls.Rotation);
                Vector2 axis=Controls.Rotate(Vector2.right,controls.Rotation);
                Color mid=shot.GetPixel((int)p.x,719-(int)p.y);
                Vector2 side=p+axis*7.5f;
                Color next=shot.GetPixel((int)side.x,719-(int)side.y);
                if(Mathf.Abs((mid-next).grayscale)>.012f) distinct++;
                if(name=="Caldera"?mid.r>mid.b:mid.b>mid.r) correct++;
                bool solid=true;
                for(int k=0;k<4;k++) {
                    Vector2 off=p+Controls.Rotate(new Vector2((k&1)==0?-2:2,k<2?-2:2),controls.Rotation);
                    Color delta=mid-shot.GetPixel((int)off.x,719-(int)off.y);
                    if(Mathf.Abs(delta.r)>.016f||Mathf.Abs(delta.g)>.016f||Mathf.Abs(delta.b)>.016f) solid=false;
                }
                if(solid) uniform++;
                count++;
            }
            Debug.Log("TIDE "+name+" art grid "+uniform+"/"+count+" solid, "+distinct+" distinct, "+correct+" palette");
            if(uniform<count*.95f || distinct<count*.15f || correct<count*.95f)
                throw new InvalidOperationException("Liquid pixel grid or palette mismatch in "+name);
        }
        void Capture(string suffix) {
            Texture2D capture=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            capture.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
            capture.Apply();
            if(suffix=="Lagoon"||suffix=="Rotated"||suffix=="Caldera") CheckLiquid(capture,suffix);
            System.IO.File.WriteAllBytes(Application.dataPath+"/../../../Logs/Review"+suffix+".png",capture.EncodeToPNG());
            Destroy(capture);
        }
#endif
    }
}
