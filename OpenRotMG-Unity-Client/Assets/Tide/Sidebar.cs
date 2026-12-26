using UnityEngine;
using Tide.Net;
using C=Tide.Canvas2D;

namespace Tide {
    public sealed partial class Painter {
        const int Gray=0xb3b3b3,GoldText=0xffdc85,Dark=0x363636;
        readonly Actor[] neighbors=new Actor[6];
        public int InventoryIndex=-1,HeldIndex=-1;
        const int MaxGold=0xffdc46;
        System.Collections.Generic.Dictionary<int,WorldPack.Starter> limits;
        int maxMask,maxCount,statFocus=-1;
        WorldPack.Starter classStats;
        static readonly string[] statLabels={"HP","MP","ATT","DEF","SPD","DEX","VIT","WIS"};
        void UpdateCaps() {
            maxMask=0;maxCount=-1;classStats=null;
            if(!slotOptions.Enabled(Options.Maxed)) return;
            if(limits==null) {
                TextAsset source=Resources.Load<TextAsset>("PortableWorld");
                if(source==null) return;
                limits=WorldPack.Classes(source.bytes);
                Resources.UnloadAsset(source);
            }
            if(limits.TryGetValue(player.Type,out classStats)) maxCount=classStats.CountMaxed(player.Stat,out maxMask);
        }
        // Indices follow WorldPack.Stats, beginning with the two resource bars.
        internal static int HoverStat(float x,float y,bool legacy) {
            if(x<12||x>=188) return -1;
            int hp=legacy?251:256,mp=legacy?268:280,h=legacy?13:16;
            if(!legacy||x>=14&&x<181) {
                if(y>=hp&&y<hp+h) return 0;
                if(y>=mp&&y<mp+h) return 1;
            }
            float row=(y-(legacy?292:306))/(legacy?13:15);
            if(row<0||row>=3) return -1;
            return 2+2*(int)row+(x>=100?1:0);
        }
        static readonly string[] statNames={"Hit Points","Magic Points","Attack","Defense","Speed","Dexterity","Vitality","Wisdom"};
        static readonly string[] statHelp={
            "Your health. If it reaches zero,\nyour character dies.",
            "Using your class ability costs\nmagic points.",
            "This stat increases the amount\nof damage done.",
            "This stat decreases the amount\nof damage taken.",
            "This stat increases the speed at\nwhich the character moves.",
            "This stat increases the speed at\nwhich the character attacks.",
            "This stat increases the speed at\nwhich hit points are recovered.",
            "This stat increases the speed at\nwhich magic points are recovered."
        };
        static readonly string[][] statLines=System.Array.ConvertAll(statHelp,delegate(string s){return s.Split('\n');});
        void StatTooltip(float py,int i) {
            if(i<0) return;
            int bonus=player.Stat[WorldPack.Boosts[i]];
            int h=84+(classStats==null?0:bonus==0?54:74),y=(int)py-h/2;
            const int x=-216;
            c.PanelShadow(x,y,212,h);
            c.Bevel(x,y,212,h,0x9b9b9b,4);
            c.Bevel(x+1,y+1,210,h-2,Dark,4);
            bool legacy=c.Legacy;
            c.Legacy=false;
            c.Label(statNames[i],x+10,y+9,18,0xffffff,true,false,192);
            for(int j=0;j<2;j++) c.Label(statLines[i][j],x+10,y+43+17*j,14,Gray,false,false,193);
            if(classStats!=null) {
                int value=WorldPack.BaseStat(player.Stat,i),cap=classStats.Limit[i];
                c.RectAt(x+10,y+83,192,2,0x191919);
                c.Label("Base "+statLabels[i],x+10,y+90,14,Gray,false,false,105);
                c.Label(value+"/"+cap,-57,y+89,16,value>=cap?MaxGold:0xffffff,true,true,90);
                if(bonus!=0) {
                    c.Label("Equipment",x+10,y+110,14,Gray,false,false,105);
                    c.Label((bonus>0?"+":"")+bonus,-57,y+110,14,bonus>0?0x81dc52:0xff7777,true,true,62);
                    y+=20;
                }
                c.Label(i==0?"Life pots to max":i==1?"Mana pots to max":"Potions to max",x+10,y+110,14,Gray,false,false,132);
                c.Label(classStats.PotionsToMax(player.Stat,i).ToString(),-57,y+110,14,0xffffff,true,true,44);
            }
            c.Legacy=legacy;
        }
        // Keep the divider and count aligned across both columns, even in the bitmap font.
        void Remaining(int i,int divider,int y) {
            string count=classStats.PotionsToMax(player.Stat,i).ToString();
            c.RectAt(divider,y+1,1,11,statFocus==i?0xffffff:0xafafaf);
            c.Label(count,divider+5,y,12,statFocus==i?0xffffff:0xdedede,true,false,i<2?25:18);
        }
        void ProgressStats() {
            for(int i=2;i<8;i++) {
                int x=(i&1)==0?12:100,y=(c.Legacy?292:306)+(i/2-1)*(c.Legacy?13:15);
                bool selected=statFocus==i;
                if(selected) {
                    c.RectAt(x,y,88,c.Legacy?13:15,0x565656);
                    c.RectAt(x,y,2,c.Legacy?13:15,0xffffff);
                }
                int stat=WorldPack.Stats[i],n=player.Stat[WorldPack.Boosts[i]];
                string number=player.Stat[stat].ToString();
                int top=y+(c.Legacy?0:1);
                c.Label(statLabels[i],x+4,top,12,selected||c.Legacy?0xffffff:Gray,selected||c.Legacy,false,24,!c.Legacy);
                c.Label(number,x+34,top,12,StatInk(stat,c.Legacy||n==0?0xffffff:n>0?0x81dc52:0xff7777),true,false,27,!c.Legacy);
                Remaining(i,x+64,top);
            }
        }
        void ProgressBar(int i,int y,int value,int maximum) {
            int h=c.Legacy?13:16;
            if(statFocus==i) {
                c.RectAt(12,y,176,h,0xffffff,44);
                c.RectAt(12,y,2,h,0xffffff);
                c.RectAt(186,y,2,h,0xffffff);
            }
            int top=y+(c.Legacy?0:1);
            c.Label(value+" / "+maximum,c.Legacy?103:94,top,c.Legacy?12:14,StatInk(WorldPack.Stats[i],0xffffff),true,true,c.Legacy?85:102);
            Remaining(i,151,top);
        }
        int StatInk(int id,int normal) { return (maxMask&(1<<id))==0?normal:MaxGold; }
        void Bar(int y,int color,string text,int value,int max,bool hover) {
            c.RectAt(12,y,176,16,0x545454);
            c.RectAt(12,y,176*Mathf.Clamp01((float)value/Mathf.Max(1,max)),16,color);
            int ink=y==256?StatInk(0,0xffffff):y==280?StatInk(3,0xffffff):0xffffff;
            c.Label(text,14,y+1,14,ink);
            if(statFocus>=0&&y!=232) ProgressBar(y==256?0:1,y,value,max);
            else if(hover) c.Label(value+" / "+max,113,y+1,14,ink,true,true,120);
        }
        public static int PointSlot(Vector2 p,bool wide,bool legacy=false) {
            float x=(p.x-(wide?520:440))/.6f-14,y=p.y/.6f-(legacy?343:364);
            int pitch=legacy?48:44;
            if(x<0||x>=172||x%44>=40||y<0||y>=pitch*2+40||y%pitch>=40) return -1;
            return (int)(y/pitch)*4+(int)(x/44);
        }
        Options slotOptions;
        // Indexed by the class SlotTypes list, so a robe slot cannot show plate.
        static readonly int[] silhouettes={0,0xa00,0xa14,0xa1a,0xa31,0xa08,0xa78,0xa7b,0xa04,0xa24,
            0,0xa2e,0xa52,0xa56,0xa5c,0xa61,0xa66,0xa97,0xaa3,0xaaa,0xab1,0xae4,0xae3,0xae5};
        public void Slot(int x,int y,int index,int item,bool selected,bool held=false,int height=40) {
            Kind kind=item>=0?types.Get(item):null;
            bool blocked=false;
            if(kind!=null&&!kind.InventoryUse&&kind.Slot>0&&player!=null&&player.Kind.Slots!=null)
                blocked=System.Array.IndexOf(player.Kind.Slots,(byte)kind.Slot)<0;
            int color=held?0xb68b43:blocked?(selected?0xa04545:0x762222):selected?0x777777:0x545454;
            if(selected||held) c.Bevel(x-1,y-1,42,height+2,GoldText,2);
            c.RectAt(x,y,40,height,color);
            if(c.Legacy) {
                c.RectAt(x+4,y+4,32,height-8,held?0x7c5c29:blocked?0x571515:selected?0x555555:0x333333);
                for(int k=0;k<4;k++) {
                    c.RectAt(x,y+height-4+k,4-k,1,0x222222);
                    c.RectAt(x+36+k,y,4-k,4,0x222222);
                }
            } else if(index==0||index==3||index==8||index==11) {
                for(int i=0;i<4;i++) c.RectAt(x+(index%4==0?0:36+i),y+(index<4?i:39-i),4-i,1,Dark);
            }
            if(item>=0) {
                int iconSize=height==40?32:28;
                c.Emblem(item,x+(40-iconSize)/2,y+(height-iconSize)/2,iconSize);
                if(slotOptions!=null&&slotOptions.Values[16]&&kind.Slot!=0&&!kind.InventoryUse) {
                    Definition def=c.Catalog.Find(item);
                    if(def!=null) {
                        string tier=def.Tier<0?"UT":"T"+def.Tier;
                        float tx=x+39-c.Measure(tier,14,true)*.5f;
                        for(int k=0;k<4;k++)
                            c.Label(tier,tx+(k==0?-1:k==1?1:0),y+height-15+(k==2?-1:k==3?1:0),14,0x17141e,true,true,25,false);
                        c.Label(tier,tx,y+height-15,14,def.Tier<0?0xe6a3ff:0xffffff,true,true,25,false);
                    }
                }
            } else if(index>=0&&index<4&&!c.Legacy&&player.Kind.Slots!=null) {
                int key=player.Kind.Slots[index];
                Definition icon=key<silhouettes.Length?c.Catalog.Find(silhouettes[key]):null;
                if(icon!=null&&icon.Tiles.Length>0) c.Draw(icon.Tiles[0],c.Origin+(x+6)*.6f,(y+6)*.6f,16.8f,16.8f,0,false,0x000000,99);
            }
            else if(index>=4&&index<12) c.Label((index-3).ToString(),x+20,y+(c.Legacy?9:5),c.Legacy?18:24,c.Legacy?0x080808:0x363636,true,true,36,false);
        }
        void Stat(int x,int y,string label,int stat,int bonus) {
            int n=player.Stat[bonus];
            string value=player.Stat[stat]+(n!=0?" ("+(n>0?"+":"")+n+")":"");
            c.Label(label+" -",x-28,y,12,Gray,false,false,26);
            c.Label(value,x,y,12,StatInk(stat,n>0?0x66cc33:n<0?0xff6666:Gray),true,false,55);
        }
        void Closest(World w) {
            Session session=w as Session;
            for(int i=0;i<6;i++) neighbors[i]=null;
            foreach(Actor a in w.Actors.Values) {
                if(!a.Kind.Player||a==player||a.Name.Length==0) continue;
                bool locked=session!=null&&session.Locked(a);
                float dist=player.Distance2(a.X,a.Y);
                for(int i=0;i<6;i++) {
                    Actor other=neighbors[i];
                    if(other!=null) {
                        bool pinned=session!=null&&session.Locked(other);
                        if(locked!=pinned?pinned:other.Distance2(player.X,player.Y)<=dist) continue;
                    }
                    for(int j=5;j>i;j--) neighbors[j]=neighbors[j-1];
                    neighbors[i]=a; break;
                }
            }
            for(int i=0;i<6;i++) {
                Actor a=neighbors[i]; if(a==null) break;
                int x=8+i%2*100,y=508+i/2*32;
                if(session!=null&&session.Locked(a)) c.Bevel(x-3,y-3,92,26,0,4,120);
                c.Portrait(a.Type,x,y,20,a.Stat[32],a.Stat[33]);
                c.Label(a.Name,x+26,y+3,14,NameColor(a),true,false,65);
            }
        }
        public Actor Neighbor(int i) { return i<0||i>=6?null:neighbors[i]; }
        // Keep the four columns aligned with the backpack. Only shorten rows
        // when the portal action also needs space in the bottom panel.
        const int SharedTop=530,SharedPitch=34,SharedHeight=32;
        public static bool PortalButton(float x,float y) {
            return x>=12&&x<188&&y>=504&&y<SharedTop-2;
        }
        public static int LootIndex(float x,float y,bool shared=false) {
            int pitch=shared?SharedPitch:44,height=shared?SharedHeight:40;
            x-=14;y-=shared?SharedTop:508;
            return x>=0&&x<172&&y>=0&&y<pitch+height&&x%44<40&&y%pitch<height?(int)(x/44)+4*(int)(y/pitch):-1;
        }
        void PortalAndLoot(Actor portal,Controls pad,float px,float py) {
            int width=pad.Pad?68:48;
            string title=portal.Name==""?c.Catalog.Label(portal.Type):portal.Name;
            bool hover=!pad.Pad&&PortalButton(px,py);
            c.Label(title,14,508,14,hover?GoldText:0xffffff,true,false,169-width);
            c.Bevel(186-width,504,width,24,hover?GoldText:0xffffff,3);
            c.Label(pad.Pad?"Enter ["+pad.Layout.Label(0)+"]":"Enter",186-width/2,508,14,0x292929,true,true,width-4,false);
        }
        // Lay out on item/slot changes only, even when the pointer is moving.
        readonly string[] tipText=new string[32];
        readonly int[] tipColor=new int[32];
        int tipCount,tipItem=-1,tipSlot,tipClass,tipKey;
        bool tipPad;
        void TipLine(string text,int tint=Gray) {
            if(tipCount>=tipText.Length) return;
            if(text==null) { tipText[tipCount++]=null;return; }
            float width;
            int lines=WrapText(text,tint==VaultWarning,out width,226);
            for(int i=0;i<lines&&tipCount<tipText.Length;i++) {
                tipText[tipCount]=parts[i];tipColor[tipCount++]=tint;
            }
        }
        const int EffectYellow=0xffff8f,VaultWarning=0xfc8642;
        void TipEffect(string line) {
            if(line.StartsWith("Heal: ")) line="+"+line.Substring(6);
            if(line.StartsWith("Magic: ")) line="+"+line.Substring(7);
            TipLine(line,EffectYellow);
        }
        // The shop panel and the tooltip both reserve a fixed header beside the icon.
        // Balance long names across two lines before reducing the font uniformly.
        void ItemTitle(string title,float x,float y,int size,int color,float width) {
            float full=c.Measure(title,size);
            if(full<=width) {
                c.Label(title,x,y,size,color);
                return;
            }
            float used=0,widest=full;
            int split=-1;
            for(int i=0;i<title.Length;i++) {
                float advance=c.Advance(title[i],size,true);
                if(title[i]==' '&&i>0&&i+1<title.Length) {
                    float line=Mathf.Max(used,full-used-advance);
                    if(line<widest) { widest=line;split=i; }
                }
                used+=advance;
            }
            float scale=Mathf.Min(1,width/widest);
            float height=size*scale;
            float top=y+(size-height)*.5f;
            if(split<0) {
                c.Label(title,x,top,size,color,true,false,width,true,scale);
                return;
            }
            float halfLine=(height+2)*.5f;
            c.Label(title.Substring(0,split),x,top-halfLine,size,color,true,false,width,true,scale);
            c.Label(title.Substring(split+1),x,top+halfLine,size,color,true,false,width,true,scale);
        }
        Actor pointedMerchant;
        bool inspectMerchants;
        Vector2 merchantPointer;
        const int ShopPreview=-2;
        void ItemTooltip(World w,Controls pad,int item,int hover,float preferredY,Actor offer=null) {
            Definition d=c.Catalog.Find(item);
            Kind k=types.Get(item);
            int gear=w.EquipmentSlot(k);
            bool unusable=!k.InventoryUse&&k.Slot!=0&&gear<0;
            bool equipped=hover>=0&&hover<4;
            if(item!=tipItem||hover!=tipSlot||player.Type!=tipClass||pad.Pad!=tipPad||tipKey!=(pad.Pad?pad.Layout.Physical(14):(int)pad.Keys[7])) {
                tipItem=item;tipSlot=hover;tipClass=player.Type;tipPad=pad.Pad;tipKey=(pad.Pad?pad.Layout.Physical(14):(int)pad.Keys[7]);
                tipCount=0;
                if(d!=null&&!string.IsNullOrEmpty(d.Description)) TipLine(d.Description);
                int desc=tipCount;
                Tide.Net.Motion m=types.Shot(item,0);
                if(m.High>0||d!=null&&(d.Cost>0||d.ItemEffects!=null)) {
                    if(desc>0) TipLine(null);
                    if(m.High>0) {
                        if(k.Shots>1) TipEffect("Shots: "+k.Shots);
                        TipEffect("Damage: "+(m.Low==m.High?m.High.ToString():m.Low+" - "+m.High));
                        if((m.Flags&32)!=0) TipLine("Ignores defense of target",0xffffff);
                        if((m.Flags&2)!=0) TipLine("Shots hit multiple targets",0xffffff);
                        if((m.Flags&1)!=0) TipLine("Shots pass through obstacles",0xffffff);
                        float range=Mathf.Floor(m.Speed*m.Life*((m.Flags&4)!=0?5:10)+.5001f)/10;
                        TipEffect("Range: "+range.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture));
                        if(k.Rate!=1) TipEffect("Rate of Fire: "+Mathf.RoundToInt(k.Rate*100)+"%");
                    }
                    if(d!=null&&d.Cost>0) TipEffect("MP Cost: "+d.Cost);
                    if(d!=null&&d.ItemEffects!=null) foreach(string effect in d.ItemEffects) TipEffect(effect);
                }
                int end=tipCount;
                if(end>0) TipLine(null);
                if(k.VaultItem&&hover>=0) TipLine("Store this item in your Vault to avoid losing it!",VaultWarning);
                if(d!=null&&d.Soulbound) TipLine("Soulbound");
                if(unusable) TipLine("Not usable by "+c.Catalog.Label(player.Type),0xfcdf42);
                if(!k.InventoryUse&&k.Slot>0&&!equipped) {
                    TipLine("Must be equipped to use");
                    if(!unusable&&gear>=0&&hover>=4) TipLine(pad.Pad?"Press X to equip":"Double-Click to equip");
                }
                if(!k.InventoryUse&&k.Slot!=0&&k.Slot!=9) {
                    string list="";
                    foreach(int id in Harbour.classes) {
                        byte[] slots=types.Get(id).Slots;
                        if(slots!=null&&System.Array.IndexOf(slots,(byte)k.Slot)>=0)
                            list+=(list==""?"":", ")+c.Catalog.Label(id);
                    }
                    if(list!="") TipLine("Usable by: "+list);
                }
                if(k.InventoryUse) {
                    TipLine(k.Consumable?"Consumed with use":"Can be used multiple times");
                    if(offer==null) TipLine(pad.Pad?(hover<0?"Press X to take":"Press X to use"):
                        hover>=0?"Double-Click or Shift-Click on item to use":
                        k.PetType!=0?"Double-Click to take":"Double-Click to take & Shift-Click to use",0xffffff);
                } else if(offer==null&&hover<0) TipLine(pad.Pad?"Press X to take":"Double-Click to take",0xffffff);
                else if(hover==1) TipLine("Press ["+(pad.Pad?pad.Layout.Label(14):Harbour.KeyName(pad.Keys[7]))+"] in world to use",0xffffff);
                if(tipCount==end+1&&tipText[end]==null) tipCount=end;
            }
            float h=62;
            for(int i=0;i<tipCount;i++) h+=tipText[i]==null?20:17;
            if(offer!=null) h+=21+(offer.Stat[45]>0?17:0);
            float y=Mathf.Clamp(preferredY,5,Mathf.Max(5,595-h));
            float x=-254;
            if(offer!=null&&pad.Pointer.x<right) {
                float cursor=(pad.Pointer.x-right)/.6f;
                x=cursor+270<=-4?cursor+20:cursor-270;
            }
            c.PanelShadow(x,y,250,h);
            c.Bevel(x,y,250,h,unusable?0xa75045:0x9b9b9b,5);
            c.Bevel(x+1,y+1,248,h-2,unusable?0x442222:Dark,4);
            c.Emblem(item,x+13,y+12,28);
            bool tier=d!=null&&!k.InventoryUse&&k.Slot!=0;
            ItemTitle(c.Catalog.Label(item),x+54,y+18,16,unusable?0xfcdf42:0xffffff,tier?150:187);
            if(tier) c.Label(d.Tier<0?"UT":"T"+d.Tier,x+224,y+18,16,d.Tier<0?0x8a2be2:0xffffff,false,true,32);
            y+=52;
            for(int i=0;i<tipCount;i++) {
                if(tipText[i]==null) {
                    c.RectAt(x+12,y+8,226,2,0);
                    for(int j=-4;j<=4;j++) {
                        int cap=4-Mathf.Abs(j);
                        c.RectAt(x+12-cap,y+9+j,cap*2+1,1,0);
                        c.RectAt(x+238-cap,y+9+j,cap*2+1,1,0);
                    }
                    y+=20;
                } else {
                    string line=tipText[i];
                    int split=tipColor[i]==EffectYellow?line.IndexOf(": "):-1;
                    if(split>=0) {
                        string key=line.Substring(0,split+2);
                        float used=c.Measure(key,14,false);
                        c.Label(key,x+10,y,14,Gray,false,false,230,false);
                        c.Label(line.Substring(split+2),x+10+used,y,14,EffectYellow,false,false,230-used,false);
                    } else c.Label(line,x+10,y,14,tipColor[i],tipColor[i]==VaultWarning,false,230,false);
                    y+=17;
                }
            }
            if(offer!=null) {
                int cost=offer.Stat[36],rank=offer.Stat[45];
                string price=offer.Stat[42]<=0?"Sold out":cost<=0?"Unavailable":
                    cost+(offer.Stat[40]==0?" Gold":" Fame");
                c.Label(price,x+10,y+4,14,EffectYellow,true,false,230);
                if(rank>0) c.Label("Rank Required: "+rank,x+10,y+21,14,player.Stat[30]<rank?0xff7979:Gray,true,false,230);
            }
        }
        void VintageBar(int y,int color,string label,int value,int maximum,bool hover) {
            int ink=StatInk(y==253?0:3,0xffffff);
            c.Label(label,54-c.Measure(label,12),y-2,12,ink,true,false,48,false);
            c.RectAt(60,y,120,9,0x202020);
            c.RectAt(60,y,120*Mathf.Clamp01((float)value/Mathf.Max(1,maximum)),9,color);
            if(statFocus>=0) ProgressBar(y==253?0:1,y-2,value,maximum);
            else if(hover) c.Label(value+" / "+maximum,120,y-2,12,ink,true,true,112);
        }
        void VintageStat(int x,int y,string name,int stat) {
            c.Label(name+": "+player.Stat[stat],x,y,12,StatInk(stat,0xffffff),true,false,82,false);
        }
        void VintagePanel(Controls pad,float px,float py) {
            c.RectAt(0,0,8,600,0x222222);
            c.RectAt(194,0,6,600,0x222222);
            c.RectAt(0,194,200,8,0x222222);
            c.RectAt(0,485,200,8,0x222222);
            c.RectAt(20,213,32,32,0xd6d6d6);
            Frame front=c.Catalog.VintageHero(player.Type,0,false,new Frame());
            if(front.W>0&&previewClothing==0&&previewTrim==0) {
                // Original portrait uses only the top-left 6x6 of the east-facing lofiChar tile.
                front.Y+=2;front.W=front.H=6;
                c.RectAt(24,217,24,24,0);
                c.Draw(front,c.Origin+24*.6f,217*.6f,24*.6f,24*.6f);
            }
            else c.Portrait(player.Type,24,217,24,previewClothing,previewTrim);
            int end=TouchDeck.Mobile?160:184;
            c.Label(player.Name==""?c.Catalog.Label(player.Type):player.Name,60,212,18,0xffffff,true,false,end-60-(maxCount>=0?35:0),false);
            if(maxCount>=0) c.Label(maxCount+"/8",end-16,214,14,maxCount==8?MaxGold:0xffffff,true,true,33,false);
            if(TouchDeck.Mobile) c.Label("...",178,208,18,Gray,true,true);
            bool hover=slotOptions.Enabled(Options.Numbers)||!pad.Pad&&px>56&&px<184&&py>=232&&py<282;
            bool fame=player.Stat[7]>=20;
            c.Label("LV."+player.Stat[7],60,234,11,0xffffff,true,false,38,false);
            int current=player.Stat[57],goal=player.Stat[58];
            if(goal==0) goal=Account.NextFameGoal(current);
            c.RectAt(100,235,80,8,0x202020);
            c.RectAt(100,235,80*Mathf.Clamp01((float)(fame?current:player.Stat[6])/Mathf.Max(1,fame?goal:player.Stat[5])),8,0x79ba00);
            if(hover) c.Label(current+"/"+(goal<0?"MAX":goal.ToString()),140,233,11,0xffffff,true,true,78);
            VintageBar(253,0xcd101a,"HP:",player.Life,player.Stat[0],hover);
            VintageBar(270,0x3931fc,"MP:",player.Mana,player.Stat[3],hover);
            if(statFocus>=0) { ProgressStats();return; }
            VintageStat(17,293,"ATT",20);VintageStat(103,293,"DEF",21);
            VintageStat(17,306,"SPD",22);VintageStat(103,306,"DEX",28);
            VintageStat(17,319,"VIT",26);VintageStat(103,319,"WIS",27);
        }
        internal static int InvitePanel(Session s,Options opt) {
            if(s==null) return 0;
            if(opt.Enabled(Options.Trades)&&s.Invitation!=""&&s.Clock<s.Expires) return 1;
            return opt.Enabled(Options.Guilds)&&s.Invited?2:0;
        }
        void Sidebar(World w,Controls pad) {
            c.Origin=right;
            c.RectAt(0,0,200,600,c.Legacy?0x333333:Dark);
            c.RectAt(0,0,2,600,0x1d1d1d);
            float px=(pad.Pointer.x-right)/.6f,py=pad.Pointer.y/.6f;
            MapBox(w,pad);
            UpdateCaps();
            int hoveredStat=MapHover&&!pad.Pad&&InventoryIndex<0&&HeldIndex<0?HoverStat(px,py,c.Legacy):-1;
            statFocus=classStats==null?-1:hoveredStat;
            if(c.Legacy) VintagePanel(pad,px,py);
            else {
                c.Portrait(player.Type,10,204,20,previewClothing,previewTrim);
                c.Label(player.Name==""?c.Catalog.Label(player.Type):player.Name,38,205,20,Gray,true,false,maxCount>=0?92:129);
                if(maxCount>=0) c.Label(maxCount+"/8",149,208,16,maxCount==8?MaxGold:0xffffff,true,true,34);
                bool safe=w.Map=="Nexus"||w.Map=="Vault"||w is Island&&((Island)w).Survival;
                Frame wrench=c.Catalog.Interface(safe?5:6);
                if(wrench.W>0) c.Outline(wrench,right+103,122,11,11);
                else c.Label(safe?"*":"R",174,204,18);
                bool hoverBar=slotOptions.Enabled(Options.Numbers)||!pad.Pad&&px>12&&px<188&&py>=232&&py<=296;
                if(player.Stat[7]>=20) Bar(232,0xe25f00,"Fame",player.Stat[57],player.Stat[58],hoverBar);
                else Bar(232,0x5a8025,"Lvl "+player.Stat[7],player.Stat[6],player.Stat[5],hoverBar);
                Bar(256,0xe03434,"HP",player.Life,player.Stat[0],hoverBar);
                Bar(280,0x6084e0,"MP",player.Mana,player.Stat[3],hoverBar);
                if(statFocus>=0) ProgressStats();
                else {
                    Stat(58,307,"ATT",20,48); Stat(144,307,"DEF",21,49);
                    Stat(58,322,"SPD",22,50); Stat(144,322,"DEX",28,53);
                    Stat(58,337,"VIT",26,51); Stat(144,337,"WIS",27,52);
                }
            }
            if(statFocus<0&&slotOptions.Values[21]) for(int i=0;i<2;i++) {
                int amount=types.Potions(player,i==1).Doses;
                c.Label(amount.ToString(),179,c.Legacy?251+i*17:257+i*24,12,0xffffff,true,true,16);
            }
            int hover=InventoryIndex>=0?(InventoryIndex<12?InventoryIndex:-1):pad.Pad?-1:PointSlot(pad.Pointer,left==0,c.Legacy);
            for(int i=0;i<12;i++) Slot(14+i%4*44,c.Legacy?343+i/4*48:364+i/4*44,i,player.Stat[8+i],i==hover,i==HeldIndex);
            if(!c.Legacy) {
                c.RectAt(8,498,184,4,0x202020);
                for(int i=-4;i<=4;i++) {
                    int k=4-Mathf.Abs(i);
                    c.RectAt(8-k,500+i,k*2+1,1,0x202020); c.RectAt(192-k,500+i,k*2+1,1,0x202020);
                }
            }
            Actor portal=w.Near(true),bag=w.Near(false);
            bool shared=bag!=null&&portal!=null&&InventoryIndex<0;
            int loot=InventoryIndex>=0?InventoryIndex-12:pad.Pad?-1:LootIndex(px,py,shared);
            Actor shop=pointedMerchant;
            Actor service=bag==null&&portal==null&&w is Session?w.Service():null;
            if(bag!=null) {
                if(shared) PortalAndLoot(portal,pad,px,py);
                for(int i=0;i<8;i++) {
                    int y=shared?SharedTop+i/4*SharedPitch:508+i/4*44;
                    Slot(14+i%4*44,y,-1,bag.Stat[8+i],i==loot,i+12==HeldIndex,shared?SharedHeight:40);
                }
            } else if(portal!=null) {
                c.Label(portal.Name==""?c.Catalog.Label(portal.Type):portal.Name,100,521,18,0xffffff,true,true,178);
                int width=pad.Pad?92:56;
                c.Bevel(100-width/2,561,width,28,0xffffff,4);
                c.Label(pad.Pad?"Enter ["+pad.Layout.Label(0)+"]":"Enter",100,566,16,0x292929,true,true,width-5,false);
            } else if(service!=null) {
                ServicePanel(service,pad);
                if(MapHover&&!pad.Pad&&!pad.TouchAim&&InventoryIndex<0&&HeldIndex<0&&
                    service.Type==0x1ca&&service.Stat[34]>0&&px>=8&&px<194&&py>=505&&py<595)
                    shop=service;
            }
            else if(InvitePanel(w as Session,slotOptions)!=0) {
                Session s=(Session)w;
                bool trade=InvitePanel(s,slotOptions)==1;
                c.Label(trade?"Trade with "+s.Invitation:"Join "+s.InvitedGuild+"?",100,512,16,0xffffff,true,true,182);
                c.Bevel(10,550,86,36,0xffffff);c.Bevel(104,550,86,36,0x555555);
                c.Label(trade?"Accept":"Review",53,558,16,Dark,true,true);
                c.Label("Decline",147,558,16,0xffffff,true,true);
            }
            else Closest(w);
            int item=hover>=0?player.Stat[8+hover]:loot>=0&&bag!=null?bag.Stat[8+loot]:-1;
            if(item>=0) ItemTooltip(w,pad,item,hover,InventoryIndex>=0?322+44*(InventoryIndex/4):py-50);
            else if(shop!=null) ItemTooltip(w,pad,shop.Stat[34],ShopPreview,py-50,shop);
            else StatTooltip(py,hoveredStat);
            c.Origin=80;
        }
    }
}
