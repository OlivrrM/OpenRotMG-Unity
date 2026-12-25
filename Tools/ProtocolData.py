"""Emit numeric network type lookup tables. No graphics, maps, text or server behavior."""
from pathlib import Path
import xml.etree.ElementTree as ET
import struct
import sys

root = Path(__file__).resolve().parents[1]
data = Path(sys.argv[1]) if len(sys.argv)>1 else root / "ServerSource/data"
if len(sys.argv)==1 and not data.exists(): data=root/"Supplied/Open-RotMG-Server-main/data"
out = root / "OpenRotMG-Unity-Client/Assets/Tide/Resources/Types.bytes"

def flags(e, tags):
    return sum(1 << i for i, tag in enumerate(tags.split()) if e.find(tag) is not None)

def val(e,key,default=1):
    return float(e.findtext(key, str(default)))

def potion(e, by_name):
    # Only a single resource restore qualifies. The Potion tag alone also
    # includes mixed drinks, buffs and cleanses.
    actions = e.findall('Activate')
    if e.find('Consumable') is None or len(actions) != 1:
        return None
    action = actions[0]
    if action.text not in ('Heal', 'Magic', 'HealNova', 'MagicNova'):
        return None
    amount = int(action.get('amount', '0'))
    if amount <= 0:
        return None
    mana = action.text.startswith('Magic')
    shared = action.text.endswith('Nova')
    doses = int(e.findtext('Doses', '1'))
    successor = e.findtext('SuccessorId')
    next_id = int(by_name[successor].get('type'), 0) if successor else -1
    return mana, shared, amount, doses, next_id

with out.open('wb') as f:
    def row(fmt,*values):
        f.write(struct.pack('<'+fmt,*values))

    grounds=ET.parse(data/'grounds.xml').getroot()
    row('H',len(grounds))
    for g in grounds:
        code = int(g.get('type'),0)
        bits = flags(g,'NoWalk Sink MinDamage MaxDamage')
        if g.findtext('Animate')=='Wave': bits |= 2
        anim=g.find('Animate') if g.find('Push') is not None else None
        row('BBfff', code,bits,val(g,'Speed'), *[-float(anim.get(a,0)) if anim is not None else 0 for a in ('dx','dy')])
    objects=ET.parse(data/'objects.xml').getroot()
    # Player.getTexture samples this same group once per Hexed transformation.
    hexable = [int(e.get('type'), 0) for e in objects if e.findtext('Group') == 'Hexable']
    row('H', len(hexable))
    for code in hexable:
        row('H', code)
    by_name={e.get('id'):e for e in objects}
    for e in objects:
        if not e.get('type'): continue
        code = int(e.get('type'),0)
        role = e.findtext('Class')
        bits = flags(e,'Enemy OccupySquare FullOccupy BlocksSight Consumable')
        if role=='Player': bits |= 32
        if role in ('Portal','GuildHallPortal'): bits |= 64
        if role=='Container': bits |= 128
        shots=e.findall('Projectile')
        traits = int(e.findtext('Activate')=='Shoot') | (flags(e,'ProtectFromSink ProtectFromGroundDamage InvUse VaultItem') << 1)
        pet=e.find('Activate') if e.findtext('Activate')=='PermaPet' else None
        if pet is not None: traits |= 32
        restore = potion(e, by_name)
        if restore is not None: traits |= 64
        # Easy's Thirsty guard checks the XML tag, including mixed and stat potions.
        if e.find('Potion') is not None: traits |= 128
        if not bits and not traits and not shots and role!='Equipment': continue
        row('HBBBffBB',code,bits,int(val(e,'SlotType',0)),int(val(e,'NumProjectiles')),
            val(e,'RateOfFire'),val(e,'ArcGap',11.25),traits,len(shots))
        slots=[int(s.strip()) for s in e.findtext('SlotTypes','0,0,0,0').split(',')][:4] if role=='Player' else [0]*4
        row('iiif4B',int(val(e,'MaxHitPoints',0)),int(val(e,'Defense',0)),int(val(e,'MpCost',0)),
            val(e,'Cooldown',.5),*slots)
        if pet is not None:
            target=by_name[pet.attrib['objectId']]
            row('HBB',int(target.attrib['type'],0),int(val(target,'Size',100)),int(pet.get('cooldown','0')))
        if restore is not None:
            row('??HBi', *restore)
        for p in shots:
            row('BBfffff',int(p.get('id','0')),flags(p,'PassesCover MultiHit Boomerang Wavy Parametric ArmorPiercing'),
                val(p,'Speed')/10,val(p,'LifetimeMS')/1000,val(p,'Amplitude',0),val(p,'Frequency'),val(p,'Magnitude',3))
            row('ii',int(val(p,'MinDamage',val(p,'Damage'))),int(val(p,'MaxDamage',val(p,'Damage'))))
print(out, out.stat().st_size)
