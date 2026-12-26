using UnityEngine;
using Tide.Net;
using C=Tide.Canvas2D;

namespace Tide {
    public sealed partial class Harbour {
        internal static readonly int[] classes={0x300,0x307,0x30e,0x310,0x31d,0x31e,0x31f,0x320,0x321,0x322,0x323,0x324,0x325};
        string Missing(int id) {
            Definition d=c.Catalog.Find(id);
            if(d==null) return id==0x30e?"":"Requires imported class data";
            int[] req=d.Prerequisites;
            if(req==null) return "";
            for(int i=0;i+1<req.Length;i+=2)
                if(account.Best(req[i])<req[i+1]) return "Reach level "+req[i+1]+" with "+c.Catalog.Label(req[i]);
            return "";
        }
        void ChooseClass() {
            if(options.Early(Options.CreateMenu)&&c.LoadSelector()) LegacyClassScreen();
            else ChooseGrid();
        }
        void ChooseGrid() {
            if(choosingLocal) c.Label("Singleplayer",400,28,24,0xffffff,true,true);
            else if(!AccountHeader(false)) return;
            int n=classes.Length;
            if(Ready) selected=(selected+controls.Side+5*controls.Step+n)%n;
            bool click=false,showReason=controls.Pad;
            for(int i=0;i<n;i++) {
                int x=68+(i%5)*140,y=88+(i/5)*140,id=classes[i];
                bool locked=Missing(id)!="";
                bool hover=Hover(x,y,105,105);
                if(Ready&&hover&&(controls.Click||oldPointer!=controls.Pointer)) { selected=i; click=controls.Click; }
                if(hover) showReason=true;
                c.Bevel(x-3,y+1,111,109,0,7,47);
                c.Bevel(x-6,y,117,114,0,10,28);
                if(i==selected&&(controls.Pad||hover)) c.Bevel(x-1,y-1,107,107,locked?0xaaaaaa:0xffffff,5);
                if(!c.Graphic(locked?36:33,x,y,105,105)) c.Bevel(x,y,105,105,locked?0x222222:0x545454,5);
                if(locked) {
                    Frame padlock=c.Catalog.SmallIcon(5);
                    c.Draw(padlock,c.Origin+(x+3)*.6f,(y+7)*.6f,9.6f,9.6f);
                    Definition d=c.Catalog.Find(id);
                    if(d!=null&&d.Tiles.Length>0) c.Draw(c.ClassFrame(classes[i],d.Tiles[0].Pose(0,0)),c.Origin+(x+32.5f)*.6f,(y+12)*.6f,24,24,-1,false,0x101010);
                    c.Label("Locked",x+52.5f,y+63,14,0xff0000,true,true);
                } else {
                    c.Emblem(id,x+32.5f,y+12,40,C.Fox);
                    int fame;account.BestFame.TryGetValue(id,out fame);
                    for(int k=0;k<Account.Goals.Length;k++)
                        c.RankStar(fame>=Account.Goals[k]?-1:-2,x+23+k*12,y+60,12,false);
                }
                c.Label(c.Catalog.Label(id),x+52.5f,y+(locked?83:79),14,0xffffff,true,true,100);
            }
            string reason=Missing(classes[selected]);
            if(showReason&&reason!="") c.Label(reason,400,491,16,Silver,true,true,750);
            if(Back || Ready&&controls.Click&&Hover(330,518,140,50)) { if(choosingLocal) Title();else Go(Page.Roster); return; }
            c.Label("back",400,524,36,Hover(330,518,140,50)?Amber:0xffffff,true,true);
            if(!browseClasses && Ready && reason=="" && (click||controls.Ok)) {
                if(choosingLocal) StartPortable(classes[selected],false);
                else {chosenClass=classes[selected]; Connect(0,-2,0,new byte[0]);}
            }
        }
        // Both casting and inventory input converge here. Using an item directly
        // from a ground bag does not spend the inventory potion fame bonus.
        void UseOwned(int index) {
            Actor p=world.Me;
            if(index==1&&options.Values[Options.Mundane]||
                options.Values[Options.Thirsty]&&types.Get(p.Stat[8+index]).IsPotion) {
                world.Cue(-1,9);
                return;
            }
            world.Use(index,p.X+controls.Aim.x*controls.Reach,p.Y+controls.Aim.y*controls.Reach);
        }
        void Quick(Actor from,int index) {
            if(from==null||index<0||index>=12||world.Me==null) return;
            Actor p=world.Me;
            int id=from.Stat[8+index];
            if(id<0) return;
            Kind k=types.Get(id);
            if(from==p&&(k.InventoryUse||index==1)) {
                UseOwned(index);
                return;
            }
            int gear=world.EquipmentSlot(k);
            if(from==p&&index>=4&&gear>=0) { world.Swap(p,index,p,gear); return; }
            Actor to=from==p && index>=4?world.Near(false):p;
            if(to==null) return;
            for(int i=to==p?4:0;i<(to==p?12:8);i++)
                if(to.Stat[8+i]<0) { world.Swap(from,index,to,i); return; }
            if(from!=p&&gear>=0&&options.Enabled(Options.BagSwap)) {world.Swap(from,index,p,gear);return;}
            world.Say("No empty slot");
        }
        Actor tapOwner,dragOwner;
        void Grab(Actor owner,int index,bool shift,bool ctrl=false) {
            drag=-1; dragOwner=null;
            if(owner==null||index<0||owner.Stat[8+index]<0) { tapOwner=null;return; }
            int item=owner.Stat[8+index];
            Kind kind=types.Get(item);
            if(owner!=world.Me&&(ctrl||shift&&kind.PetType!=0)) {
                tapOwner=null; slot=-1; holder=null;
                if(owner==world.Near(false)) Quick(owner,index);
                return;
            }
            if(shift&&kind.InventoryUse) {
                tapOwner=null;
                if(owner==world.Me) Quick(owner,index);
                else if(remote!=null) remote.UseBag(owner,index);
                else if(island!=null&&island.CanDrop)island.Drink(owner,index);
                return;
            }
            dragOwner=owner;dragItem=item;drag=index;
        }
        bool CanDropItem { get {return remote!=null||island!=null&&island.CanDrop;} }
        void DropItem(int index,int expected) {
            if(remote!=null)remote.Drop(index,expected);
            else if(island!=null)island.Drop(index,expected);
        }
        void Release(Actor owner,int index) {
            Actor from=dragOwner;
            int slotIndex=drag;
            drag=-1;dragOwner=null;
            if(owner==null&&from==world.Me&&slotIndex>=0&&CanDropItem&&!controls.OverPanel&&
                controls.Pointer.x>=(options.Values[1]?0:80)&&controls.Pointer.x<(options.Values[1]?520:440)&&
                controls.Pointer.y>=0&&controls.Pointer.y<360) {
                tapOwner=null;DropItem(slotIndex,dragItem);return;
            }
            if(from==null||slotIndex<0||from!=world.Me&&from!=world.Near(false)||
                from.Stat[8+slotIndex]!=dragItem||owner==null||index<0) {
                tapOwner=null;return;
            }
            if(owner==from&&slotIndex==index) Tap(from,index,0);
            else { tapOwner=null;world.Swap(from,slotIndex,owner,index); }
        }
        int tapSlot,tapItem,tapButton,dragItem;
        float tapTime;
        void Tap(Actor owner,int index,int button) {
            int item=owner.Stat[8+index];
            float time=Time.unscaledTime;
            if((options.Enabled(Options.Context)||controls.Pad||OnTouch)&&item>=0 && tapOwner==owner && index==tapSlot && tapItem==item && tapButton==button && time-tapTime<=.35f) {
                tapOwner=null; slot=-1; holder=null; Quick(owner,index);
            } else {
                tapOwner=item>=0?owner:null; tapSlot=index; tapItem=item; tapButton=button; tapTime=time;
            }
        }
        static bool CtrlHeld() {
            return Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl);
        }
        // Fixed phrases only. Never echo a server-supplied object name into chat.
        static string PortalCall(int type,string map,string name) {
            switch(type) {
                case 0x717: return "pc here";
                case 0x718: return "snake here";
                case 0x719: return "SD here";
                case 0x70c: return "sprite here";
                case 0x71a: return "UDL here";
                case 0x71b: return "abyss here";
                case 0x72c: return "tomb here";
                case 0x730: return "OT here";
                case 0x733: return "jungle here";
                case 0x739: return "manor here";
                case 0x741: return "davy here";
                case 0x742: return "beach here";
                case 0x890: return "lab here";
                case 0xd7b: return "O1 here";
                // Only the opened Wine Cellar uses the generic dungeon entrance.
                case 0x700: return map=="Oryx's Chamber"||name=="Wine Cellar"?"WC here":null;
                default: return null;
            }
        }
        const float PortalCallDelay=10f;
        float nextCallHint;
        bool CallPortal(Actor door,float now) {
            if(door==null||!door.Kind.Portal||remote==null||world!=remote||remote.Ended) return false;
            string message=PortalCall(door.Type,world.Map,door.Name);
            if(message==null) return false;
            // Consume even a blocked click so it cannot shoot or enter the dungeon.
            controls.ConsumePortalClick();
            tapOwner=null;
            if(now>=door.NextPortalCall) {
                door.NextPortalCall=now+PortalCallDelay;
                remote.Chat(message);
            } else if(now>=nextCallHint) {
                nextCallHint=now+1;
                world.Label(world.Me,"Call in "+Mathf.CeilToInt(door.NextPortalCall-now)+"s",0xffd966);
            }
            return true;
        }
        float goldTap=-1;
        void PointerActions() {
            PointerActions(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift),Time.realtimeSinceStartup);
        }
        void PointerActions(bool shift,float now) {
            if(controls.Click&&drag<0&&OpenChatPlayer(controls.Pointer)) return;
            int here=Painter.PointSlot(controls.Pointer,options.Values[1],c.Legacy);
            float x=(controls.Pointer.x-(options.Values[1]?520:440))/.6f,y=controls.Pointer.y/.6f;
            if(x>=4&&x<196&&y>=4&&y<196) {
                float wheel=Input.mouseScrollDelta.y;
                if(wheel!=0) painter.ZoomMap(world,wheel>0?1:-1);
                if(controls.Click) {
                    int zoom=Painter.MapZoomHit(x,y,OnTouch);
                    if(zoom!=0) painter.ZoomMap(world,zoom);
                    else if(remote!=null) ShowTargets(new Vector2(x,y),false);
                    return;
                }
            }
            if(controls.Click&&remote!=null&&options.Enabled(Options.DoubleGold)&&painter.CurrencyBounds.Contains(controls.Pointer)) {
                if(now-goldTap<=.35f) { goldTap=-1;OpenGold(); }
                else goldTap=now;
                controls.Shoot=false;
                return;
            }
            Actor bag=world.Near(false);
            Actor portal=bag!=null||controls.Click?world.Near(true):null;
            bool shared=bag!=null&&portal!=null;
            if(shift&&controls.Click&&drag<0&&remote!=null) {
                bool action=x>=0&&x<200&&(shared?Painter.PortalButton(x,y):bag==null&&y>=505&&y<=599);
                if(CallPortal(action?portal:painter.PortalAt(world,controls.Pointer),now)) return;
            }
            int loot=bag==null?-1:Painter.LootIndex(x,y,shared);
            if(controls.Click&&here<0&&loot<0) tapOwner=null;
            if(controls.Click&&x>=0 && x<200) {
                if(here>=0) Grab(world.Me,here,shift);
                if((!c.Legacy||TouchDeck.Mobile)&&y>=199&&y<230&&x>=164) {
                    if(world.Map=="Nexus"||world.Map=="Vault"||island!=null&&island.Survival) { back=Page.Playing; Go(Page.Options); }
                    else world.Home();
                    return;
                }
                if(shared&&Painter.PortalButton(x,y)&&drag<0) { world.Enter();return; }
                if(y>=505&&y<=599) {
                    if(loot>=0) Grab(bag,loot,shift,CtrlHeld());
                    else if(remote!=null&&bag==null&&world.Service()!=null) { if(y>=548) Interact(); }
                    else if(bag==null&&portal!=null) world.Enter();
                    else if(remote!=null&&bag==null&&Painter.InvitePanel(remote,options)!=0) {
                        if(y>=546) {
                            if(x>=100) {
                                if(Painter.InvitePanel(remote,options)==1) remote.Invitation="";
                                else remote.InvitedGuild="";
                            } else if(Painter.InvitePanel(remote,options)==1) {
                                remote.RequestTrade(remote.Invitation);remote.Invitation="";
                            } else OpenGuild(null);
                        }
                    }
                    else if(remote!=null&&bag==null) {
                        Actor other=painter.Neighbor((int)((y-505)/32)*2+(x>=100?1:0));
                        if(other!=null) { person=other; Go(Page.Player); }
                    }
                }
            }
            if(here>=4&&CanDropItem&&world.Me.Stat[8+here]>=0&&Input.GetKeyDown(KeyCode.Delete)) {
                dropItem=world.Me.Stat[8+here];dropSlot=here; Go(Page.Drop);return;
            }
            if(here>=0&&Input.GetMouseButtonDown(1)) Tap(world.Me,here,1);
            if(drag>=0&&!controls.TouchPointer&&(OnTouch||!Input.GetMouseButton(0)))
                Release(here>=0?world.Me:loot>=0?bag:null,here>=0?here:loot);
        }
        Actor focusedBag,pendingBag;
        int heldItem,pendingIndex,rememberSlot=4;
        float pendingUntil;
        static int FirstItem(Actor bag,int start=0) {
            if(bag!=null) for(int i=0;i<8;i++) {
                int s=(start+i)%8;
                if(bag.Stat[8+s]>=0) return 12+s;
            }
            return -1;
        }
        void OpenInventory() {
            focusedBag=world.Near(false); pendingBag=null;
            if(!controls.Pad) return;
            int first=FirstItem(focusedBag);
            selected=first>=0?first:rememberSlot;
        }
        static int GridMove(int index,int count,int side,int step) {
            // One axis at a time keeps a small thumbstick drift from skipping rows.
            if(step!=0) return (index+step*4+count)%count;
            return index/4*4+(index%4+4+side)%4;
        }
        void Inventory() {
            var bag=world.Near(false);
            int count=bag==null?12:20;
            if(holder!=null&&(holder!=world.Me&&holder!=bag||holder.Stat[8+slot]!=heldItem)) { holder=null; slot=-1; }
            if(controls.Pad) {
                if(focusedBag!=bag) {
                    pendingBag=null;focusedBag=bag;
                    if(selected>=12) {
                        int first=FirstItem(bag);
                        selected=first<0?rememberSlot:first;
                        return; // No action on an item under a newly moved cursor.
                    }
                }
                if(pendingBag!=null) {
                    if(bag!=pendingBag||selected!=12+pendingIndex||Time.unscaledTime>pendingUntil) pendingBag=null;
                    else if(bag.Stat[8+pendingIndex]<0) {
                        int next=FirstItem(bag,pendingIndex+1);
                        selected=next<0?rememberSlot:next;pendingBag=null;
                    }
                }
            }
            selected=(selected+count)%count;
            if(Ready) {
                if(controls.Pad) {
                    selected=GridMove(selected,count,controls.Side,controls.Step);
                    if(Input.GetKeyDown(KeyCode.JoystickButton4)) {
                        // LB switches between the pack and loot, or equipment when away from a bag.
                        int first=FirstItem(bag);
                        if(selected>=12) selected=rememberSlot;
                        else if(bag!=null) selected=first<0?12:first;
                        else selected=selected<4?rememberSlot:selected%4;
                    }
                    if(selected>=4&&selected<12) rememberSlot=selected;
                } else selected=(selected+controls.Side+4*controls.Step+count)%count;
            }
            bool clicked=false,quick=false;
            if(Ready&&!controls.Pad&&(oldPointer!=controls.Pointer||controls.Click||Input.GetMouseButtonDown(1))) {
                int here=Painter.PointSlot(controls.Pointer,options.Values[1],c.Legacy);
                int loot=Painter.LootIndex((controls.Pointer.x-(options.Values[1]?520:440))/.6f,controls.Pointer.y/.6f);
                if(here<0&&bag!=null&&loot>=0) here=loot+12;
                if(here>=0) { selected=here; clicked=controls.Click; quick=Input.GetMouseButtonDown(1); }
            }
            var current=selected<12?world.Me:bag;
            int s=selected<12?selected:selected-12;
            int id=current.Stat[8+s];
            if(!Ready) return;
            if(Back&&slot>=0&&controls.Pad) { slot=-1;holder=null;return; }
            if(Back||controls.Bag) { Go(Page.Playing); return; }
            if(CanDropItem && slot<0 && current==world.Me && s>=4 && id>=0) {
                if(Input.GetKeyDown(KeyCode.Delete)||Input.GetKeyDown(KeyCode.JoystickButton5)) {
                    dropItem=id; dropSlot=s; Go(Page.Drop); return;
                }
            }
            if(clicked&&current==bag&&CtrlHeld()) { Grab(bag,s,false,true);return; }
            if(quick||clicked) { Tap(current,s,quick?1:0); return; }
            if(Input.GetKeyDown(KeyCode.JoystickButton2)||Input.GetKeyDown(KeyCode.Space)) {
                TakeSelection(current,s,bag);return;
            }
            if(!controls.Ok) return;
            if(slot<0) {
                if(id>=0) { holder=current; slot=s;heldItem=id; }
            } else {
                if(holder==world.Me||holder==bag) world.Swap(holder,slot,current,s);
                holder=null; slot=-1;
            }
        }
        void TakeSelection(Actor current,int s,Actor bag) {
            // Leave the cursor on the item until the authoritative slot update arrives.
            if(controls.Pad&&current==bag&&current.Stat[8+s]>=0) {
                if(pendingBag==bag&&pendingIndex==s) return;
                for(int i=4;i<12;i++) if(world.Me.Stat[8+i]<0) {
                    rememberSlot=i;pendingBag=bag;pendingIndex=s;pendingUntil=Time.unscaledTime+1.5f;break;
                }
            }
            Quick(current,s); slot=-1; holder=null;
        }
    }
}
