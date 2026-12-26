using System;
using System.IO;
using System.Collections.Generic;

namespace Tide.Net {
    public sealed class Offer {
        public readonly int[] Items=new int[12];
        public readonly bool[] Allowed=new bool[12],Given=new bool[12];
        public Offer(Reader r) {
            if(r.Short()!=12) throw new IOException();
            for(int i=0;i<12;i++) {
                Items[i]=r.Int(); r.Int(); Allowed[i]=r.Byte()!=0; Given[i]=r.Byte()!=0;
            }
        }
        public bool Read(Reader r,bool change) {
            if(r.Short()!=12) throw new IOException();
            bool same=true;
            for(int i=0;i<12;i++) {
                bool flag=r.Byte()!=0;
                if(flag!=Given[i]) same=false;
                if(change) Given[i]=flag;
            }
            return same;
        }
        public Writer Write(Writer w) {
            w.Short(12);
            foreach(bool value in Given) w.Byte(value?1:0);
            return w;
        }
        public int Count {
            get { int n=0; foreach(bool item in Given) if(item) n++; return n; }
        }
    }
    public sealed class Trade {
        public Offer Mine,Theirs;
        public string Name;
        public bool Agreed,PartnerAgreed;
        public int Until;
        public void Changed(int now) { Agreed=PartnerAgreed=false; Until=now+3500; }
        public bool Ready(int now) { return !Agreed && now>=Until && Mine.Count+Theirs.Count>0; }
    }
    public sealed partial class Session {
        // Lists contain stable account IDs. Edit requests use the visible object's ID.
        readonly HashSet<int>[] contacts={new HashSet<int>(),new HashSet<int>()};
        readonly bool[] received=new bool[2];
        void AccountList(Reader r) {
            int list=r.Int();
            if(list<0||list>=contacts.Length) return;
            var entries=new HashSet<int>();
            for(int n=r.Count(4);n>0;n--) entries.Add(r.Int());
            r.Done();
            contacts[list]=entries;
            received[list]=true;
            if(list==1) foreach(Actor a in Actors.Values) if(Ignored(a)) a.SpeechLeft=0;
        }
        public bool Locked(Actor a) { return a!=null&&a!=Me&&a.Stat[38]>0&&contacts[0].Contains(a.Stat[38]); }
        public bool Ignored(Actor a) { return a!=null&&a!=Me&&a.Stat[38]>0&&contacts[1].Contains(a.Stat[38]); }
        public bool CanEdit(Actor a) {
            Actor now;
            return received[0]&&received[1]&&Me!=null&&!Ended&&a!=null&&a!=Me&&a.Kind.Player&&a.Stat[38]>0&&
                Actors.TryGetValue(a.Id,out now)&&a==now;
        }
        public bool EditContact(Actor a,bool ignore) {
            if(!CanEdit(a)) return false;
            int list=ignore?1:0;
            bool add=!contacts[list].Contains(a.Stat[38]);
            send(new Writer().Int(list).Byte(add?1:0).Int(a.Id).End(53));
            return true;
        }
        public Trade Deal;
        public string Invitation="";
        public int Expires;
        int nextTeleport;
        public string TeleportError(Actor target) {
            Actor current;
            if(GuardTeleport) return "Teleport Guard is on.";
            if(!CanTeleport) return "Cannot teleport in this world.";
            if(Me==null || Ended || target==null || !target.Kind.Player || target==Me ||
                !Actors.TryGetValue(target.Id,out current) || current!=target) return "Player unavailable.";
            if(Me.Condition(21)) return "Cannot teleport while paused.";
            if(target.Condition(21)) return "Player is paused.";
            if(target.Condition(13)) return "Player is invisible.";
            if(Clock<nextTeleport) return "Teleport in "+((nextTeleport-Clock+999)/1000)+"s";
            return "";
        }
        public bool Teleport(Actor target) {
            string message=TeleportError(target);
            if(message!="") { Say(message); return false; }
            send(new Writer().Int(target.Id).End(49));
            nextTeleport=Clock+10000;
            return true;
        }
        public void RequestTrade(string name) {
            if(Deal==null && name!="" && name.Length<=16) send(new Writer().Text(name).End(21));
        }
        public void OfferItem(int i) {
            if(Deal==null||i<0||i>=12||!Deal.Mine.Allowed[i]||Deal.Mine.Items[i]<0||Deal.Agreed) return;
            Deal.Mine.Given[i]=!Deal.Mine.Given[i];
            Deal.Changed(Clock);
            send(Deal.Mine.Write(new Writer()).End(37));
        }
        public void AcceptTrade() {
            if(Deal==null||!Deal.Ready(Clock)) return;
            Deal.Agreed=true;
            send(Deal.Theirs.Write(Deal.Mine.Write(new Writer())).End(57));
        }
        public void CancelTrade() {
            if(Deal==null) return;
            send(new Writer().End(1)); Deal=null;
        }
        public void Drop(int i,int expected) {
            if(Me!=null && !Ended && !Me.Condition(21) && Deal==null && i>=0 && i<12 && expected>=0 && Me.Stat[8+i]==expected)
                send(Slot(new Writer(),Me,i).End(35));
        }
        void TradePacket(int op,Reader r) {
            switch(op) {
                case 61:
                    Invitation=r.Text(); Expires=Clock+20000;
                    Say("Trade request from "+Invitation+"  /  Players"); break;
                case 67:
                    Deal=new Trade { Mine=new Offer(r), Name=r.Text(), Theirs=new Offer(r) };
                    Invitation=""; Deal.Changed(Clock); break;
                case 23:
                    if(Deal==null) { r.Bytes(r.Left); break; }
                    Deal.Theirs.Read(r,true); Deal.Changed(Clock); break;
                case 18:
                    if(Deal==null) { r.Bytes(r.Left); break; }
                    bool valid=Deal.Mine.Read(r,false);
                    Deal.PartnerAgreed=Deal.Theirs.Read(r,false)&&valid;
                    break;
                case 12:
                    Deal=null; r.Int(); Say(r.Text()); break;
            }
        }
    }
}
