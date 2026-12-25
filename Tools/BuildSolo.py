"""Build the bundled, loopback-only native desktop variant of OpenRotMG Server."""
from pathlib import Path
import os, shutil, subprocess, sys
root=Path(__file__).resolve().parents[1]
source=root/'ServerSource'
if not source.exists(): source=root/'Supplied/Open-RotMG-Server-main'
work=root/'Logs/SoloServer'
dest=root/'Builds/Windows/Singleplayer'
work.mkdir(parents=True,exist_ok=True)
for name in ('Cargo.toml','Cargo.lock','LICENSE'):
    shutil.copy2(source/name,work/name)
shutil.copytree(source/'src',work/'src',dirs_exist_ok=True)
excluded=shutil.ignore_patterns('sfx','reference')
shutil.copytree(source/'data',work/'data',dirs_exist_ok=True,ignore=excluded)

def patch(filename,old,new):
    path=work/'src'/filename
    s=path.read_text('utf-8')
    if s.count(old)!=1: raise ValueError(f'Unexpected upstream source {filename}: {old[:36]}')
    path.write_text(s.replace(old,new),encoding='utf-8',newline='\n')

# Use the supplied desktop lifecycle (state lock, parent pipe and graceful save).
# Unity provides the entire client. Publish no browser assets or network-facing sockets.
patch('config.rs','impl Config {','''impl Config {
    pub fn unity(args: &[String]) -> Result<Self> {
        ensure!(matches!(args.len(),2|3) && args[0]=="--unity-solo", "expected --unity-solo STATE [BOTS]");
        let bots=args.get(2).map(|v| v.parse::<usize>()).transpose()?.unwrap_or(0);
        ensure!(bots<=20,"choose between 0 and 20 bots");
        let dir=std::env::current_exe()?.parent().context("missing server directory")?.to_owned();
        let mut c:Config=serde_json::from_value(serde_json::json!({
            "bind":"127.0.0.1:0","origin":"http://127.0.0.1:0",
            "native":{"bind":"127.0.0.1:0","host":"127.0.0.1"},
            "data":dir.join("data"),"client":dir,"state":args[1],
            "max_players":85,"behind_proxy":false,"shore_bots":bots>0,"bot_population":bots,"bot_llm":false
        }))?;
        c.desktop=true;
        c.validate(false)?;
        Ok(c)
    }''')
patch('config.rs','!self.desktop,\n                "offline desktop servers forbid public native sockets"',
      'native.bind.ip().is_loopback() && native.host=="127.0.0.1",\n                "only local native sockets are allowed"')
# Permit the included local adventurers only. Keep network-backed dialogue disabled.
patch('config.rs','!self.shore_bots && !self.bot_llm,','!self.bot_llm && (!self.shore_bots || (1..=20).contains(&self.bot_population)),')
patch('config.rs','--desktop requires shore_bots:false and bot_llm:false','--desktop requires local bots only, maximum 20')
patch('config.rs','native.bind.port() == 2050,','native.bind.port() == 0,')
patch('main.rs','let (config, dev_control) = config::Config::load(&args)?;',
      'let (config, dev_control) = (config::Config::unity(&args)?, false);')
main=(work/'src/main.rs').read_text('utf-8')
patch('main.rs',main[main.index('    validate_client_assets(&client)?;'):main.index('    let mut content = content::Content')],'')
patch('main.rs','let swf = Arc::new(keys.client(&client.join("client.swf"))?);','let swf = Arc::new(Vec::new());')
patch('crypto.rs','    pub fn client(&self, path: &Path)', '''    pub fn desktop_public_key(&self) -> Result<String> {
        Ok(STANDARD.encode(self.private.to_public_key().to_public_key_der()?.as_bytes()))
    }
    pub fn client(&self, path: &Path)''')
patch('server.rs','    let app = routes(&a, client);','''    let _ = client;
    let app = Router::new()
        .route("/legacy-api/native-char/list", post(native_chars))
        .route("/legacy-api/native-char/delete", post(delete_character))
        .route("/legacy-api/native-char/fame", post(fame))
        .with_state(a.clone());
    let port=native.as_ref().context("missing native listener")?.local_addr()?.port();
    println!("UNITY_SOLO {} {} {}",listener.local_addr()?.port(),port,a.keys.desktop_public_key()?);
    std::io::Write::flush(&mut std::io::stdout())?;''')
if '--prepare' in sys.argv: sys.exit(0)
env=dict(os.environ,CARGO_PROFILE_RELEASE_LTO='false',CARGO_PROFILE_RELEASE_CODEGEN_UNITS='16',
         CARGO_PROFILE_RELEASE_OPT_LEVEL='2',CARGO_BUILD_JOBS='4')
# Cargo embeds absolute source paths in panic messages. Keep home folders out of releases.
import shlex
flags=env.get('CARGO_ENCODED_RUSTFLAGS')
flags=flags.split(chr(31)) if flags else shlex.split(env.get('RUSTFLAGS',''),posix=False)
flags += ['--remap-path-prefix='+str(work.resolve())+'=server',
          '--remap-path-prefix='+str(Path.home())+'=home']
env['CARGO_ENCODED_RUSTFLAGS']=chr(31).join(flags)
with (root/'Logs/SoloCompile.log').open('w') as log:
    subprocess.run(['cargo','+stable','build','--locked','--release']+(['--offline'] if '--offline' in sys.argv else []),
                   cwd=work,env=env,stdout=log,stderr=subprocess.STDOUT,check=True)
dest.mkdir(parents=True,exist_ok=True)
shutil.copy2(work/'target/release/openrotmg.exe',dest/'OpenRotMG-Local.exe')
shutil.copytree(work/'data',dest/'data',dirs_exist_ok=True,ignore=excluded)
shutil.copy2(work/'LICENSE',dest/'LICENSE')
other=root/'Builds/Windows64/Singleplayer'
other.mkdir(parents=True,exist_ok=True)
shutil.copy2(dest/'OpenRotMG-Local.exe',other/'OpenRotMG-Local.exe')
shutil.copytree(work/'data',other/'data',dirs_exist_ok=True,ignore=excluded)
shutil.copy2(work/'LICENSE',other/'LICENSE')
print('Built native offline server',dest)
