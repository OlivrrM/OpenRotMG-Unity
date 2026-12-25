using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace Tide.Net {
    public sealed class GuildMember {
        public string Name;
        public int Rank,Fame;
    }
    public sealed class GuildRoll {
        public string Name,Hall;
        public int Total,Fame;
        public readonly List<GuildMember> Members=new List<GuildMember>();
        public static bool IsService(int type) {
            return type==0x1df||type==0x1e5||type==0x1e7||type>=0x736&&type<=0x738;
        }
        public static int Cost(int type) { return type==0x736?10000:type==0x737?100000:type==0x738?250000:0; }
        public static string Role(int r) {
            return r==40?"Founder":r==30?"Leader":r==20?"Officer":r==10?"Member":"Initiate";
        }
        public static bool CanRank(int actor,int old,int next) {
            return old>=0&&old%10==0&&old<actor&&next!=old&&next>=0&&next<=30&&next%10==0&&
                (actor==40||actor==30||actor==20&&next<20);
        }
        public static GuildRoll Read(string body) {
            if(body.Length>65536) throw new InvalidDataException();
            XmlReaderSettings opts=new XmlReaderSettings();
            opts.ProhibitDtd=true;opts.XmlResolver=null;
            XmlDocument doc=new XmlDocument();doc.XmlResolver=null;
            using(XmlReader r=XmlReader.Create(new StringReader(body),opts)) doc.Load(r);
            XmlElement root=doc.DocumentElement;
            if(root.Name!="Guild") throw new InvalidDataException();
            GuildRoll g=new GuildRoll();
            g.Name=root.GetAttribute("name");g.Hall=root["HallType"].InnerText;
            g.Total=int.Parse(root["TotalFame"].InnerText);g.Fame=int.Parse(root["CurrentFame"].InnerText);
            foreach(XmlElement row in root.SelectNodes("Member")) {
                GuildMember m=new GuildMember();
                m.Name=row["Name"].InnerText;m.Rank=int.Parse(row["Rank"].InnerText);m.Fame=int.Parse(row["Fame"].InnerText);
                if(g.Members.Count>=50||m.Name.Length>50) throw new InvalidDataException();
                g.Members.Add(m);
            }
            return g;
        }
    }
    public sealed partial class Session {
        public int GuildExpiry;
        public string Inviter="",InvitedGuild="";
        public bool Invited { get { return Me!=null&&Me.Guild==""&&InvitedGuild!=""&&Clock<GuildExpiry; } }
        public bool CanInvite(Actor a) {
            return Me!=null&&Me.Guild!=""&&Me.Stat[63]>=20&&a!=null&&a!=Me&&a.Name!=""&&a.Guild==""&&
                a.Stat[30]>0&&a.Stat[56]!=0&&Me.Distance2(a.X,a.Y)<=400&&Actors.ContainsKey(a.Id)&&Actors[a.Id]==a;
        }
        public bool InviteGuild(Actor a) {
            if(!CanInvite(a)) return false;
            send(new Writer().Text(a.Name).End(8));return true;
        }
        public bool JoinGuild(string expected) {
            if(!Invited||InvitedGuild!=expected) return false;
            send(new Writer().Text(expected).End(5)); InvitedGuild="";return true;
        }
        public bool CreateGuild(Actor desk,string name) {
            if(Me==null||Me.Guild!=""||Me.Stat[56]==0||Me.Stat[39]<1000||ActionPending||desk==null||
                desk.Type!=0x1df||Service()!=desk||String.IsNullOrEmpty(name)||name.Trim()==""||name.Length>20) return false;
            foreach(char ch in name) if(ch!=' '&&!(ch>='a'&&ch<='z'||ch>='A'&&ch<='Z')) return false;
            ActionPending=true;send(new Writer().Text(name).End(15));return true;
        }
        public bool UpgradeGuild(Actor desk,string guild,int cost) {
            if(Me==null||guild==""||Me.Guild!=guild||Me.Stat[63]<30||ActionPending||desk==null||
                Service()!=desk||cost<=0||GuildRoll.Cost(desk.Type)!=cost) return false;
            ActionPending=true;send(new Writer().Int(desk.Id).End(50));return true;
        }
        public bool ManageGuild(string guild,GuildMember target,int rank) {
            if(Me==null||guild==""||Me.Guild!=guild||ActionPending||target==null||String.IsNullOrEmpty(target.Name)) return false;
            bool self=String.Equals(Me.Name,target.Name,StringComparison.OrdinalIgnoreCase);
            if(rank==-1) {
                if(!self&&(Me.Stat[63]<20||Me.Stat[63]<=target.Rank)) return false;
                send(new Writer().Text(target.Name).End(78));
            } else {
                if(self||!GuildRoll.CanRank(Me.Stat[63],target.Rank,rank)) return false;
                send(new Writer().Text(target.Name).Int(rank).End(40));
            }
            ActionPending=true;return true;
        }
    }
}
