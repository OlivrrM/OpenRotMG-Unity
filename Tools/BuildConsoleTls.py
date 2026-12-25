"""Build the Unity Xbox native TLS plugin from an authenticated BearSSL 0.6 source archive.
Place bearssl-0.6.tar.gz from https://www.bearssl.org/ in Logs first.
Run with --desktop in a Visual Studio x86 prompt for the Windows integration test.
"""
import hashlib, os, sys, subprocess, tarfile, shutil
from pathlib import Path
root=Path(__file__).resolve().parents[1]
desktop='--desktop' in sys.argv
temp=root/'Logs'/('TlsTest' if desktop else 'TlsBuild')
temp.mkdir(parents=True,exist_ok=True)
os.chdir(temp)
archive=root/'Logs/bearssl-0.6.tar.gz'
if hashlib.sha256(archive.read_bytes()).hexdigest()!='6705bba1714961b41a728dfc5debbe348d2966c117649392f8c8139efc83ff14':
    raise RuntimeError("Unexpected BearSSL source")
with tarfile.open(archive) as t:
    for entry in t:
        if entry.isfile() and entry.name.startswith(('bearssl-0.6/src/','bearssl-0.6/inc/')):
            t.extract(entry)
src=Path("bearssl-0.6")
sdk=Path(os.environ.get('XEDK',''))
bin=sdk/'bin/win32'
def run(cmd,params):
    with open('args.rsp','w') as f:
        for p in params: print('"'+str(p)+'"',file=f)
    subprocess.run([cmd,'@args.rsp'],check=True)
flags=['/nologo','/MT','/O2','/c','/TC','/w','/Ibearssl-0.6/inc','/Ibearssl-0.6/src',
       '/DBR_USE_WIN32_RAND=0','/DBR_USE_WIN32_TIME=0','/DBR_USE_URANDOM=0','/DBR_USE_UNIX_TIME=0',
       '/DBR_AES_X86NI=0','/DBR_SSE2=0','/DBR_RDRAND=0','/DBR_64=0']
if not desktop: flags+=['/Dinline=__inline','/D_XBOX','/D_XBOX_VER=200','/I'+str(sdk/'include/xbox')]
files=sorted((src/'src').rglob('*.c'))+[root/'Tools/ConsoleTls.c']
run('cl.exe' if desktop else bin/'cl.exe',flags+files)
exports=['TlsOpen','TlsRead','TlsWrite','TlsState','TlsRelease']
Path('TideTls.def').write_text('EXPORTS\n'+''.join('    '+name+' @'+str(i+1)+'\n' for i,name in enumerate(exports)),encoding='ascii')
flags=['/DLL','/nologo','/out:TideTls.dll','/DEF:TideTls.def','/OPT:REF']
if not desktop: flags+=['/LIBPATH:'+str(sdk/'lib/xbox'),'/SUBSYSTEM:XBOX','/BASE:0x06000000','xapilib.lib','xboxkrnl.lib']
run('link.exe' if desktop else bin/'link.exe',flags+[p.stem+'.obj' for p in files])
if not desktop:
    subprocess.run([bin/'imagexex.exe','/nologo','/in:TideTls.dll','/out:TideTls.xex'],check=True)
    dest=root/'OpenRotMG-Unity-Client/Assets/Plugins'
    for name in ('TideTls.def','TideTls.xex'):shutil.copyfile(name,dest/name)
print("Built TideTls",temp)
