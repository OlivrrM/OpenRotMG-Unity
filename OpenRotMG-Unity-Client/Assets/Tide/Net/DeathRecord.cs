using System;
using System.IO;
using System.Xml;
using System.Collections.Generic;
using System.Globalization;

namespace Tide.Net {
    public sealed class DeathRecord {
        public sealed class Row {
            public string Name,Description;
            public int Amount;
            public bool Fame,Percent;
        }
        public readonly List<Row> Rows=new List<Row>();
        public string Name="",Killer="",Date="";
        public int Type,Level,Tex1,Tex2,Total;
        public void Add(string name,int value,bool fame=false,bool percent=false,string description=null) {
            if(value==0&&!fame&&!percent) return;
            Rows.Add(new Row { Name=name,Amount=value,Fame=fame,Percent=percent,Description=description });
        }
        static int Number(XmlNode n,string key) {
            XmlNode node=n.SelectSingleNode(key);
            if(node==null) return 0;
            return int.Parse(node.InnerText,CultureInfo.InvariantCulture);
        }
        public static DeathRecord Parse(string xml,int character) {
            if(string.IsNullOrEmpty(xml)||xml.Length>65536) throw new IOException("Invalid fame report");
            XmlReaderSettings settings=new XmlReaderSettings { ProhibitDtd=true,XmlResolver=null };
            XmlDocument doc=new XmlDocument();
            doc.XmlResolver=null;
            using(XmlReader r=XmlReader.Create(new StringReader(xml),settings)) doc.Load(r);
            XmlElement f=doc.DocumentElement;
            XmlNode ch=f["Char"];
            if(f.Name!="Fame"||ch==null||character<=0||Number(ch,"@id")!=character||
               f["TotalFame"]==null||f["BaseFame"]==null||ch["Account"]==null)
                throw new IOException("Missing character report");
            DeathRecord report=new DeathRecord();
            report.Name=ch["Account"]["Name"].InnerText;
            report.Type=Number(ch,"ObjectType");report.Level=Number(ch,"Level");
            report.Tex1=Number(ch,"Tex1");report.Tex2=Number(ch,"Tex2");
            report.Killer=f["KilledBy"].InnerText;
            long when=long.Parse(f["CreatedOn"].InnerText,CultureInfo.InvariantCulture);
            report.Date=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(when).ToLocalTime().ToString("MMMM d, yyyy",CultureInfo.InvariantCulture);
            report.Total=Number(f,"TotalFame");
            int shots=Number(f,"Shots");
            report.Add("Shots",shots);
            if(shots>0) report.Add("Accuracy",(int)(100L*Number(f,"ShotsThatDamage")/shots),false,true);
            report.Add("Tiles Seen",Number(f,"TilesUncovered"));
            report.Add("Monster Kills",Number(f,"MonsterKills"));
            report.Add("God Kills",Number(f,"GodKills"));
            report.Add("Oryx Kills",Number(f,"OryxKills"));
            report.Add("Quests Completed",Number(f,"QuestsCompleted"));
            report.Add("Dungeons Completed",checked(Number(f,"PirateCavesCompleted")+Number(f,"UndeadLairsCompleted")+
                Number(f,"AbyssOfDemonsCompleted")+Number(f,"SnakePitsCompleted")+Number(f,"SpiderDensCompleted")+
                Number(f,"SpriteWorldsCompleted")+Number(f,"TombsCompleted")));
            report.Add("Party Member Level Ups",Number(f,"LevelUpAssists"));
            report.Add("Base Fame Earned",Number(f,"BaseFame"),true);
            foreach(XmlElement bonus in f.SelectNodes("Bonus")) {
                if(report.Rows.Count>=64) throw new IOException("Too many fame bonuses");
                report.Add("Bonus: "+bonus.GetAttribute("id"),int.Parse(bonus.InnerText,CultureInfo.InvariantCulture),
                    true,false,bonus.GetAttribute("desc"));
            }
            return report;
        }
    }
}
