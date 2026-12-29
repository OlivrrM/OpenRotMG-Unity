using UnityEngine;
using System.Collections.Generic;

namespace Tide {
    public sealed class Sounds {
        public const int Focus=-1,Select=6;
        static readonly string[] events={"","death_screen","enter_realm","level_up","loot_appears","no_mana","button_click","inventory_move_item","use_potion","error"};
        readonly RealmArt art;
        readonly Net.Types types;
        readonly HashSet<int> oldActors=new HashSet<int>();
        readonly Dictionary<int,int> oldWeapons=new Dictionary<int,int>();
        // Indices correspond to the supplied movie's loadEmbeds sound events.
        static readonly string[] original={"","death","enterWorld","levelUp","lootAppeared","spellFail","","inventory","potion","error","nextChar",
            "enemyHurt","enemyDeath","playerHurt","playerDeath","magicShoot","arrowShoot","bladeSwing","daggerSwing"};
        bool vintage;
        readonly AudioSource effects,weapons,music;
        readonly Dictionary<string,AudioClip> library=new Dictionary<string,AudioClip>();
        bool quiet=true,weaponQuiet,playing;
        int musicLevel=-1,effectsLevel=-1,weaponLevel=-1;
        public Sounds(GameObject root,RealmArt catalog,Net.Types data) {
            art=catalog;types=data;
            var mappings=Resources.Load<TextAsset>("SuppliedLegacySound");
            if(mappings!=null) {
                using(var r=new System.IO.BinaryReader(new System.IO.MemoryStream(mappings.bytes))) {
                    for(int n=r.ReadInt32();n>0;n--) oldActors.Add(r.ReadInt32());
                    for(int n=r.ReadInt32();n>0;n--) oldWeapons.Add(r.ReadInt32(),r.ReadInt32());
                }
                Resources.UnloadAsset(mappings);
            }
            effects=root.AddComponent<AudioSource>();
            weapons=root.AddComponent<AudioSource>();
            music=root.AddComponent<AudioSource>();
            effects.playOnAwake=weapons.playOnAwake=music.playOnAwake=false;
            music.clip=Resources.Load<AudioClip>("SuppliedTheme");
            music.loop=true;
            music.volume=0;
            if(music.clip!=null) Debug.Log("TIDE theme loaded, seconds "+music.clip.length);
        }
        static void ApplyLevel(AudioSource source,int level,ref int applied) {
            if(applied==level) return;
            source.volume=level*.01f;
            applied=level;
        }
        public void Settings(Options opt,bool review) {
            ApplyLevel(music,review?0:opt.Volume(0),ref musicLevel);
            ApplyLevel(effects,review?0:opt.Volume(1),ref effectsLevel);
            ApplyLevel(weapons,review?0:opt.Volume(2),ref weaponLevel);
            quiet=effectsLevel==0;weaponQuiet=weaponLevel==0;
            vintage=opt.Enabled(Options.LegacySounds);
            bool enabled=musicLevel>0&&music.clip!=null;
            if(enabled==playing) return;
            if(enabled) music.Play(); else music.Stop();
            playing=enabled;
        }
        public void Play(int id) { if(id>=0) Cue(-1,id); }
        int OriginalEvent(int source,int kind) {
            if(source<0) return kind>0&&kind<events.Length&&kind!=Select?kind:0;
            int id;
            if(kind==10) return oldWeapons.TryGetValue(source,out id)?id:0;
            if(kind==11) return 4;
            if(kind==0&&Key(source,kind)=="use_potion") return 8;
            if((kind==1||kind==2)&&oldActors.Contains(source))
                return (types.Get(source).Player?12:10)+kind;
            return 0;
        }
        AudioClip Lookup(string key) {
            if(string.IsNullOrEmpty(key)||key.Contains("..")) return null;
            AudioClip clip;
            if(!library.TryGetValue(key,out clip)) {
                clip=Resources.Load<AudioClip>("SuppliedSfx/"+key);
                library.Add(key,clip);
            }
            return clip;
        }
        public void Carousel(int id) {
            if(quiet) return;
            var clip=Lookup("legacy/"+original[id]);
            if(clip!=null) effects.PlayOneShot(clip);
            else Play(id==10?Select:id);
        }
        public string Key(int source,int kind) {
            string key="";
            if(source>=0) {
                Definition d=art.Find(source);
                if(d==null) return "";
                if(kind>=256) key=System.Math.Max(0,d.SoundIndex)==kind-256?d.Sound:"";
                else if(kind==10) key=d.WeaponSound;
                else if(kind==11) key=d.Loot?"loot_appears":"";
                else key=kind==1?d.HitSound:kind==2?d.DeathSound:d.SoundIndex<0?d.Sound:"";
            } else if(kind>=0&&kind<events.Length) key=events[kind];
            return key=="monster/tress_death"?"monster/trees_death":key;
        }
        public void Cue(int source,int kind) {
            if(kind==10?weaponQuiet:quiet) return;
            string key=Key(source,kind);
            if(kind==11&&string.IsNullOrEmpty(key)) return;
            int id=vintage?OriginalEvent(source,kind):0;
            AudioClip clip=id==0?null:Lookup("legacy/"+original[id]);
            if(clip==null) clip=Lookup(key);
            if(clip!=null) (kind==10?weapons:effects).PlayOneShot(clip);
        }
#if UNITY_STANDALONE_WIN
        public void VerifyEffects() {
            if(oldWeapons.Count!=0) {
                if(OriginalEvent(0xa97,10)!=15||OriginalEvent(0xa00,10)!=17||OriginalEvent(0x30e,1)!=13||
                    OriginalEvent(0x30e,2)!=14||OriginalEvent(0x325,1)!=0||OriginalEvent(-1,6)!=0)
                    throw new System.InvalidOperationException("Legacy sound binding");
                foreach(string key in original) if(key!="") {
                    AudioClip sound=Lookup("legacy/"+key);
                    if(sound==null||sound.length<=0) throw new System.InvalidOperationException("Missing legacy effect "+key);
                }
                Debug.Log("TIDE verified legacy event clips, "+oldWeapons.Count+" weapons and "+oldActors.Count+" actors");
            }
            var keys=new HashSet<string>();
            foreach(Definition d in art.Definitions) {
                keys.Add(d.Sound); keys.Add(d.WeaponSound); keys.Add(d.HitSound); keys.Add(d.DeathSound);
            }
            foreach(string key in events) keys.Add(key);
            keys.Remove(""); keys.Remove(null);
            if(keys.Remove("monster/tress_death")) keys.Add("monster/trees_death");
            int found=0;
            foreach(string key in keys) {
                AudioClip clip=Resources.Load<AudioClip>("SuppliedSfx/"+key);
                if(clip!=null&&clip.length>0) found++;
                else Debug.LogWarning("TIDE missing effect "+key);
            }
            if(found>0&&Resources.Load<AudioClip>("SuppliedSfx/magicShoot")==null)
                throw new System.InvalidOperationException("Energy Staff effect missing");
            Debug.Log("TIDE verified effects "+found+" of "+keys.Count);
        }
#endif
        public void Dispose() { music.Stop();effects.Stop();weapons.Stop();library.Clear(); }
    }
}
