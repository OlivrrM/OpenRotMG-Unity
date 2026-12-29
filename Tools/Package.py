"""Make verified release archives. Keep supplied art, user state and SDK files out of the source archive."""
import argparse
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
from hashlib import sha256
from struct import unpack_from
from os import replace
from shutil import copyfile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--include-web', action='store_true', help='Include the optional WebGL launcher archive')
args = parser.parse_args()

root = Path(__file__).resolve().parents[1]
project = root / 'OpenRotMG-Unity-Client'
packages = root / 'Packages'
packages.mkdir(exist_ok=True)
apk=root/'Builds/Android/OpenRotMG-Unity.apk'
if not apk.is_file(): raise ValueError('Missing Android APK')
common = [root / 'README.md',root / 'GUIDE.md',root / 'Notices/OpenRotMG-Server-LICENSE.txt']
common += [root/'Docs'/(shot+'.png') for shot in ('BotRanks','Teleport','Portrait','TouchTargets','LocalNexus','Shots','Compact','Loot','Quality','Legacy','TrainingSign','Maxed','MaxedLegacy','LegacyClasses','Carousel')]
common += [root/'Docs'/(shot+'.png') for shot in ('Online','Browser','Confused','EarlyDeath','EarlyRoster','EarlyRogue','LegacyTitle','LegacySettings','LegacyOptions','Unranked','LocalBattle','RosterAttack')]
common += [root/'Docs'/(shot+'.gif') for shot in ('Spellfire','Legacy','Loot','Carousel','Workshop','ExaltClasses','Xbox360')]
common.append(root/'Notices/BearSSL-LICENSE.txt')
digests = []

def package(label, pairs):
    out = packages / ('OpenRotMG-Unity-' + label + '.zip')
    temp = out.with_suffix('.zip.partial')
    with ZipFile(temp, 'w', ZIP_DEFLATED, compresslevel=6) as z:
        for path, entry in sorted(pairs):
            if path.suffix.lower()=='.localkey' or not path.is_file() or path.is_symlink():
                raise ValueError(path)
            path.resolve().relative_to(root)
            z.write(path, entry.as_posix())
    with ZipFile(temp) as z:
        if z.testzip() is not None or len(set(z.namelist())) != len(pairs):
            raise ValueError('Archive is inconsistent')
        for path, name in pairs:
            if sha256(z.read(name.as_posix())).digest()!=sha256(path.read_bytes()).digest():
                raise ValueError(str(name))
    replace(temp,out)
    digests.append(sha256(out.read_bytes()).hexdigest()+'  '+out.name)
    print(out.name,len(pairs),'files verified',out.stat().st_size,'bytes')

def entries(paths):
    return [(p,p.relative_to(root)) for p in paths]

sources = common + [root / n for n in ['Web/index.html','Tools/XboxBridge.py','Tools/SaveImages.py','Tools/SaveImages.cmd','Tests/Utilities.py','Tests/SoloManager.py','Tools/Previews.js','Tools/Carousel.js','Tools/ClassicData.py','Tools/ClassicFont.java',
    'Tools/PortableWorld.py','Tools/LegacyData.py','Tools/BuildConsoleTls.py','Tools/ConsoleTls.c','Tools/ConsoleRoots.h',
    'Tools/ProtocolData.py','Tools/ImportArt.cs','Tools/ExaltArt.cs','Tools/ExaltPoses.cs','Tools/ImportArt.ps1','Tools/Package.py','Tools/BuildSolo.py','Tools/SoloManager.cs','Tools/WorldLink.cs','Tools/BuildManager.ps1','Tools/ImportSfx.ps1',
    'Tools/PrepareLogin.ps1','Tools/SignAndroid.ps1','Tools/Test.ps1','Tools/Review.ps1','Tools/Build.ps1','Tests/Checks.cs','Tests/PortableChecks.cs','Tests/packets.txt',
    'Play.cmd','.gitignore','.gitattributes']]
web_files=['index.html','online.js','jsencrypt.min.js','jsencrypt.LICENSE.txt']
sources += [root/'Web'/f for f in web_files[1:]]
sources += [root/'Tools/BuildWebLauncher.ps1',root/'Tests/WebTransport.js']
sources += [root/'Tools/BuildAndroidLogin.ps1',root/'Tools/Android/LoginKeys.java']
sources += [root/'Tools/WebBridge'/f for f in ('Cargo.toml','Cargo.lock','src/main.rs')]
sources += [project/'Assets'/p for p in ('Plugins/WebGL.meta','Plugins/WebGL/OpenRealm.jslib','Plugins/WebGL/OpenRealm.jslib.meta')]
sources += [project/'Assets'/p for p in ('Plugins.meta','Plugins/Android.meta',
    'Plugins/Android/AndroidManifest.xml','Plugins/Android/AndroidManifest.xml.meta')]
sources += [project/'Assets/Tide/Editor/WindowsIcon.png',project/'Assets/Tide.meta',project/'ProjectSettings/ProjectVersion.txt']
sources += [p for p in (project/'Assets/Tide').rglob('*') if p.is_file() and
            p.suffix in {'.cs','.shader','.meta','.unity','.bytes'} and not any(x.startswith('Supplied') for x in p.parts)]
server=root/'ServerSource'
if not server.exists(): server=root/'Supplied/Open-RotMG-Server-main'
server_files=[server/name for name in ('Cargo.toml','Cargo.lock','LICENSE','rust-toolchain.toml')]
server_files += [p for p in (server/'src').rglob('*') if p.is_file()]
game_data=[p for p in (server/'data').rglob('*') if p.is_file() and
           p.relative_to(server/'data').parts[0] not in ('sfx','reference')]
server_source=[(p,Path('ServerSource')/p.relative_to(server)) for p in server_files+game_data]
# Keep the upstream checkout intact. Its web launcher is absent from this distribution.
server_guide=root/'Notices/ServerSource.md' if server.parent.name=='Supplied' else server/'README.md'
server_source.append((server_guide,Path('ServerSource/README.md')))
package('Source', entries(sources)+server_source)
for target, executable in [('Xbox360','default.xex'),('Windows','OpenRotMG-Unity.exe'),('Windows64','OpenRotMG-Unity.exe')]:
    base=root/'Builds'/target
    media=base/('Media' if target=='Xbox360' else 'OpenRotMG-Unity_Data')
    # Unity on Xbox loads the .def exports at runtime alongside each .mono and .xex.
    excluded={'.pdb','.mdb','.xdb','.log','.tmp','.localkey','.db','.sav','.guest','.dpapi','.jks','.key','.keystore','.p12'}
    binaries=[base/executable]+[p for p in media.rglob('*') if p.is_file() and p.suffix.lower() not in excluded
        and p.name.lower() not in ('output_log.txt','player.log','player-prev.log')]
    if len(binaries)<5 or not (media/'resources.assets').is_file():
        raise ValueError('Build incomplete: '+target)
    if target=='Xbox360':
        for ext in ('.xex','.def'):
            plugin=media/'Plugins'/('TideTls'+ext)
            if plugin not in binaries or plugin.read_bytes()!=(project/'Assets/Plugins'/plugin.name).read_bytes():
                raise ValueError('Missing or stale Xbox HTTPS plugin')
        modules=list((media/'Managed').glob('*.dll.mono'))
        if not modules or not (media/'Managed/Assembly-CSharp.dll.mono').is_file():
            raise ValueError('Xbox player has no managed game code')
        for module in modules:
            exports=module.with_suffix('.def')
            if module.with_suffix('.xex') not in binaries or exports not in binaries or not exports.read_bytes().startswith(b'EXPORTS'):
                raise ValueError('Missing Xbox runtime files for '+module.name)
        if binaries[0].read_bytes()[:4]!=b'XEX2':
            raise ValueError('Invalid XEX')
        package(target,entries(common)+[(root/'Tools'/f,Path(f)) for f in ('PrepareLogin.ps1','XboxBridge.py')]+[(p,p.relative_to(base)) for p in binaries])
    else:
        # Both archive variants use the same launcher layout and separate local server.
        player=(base/executable).read_bytes()
        pe=unpack_from('<I',player,60)[0]
        if player[pe:pe+4]!=b'PE\0\0' or unpack_from('<H',player,pe+4)[0]!=(0x8664 if target=='Windows64' else 0x14c):
            raise ValueError('Wrong Windows architecture for '+target)
        solo=root/'Builds/Windows/Singleplayer'
        shared=[solo/'OpenRotMG-Manager.exe',solo/'OpenRotMG-Local.exe',solo/'LICENSE']
        for p in game_data:
            runtime=solo/p.relative_to(server)
            if runtime.read_bytes()!=p.read_bytes(): raise ValueError('Stale data '+str(runtime))
            shared.append(runtime)
        package(target,entries(common+[root/'Play.cmd']+shared)+
                [(p,Path('Builds/Windows')/p.relative_to(base)) for p in binaries])
if args.include_web:
    web=root/'Builds/Web'
    for name in web_files:
        if (web/name).read_bytes()!=(root/'Web'/name).read_bytes():
            raise ValueError('Web build is stale: '+name)
    runtime=web_files+['icon.png','Release/UnityLoader.js','Release/Web.datagz','Release/Web.jsgz','Release/Web.memgz']
    package('WebGL-Windows64',[(root/'Builds/OpenRotMG-Web.exe',Path('OpenRotMG-Web.exe'))]+
            [(web/name,Path('Web')/name) for name in runtime])
with ZipFile(apk) as z:
    if z.testzip() is not None or not {'AndroidManifest.xml','lib/armeabi-v7a/libunity.so','classes.dex'} <= set(z.namelist()):
        raise ValueError('Incomplete Android package')
deploy=packages/apk.name
copyfile(apk,deploy)
if deploy.read_bytes()!=apk.read_bytes(): raise ValueError('APK copy failed')
digests.append(sha256(deploy.read_bytes()).hexdigest()+'  '+deploy.name)
print(deploy.name,deploy.stat().st_size,'bytes')
(packages/'SHA256SUMS.txt').write_text('\n'.join(digests)+'\n',encoding='ascii')
