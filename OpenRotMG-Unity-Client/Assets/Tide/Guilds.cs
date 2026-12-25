#if UNITY_WEBGL && !UNITY_EDITOR
using ConsoleRequest = Tide.Net.BrowserRequest;
#endif
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using Tide.Net;

namespace Tide {
    public sealed partial class Harbour {
        enum GuildView { Home, Roster, Member, Board, Create, Edit, Change, Upgrade, Join }
        GuildView guildView;
        GuildRoll guildRoll;
        GuildMember subject;
        Actor guildDesk;
        string guildName="",guildBoard="",guildQuestion="",guildChoice="";
        int guildPage,changeTo,guildCost;
        float guildDeadline;
        readonly List<string> boardLines=new List<string>();
        bool rosterRequest;
#if (UNITY_XBOX360 || UNITY_WEBGL) && !UNITY_EDITOR
        ConsoleRequest guildHttp;
#else
        UnityWebRequest guildHttp;
#endif
        string GuildPrompt { get { return guildView==GuildView.Edit?"Edit guild board":"Name your guild"; } }
        int GuildLimit { get { return guildView==GuildView.Edit?4096:20; } }

        void SubmitChat() {
            string msg=line.Trim();line="";
            if(String.Equals(msg,"/guildmenu",StringComparison.OrdinalIgnoreCase)) OpenGuild(remote.Service());
            else { if(msg!="") remote.Chat(msg);Go(Page.Playing); }
        }
        void ShowGuild(GuildView view) {
            guildView=view;guildPage=0;
            Go(Page.Guild);
        }
        void OpenGuild(Actor desk) {
            if(localGame||remote==null||remote.Me==null) {Notify("Guilds are available online.");return;}
            guildDesk=desk;guildName=remote.Me.Guild;
            int type=desk==null?0:desk.Type;
            if(guildName!=""&&type==0x1e7) LoadGuild("getBoard");
            else if(guildName!=""&&type==0x1e5) LoadGuild("listMembers");
            else if(guildName!=""&&GuildRoll.Cost(type)>0) {
                if(remote.Me.Stat[63]<30) {Notify("Only Leaders and the Founder can upgrade the hall.");return;}
                guildCost=GuildRoll.Cost(type);
                ConfirmGuild(GuildView.Upgrade,"Upgrade the hall for "+guildCost+" Guild Fame?");
            } else ShowGuild(GuildView.Home);
        }
        void CloseGuildRequest() {
            if(guildHttp==null) return;
#if !UNITY_XBOX360 || UNITY_EDITOR
            if(!guildHttp.isDone) guildHttp.Abort();
#endif
            guildHttp.Dispose();guildHttp=null;
        }
        void LoadGuild(string method) {
            if(localGame||remote==null||remote.Me==null||guildName==""||remote.Me.Guild!=guildName||
                (method=="setBoard"&&remote.Me.Stat[63]<20)) {
                Notify("Check your guild membership and rank.");return;
            }
            CloseGuildRequest();
            rosterRequest=method=="listMembers";
            ShowGuild(rosterRequest?GuildView.Roster:GuildView.Board);
            try {
                var form=new WWWForm();
                form.AddField("guid",user);form.AddField("password",password);
                if(rosterRequest) {form.AddField("offset",0);form.AddField("num",50);}
                if(method=="setBoard") form.AddField("board",line);
                string url="https://game.openrotmg.org/legacy-api/guild/"+method;
#if (UNITY_XBOX360 || UNITY_WEBGL) && !UNITY_EDITOR
                guildHttp=new ConsoleRequest(url,form.data);
#else
                guildHttp=UnityWebRequest.Post(url,form);guildHttp.redirectLimit=0;guildHttp.Send();
#endif
                guildDeadline=Time.realtimeSinceStartup+35;
            } catch(Exception) { Notify("Could not contact the guild service."); }
        }
        void PollGuild() {
            if(!guildHttp.isDone) {
                if(Time.realtimeSinceStartup>guildDeadline) Notify("Guild request timed out. Check the board before retrying.");
                return;
            }
            try {
#if (UNITY_XBOX360 || UNITY_WEBGL) && !UNITY_EDITOR
                if(!String.IsNullOrEmpty(guildHttp.error)) throw new Exception();
                string body=guildHttp.text;
#else
                if(guildHttp.isError||guildHttp.responseCode!=200) throw new Exception();
                string body=guildHttp.downloadHandler.text;
#endif
                if(body.StartsWith("<Error>")||remote.Me.Guild!=guildName) throw new Exception();
                if(rosterRequest) {
                    guildRoll=GuildRoll.Read(body);
                    if(guildRoll.Name!=guildName) throw new Exception();
                } else {
                    if(body.Length>4096) throw new Exception();
                    guildBoard=body;boardLines.Clear();
                    foreach(string paragraph in body.Replace("\r","").Replace("\t","    ").Split('\n')) {
                        string row="";
                        foreach(char ch in paragraph) {
                            if(c.Measure(row+ch,17,false)>540) {boardLines.Add(row);row="";}
                            row+=ch;
                        }
                        boardLines.Add(row);
                    }
                }
            } catch(Exception) {Notify("Guild data unavailable. Reopen the guild menu to refresh.");}
            finally {CloseGuildRequest();}
        }
        void ConfirmGuild(GuildView view,string message) {
            guildQuestion=message;ShowGuild(view);
        }
        void GuildSubmit() {
            if(line.Length>GuildLimit) line=line.Substring(0,GuildLimit);
            if(guildView==GuildView.Edit) ConfirmGuild(GuildView.Edit,"Replace the guild board with this message?");
            else {
                line=line.Trim();
                if(line==""||!System.Text.RegularExpressions.Regex.IsMatch(line,"^[A-Za-z ]+$")) {
                    Notify("Guild names use 1 to 20 letters and spaces.");return;
                }
                ConfirmGuild(GuildView.Create,"Create "+line+" for 1000 account Fame?");
            }
        }
        void GuildInput() {
            Panel(GuildPrompt,GuildLimit==20?"Use letters and spaces. Creation costs 1000 account Fame.":"Enter to review     Shift + Enter for a new line");
            line=TypeInto(line,GuildLimit);
            bool newline=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
            if(Ready&&newline&&controls.Ok&&GuildLimit>20&&line.Length<GuildLimit) line+="\n";
            c.Bevel(121,205,558,118,0x202020,5);
            string[] lines=line.Split('\n');
            for(int i=0;i<4&&i<lines.Length;i++)
                c.Label(Tail(lines[lines.Length-1-i]+(i==0?"|":""),17,520),138,285-i*23,17,0xffffff,false);
            c.Label(line.Length+" / "+GuildLimit,400,338,16,Silver,false,true);
            if(Back) {ShowGuild(GuildView.Home);return;}
            if(!newline&&Row(0,"Review",236)) {GuildSubmit();return;}
            if(Row(1,"Cancel",268)) ShowGuild(GuildView.Home);
        }
        void GuildConfirm() {
            Panel("Confirm",guildName);
            c.Label(guildQuestion,400,229,21,0xffffff,true,true,553);
            if(guildView==GuildView.Edit) c.Label(Tail(line.Replace("\n"," "),16,519),400,272,16,Silver,false,true);
            Move(2);
            if(Back||Row(0,"Cancel",213)) {
                if(guildView==GuildView.Edit||guildView==GuildView.Create) Go(Page.GuildInput);
                else ShowGuild(GuildView.Home);
                return;
            }
            if(!Row(1,"Confirm",245)) return;
            if(guildView==GuildView.Edit) {LoadGuild("setBoard");return;}
            bool ok=guildView==GuildView.Create?remote.CreateGuild(guildDesk,line):
                guildView==GuildView.Join?remote.JoinGuild(guildChoice):
                guildView==GuildView.Upgrade?remote.UpgradeGuild(guildDesk,guildName,guildCost):
                remote.ManageGuild(guildName,subject,changeTo);
            if(ok) Go(Page.Playing);else Notify("Guild request unavailable. Check your rank, location and Fame.");
        }
        void GuildMenu() {
            if(remote==null||remote.Me==null) { Go(Page.Playing);return; }
            Actor me=remote.Me;
            if(me.Guild!=guildName) {Notify("Your guild membership changed.");return;}
            if(guildHttp!=null) {
                Panel(guildName,"Contacting guild service...");
                if(Back||Row(0,"Close",264)) Go(Page.Playing);else PollGuild();
                return;
            }
            int role=me.Stat[63];
            if(guildView==GuildView.Home) {
                Panel(guildName==""?"Guilds":guildName,guildName==""?"Visit the Guild Register in the Nexus to start a guild.":GuildRoll.Role(role)+"     /guild sends a message to your guild");
                if(guildName=="") {
                    bool create=guildDesk!=null&&guildDesk.Type==0x1df;
                    int i=0;
                    int actions=(create?1:0)+(remote.Invited?2:0);
                    selected=Math.Min(actions,selected);Move(actions+1);
                    if(remote.Invited) {
                        c.Label(remote.Inviter+" invited you to "+remote.InvitedGuild,400,193,19,Amber,true,true,511);
                        if(Row(i++,"Join "+remote.InvitedGuild,151)) {
                            guildChoice=remote.InvitedGuild;ConfirmGuild(GuildView.Join,"Join "+guildChoice+"?");return;
                        }
                        if(Row(i++,"Decline",184)) {remote.InvitedGuild="";ShowGuild(GuildView.Home);return;}
                    } else c.Label("No pending invitations",400,208,20,Silver,false,true);
                    if(create&&Row(i++,"Create guild    /    1000 Fame",217)) {
                        if(me.Stat[56]==0||me.Stat[39]<1000) {Notify("Choose a name and earn 1000 account Fame first.");return;}
                        guildView=GuildView.Create;line="";Go(Page.GuildInput);return;
                    }
                    if(Back||Row(i,"Close",260)) Go(Page.Playing);
                } else {
                    Move(5);
                    if(Back||Row(0,"Back to game",120)) {Go(Page.Playing);return;}
                    if(Row(1,"Guild Chronicle",153)) {LoadGuild("listMembers");return;}
                    if(Row(2,"Guild Board",186)) {LoadGuild("getBoard");return;}
                    if(Row(3,"Guild chat",219)) {line="/guild ";Go(Page.Chat);return;}
                    if(Row(4,"Leave guild",252)) {
                        subject=new GuildMember();subject.Name=me.Name;changeTo=-1;
                        ConfirmGuild(GuildView.Change,"Leave "+guildName+"?");return;
                    }
                    if(role>=20) Hint("SELECT A NEARBY PLAYER TO INVITE THEM");
                }
            } else if(guildView==GuildView.Member) {
                Panel(subject.Name,GuildRoll.Role(subject.Rank)+"    /    "+subject.Fame+" Fame contributed");
                int n=1;
                bool other=subject.Name!=me.Name&&role>=20&&role>subject.Rank;
                if(other) {
                    for(int r=0;r<=30;r+=10) if(GuildRoll.CanRank(role,subject.Rank,r)) {
                        if(Row(n,"Make "+GuildRoll.Role(r),122+32*n)) {
                            changeTo=r;ConfirmGuild(GuildView.Change,"Make "+subject.Name+" a "+GuildRoll.Role(r)+"?");return;
                        }
                        n++;
                    }
                    if(Row(n,"Remove from guild",122+32*n)) {
                        changeTo=-1;ConfirmGuild(GuildView.Change,"Remove "+subject.Name+" from "+guildName+"?");return;
                    }
                    n++;
                }
                if(Back||Row(0,"Back to roster",122)) {ShowGuild(GuildView.Roster);return;}
                Move(n);
            } else if(guildView==GuildView.Board||guildView==GuildView.Roster) {
                bool roster=guildView==GuildView.Roster,edit=!roster&&role>=20;
                int size=roster?5:10,count=roster?guildRoll.Members.Count:boardLines.Count;
                int pages=Math.Max(1,(count+size-1)/size);
                Panel(roster?guildName:"Guild Board",roster?
                    guildRoll.Hall+"    /    "+count+" members    /    Fame "+guildRoll.Fame+" of "+guildRoll.Total:guildName);
                if(Back||Row(0,"Back",267,153,78,24)) {ShowGuild(GuildView.Home);return;}
                int step=Ready?controls.Side:0;
                if(Row(1,"<",267,241,44,24)) step=-1;
                if(Row(2,">",267,350,44,24)) step=1;
                if(step!=0) {guildPage=(guildPage+step+pages)%pages;selected=Math.Min(2,selected);}
                c.Label((guildPage+1)+" / "+pages,396,455,16,Silver,false,true,92);
                int first=guildPage*size,visible=Math.Min(size,count-first);
                Move(3+(roster?visible:edit?1:0));
                if(roster) {
                    for(int i=0;i<visible;i++) {
                        GuildMember m=guildRoll.Members[first+i];
                        if(Row(3+i,m.Name+"    /    "+GuildRoll.Role(m.Rank),108+i*30,153,333,26,m.Fame.ToString())) {
                            subject=m;ShowGuild(GuildView.Member);return;
                        }
                    }
                    Hint("SELECT A MEMBER TO VIEW RANK AND CONTRIBUTION");
                } else {
                    if(guildBoard=="") c.Label("The board is empty.",400,267,18,Silver,false,true);
                    for(int i=0;i<visible;i++) c.Label(boardLines[first+i],128,179+i*24,17,0xffffff,false,false,546);
                    if(edit&&Row(3,"Edit",267,405,81,24)) {line=guildBoard;guildView=GuildView.Edit;Go(Page.GuildInput);}
                }
            } else GuildConfirm();
        }
    }
}
