"""Extract only the selector assets, mapped game effects and class IDs from the supplied movies."""
from pathlib import Path
import sys, re, zlib, struct
from xml.etree import ElementTree as XML

root=Path(__file__).resolve().parents[1]
resources=root/'OpenRotMG-Unity-Client/Assets/Tide/Resources'
source=Path(sys.argv[1]) if len(sys.argv)>1 else root/'Supplied/original-client.swf'
current=Path(sys.argv[2]) if len(sys.argv)>2 else root/'Supplied/openrotmg.swf'

def movie(path):
    data=path.read_bytes()
    if data[:3] not in (b'FWS',b'CWS'): raise ValueError('Unsupported movie')
    block=zlib.decompress(data[8:]) if data[0]==67 else data[8:]
    offset=4+((block[0]>>3)*4+12)//8
    images,sounds={},{}
    while offset+2<=len(block):
        tag,=struct.unpack_from('<H',block,offset)
        code,n=divmod(tag,64)
        offset+=2
        if not code:break
        if n==63:
            n,=struct.unpack_from('<I',block,offset)
            offset+=4
        if offset+n>len(block):raise ValueError('Truncated SWF')
        p=block[offset:offset+n];offset+=n
        if code==36 and p[2]==5:
            key,_,w,h=struct.unpack_from('<HBHH',p)
            images[key]=(w,h,p[7:])
        if code==14 and p[2]>>4==2:
            sounds[int.from_bytes(p[:2],'little')]=p[9:]
    return block,images,sounds

data,old,clips=movie(source)
_,new,_=movie(current)
objects={}
for xml in re.findall(rb'<Object [^>]*>.*?</Object>',data,re.S):
    try: obj=XML.fromstring(xml)
    except XML.ParseError:continue
    if obj.get('type'):objects[int(obj.get('type'),0)]=obj
heroes=[0x300,0x307,0x30e,0x310,0x31d,0x31e,0x31f]
def rgba(sheet):
    w,h,p=sheet
    raw=zlib.decompress(p)
    if len(raw)!=w*h*4: raise ValueError('Bad image')
    # SWF DefineBitsLossless2 uses premultiplied ARGB, Unity uses straight RGBA.
    out=bytearray(len(raw))
    for j in range(0,len(raw),4):
        a=raw[j]
        if a==255: out[j:j+3]=raw[j+1:j+4]
        elif a:
            for k in range(3):out[j+k]=min(255,(raw[j+1+k]*255+a//2)//a)
        out[j+3]=a
    return out

pack=bytearray(b'L101')
for key,w,h in [(40,800,600),(55,255,85),(46,48,54),(52,202,76),(38,195,68),
                (36,547,300),(42,263,115),(35,245,95)]:
    if old[key][:2]!=(w,h): raise ValueError('Expected the supplied Build 100 selector')
    pack+=struct.pack('<ii',w,h)+rgba(old[key])
for sheet,count in [(old[41],7),(new[165],6)]:
    w,h,_=sheet
    pixels=rgba(sheet)
    for i in range(count):
        if count==7:
            obj=objects[heroes[i]]
            # Use just the class description following the mirror's separator.
            desc=obj.findtext('Description').split('||')[-1].strip().encode('utf8')
            pack+=struct.pack('<i',len(desc))+desc
            y=40*int(obj.findtext('AnimatedChar'))+8
        else:
            y=24*(7+i)+8
        for row in range(y,y+8):pack+=pixels[row*w*4:row*w*4+32]
(resources/'SuppliedLegacy.bytes').write_bytes(pack)
# Build 100 composes the death illustration from four separate 8x8 tiles.
grave=bytearray()
for key,index in [(48,19),(43,243),(43,244),(48,17)]:
    w=old[key][0]
    pixels=rgba(old[key])
    for row in range(8):
        start=((index//16*8+row)*w+index%16*8)*4
        grave+=pixels[start:start+32]
(resources/'SuppliedLegacyGrave.bytes').write_bytes(grave)
pack=bytearray()
keys={key for key,obj in objects.items() if obj.findtext('Class') in ('Character','Player','Enemy') or obj.findtext('HitSound') or obj.findtext('DeathSound')}
weapons={key:obj.findtext('OldSound') for key,obj in objects.items() if obj.findtext('OldSound')}
if len(weapons)!=61:raise ValueError('Unexpected weapon catalog')
pack+=struct.pack('<i',len(keys))
for key in sorted(keys):pack+=struct.pack('<i',key)
pack+=struct.pack('<i',len(weapons))
effects=['','death','enterWorld','levelUp','lootAppeared','spellFail','','inventory','potion','error','nextChar',
         'enemyHurt','enemyDeath','playerHurt','playerDeath','magicShoot','arrowShoot','bladeSwing','daggerSwing']
for key,name in sorted(weapons.items()):pack+=struct.pack('<ii',key,effects.index(name))
# The movie has unreferenced sounds too. Copy only the effects registered by loadEmbeds.
ids=[0,1,18,11,5,7,0,15,13,7,23,21,9,20,20,3,2,19,19]
dest=resources/'SuppliedSfx/legacy'
dest.mkdir(parents=True,exist_ok=True)
for i,sound in enumerate(ids):
    if sound:
        audio=clips[sound]
        if audio[:1]!=b'\xff':raise ValueError('Expected MP3 effect')
        (dest/(effects[i]+'.mp3')).write_bytes(audio)
(resources/'SuppliedLegacySound.bytes').write_bytes(pack)
print('Imported selector,',len(weapons),'weapon bindings,',len(keys),'actors and',len(set(ids))-1,'distinct effects')
