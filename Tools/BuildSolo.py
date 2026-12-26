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
        if let Some(options)=std::env::var_os("UNITY_WORLD_RULES") {
            let v=options.to_str().context("invalid rules")?.split(',').map(str::parse::<u64>).collect::<Result<Vec<_>,_>>()?;
            ensure!(v.len()==6 && v[0]<=85 && v[1]<=8 && v[3]<=20,"invalid world rules");
            c.max_players=v[0] as usize;
            c.realm_count=v[1] as usize;
            c.realm_seed=v[2];
            c.bot_veterans=(v[3] as usize).min(bots);
            c.bot_session_seconds=[v[4],v[5]];
        }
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
# Use the upstream state lock and identity validation for local account management.
patch('store.rs','mod accounts;', 'pub(crate) mod accounts;')
patch('store/accounts.rs','pub(super) fn hash(', 'pub(crate) fn hash(')
patch('store/accounts.rs','pub(super) fn password(', 'pub(crate) fn password(')
patch('account_save.rs','        [_, "verify-account", file, data] => {',"""        [_, "accounts", state] => {
            phase.stage("Cannot read local accounts. Close the game first.");
            let state=Path::new(state);
            let _lock=StateLock::acquire(state)?;
            let db=readonly(&state.join("game.db"))?;
            let mut stmt=db.prepare("SELECT a.id,a.name,coalesce(c.email,''),(SELECT count(*) FROM characters x WHERE x.account=a.id)
                FROM accounts a LEFT JOIN credentials c ON c.account=a.id
                WHERE NOT EXISTS(SELECT 1 FROM shore_bots b WHERE b.account=a.id) ORDER BY a.id")?;
            let accounts=stmt.query_map([],|r| Ok(serde_json::json!({
                "id":r.get::<_,i32>(0)?,"name":r.get::<_,String>(1)?,"login":r.get::<_,String>(2)?,"heroes":r.get::<_,i32>(3)?
            })))?.collect::<rusqlite::Result<Vec<_>>>()?;
            phase.emit(&serde_json::json!({"accounts":accounts}))?;
        }
        [_, "account-edit", state, data, account, backup] => {
            phase.stage("Could not change local login. Check the email and password and close the game.");
            let state=Path::new(state);
            let _lock=StateLock::acquire(state)?;
            let (prior,email,password):(String,String,String)=serde_json::from_reader(std::io::stdin().take(4096))?;
            let login=crate::store::accounts::email(&email)?;
            crate::store::accounts::password(&password)?;
            let hash=crate::store::accounts::hash(&password)?;
            let content=Content::load(Path::new(data))?;
            snapshot(&state.join("game.db"), Path::new(backup), &content)?;
            let mut db=Connection::open(state.join("game.db"))?;
            let tx=db.transaction()?;
            ensure!(tx.execute("UPDATE credentials SET email=?1,password_hash=?2 WHERE account=?3 AND email=?4",
                rusqlite::params![login,hash,account.parse::<i32>()?,prior])?==1,"refresh accounts");
            phase.mutating("Check local accounts before retrying.");
            tx.commit()?;
            phase.emit(&serde_json::json!({"login":login}))?;
        }
        [_, "verify-account", file, data] => {""")
patch('account_save.rs','let save = crate::store::account_save::export(', 'let mut save = crate::store::account_save::export(')
patch('account_save.rs','            let mut file = private_create(Path::new(output))?;',"""            // Portable guests need a login on import. Never change the existing guest.
            if save.email.is_none() {
                save.email=Some(format!("player-{}@offline.invalid",account));
            }
            let mut file = private_create(Path::new(output))?;""")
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
