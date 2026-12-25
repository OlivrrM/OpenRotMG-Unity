"""Compile supplied server maps into independently readable 16x16 blocks for Unity 5."""
from pathlib import Path
from xml.etree import ElementTree as Xml
import zlib, io, struct, array, sys
root=Path(__file__).resolve().parents[1]
data=root/'ServerSource/data'
if not data.exists():data=root/'Supplied/Open-RotMG-Server-main/data'
objects={e.get('id'):e for e in Xml.parse(data/'objects.xml').iter('Object')}
def code(o):return int(o.get('type'),0)
out=io.BytesIO()
def put(fmt,*values):out.write(struct.pack('<'+fmt,*values))
def string(s):
    b=s.encode()
    put('H',len(b));out.write(b)
put('I',0x504f5231)
stats=['MaxHitPoints','MaxMagicPoints','Attack','Defense','Speed','Dexterity','HpRegen','MpRegen']
heroes=[o for o in objects.values() if o.findtext('Class')=='Player' and o.find('LevelIncrease') is not None]
put('H',len(heroes))
for o in heroes:
    put('Hhh',code(o),*[int(k.strip(),0) for k in o.findtext('Equipment').split(',')[:2]])
    for stat in stats:
        growth=next((g for g in o.findall('LevelIncrease') if g.text==stat),None)
        a,b=(int(growth.get(k)) for k in ('min','max')) if growth is not None else (0,0)
        put('HHB',int(o.findtext(stat,'0')),int(o.find(stat).get('max','999')),a+b)
gear=[o for o in objects.values() if o.findtext('SlotType') and o.find('Item') is not None]
put('H',len(gear))
for o in gear:
    bonuses=[(int(e.get('stat')),int(e.get('amount'))) for e in o.findall('ActivateOnEquip') if e.text=='IncrementStat']
    put('HhhB',code(o),int(o.findtext('SlotType')),int(o.findtext('Tier','-1')),len(bonuses))
    for s,n in bonuses:put('Bh',s,n)
maps=['nexus','realm-fsod-1','pirate-cave','undead-lair','vault','tutorial','kitchen','oryx-chamber']
put('B',len(maps))
for name in maps:
    raw=io.BytesIO(zlib.decompress((data/(name+'.wmap')).read_bytes()))
    def n(length=2):return int.from_bytes(raw.read(length),'little')
    def text():
        b=n(1)
        return raw.read(b if b<128 else (b&127)+128*n(1)).decode()
    table=[(n(),text(),text(),n(1),n(1)) for _ in range(n())]
    w,h=n(4),n(4)
    grid=array.array('H',raw.read())
    if sys.byteorder!='little':grid.byteswap()
    assert len(grid)==w*h and max(grid)<len(table)
    spawns=[(i%w,i//w) for i,c in enumerate(grid) if table[c][4]==1]
    put('HHH',w,h,len(spawns))
    for x,y in spawns:put('HH',x,y)
    put('H',len(table)+1)
    for tile,obj,conf,terrain,region in table+[(255,'','',0,0)]:
        args=dict(k.split(':',1) for k in conf.split(';') if ':' in k)
        if obj in ('Guild Hall Portal','Character Changer','Guild Register','Money Changer','Merchant','Name Changer'):obj=''
        put('BHBH',tile,code(objects[obj]) if obj else 0,terrain,int(args.get('size','100')))
        string(args.get('name',''))
    # Lossless palette RLE. The index keeps the other 4 million cells off the simulation heap.
    for cy in range(0,h,16):
        for cx in range(0,w,16):
            vals=[]
            for y in range(cy,cy+16):
                if y<h:vals.extend(grid[y*w+cx:y*w+min(cx+16,w)])
                vals.extend([len(table)]*(16 if y>=h else max(0,cx+16-w)))
            assert len(vals)==256
            runs=[];prev=-1
            for v in vals:
                if prev==v:runs[-1]+=1<<16
                else:runs.append(v);prev=v
            put('H',len(runs)*3)
            for run in runs:put('HB',run&65535,run>>16)
    print(name,w,h,len(spawns),out.tell())
# The portable runtime has no server to apply equipment tiers or hit conditions.
# Append only numeric fields used during simulation. The map index stays unchanged.
effects={"Quiet":2,"Weak":3,"Slowed":4,"Sick":5,"Dazed":6,"Stunned":7,"Blind":8,
         "Hallucinating":9,"Drunk":10,"Confused":11,"Paralyzed":14,"Bleeding":16,"Armor Broken":27}
payload=[]
for o in objects.values():
    for shot in o.findall("Projectile"):
        for effect in shot.findall("ConditionEffect"):
            if effect.text in effects:
                payload.append((code(o),int(shot.get("id",0)),effects[effect.text],float(effect.get("duration"))))
put("H",len(payload))
for record in payload:put("HBBf",*record)
powers=[]
for o in gear:
    if o.findtext("SlotType") not in ("4","12","13","16","18","19","20","21","22","23"):continue
    a=o.find("Activate")
    if a is None:continue
    powers.append((code(o),int(a.get("amount",a.get("totalDamage","0"))),float(a.get("radius","0")),
                   float(a.get("duration",a.get("condDuration","0"))),int(a.get("maxTargets","0"))))
put("H",len(powers))
for record in powers:put("HHffB",*record)
immune=[code(o) for o in objects.values() if o.find("StasisImmune") is not None]
put("H",len(immune))
for obj in immune:put("H",obj)
dest=root/'OpenRotMG-Unity-Client/Assets/Tide/Resources/PortableWorld.bytes'
dest.write_bytes(out.getvalue())
print('Classes',len(heroes),'gear',len(gear))
