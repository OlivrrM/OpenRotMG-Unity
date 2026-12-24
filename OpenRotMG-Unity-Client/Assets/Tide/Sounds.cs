using UnityEngine;
using System.Collections.Generic;

namespace Tide {
    public sealed class Sounds {
        public const int Focus=-1,Select=6;
        static readonly string[] events={"","death_screen","enter_realm","level_up","loot_appears","no_mana","button_click","inventory_move_item","use_potion","error"};
        readonly RealmArt art;
        readonly AudioSource effects,music;
        readonly Dictionary<string,AudioClip> library=new Dictionary<string,AudioClip>();
        bool quiet=true,weaponQuiet,playing;
        public Sounds(GameObject root,RealmArt catalog) {
            art=catalog;
            effects=root.AddComponent<AudioSource>();
            music=root.AddComponent<AudioSource>();
            effects.playOnAwake=music.playOnAwake=false;
            music.clip=Resources.Load<AudioClip>("SuppliedTheme");
            music.loop=true;
            music.volume=.3f;
            if(music.clip!=null) Debug.Log("TIDE theme loaded, seconds "+music.clip.length);
        }
        public void Settings(Options opt,bool review) {
            quiet=review||opt.Values[7];weaponQuiet=opt.Values[10];
            bool enabled=!review&&!opt.Values[11]&&music.clip!=null;
            if(enabled==playing) return;
            if(enabled) music.Play(); else music.Stop();
            playing=enabled;
        }
        public void Play(int id) { if(id>=0) Cue(-1,id); }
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
            if(quiet||kind==10&&weaponQuiet) return;
            string key=Key(source,kind);
            if(string.IsNullOrEmpty(key)||key.Contains("..")) return;
            AudioClip clip;
            if(!library.TryGetValue(key,out clip)) {
                clip=Resources.Load<AudioClip>("SuppliedSfx/"+key);
                library.Add(key,clip);
            }
            if(clip!=null) effects.PlayOneShot(clip,kind==10?.75f:1f);
        }
#if UNITY_STANDALONE_WIN
        public void VerifyEffects() {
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
        public void Dispose() { music.Stop();effects.Stop();library.Clear(); }
    }
}
