"""Windows integration checks. All saves and loopback invitations are disposable."""
from pathlib import Path
import base64, contextlib, hashlib, http.client, json, os, socket, subprocess, tempfile, uuid, urllib.parse
root=Path(__file__).resolve().parents[1]
binpath=root/'Builds/Windows64/Singleplayer'
server=binpath/'OpenRotMG-Local.exe'
runner=binpath/'OpenRotMG-Manager.exe'
data=binpath/'data'

def save(op,*args,secret='',fails=False):
    p=subprocess.run([server,'--local-save',op,*map(str,args)],input=secret.encode(),capture_output=True,timeout=60)
    answer=json.loads(p.stdout)
    assert (p.returncode!=0)==fails, (op,answer.get("error"))
    return answer

def seal(path,content):
    # Test fixtures only. Use the same current-user scope as the manager.
    script='''Add-Type -AssemblyName System.Security
    $b=[Text.Encoding]::UTF8.GetBytes([Console]::In.ReadToEnd())
    [IO.File]::WriteAllBytes($env:TEST_DEST,[Security.Cryptography.ProtectedData]::Protect($b,$null,[Security.Cryptography.DataProtectionScope]::CurrentUser))'''
    subprocess.run(['powershell.exe','-NoProfile','-NonInteractive','-Command',script],input=content.encode(),check=True,env=dict(os.environ,TEST_DEST=str(path)))
    assert content.encode() not in path.read_bytes()

@contextlib.contextmanager
def session(state,invitation=None):
    args=[runner,'--run',state,'2']
    if invitation:
        seal(state/'session-77',invitation)
        args.append('77')
    child=subprocess.Popen(args,stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=subprocess.PIPE)
    try:
        line=child.stdout.readline().decode().strip()
        assert line.startswith('UNITY_SOLO '),line[:65]
        parts=line.split()
        assert len(parts)==6 and len(parts[3])==392
        yield parts
    finally:
        child.stdin.close()
        assert child.wait(20)==0
        child.stdout.close();child.stderr.close()

def roster(parts):
    _,port,_,_,user,password=parts
    form=urllib.parse.urlencode(dict(guid=base64.b64decode(user),password=b'' if password=='-' else base64.b64decode(password)))
    c=http.client.HTTPConnection('127.0.0.1',int(port),timeout=15)
    try:
        c.request('POST','/legacy-api/native-char/list',form,{'Content-Type':'application/x-www-form-urlencoded'})
        data=c.getresponse().read()
        assert b'<Chars' in data and b'<DNS>127.0.0.1</DNS>' in data
    finally:c.close()
    with socket.create_connection(('127.0.0.1',int(parts[2])),timeout=4):pass

def account_grid(state,rows,active=0):
    # Use Windows PowerShell for the same .NET Framework serializer and ListView as the app.
    script=r"""
    $ErrorActionPreference='Stop'
    Add-Type -AssemblyName System.Windows.Forms
    [Windows.Forms.Application]::EnableVisualStyles()
    $manager=[Reflection.Assembly]::LoadFrom($env:TEST_MANAGER).GetType('Manager')
    $dir=$env:TEST_STATE
    $values=@{
        root=[IO.Path]::GetDirectoryName($env:TEST_MANAGER)
        dir=$dir
        db=Join-Path $dir 'game.db'
        loginFile=Join-Path $dir 'local-login.bin'
        logPath=Join-Path $dir 'singleplayer.log'
        rules=[Activator]::CreateInstance($manager.GetNestedType('Rules'))
    }
    foreach($key in $values.Keys) {
        $manager.GetField($key,'Static,NonPublic').SetValue($null,$values[$key])
    }
    $form=[Activator]::CreateInstance($manager,$true)
    try {
        $grid=$manager.GetField('accounts','Instance,NonPublic').GetValue($form)
        foreach($pass in 1,2) {
            $manager.GetMethod('RefreshAccounts',[Reflection.BindingFlags]'Instance,NonPublic').Invoke($form,$null)
            if ($grid.Items.Count -ne [int]$env:TEST_ROWS) {throw 'Incorrect row count'}
            $active=@($grid.Items | Where-Object {$_.SubItems[3].Text -eq 'Active'})
            if ($active.Count -ne [int]$env:TEST_ACTIVE) {throw 'Incorrect active account'}
        }
    } finally {$form.Dispose()}
    """
    subprocess.run(['powershell.exe','-NoProfile','-NonInteractive','-STA','-Command',script],check=True,timeout=30,
                   env=dict(os.environ,TEST_MANAGER=str(runner),TEST_STATE=str(state),TEST_ROWS=str(rows),TEST_ACTIVE=str(active)))
    print('Windows Accounts tab loaded and refreshed',rows,'row(s)',flush=True)

def run(folder):
    host=folder/'host';guest=folder/'guest';copy=folder/'copy'
    for path in (host,guest,copy):path.mkdir()
    (host/'world.json').write_text(json.dumps(dict(Players=8,Realms=1,Seed='557',Veterans=1,Min=90,Max=220)))
    with socket.socket() as port:
        port.bind(('127.0.0.1',0))
        n=port.getsockname()[1]
    invite='127.0.0.1:%s/%s'%(n,uuid.uuid4().hex)
    with session(host,'Host '+invite) as world:
        roster(world)
        with socket.create_connection(('127.0.0.1',n),timeout=4) as bad:
            bad.sendall(b'0'*32+b'?')
            assert bad.recv(424)==b''
        with session(guest,'Join '+invite) as friend:
            assert friend[3]==world[3] and friend[4]!=world[4] and friend[5]=='-'
            roster(friend)
        with session(guest,'Join '+invite) as again: assert again[4]==friend[4]
    assert not (guest/'game.db').exists()
    print('Host, join, invitation rejection, guest isolation and reconnect OK',flush=True)
    people=save('accounts',host)['accounts']
    assert len(people)==2
    account_grid(host,2)
    account_grid(copy,0)
    export=folder/'test.json'
    save('export',host,data,people[0]['id'],export)
    preview=save('preview',copy,data,export)
    assert not preview['replaced']
    password=uuid.uuid4().hex
    save('import',copy,data,export,copy/'before.sqlite','0'*64,secret=password,fails=True)
    save('import',copy,data,export,copy/'before.sqlite',preview['expected'],secret=password)
    user=save('accounts',copy)['accounts'][0]
    snapshot=folder/'manual.sqlite'
    save('snapshot',copy,data,snapshot)
    assert save('verify-snapshot',snapshot,data)['verified']
    login='test@offline.invalid'
    save('account-edit',copy,data,user['id'],folder/'edit.sqlite',secret=json.dumps([user['login'],login,password]))
    seal(copy/'local-login.bin',login+'\n'+password)
    account_grid(copy,1,1)
    with session(copy) as registered:
        assert base64.b64decode(registered[4]).decode()==login
        roster(registered)
    assert list((copy/'Backups').glob('*Before starting.sqlite'))
    assert password not in (copy/'singleplayer.log').read_text() and login not in (copy/'singleplayer.log').read_text()
    save('restore',copy,data,snapshot,folder/'restore.sqlite')
    assert save('accounts',copy)['accounts']==[user]
    preview=save('preview',copy,data,export)
    assert preview['replaced']
    save('replace',copy,data,export,folder/'replace.sqlite',preview['expected'],secret=password)
    print('Local export, validated import, edited login, backups, restore and replacement OK')
if __name__=='__main__':
    with tempfile.TemporaryDirectory(prefix='openrotmg-') as folder:run(Path(folder))
