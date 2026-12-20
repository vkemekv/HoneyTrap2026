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
        AudioSource music, effects;
        HiveAudioClips clips;
        public bool CanMove => !pointerMode && ScreenPage == Page.Play && !captured && !practice;
        public bool InSession => ScreenPage == Page.Play;
        public float Instinct => instinct;
        public bool IsPractice => practice;
        bool practice, captured, chased, hidden, sprinting, won;
        float instinct, resistance, toastUntil;
        int honey, jelly;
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
            music.loop=true; music.playOnAwake=effects.playOnAwake=false;
            music.volume=PlayerPrefs.GetFloat("HoneyTrap.Sound",.7f);
            effects.volume=PlayerPrefs.GetFloat("HoneyTrap.SFX",1f);
            if (clips) music.clip=clips.music;
            Change(Page.Title);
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
                    v.SetDirectAudioMute(0,false);
                    v.SetDirectAudioVolume(0,music.volume);
                    v.Play();
                };
                intro.loopPointReached+=v=>{if(ScreenPage==Page.Intro) Begin(false);};
                intro.errorReceived+=(v,error)=>{if (ScreenPage==Page.Intro) { introFailed=true; music.Stop(); } Debug.LogWarning(error);};
            }
            introFailed=false; introRequested=Time.unscaledTime;
            intro.url=System.IO.Path.Combine(Application.streamingAssetsPath,"HoneyTrap_LastAutumn.mp4").Replace((char)92,'/');
            intro.Prepare();
        }
        void OnDisable()
        {
            if (intro) intro.Stop();
            Time.timeScale = originalTime; Cursor.lockState = originalLock; Cursor.visible = originalVisible;
            RestoreItems();
            if (music) music.Stop();
            if (effects) effects.Stop();
        }
        void Change(Page next)
        {
            if (intro && ScreenPage==Page.Intro && next!=Page.Intro)
            {
                intro.Stop();
                music.Stop();
                music.clip=clips ? clips.music : null;
            }
            pointerMode=false;
            if (next==Page.Title || next==Page.Results) music.Stop();
            previousSource=null;
            ScreenPage = next;
            bool play = next == Page.Play;
            Time.timeScale = play ? 1 : 0;
            Cursor.lockState = play && !practice ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !play || practice;
        }
        void RestoreItems()
        {
            foreach (var item in taken) if (item) item.gameObject.SetActive(true);
            taken.Clear(); pickedIds.Clear(); target=null;
        }
        void Begin(bool rehearsal)
        {
            RestoreItems();
            practice=rehearsal; captured=chased=hidden=sprinting=false;
            rules=new HiveRules(); instinct=resistance=toastUntil=0; honey=jelly=0;
            Change(Page.Play);
            if (music.clip) music.Play();
            if (!practice) onRunStarted.Invoke();
        }
        public void SetInstinct(float normalized) { if (InSession) instinct=Mathf.Clamp01(normalized); }
        public void SetChased(bool value) { if (InSession) chased=value; }
        public void SetHidden(bool value) { if (InSession) hidden=value; }
        public void SetSprinting(bool value) { if (InSession) sprinting=value; }
        public void Capture()
        {
            if (!InSession || captured) return;
            captured=true; resistance=.5f; hidden=sprinting=false; target=null;
        }
        public void MeetQueen() { if (InSession) End(false,"여왕벌과 마주쳤습니다"); }
        void End(bool success,string reason)
        {
            if (!InSession) return;
            won=success; result=reason; Change(Page.Results);
            if (clips) PlayEffect(success ? clips.clear : clips.failure);
            if (practice) return;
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
            if (royal) jelly++; else honey++;
            message=royal ? $"로열젤리  +{jellyPoints}" : $"벌집꿀  +{honeyPoints}";
            toastUntil=elapsed+1.6f;
        }
        public bool TryCollect(HivePickup item)
        {
            if (!InSession || practice || captured || !item || !item.isActiveAndEnabled || !pickedIds.Add(item.Id)) return false;
            Collect(item.IsRoyal); taken.Add(item); item.gameObject.SetActive(false); target=null; return true;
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
            if (!practice && keys!=null && keys.tabKey.wasPressedThisFrame)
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
            bool practiceFast=practice && keys!=null && keys.leftShiftKey.isPressed;
            if (practice) speed=practiceFast ? speedThreshold+1 : 0;
            sprinting=!captured && speed>speedThreshold;
            rules.Tick(dt,captured?0:speed,speedThreshold);
            if (rules.Finished) { End(true,"벌집에 봄이 찾아왔습니다"); return; }
            if (practice && keys!=null)
            {
                if (!captured && keys.digit1Key.wasPressedThisFrame) Collect(false);
                if (!captured && keys.digit2Key.wasPressedThisFrame) Collect(true);
                if (keys.digit3Key.wasPressedThisFrame) Capture();
                if (keys.digit4Key.wasPressedThisFrame) SetInstinct(instinct>=1?0:instinct+.25f);
                if (keys.digit5Key.wasPressedThisFrame) { rules.Tick(springSeconds,0,speedThreshold); End(true,"벌집에 봄이 찾아왔습니다"); return; }
                if (keys.digit6Key.wasPressedThisFrame) { MeetQueen(); return; }
            }
            if (captured)
            {
                resistance-=dt*.12f;
                if (keys!=null && keys.spaceKey.wasPressedThisFrame) resistance+=.085f;
                if (resistance<=0) End(false,"경비벌에게 붙잡혀 추방되었습니다");
                else if (resistance>=1)
                {
                    captured=false; chased=true; message="탈출 성공"; toastUntil=elapsed+1.6f;
                    if (!practice) onEscaped.Invoke();
                }
                return;
            }

            target=null;
            if (practice) return;
            var cam=playerCamera?playerCamera:Camera.main;
            if (cam && Physics.Raycast(cam.ViewportPointToRay(new Vector3(.5f,.5f)),out var hit,reach,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide))
                target=hit.collider.GetComponentInParent<HivePickup>();
            if (target && keys!=null && keys.eKey.wasPressedThisFrame) TryCollect(target);
        }
    }
}






