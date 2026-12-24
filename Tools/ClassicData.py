"""Convert the supplied title map and OBJ model data to a local-only resource."""
from pathlib import Path
import base64, json, struct, sys, zlib
import xml.etree.ElementTree as ET
data=Path(sys.argv[1]).read_bytes()
s=zlib.decompress(data[8:]) if data[:3]==b'CWS' else data[8:]
p=4+((s[0]>>3)*4+12)//8
ids,models,parts={},{},{}
while p<len(s):
    t=int.from_bytes(s[p:p+2],"little"); p+=2; n=t&63
    if n==63: n=int.from_bytes(s[p:p+4],"little");p+=4
    if p+n>len(s): raise ValueError('Truncated movie')
    if t>>6==87:
        ident=int.from_bytes(s[p:p+2],"little")
        raw=s[p+6:p+n].strip()
        if raw.startswith((b'<GroundTypes',b'<Objects')):
            for e in ET.fromstring(raw):
                if e.tag not in ('Ground','Object'): continue
                code=int(e.get('type'),0)
                ids[e.get('id')]=code
                if e.findtext('Model'): models[code]=e.findtext('Model')
        else: parts[ident]=raw
    p+=n
mapping={'Tower':87,'Pillar':172,'Broken Pillar':151,'Sign':144,'Obelisk':145,
 'Cube':99,'Big Cube':94,'Ico':96,'Octa':64,'Pyramid':179,'Tetra':174,'Dodec':159,
 'Table':152,'Table Edge':166,'Web':98,'Crate':114,'GasEmitter':136,'CloningVat':101,
 'Lab Tank':115,'Tesla':111,'Monster Tank1':103,'Monster Tank2':120,'Monster Tank3':132,'Monster Tank4':170}
out=bytearray(Path(sys.argv[2]).read_bytes())
def write(fmt,*args): out.extend(struct.pack('<'+fmt,*args))
m=json.loads(parts[104])
tiles=zlib.decompress(base64.b64decode(m['data']))
assert m['width']==m['height']==128 and len(tiles)==32768
for (i,) in struct.iter_unpack('>H',tiles):
    entry=m['dict'][i]; o=entry.get('objs',[{}])[0].get('id')
    write('ii',ids.get(entry['ground'],72),ids.get(o,-1))
write('i',len(mapping))
for kind,tag in mapping.items():
    vertex=[];uv=[];faces=[]
    for line in parts[tag].decode('ascii').splitlines():
        cols=line.split()
        if not cols: continue
        if cols[0]=='v': vertex.append(tuple(map(float,cols[1:4])))
        elif cols[0]=='vt': uv.append(tuple(map(float,cols[1:3])))
        elif cols[0]=='f':
            f=[]
            for j,item in enumerate(cols[1:]):
                pair=item.split('/')
                xyz=vertex[int(pair[0])-1]
                u,v=uv[int(pair[1])-1] if len(pair)>1 and pair[1] else ((0,0),(1,0),(1,1),(0,1))[j%4]
                f.append(xyz+(u,v))
            for j in range(2,len(f)):
                tri=(f[0],f[j-1],f[j])
                du=min(x[3] for x in tri)//1;dv=min(x[4] for x in tri)//1
                faces.append([v[:3]+(v[3]-du,v[4]-dv) for v in tri])
    types=[t for t in models if models[t]==kind]
    write('i',len(types))
    for t in types: write('i',t)
    write('i',len(faces))
    for f in faces:
        for v in f: write('5f',*v)
Path(sys.argv[3]).write_bytes(out)
print('Title map and',len(mapping),'models for',len(models),'objects packed.')
