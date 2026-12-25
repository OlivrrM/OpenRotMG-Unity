#if UNITY_WEBGL && !UNITY_EDITOR
using ConsoleRequest = Tide.Net.BrowserRequest;
#endif
using UnityEngine;
using UnityEngine.Networking;
using Tide.Net;
using System;
using System.Collections.Generic;

namespace Tide {
    public sealed partial class Canvas2D {
        // Radial segments with a lighter inside edge, centred on the portrait.
        public void FameRing(float angle,float scale) {
            for(int layer=0;layer<3;layer++) for(int i=0;i<26;i++) {
                float a=angle+2*Mathf.PI*i/26f,co=Mathf.Cos(a),si=Mathf.Sin(a);
                float radius=(layer==2?82:88)*scale;
                float w=(layer==0?16:13)*scale,h=(layer==2?4:layer==0?20:17)*scale;
                float x=400+si*radius,y=112-co*radius+(layer==0?2:0);
                int start=count;
                RectAt(x-w/2,y-h/2,w,h,layer==2?0xbbbbbb:layer==1?0x505050:0,layer==0?76:255);
                float cx=Origin+x*Unit,cy=360-y*Unit;
                for(int j=start;j<count;j++) {
                    float dx=vertices[j].x-cx,dy=vertices[j].y-cy;
                    vertices[j]=new Vector3(cx+co*dx+si*dy,cy-si*dx+co*dy,Depth);
                }
            }
        }
    }

    public sealed partial class Harbour {
        DeathRecord report;
        float deathStart,tallyStart;
        int fameOffset;
        bool scrollingFame,skipTally,hasReport;
        void BeginDeath() {
            Actor a=world.Me;
            loadingFadeUntil=0;
            deathStart=Time.unscaledTime;tallyStart=deathStart+1.6f;
            fameOffset=0;scrollingFame=skipTally=hasReport=false;
            report=new DeathRecord { Type=a==null?loadingClass:a.Type,Level=a==null?0:a.Stat[7],
                Name=a==null?"":a.Name,Tex1=a==null?0:a.Stat[32],Tex2=a==null?0:a.Stat[33],
                Killer=remote==null?"":remote.Killer };
            Go(Page.Finish);
            if(island!=null) {
                report.Add("Monster Kills",island.Kills);
                report.Add("Experience",island.Score);
                if(island.Survival) {
                    report.Add("Camps explored",island.Camps); report.Add("Hordes",island.Wave);
                    report.Add("Seconds survived",(int)island.Seconds);
                } else report.Add("Best",best);
                return;
            }
            if(review||remote.DeathCharacter<=0||remote.DeathAccount<=0) return;
            RequestReport();
        }
        void RequestReport() {
            if(request!=null||review||remote==null||localGame&&localKey==null) return;
            string url=(localGame?"http://127.0.0.1:"+localHttp:"https://game.openrotmg.org")+"/legacy-api/native-char/fame";
            // The server has already committed the death. This request only reads its receipt.
            try {
#if (UNITY_XBOX360 || UNITY_WEBGL) && !UNITY_EDITOR
                var form=new WWWForm();
                form.AddField("accountId",remote.DeathAccount.ToString());
                form.AddField("charId",remote.DeathCharacter.ToString());
                request=new ConsoleRequest(url,form.data);
#else
                var form=new Dictionary<string,string>();
                form.Add("accountId",remote.DeathAccount.ToString());
                form.Add("charId",remote.DeathCharacter.ToString());
                request=UnityWebRequest.Post(url,form);
                request.redirectLimit=0;
                request.Send();
#endif
                deadline=Time.realtimeSinceStartup+12;
            } catch(Exception) { CloseReport(); }
        }
        void CloseReport() {
            if(request==null) return;
#if !UNITY_XBOX360 || UNITY_EDITOR
            if(!request.isDone) request.Abort();
#endif
            request.Dispose(); request=null;
        }
        void PollReport() {
            if(request==null) return;
            if(!request.isDone) { if(Time.realtimeSinceStartup>deadline) CloseReport(); return; }
            try {
#if (UNITY_XBOX360 || UNITY_WEBGL) && !UNITY_EDITOR
                if(!string.IsNullOrEmpty(request.error)) return;
                string data=request.text;
#else
                if(request.isError||request.responseCode!=200) return;
                string data=request.downloadHandler.text;
#endif
                ReceiveReport(data);
            } catch(Exception) { Debug.LogWarning("Fame report unavailable."); }
            finally { CloseReport(); }
        }
        void ReceiveReport(string data) {
            report=DeathRecord.Parse(data,remote.DeathCharacter);
            hasReport=true;
            tallyStart=Mathf.Max(tallyStart,Time.unscaledTime);
        }
        void DeathBackdrop() {
            if(options.Early(Options.DeathMenu)) {
                if(world!=null&&world.Me!=null) painter.WorldView(world,options,controls);
                else painter.Title();
                c.BoxAt(0,0,640,360,0,154);
                return;
            }
            float t=Time.unscaledTime-deathStart;
            if(t<.6f&&world.Me!=null) {
                painter.WorldView(world,options,controls);
                c.BoxAt(0,0,640,360,0,(int)(255*Mathf.SmoothStep(0,1,t/.6f)));
            } else {
                painter.Title();
                if(t<1.35f) c.BoxAt(0,0,640,360,0,(int)(255*Mathf.SmoothStep(1,0,(t-.6f)/.75f)));
            }
        }
        void DeathScreen() {
            if(options.Early(Options.DeathMenu)) { LegacyDeath();return; }
            float now=Time.unscaledTime,t=now-deathStart;
            if(t<.6f||report==null) return;
            float entry=Mathf.SmoothStep(0,1,(t-.6f)/.76f);
            int start=c.QuadCount;
            c.FameRing((1-entry)*1.1f,.72f+.28f*entry);
            float side=100*(.6f+.4f*entry);
            c.Portrait(report.Type,400-side/2,112-side/2,side,report.Tex1,report.Tex2);
            string title=report.Name+(report.Level==0?"":", Level "+report.Level)+" "+c.Catalog.Label(report.Type);
            c.Label(title,400,230,36,0xcccccc,true,true,765);
            string details=report.Date==""?"killed":"killed on "+report.Date;
            if(report.Killer!="") details+=" by "+report.Killer;
            c.Label(island==null?details:island.Tutorial?"Return to Play to retry the tutorial.":"Fallen in "+island.Map,400,274,24,0xcccccc,true,true,760);
            bool fastForward=Ready&&controls.Ok&&!skipTally&&(hasReport||island!=null)&&now-tallyStart<report.Rows.Count+.8f;
            if(!hasReport&&island==null) {
                string note=request!=null?"Retrieving fame...":controls.Pad?"Fame unavailable. Press Y to retry.":"Fame unavailable. Click here to retry.";
                c.Label(note,400,375,18,Silver,true,true);
                if(Ready&&request==null&&((Hover(160,360,480,50)&&controls.Click)||Input.GetKeyDown(KeyCode.JoystickButton3)))
                    RequestReport();
            } else DrawTally(now);
            bool exit=Link(0,"continue",400,36,520)||Back;
            c.FadeFrom(start,entry);
            if(!exit||entry<1||fastForward) return;
            ExitDeath();
        }
        void ExitDeath() {
            if(island!=null||review) { Title();return; }
            Disconnect();SignIn(false);
        }
        void DrawTally(float now) {
            int totalRows=report.Rows.Count;
            if(Ready&&!skipTally&&(controls.Ok||controls.Step!=0||Input.mouseScrollDelta.y!=0||(controls.Click&&Hover(0,305,800,200)))) {
                if(now-tallyStart<totalRows+.35f) fameOffset=Mathf.Max(0,totalRows-5);
                skipTally=true;
            }
            float elapsed=skipTally?totalRows+2:now-tallyStart;
            int visible=Mathf.Clamp((int)Mathf.Floor(elapsed)+1,0,totalRows);
            int max=Mathf.Max(0,visible-5);
            bool finished=elapsed>=totalRows+.35f;
            if(!finished) fameOffset=max;
            if(finished&&Ready) {
                fameOffset+=controls.Step-(int)Input.mouseScrollDelta.y;
                if(controls.Click&&Hover(780,312,20,155)) {
                    if(Hover(780,312,20,18)) fameOffset--;
                    else if(Hover(780,450,20,17)) fameOffset++;
                    else scrollingFame=true;
                }
                if(!Input.GetMouseButton(0)) scrollingFame=false;
            }
            float thumb=116f*5/Mathf.Max(5,visible);
            if(max>0&&scrollingFame) fameOffset=Mathf.RoundToInt((controls.Pointer.y/.6f-331-thumb*.5f)*max/(116-thumb));
            fameOffset=Mathf.Clamp(fameOffset,0,max);
            if(finished) {
                c.RectAt(8,316,766,1,0x494949); c.RectAt(8,464,766,1,0x494949);
                c.RectAt(8,316,1,148,0x494949); c.RectAt(773,316,1,148,0x494949);
                c.RectAt(783,331,16,116,0,120);
                c.Bevel(783,331+fameOffset*(116-thumb)/Mathf.Max(1,max),16,thumb,0xffffff,3);
                c.Pointer(new Vector2(554,189),new Vector2(554,196),6,0xffffff);
                c.Pointer(new Vector2(554,279),new Vector2(554,272),6,0xffffff);
            }
            string tip=null;
            for(int i=fameOffset;i<Mathf.Min(visible,fameOffset+5);i++) {
                DeathRecord.Row row=report.Rows[i];
                float y=321+(i-fameOffset+Mathf.Max(0,5-visible))*28;
                float progress=Mathf.SmoothStep(0,1,(elapsed-i)/.55f);
                int first=c.QuadCount;
                string value=(row.Description==null?"":"+")+(progress>=1?row.Amount:Mathf.RoundToInt(row.Amount*progress))+(row.Percent?" %":"");
                c.Label(row.Name,424-c.Measure(row.Name,18),y,18,Silver);
                c.Label(value,464,y,18,row.Fame?0xffc800:0x57ad62);
                if(row.Fame) c.Coin(false,470+c.Measure(value,18),y+1,17);
                if(Hover(110,y-3,560,28)) tip=row.Description;
                if(progress<1) c.FadeFrom(first,Mathf.Min(1,progress*3));
            }
            if(hasReport&&elapsed>=totalRows) {
                float p=Mathf.SmoothStep(0,1,(elapsed-totalRows)/.8f);
                string amount=(p>=1?report.Total:Mathf.RoundToInt(report.Total*p)).ToString();
                c.Label("Total Fame Earned",424-c.Measure("Total Fame Earned",24),475,24,0xcccccc);
                c.Label(amount,464,475,24,0xffc800);
                c.Coin(false,471+c.Measure(amount,24),476,19);
            }
            if(!string.IsNullOrEmpty(tip)) {
                c.Bevel(76,281,648,29,0x222222,4);
                c.Label(tip,400,287,16,0xffffff,false,true,630);
            }
        }
    }
}
