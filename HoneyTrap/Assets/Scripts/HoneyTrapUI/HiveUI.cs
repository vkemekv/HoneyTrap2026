using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace HoneyTrap
{
    [DisallowMultipleComponent]
    public sealed partial class HiveUI : MonoBehaviour
    {
        public Font koreanFont;
        public Transform speedSource;
        [Min(0)] public float speedThreshold = 6, reach = 2.5f;
        HiveRules rules = new HiveRules();
        const int springSeconds = HiveRules.Duration, honeyPoints = HiveRules.Honey, jellyPoints = HiveRules.Jelly;
        float elapsed => (float)rules.Seconds;
        Vector3 previousPosition;
        Transform previousSource;
        public Camera playerCamera;
        public UnityEvent onRunStarted = new UnityEvent(), onEscaped = new UnityEvent(), onRunEnded = new UnityEvent();
        public enum Page { Title, Help, Intro, Play, Pause, Results, Ranking }
        public Page ScreenPage { get; private set; }
        bool pointerMode;
        AudioSource music, effects, endingSound;
        int normalSample;
        HiveAudioClips clips;
        public bool CanMove => !pointerMode && ScreenPage == Page.Play && !captured;
        public bool InSession => ScreenPage == Page.Play;
        public float Instinct => instinct;
        public float GuardProgress => (InSession || ScreenPage == Page.Pause)
            ? Mathf.Clamp01(elapsed / springSeconds) : 0f;
        bool chased, hidden, sprinting, won;
        float instinct, toastUntil;
        int honey, jelly;
        public int Coins => honey * honeyPoints + jelly * jellyPoints;
        BeeDuel duel;
        bool captured => duel && duel.Busy;
        string message, result;
        Page rankBack;
        float originalTime;
        bool originalVisible;
        CursorLockMode originalLock;
        HivePickup target;
        readonly List<HivePickup> taken = new List<HivePickup>();
        readonly HashSet<string> pickedIds = new HashSet<string>();
        [Serializable] class Record { public int score; public string ending; }
        [Serializable] class Records { public List<Record> rows = new List<Record>(); }
        Records records;
        const string RecordKey = "HoneyTrap.UI.Ranking.180s.v2";
        int Score => rules.Score(honey,jelly);
        void OnEnable()
        {
            originalTime = Time.timeScale; originalVisible = Cursor.visible; originalLock = Cursor.lockState;
            records = JsonUtility.FromJson<Records>(PlayerPrefs.GetString(RecordKey,"{}")) ?? new Records();
            if (records.rows == null) records.rows = new List<Record>();
            clips=Resources.Load<HiveAudioClips>("HiveAudio");
            if (!music) music=gameObject.AddComponent<AudioSource>();
            if (!effects) effects=gameObject.AddComponent<AudioSource>();
            if (!endingSound) endingSound=gameObject.AddComponent<AudioSource>();
            music.loop=true;
            music.playOnAwake=effects.playOnAwake=endingSound.playOnAwake=false;
            music.volume=PlayerPrefs.GetFloat("HoneyTrap.Sound",.7f);
            effects.volume=PlayerPrefs.GetFloat("HoneyTrap.SFX",1f);
            normalSample=0;
            Change(Page.Title);
        }
        void PlayMusic(AudioClip track, int sample=0)
        {
            if (music.clip==track && music.isPlaying) return;
            music.Stop();
            music.clip=track;
            if (!track) return;
            if (sample>0 && sample<track.samples) music.timeSamples=sample;
            music.Play();
        }

        void UpdateMusic(Page next)
        {
            if (!clips) return;
            if (next!=Page.Results) endingSound.Stop();
            if (next==Page.Pause) { music.Pause(); return; }
            if (next==Page.Play)
            {
                if (ScreenPage==Page.Pause) music.UnPause();
                else PlayMusic(clips.music);
                return;
            }
            bool menu=next==Page.Title || next==Page.Help || (next==Page.Ranking && rankBack==Page.Title);
            PlayMusic(menu ? clips.introMusic : null);
        }

        void PlayEnding(bool success)
        {
            if (!clips) return;
            endingSound.volume=effects.volume;
            endingSound.clip=success ? clips.clear : clips.failure;
            if (endingSound.clip) endingSound.Play();
        }

        UnityEngine.Video.VideoPlayer intro;
        bool introFailed;
        float introRequested;
        void StartIntro()
        {
            Change(Page.Intro);
            if (!intro)
            {
                intro=gameObject.AddComponent<UnityEngine.Video.VideoPlayer>();
                intro.playOnAwake=false;
                intro.renderMode=UnityEngine.Video.VideoRenderMode.APIOnly;
                intro.timeUpdateMode=UnityEngine.Video.VideoTimeUpdateMode.UnscaledGameTime;
                intro.audioOutputMode=UnityEngine.Video.VideoAudioOutputMode.Direct;
                intro.prepareCompleted+=v=>
                {
                    if (ScreenPage!=Page.Intro) return;
                    if (v.audioTrackCount>0)
                    {
                        v.SetDirectAudioMute(0,false);
                        v.SetDirectAudioVolume(0,music.volume);
                    }
                    else if (clips) PlayMusic(clips.introMusic);
                    v.Play();
                };
                intro.loopPointReached+=v=>{if(ScreenPage==Page.Intro) Begin();};
                intro.errorReceived+=(v,error)=>{if (ScreenPage==Page.Intro) { introFailed=true; if (clips) PlayMusic(clips.introMusic); } Debug.LogWarning(error);};
            }
            introFailed=false; introRequested=Time.unscaledTime;
            intro.url=System.IO.Path.Combine(Application.streamingAssetsPath,"HoneyTrap_LastAutumn.mp4").Replace((char)92,'/');
            intro.Prepare();
        }
        void OnDisable()
        {
            if (intro) intro.Stop();
            Time.timeScale = originalTime; Cursor.lockState = originalLock; Cursor.visible = originalVisible;
            if (music) music.Stop();
            if (effects) effects.Stop();
            if (endingSound) endingSound.Stop();
        }
        void Change(Page next)
        {
            if (intro && ScreenPage==Page.Intro && next!=Page.Intro)
            {
                intro.Stop();
            }
            pointerMode=false;
            UpdateMusic(next);
            previousSource=null;
            ScreenPage = next;
            bool play = next == Page.Play;
            Time.timeScale = play ? 1 : 0;
            Cursor.lockState = play ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !play;
        }
        void RestoreItems()
        {
            foreach (var item in taken) if (item) item.Restore();
            taken.Clear(); pickedIds.Clear(); target=null;
        }
        void Begin()
        {
            RestoreItems();
            chased=hidden=sprinting=false;
            rules=new HiveRules(); instinct=toastUntil=0; honey=jelly=0;
            Change(Page.Play);
            normalSample=0;
            onRunStarted.Invoke();
        }
        public void SetInstinct(float normalized) { if (InSession) instinct=Mathf.Clamp01(normalized); }
        public void SetChased(bool value) { if (InSession) chased=value; }
        public void SetHidden(bool value) { if (InSession) hidden=value; }
        public void SetSprinting(bool value) { if (InSession) sprinting=value; }
        internal void ShowDuel(BeeDuel current)
        {
            duel=current;
            if (clips && clips.battle)
            {
                normalSample=music.clip==clips.music && music.clip ? music.timeSamples : 0;
                PlayMusic(clips.battle);
            }
            caughtAt=Time.time;
            hidden=sprinting=false;
            target=null;
        }
        internal void LoseDuel()
        {
            duel=null;
            End(false,"경비벌과의 대결에서 패배했습니다");
        }

        public void MeetQueen() { if (InSession) End(false,"여왕벌과 마주쳤습니다."); }
        void End(bool success,string reason)
        {
            if (!InSession) return;
            if (duel) duel.CancelForResults();
            duel=null;
            won=success; result=reason; Change(Page.Results);
            PlayEnding(success);
            records.rows.Add(new Record {score=Score,ending=success?"봄 도달":"생존 실패"});
            records.rows.Sort((a,b)=>b.score.CompareTo(a.score));
            if (records.rows.Count>5) records.rows.RemoveAt(5);
            PlayerPrefs.SetString(RecordKey,JsonUtility.ToJson(records)); PlayerPrefs.Save();
            onRunEnded.Invoke();
        }
        void PlayEffect(AudioClip clip)
        {
            if (clip) effects.PlayOneShot(clip);
        }
        void Collect(bool royal)
        {
            if (clips) PlayEffect(royal ? clips.royalJelly : clips.pickup);
            if (royal) jelly++;
            else honey++;
            rules.EatHoney();
            message=royal ? $"로열젤리  +{jellyPoints}" : $"벌집꿀  +{honeyPoints}";
            toastUntil=elapsed+1.6f;
        }
        public bool TryCollect(HivePickup item)
        {
            if (!InSession || captured || !item || !item.isActiveAndEnabled || !pickedIds.Add(item.Id)) return false;
            taken.Add(item);
            target=null;
            item.HideCollected();
            Collect(item.IsRoyal);
            return true;
        }
        void Update()
        {
            var keys=Keyboard.current;
            if (keys!=null && (keys.escapeKey.wasPressedThisFrame || keys.pKey.wasPressedThisFrame))
            {
                if (InSession) { Change(Page.Pause); return; }
                if (ScreenPage==Page.Pause) { Change(Page.Play); return; }
            }
            if (!InSession) return;
            if (clips && clips.battle && music.clip==clips.battle && (!duel || !duel.Active))
                PlayMusic(clips.music,normalSample);
            if (keys!=null && keys.tabKey.wasPressedThisFrame)
            {
                pointerMode=!pointerMode;
                Cursor.lockState=pointerMode?CursorLockMode.None:CursorLockMode.Locked;
                Cursor.visible=pointerMode;
            }
            float dt=Time.deltaTime;
            var cameraSource=playerCamera ? playerCamera : Camera.main;
            var source=speedSource ? speedSource : cameraSource ? cameraSource.transform : null;
            float speed=0;
            if (source && source==previousSource && dt>0) speed=Vector3.Distance(source.position,previousPosition)/dt;
            if (source) previousPosition=source.position;
            previousSource=source;
            sprinting=!captured && speed>speedThreshold;
            rules.Tick(dt,captured?0:speed,speedThreshold);
            if (rules.Finished) { End(true,"벌집에 봄이 찾아왔습니다"); return; }
            if (rules.Starved) { End(false,"굶어 죽었다."); return; }
            if (captured) return;
            target=null;
            var cam=playerCamera?playerCamera:Camera.main;
            if (cam && Physics.Raycast(cam.ViewportPointToRay(new Vector3(.5f,.5f)),out var hit,reach,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide))
                target=hit.collider.GetComponentInParent<HivePickup>();
            if (target && keys!=null && keys.eKey.wasPressedThisFrame) TryCollect(target);
        }
    }
}






