#if !UNITY_XBOX360
using System;
using System.Collections.Generic;
using UnityEngine;
using Tide.Net;
using Stamp=Tide.Net.Adventure.Stamp;
using Zone=Tide.Net.Adventure.Zone;
using Design=Tide.Net.Adventure.Design;
using Artwork=Tide.Net.Adventure.Artwork;
namespace Tide {
    internal sealed partial class Studio {
        void Slots(int x,int y,int[] items,int columns,int width,int height){
            for(int i=0;i<items.Length;i++){
                int n=i,id=items[n],u=x+i%columns*width,v=y+i/columns*height;
                bool remove=id>=0&&Btn(u+width-31,v,25,23,"x",Dark);
                if(remove){Remember();items[n]=-1;continue;}
                if(Btn(u,v,width-6,height-6,"",BG)){
                    Pick(4,"Choose item "+(n+1),delegate(int item){items[n]=item;});
                }
                if(id>=0){
                    Icon(id,u+5,v+5,height-16);
                    if(width>122)T(u+height-5,v+6,width-height-20,Name(id));
                    Box(u+width-31,v,25,23,Dark);T(u+width-31,v-2,25,"x",Ink,15,true,true);
                    if(new Rect(u,v,width,height).Contains(E.mousePosition))Notify(Name(id));
                }else T(u+2,v+4,width-10,"+",Muted,23,true,true);
            }
        }
        int ArtChoice(int x,int y,int w,string label,int index,int style){
            int count=Doc.Art.Count;
            string current=index<0?"Default":Doc.Art[index].Name;
            if(Btn(x,y,w,31,label+"   /   "+current)){
                int i=index;Remember();
                do {if(++i==count)return -1;}while(Doc.Art[i].Style!=style);
                return i;
            }
            return index;
        }
        void Inspector(){
            const int x=992,w=261;
            Box(978,74,290,596,Panel);
            int to=Cycle(x,85,w,Z.Name,room,Doc.Rooms.Count);
            if(to!=room){room=to;Center();}
            Stamp t=focus>=0?Z.At(focus,layer):brush;
            Heading(x,126,focus>=0?"SELECTION   /   "+focus%Z.Width+", "+focus/Z.Width:"BRUSH PROPERTIES");
            if(t==null){
                Icon(-tile-1,x,167,60);T(x+73,175,184,Name(-tile-1),Ink,17,true);
                int n=tile>=256?Doc.Art[tile-256].Base:tile;
                T(x+73,199,175,types.Hazard[n]?"Hazard":types.Water[n]?"Water":types.Speed[n]==0?"Blocked":"Walkable",Muted);
                Heading(x,252,"QUICK START");
                string[] guide={"B    Paint the selected asset","I     Inspect objects and rules","E    Erase the top visible layer","Shift + erase clears one layer","Home    Center on spawn","!    Event or trigger","World   Rooms, hero and gear","Files   Share or open a map"};
                for(int i=0;i<guide.Length;i++)T(x,287+32*i,w,guide[i],Muted);
                if(Btn(x,583,w,53,"Edit world  >"))Page(3);
                return;
            }
            bool rule=t.Category==Adventure.Rule,enemy=t.Category==Adventure.Enemy;
            if(!rule){
                if(t.Art>=0)Preview(t.Art,x,162,42);else Icon(t.Type,x,162,42);
            }
            T(x+(rule?0:53),169,rule?w:208,rule?"Event rule":Name(t.Type),Gold,17,true);
            t.Text=Field(x,213,w,t.Text,112);
            if(rule){
                t.When=Cycle(x,255,w,"If   /   "+Adventure.Triggers[t.When],t.When,Adventure.Triggers.Length);
                if((t.When==8||t.When==9)&&Btn(x,291,w,30,t.HP<=0?"Choose required item":Name(t.HP-1)))Pick(4,"Required item",i=>t.HP=i+1);
                else if(t.When==5||t.When==11)t.Signal=Number(x,291,"Signal",t.Signal,1,99,w);
                else if(t.When!=1&&t.When!=4&&t.When!=8&&t.When!=9)t.Radius=Number(x,291,t.When==0?"Radius":t.When==3?"Kills":t.When==7?"HP %":t.When==10?"Level":"Seconds",t.Radius,0,t.When==7?100:t.When==10?20:255,w);
                int before=t.Action;t.Action=Cycle(x,330,w,"Do   /   "+Adventure.Actions[t.Action],t.Action,Adventure.Actions.Length);
                if(t.Action!=before){t.Type=t.Action==1||t.Action==14||t.Action==15?0x60a:t.Action==2||t.Action==16?0xa22:72;t.Amount=1;}
                if(t.Action==1||t.Action==2||t.Action==10||t.Action==14||t.Action==15||t.Action==16){
                    int g=t.Action==10?0:t.Action==2||t.Action==16?4:2;
                    if(Btn(x,369,w,31,Name(g==0?-1-t.Type:t.Type)))Pick(g,Groups[g],delegate(int i){t.Type=g==0?-1-i:i;});
                }
                if(t.Action==12)t.Amount=Number(x,407,"Signal",t.Amount,1,99,w);
                if(t.Action==13){
                    t.Amount=Mathf.Clamp(t.Amount,1,Adventure.Auras.Length-1);
                    t.Amount=Cycle(x,369,w,Adventure.Auras[t.Amount],t.Amount,Adventure.Auras.Length-1,1);
                    t.Delay=Number(x,407,"Duration / 10",t.Delay,2,600,w);
                }
                if(t.Action==14||t.Action==15){
                    t.Count=Number(x,407,"Shots",t.Count,1,24,w);t.Spread=Number(x,444,"Arc",t.Spread,0,360,w);
                    if(t.Action==15)t.AI=Cycle(x,483,w,Adventure.Patterns[t.AI],t.AI,Adventure.Patterns.Length);
                }
                if(t.Action==1||t.Action==3||t.Action==4||t.Action==7||t.Action==9)
                    t.Amount=Number(x,407,t.Action==7?"Signal":"Amount",t.Amount,1,t.Action==7?99:t.Action==1?24:9999,w);
                if(t.Action==5||t.Action==6||t.Action==10){
                    t.TX=Number(x,445,"Target X",t.TX,0,Z.Width-1,w);t.TY=Number(x,481,"Target Y",t.TY,0,Z.Height-1,w);
                }
                if(t.Action==11)Slots(x,376,t.Items,4,66,60);
                T(x,531,w,"Text above plays when triggered.",Muted);
            }else if(t.Category==Adventure.Bag){
                Heading(x,261,"CONTENTS");Slots(x,302,t.Items,4,66,60);
            }else{
                if(enemy){
                    if(Btn(x,252,129,30,"Behavior",detail==0?On:Idle))detail=0;
                    if(Btn(x+134,252,127,30,"Loot + art",detail==1?On:Idle))detail=1;
                }
                if(enemy&&detail==0){
                    t.AI=Cycle(x,292,w,Adventure.Patterns[t.AI],t.AI,Adventure.Patterns.Length);
                    t.HP=Number(x,329,"HP (0 auto)",t.HP,0,999999,w);
                    t.Defense=Number(x,364,"DEF (-1 auto)",t.Defense,-1,500,w);
                    t.Speed=Number(x,399,"Speed / 10",t.Speed,0,150,w);
                    t.Damage=Number(x,434,"Damage",t.Damage,0,999,w);
                    t.Delay=Number(x,469,"Delay / 10",t.Delay,2,600,w);
                    t.Count=Number(x,504,"Shots",t.Count,1,24,w);
                    t.Spread=Number(x,539,"Arc",t.Spread,0,360,w);
                }else{
                    t.Scale=Number(x,293,"Size %",t.Scale,25,400,w);t.Art=ArtChoice(x,331,w,"Sprite",t.Art,0);
                    if(enemy){
                        t.Signal=Number(x,374,"Kill signal",t.Signal,0,99,w);Heading(x,407,"DROPS");Slots(x,441,t.Items,4,66,60);
                    }else if(t.Category==Adventure.Portal){
                        Heading(x,380,"DESTINATION");
                        t.Destination=Cycle(x,411,w,Doc.Rooms[t.Destination].Name,t.Destination,Doc.Rooms.Count);
                        t.Signal=Number(x,454,"Unlock signal",t.Signal,0,99,w);
                        T(x,494,w,"0 leaves the portal open.",Muted);
                    }
                }
            }
            if(focus>=0){
                if(Btn(x,601,146,42,"Use as brush"))UseBrush(t.Copy());
                if(Btn(x+154,601,107,42,"Delete",0x703642)){Remember();Z.Set(focus,layer,null);focus=-1;}
            }else T(x,599,w,"Paint to place a copy on the map.",Muted);
        }
        int design,designPage;
        void NewDesign(bool enemy){
            if(Doc.Designs.Count>=128){Notify("The project can hold 128 designs.");return;}
            Pick(enemy?2:4,enemy?"Base enemy":"Base item",delegate(int id){
                var p=new Design{Source=id,Name=Name(id)+" II",Monster=enemy,Info="Custom "+(enemy?"enemy":"item")};
                var k=types.Get(id);var shot=types.Shot(id,0);
                p.Values[0]=Mathf.Clamp(shot.High,1,999);
                p.Values[1]=Mathf.Clamp(k.Shots,1,24);p.Values[7]=Mathf.Clamp(k.Cost,0,999);
                p.Values[13]=Mathf.Clamp(k.Hp,1,999999);p.Values[14]=Mathf.Clamp(k.Defense,0,500);
                p.Values[22]=Mathf.Clamp(art.Find(id).Tier,-1,20);
                if(k.Consumable)p.Values[9]=2;
                design=Doc.Designs.Count;Doc.Designs.Add(p);designPage=0;
            },false);
        }
        static readonly int[][] fields={
            new int[]{13,14,15,20,21,16,17,18,19},new int[]{22,6,7,8,9,10,11,12},
            new int[]{0,1,2,3,4,5,23,24,25}
        };
        void Designs(){
            Box(14,79,372,585,Panel);Heading(34,96,"DESIGN LIBRARY");
            if(Btn(34,136,159,43,"+ Item",On))NewDesign(false);
            if(Btn(202,136,163,43,"+ Enemy",On))NewDesign(true);
            T(34,192,340,"Choose a base to inherit its equipment",Muted);
            T(34,217,340,"slot or enemy type. Edit it on the right.",Muted);
            if(Doc.Designs.Count==0){
                T(429,242,800,"Create a weapon, a potion or a boss",Ink,30,true);
                T(429,295,780,"Start with + Item or + Enemy, then draw a sprite in Pixels.",Muted,20);
                T(429,335,780,"Place enemies on the map. Add items to loot or starting gear.",Muted,20);return;
            }
            if(Btn(34,270,43,32,"<"))design=(design+Doc.Designs.Count-1)%Doc.Designs.Count;
            if(Btn(322,270,43,32,">"))design=(design+1)%Doc.Designs.Count;
            T(80,271,240,(design+1)+"  /  "+Doc.Designs.Count,Gold,16,true,true);
            for(int i=0;i<6&&i<Doc.Designs.Count;i++){
                int n=design/6*6+i;if(n>=Doc.Designs.Count)break;
                int y=314+i*55;
                if(Btn(34,y,331,50,"",design==n?On:BG))design=n;
                Icon(Adventure.First+n,42,y+5,40);T(96,y+11,256,Doc.Designs[n].Name,Ink,16,true);
            }
            var p=Doc.Designs[design];int id=Adventure.First+design;
            Box(401,79,865,585,Panel);Icon(id,428,115,98);Heading(556,96,Groups[p.Monster?2:4].ToUpperInvariant()+"   /   "+Name(p.Source));
            p.Name=Field(556,134,348,p.Name);p.Info=Field(556,176,671,p.Info,120);
            p.Art=ArtChoice(920,134,307,"Sprite",p.Art,0);
            if(Btn(428,242,391,39,p.Monster?"Behavior and phases":"Stats and effects",designPage==0?On:Idle))designPage=0;
            if(Btn(827,242,400,39,"Projectiles",designPage==1?On:Idle))designPage=1;
            int[] a=fields[designPage==1?2:p.Monster?0:1];
            for(int i=0;i<a.Length;i++){
                int x=428+(i/5)*410,y=302+i%5*45,j=a[i];if(!p.Monster&&j>=24)continue;
                int v=p.Values[j];string label=Adventure.Attributes[j];
                string[] values=j==5?Adventure.Paths:j==9?Adventure.Effects:j==11?Adventure.Stats:j==15||j==17?Adventure.Patterns:j==24?Adventure.Auras:null;
                if(j==23)v=ArtChoice(x,y,387,"Shot",v,0);
                else if(values!=null)v=Cycle(x,y,387,label+"    /    "+values[v],v,values.Length);
                else v=Number(x,y,label,v,Adventure.Min[j],Adventure.Max[j],387);
                p.Values[j]=v;
            }
            T(428,535,785,p.Monster?"Phase at 0% disables the second phase. Chase uses melee attacks.":"Use effects apply to consumables and abilities. Match the base to your class.",Muted);
            if(p.Monster&&Btn(428,588,392,45,"Sync all placed copies")){
                Remember();
                foreach(var z in Doc.Rooms)foreach(var m in z.Marks){
                    Stamp s=m.Value;if(s.Category!=2||s.Type!=id)continue;
                    Stamp b=p.Place(id);s.HP=b.HP;s.Art=b.Art;s.AI=b.AI;s.Defense=b.Defense;s.Damage=b.Damage;s.Count=b.Count;s.Delay=b.Delay;s.Speed=b.Speed;s.Spread=b.Spread;
                }
                Notify("Updated enemy behavior and appearance in every room.");
            }
            if(Btn(837,588,390,45,p.Monster?"Paint on map":"Place in loot bag",On)){
                if(p.Monster)UseBrush(p.Place(id));
                else {UseBrush(new Stamp(Adventure.Bag,0x500));brush.Items[0]=id;}
                Page(0);
            }
        }
        int width=48,height=40,shape=1,seed=101;
        static readonly string[] shapes={"Plain","Island","Keep","Woods"};
        void WorldPage(){
            Box(16,80,555,585,Panel);Box(587,80,677,585,Panel);
            Heading(38,96,"ADVENTURE NAME");Doc.Name=Field(38,130,506,Doc.Name);
            Heading(38,175,"ROOMS    /    "+Doc.Rooms.Count+" OF 16");
            int n=Cycle(38,210,506,Z.Name,room,Doc.Rooms.Count);
            if(n!=room){room=n;Center();}
            Z.Name=Field(38,251,506,Z.Name);
            if(Btn(38,292,250,38,room==Doc.Start?"Starting room":"Make start",room==Doc.Start?On:Idle)){Remember();Doc.Start=room;}
            if(Btn(296,292,248,38,"Edit this room"))Page(0);
            Heading(38,350,"NEW ROOM");
            width=Number(38,390,"Width",width,8,256,244);
            height=Number(300,390,"Height",height,8,256,244);
            shape=Cycle(38,437,244,shapes[shape],shape,4);seed=Number(300,437,"Seed",seed,0,999999,244);
            bool dup=Btn(38,493,244,42,"Duplicate current");
            if(dup||Btn(300,493,244,42,"+ Generate",On)){
                if(Doc.Rooms.Count==16)Notify("Room limit reached.");
                else{Remember();var z=dup?Z.Copy():Adventure.Generate("",width,height,shape,seed);
                    room=Doc.Rooms.Count;z.Name=dup?z.Name+" copy":shapes[shape]+" "+room;Doc.Rooms.Add(z);Center();}
            }
            T(38,560,500,"Place a portal to connect two rooms. Use Inspect to choose",Muted);
            T(38,587,500,"its destination, then add a return portal in the other room.",Muted);
            Heading(617,96,"STARTING HERO");
            Icon(Doc.Hero,617,139,84);
            if(Btn(723,140,232,35,Name(Doc.Hero)))Pick(5,"Hero class",i=>Doc.Hero=i);
            Doc.Level=Number(970,142,"Level",Doc.Level,1,20,258);
            Doc.Cloth=ArtChoice(723,189,244,"Cloth",Doc.Cloth,2);Doc.Trim=ArtChoice(976,189,252,"Trim",Doc.Trim,2);
            Heading(617,252,"EQUIPMENT   /   WEAPON, ABILITY, ARMOR, RING");
            Slots(617,293,Doc.Gear,4,155,63);
            T(617,491,602,"Empty weapon and ability slots use class defaults.",Muted);
            T(617,520,602,"Incompatible gear is skipped. Slots 5 to 12 are the backpack.",Muted);
            if(Btn(617,584,609,47,"Play from start   /   "+Doc.Rooms[Doc.Start].Name,On))RunRoom=Doc.Start;
        }
    }
}
#endif
