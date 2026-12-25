using System.Collections.Generic;
using UnityEngine;
using Tide.Net;
using C=Tide.Canvas2D;

namespace Tide {
    public sealed partial class Harbour {
        readonly List<Actor> people=new List<Actor>();
        Actor person;
        bool fromChat;
        Vector2 chatClick;
        bool OpenChatPlayer(Vector2 click) {
            if(options.Values[9]||remote==null||page!=Page.Playing) return false;
            Actor target=painter.ChatTarget(remote,click);
            if(target==null) return false;
            person=target;Go(Page.Player);
            fromChat=true;chatClick=click;
            return true;
        }
        // The same action menu is shared with sidebar portraits. Use an anchor
        // fixed at mouse-down for chat, leaving the cursor free to move to a row.
        void PlayerMenuBounds(int height,out float edge,out int top) {
            edge=options.Values[1]?520:440;
            top=594-height;
            if(!fromChat) return;
            float left=options.Values[1]?0:80;
            edge=Mathf.Clamp(chatClick.x+225*.6f-6,left+225*.6f+2,edge);
            top=Mathf.Clamp(Mathf.FloorToInt(chatClick.y/.6f)-height-9,4,596-height);
        }
        int dropSlot,dropItem;
        void OpenPlayers() {
            people.Clear();
            foreach(Actor a in remote.Actors.Values) if(a!=remote.Me&&a.Kind.Player) people.Add(a);
            people.Sort(delegate(Actor a,Actor b) {
                if(remote.Locked(a)!=remote.Locked(b)) return remote.Locked(a)?-1:1;
                return a.Distance2(remote.Me.X,remote.Me.Y).CompareTo(b.Distance2(remote.Me.X,remote.Me.Y));
            });
            Go(Page.Players);
        }
        void DesktopPlayers() {
            bool single=page==Page.Player;
            Actor current;
            if(single&&(person==null||!remote.Actors.TryGetValue(person.Id,out current)||current!=person)) {
                Go(Page.Playing);return;
            }
            bool invite=!single&&remote.Invitation!=""&&remote.Clock<remote.Expires;
            bool contacts=single&&remote.CanEdit(person);
            bool guildInvite=single&&!localGame&&remote.CanInvite(person);
            int n=single?(contacts?5:3)+(guildInvite?1:0):people.Count+(invite?1:0);
            int rows=Mathf.Clamp(n,1,7),height=52+rows*34,top;
            float edge;
            PlayerMenuBounds(height,out edge,out top);
            float x=(controls.Pointer.x-edge)/.6f,y=controls.Pointer.y/.6f;
            if(Back||Ready&&controls.Click&&(x< -225||x> -3||y<top||y>=top+height||x> -34&&y<top+34)) {
                Go(Page.Playing);return;
            }
            c.Origin=edge;
            if(fromChat) c.PanelShadow(-225,top,222,height,150);
            c.Bevel(-225,top,222,height,0x999999);
            c.Bevel(-224,top+1,220,height-2,Slate);
            c.Label("x",-18,top+6,20,Silver,true,true);
            if(single) {
                c.Emblem(person.Type,-217,top+8,24);
                c.PlayerRank(person,-185,top+11);
                c.Label(person.Name,-164,top+9,18,person.Stat[56]>0?0xffdc00:Silver,true,false,128);
            } else c.Label("Players",-213,top+9,18);
            if(n==0) c.Label("No other players nearby",-213,top+45,16,Silver,false);
            else {
                if(!fromChat||Input.GetKeyDown(KeyCode.UpArrow)||Input.GetKeyDown(KeyCode.DownArrow)) Move(n);
                if(Ready&&Input.mouseScrollDelta.y!=0) selected=Mathf.Clamp(selected-(int)Input.mouseScrollDelta.y,0,n-1);
                int first=Mathf.Clamp(selected-rows+1,0,n-rows);
                for(int j=0;j<rows;j++) {
                    int i=j+first,t=top+41+j*34;
                    bool hover=x>=-218&&x< -10&&y>=t&&y<t+30;
                    bool hit=Select(i,hover);
                    Actor a=single||invite&&i==0?null:people[i-(invite?1:0)];
                    c.Bevel(-218,t,208,30,selected==i?0x616161:0x252525);
                    if(single) {
                        string reason=remote.TeleportError(person);
                        bool locked=remote.Locked(person),ignored=remote.Ignored(person);
                        bool offer=guildInvite&&i==n-1;
                        string name=offer?"Invite to guild":i==0?(reason==""?"Teleport":reason):i==1?"Trade":i==2?"Tell":
                            i==3?(locked?"Unlock":"Lock"):(ignored?"Unignore":"Ignore");
                        Frame icon=offer?new Frame():i==3?c.Catalog.SmallIcon(locked?6:5):i==1?c.Catalog.Interface(7):
                            i==4?c.Catalog.Interface(ignored?9:8):new Frame();
                        if(icon.W>0) c.Outline(icon,c.Origin-126,(t+6)*.6f,10.8f,10.8f);
                        c.Label(name,-114,t+7,16,i==0&&reason!=""?Silver:0xffffff,true,true,198);
                        if(!hit) continue;
                        if(i==0&&reason=="") { remote.Teleport(person);Go(Page.Playing); }
                        if(i==1) { remote.RequestTrade(person.Name);Go(Page.Playing); }
                        if(i==2) { line="/tell "+person.Name+" ";Go(Page.Chat); }
                        if(offer) { remote.InviteGuild(person);Go(Page.Playing); }
                        else if(i>=3&&remote.EditContact(person,i==4)) Go(Page.Playing);
                    } else if(a!=null) {
                        c.Emblem(a.Type,-213,t+4,22);
                        c.PlayerRank(a,-183,t+7);
                        c.Label(a.Name,-163,t+6,16,a.Stat[56]>0?0xffdc00:0xdddddd,true,false,139);
                        if(hit) { person=a;Go(Page.Player); }
                    } else {
                        c.Label("Trade with "+remote.Invitation,-114,t+7,16,Amber,true,true,195);
                        if(hit) { remote.RequestTrade(remote.Invitation);Go(Page.Playing); }
                    }
                    if(hit) break;
                }
            }
            c.Origin=80;
        }
        void SocialMenu() {
            if(!controls.Pad&&(page==Page.Player||page==Page.Players)) { DesktopPlayers();return; }
            if(page==Page.Drop) {
                Panel("Drop this item?",c.Catalog.Label(dropItem));
                c.Icon(dropItem,297,115,46);
                Move(2);
                if(Row(0,"Keep item",190)||Back) Go(controls.Pad?Page.Bag:Page.Playing);
                if(Row(1,"Drop on ground",223)) { DropItem(dropSlot,dropItem); Go(controls.Pad?Page.Bag:Page.Playing); }
                Hint(remote!=null?"OTHER PLAYERS MAY TAKE DROPPED ITEMS":"DROPPED ITEMS ARE LOST WHEN YOU LEAVE THIS MAP");
            } else if(page==Page.Players) {
                Panel("Players",remote.Map+"    /    NEARBY");
                bool invite=remote.Invitation!=""&&remote.Clock<remote.Expires;
                int n=people.Count+(invite?1:0);
                selected=Mathf.Min(n,selected); Move(n+1);
                for(int i=Mathf.Max(0,selected-5),j=0;i<=n&&j<6;i++,j++) {
                    Actor a=i==n||invite&&i==0?null:people[i-(invite?1:0)];
                    int y=105+j*33;
                    if(a!=null) c.Icon(a.Type,146,y,26);
                    string text=i==n?"Back":a==null?"Trade: "+remote.Invitation:a.Name+"  LV "+a.Stat[7];
                    if(Row(i,text,y,177,316)) {
                        if(i==n) Go(Page.Playing);
                        else if(a==null) { remote.RequestTrade(remote.Invitation); Go(Page.Playing); }
                        else { person=a; Go(Page.Player); }
                        return;
                    }
                }
                Hint(n==0?"NO OTHER PLAYERS IN VIEW":"A   SELECT      B   BACK");
                if(Back) Go(Page.Playing);
            } else if(page==Page.Player) {
                if(person==null||!remote.Actors.ContainsKey(person.Id)) { OpenPlayers(); return; }
                Panel(person.Name,c.Catalog.Label(person.Type)+"    /    LV "+person.Stat[7]);
                c.Icon(person.Type,300,100,40,C.Fox);
                bool contacts=remote.CanEdit(person);
                bool guildInvite=!localGame&&remote.CanInvite(person);
                Move((contacts?5:3)+(guildInvite?1:0));
                if(Row(0,"Back",143)||Back) {OpenPlayers();return;}
                string reason=remote.TeleportError(person);
                if(Row(1,reason==""?"Teleport":reason,171)&&reason=="") {
                    remote.Teleport(person); Go(Page.Playing);
                }
                if(Row(2,"Request trade",199)) { remote.RequestTrade(person.Name); Go(Page.Playing);return; }
                if(contacts) {
                    if(Row(3,remote.Locked(person)?"Unlock":"Lock",227)) { remote.EditContact(person,false); Go(Page.Playing);return; }
                    if(Row(4,remote.Ignored(person)?"Unignore":"Ignore",255)) { remote.EditContact(person,true); Go(Page.Playing);return; }
                }
                if(guildInvite&&Row(contacts?5:3,"Invite to guild",contacts?283:227,158,324,22)) { remote.InviteGuild(person);Go(Page.Playing); }
                Hint(person.Guild==""?"TELEPORT IS AVAILABLE ONLY IN ELIGIBLE WORLDS":person.Guild+"   /   "+GuildRoll.Role(person.Stat[63]));
            } else TradeMenu();
        }
        void TradeMenu() {
            Trade d=remote.Deal;
            if(d==null) { Go(Page.Playing); return; }
            bool confirm=page==Page.ConfirmTrade;
            Panel(confirm?"Confirm trade?":"Trade","WITH "+d.Name+"   /   HIGHLIGHTED ITEMS WILL CHANGE HANDS");
            if(Ready && !confirm) {
                int row=selected/8,column=selected%8;
                selected=((row+controls.Step+3)%3)*8+(column+controls.Side+8)%8;
            }
            bool click=false;
            for(int side=0;side<2;side++) {
                Offer offer=side==0?d.Mine:d.Theirs;
                int origin=157+side*169;
                c.Text((side==0?"GIVE   ":"GET   ")+offer.Count,origin+75,103,1,0xffffff,true);
                for(int i=0;i<12;i++) {
                    int index=(i/4)*8+side*4+i%4;
                    int x=origin+i%4*39,y=117+i/4*34,item=offer.Items[i];
                    bool hover=!controls.Pad&&new Rect(x,y,36,32).Contains(controls.Pointer);
                    if(Ready&&!confirm&&hover&&(oldPointer!=controls.Pointer||controls.Click)) {
                        selected=index; click=controls.Click;
                    }
                    bool focus=!confirm&&selected==index;
                    c.BoxAt(x,y,36,32,focus?0xffffff:0x222222);
                    c.BoxAt(x+2,y+2,32,28,offer.Given[i]?(side==0?0xaf5236:0x238659):0x555555);
                    if(item>=0 && (!confirm||offer.Given[i])) c.Icon(item,x+6,y+4,24);
                    if(!offer.Allowed[i]&&!confirm) c.BoxAt(x+2,y+2,32,28,0x222222,144);
                    if(focus&&item>=0) c.Text(c.Catalog.Label(item),320,226,1,0xffffff,true,50);
                }
            }
            if(confirm) {
                Move(2);
                if(Row(0,"Go back",245)||Back) Go(Page.Trade);
                if(Row(1,"Accept exchange",276)) { remote.AcceptTrade(); Go(Page.Trade); }
                Hint("THE SERVER COMPLETES THE TRADE WHEN BOTH AGREE");
                return;
            }
            int seconds=Mathf.CeilToInt((d.Until-remote.Clock)*.001f);
            c.Text(d.PartnerAgreed?"PARTNER ACCEPTED":"AWAITING PARTNER",320,244,1,Silver,true);
            string action=d.Agreed?"ACCEPTED":seconds>0?"REVIEW IN "+seconds:"REVIEW TRADE";
            c.BoxAt(208,261,224,28,d.Ready(remote.Clock)?Amber:0x555555);
            c.Text(action,320,268,2,d.Ready(remote.Clock)?0x222222:Silver,true);
            Hint(controls.Pad?"A  TOGGLE   Y  REVIEW   B  CANCEL":"CLICK  TOGGLE     TAB  REVIEW     ESC  CANCEL");
            if(!Ready) return;
            if(Back) { remote.CancelTrade(); Go(Page.Playing); return; }
            if(d.Ready(remote.Clock)&&(controls.Bag||Input.GetKeyDown(KeyCode.Tab)||controls.Click&&new Rect(208,261,224,28).Contains(controls.Pointer))) {
                Go(Page.ConfirmTrade); return;
            }
            if((click||controls.Ok)&&selected%8<4) remote.OfferItem((selected/8)*4+selected%4);
        }
    }
}
