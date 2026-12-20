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
        [Min(5)] public float springSeconds = 300;
        [Min(0)] public int honeyPoints = 10, jellyPoints = 30, survivalPerSecond = 1;
        [Min(0)] public float sprintCostPerSecond = 2, reach = 2.5f;
        public Camera playerCamera;
        public UnityEvent onRunStarted = new UnityEvent(), onEscaped = new UnityEvent(), onRunEnded = new UnityEvent();
        public enum Page { Title, Help, Intro, Play, Pause, Results, Ranking }
        public Page ScreenPage { get; private set; }
        public bool CanMove => ScreenPage == Page.Play && !captured && !practice;
        public bool InSession => ScreenPage == Page.Play;
        public float Instinct => instinct;
        public bool IsPractice => practice;
        bool practice, captured, chased, hidden, sprinting, won;
        float elapsed, instinct, resistance, penalty, toastUntil;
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
        const string RecordKey = "HoneyTrap.UI.Ranking.1";
        int Score => Mathf.Max(0,honey*honeyPoints+jelly*jellyPoints+Mathf.FloorToInt(elapsed)*survivalPerSecond-Mathf.FloorToInt(penalty));
        void OnEnable()
        {
            originalTime = Time.timeScale; originalVisible = Cursor.visible; originalLock = Cursor.lockState;
            records = JsonUtility.FromJson<Records>(PlayerPrefs.GetString(RecordKey,"{}")) ?? new Records();
            if (records.rows == null) records.rows = new List<Record>();
            AudioListener.volume = PlayerPrefs.GetFloat("HoneyTrap.UI.Volume", AudioListener.volume);
            Change(Page.Title);
        }
        void OnDisable()
        {
            Time.timeScale = originalTime; Cursor.lockState = originalLock; Cursor.visible = originalVisible;
            RestoreItems();
        }
        void Change(Page next)
        {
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
            elapsed=instinct=resistance=penalty=toastUntil=0; honey=jelly=0;
            Change(Page.Play);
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
            if (practice) return;
            records.rows.Add(new Record {score=Score,ending=success?"봄 도달":"생존 실패"});
            records.rows.Sort((a,b)=>b.score.CompareTo(a.score));
            if (records.rows.Count>5) records.rows.RemoveAt(5);
            PlayerPrefs.SetString(RecordKey,JsonUtility.ToJson(records)); PlayerPrefs.Save();
            onRunEnded.Invoke();
        }
        void Collect(bool royal)
        {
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
            float dt=Time.deltaTime;
            elapsed=Mathf.Min(springSeconds,elapsed+dt);
            if (elapsed>=springSeconds) { End(true,"벌집에 봄이 찾아왔습니다"); return; }
            if (practice && keys!=null)
            {
                if (!captured && keys.digit1Key.wasPressedThisFrame) Collect(false);
                if (!captured && keys.digit2Key.wasPressedThisFrame) Collect(true);
                if (keys.digit3Key.wasPressedThisFrame) Capture();
                if (keys.digit4Key.wasPressedThisFrame) SetInstinct(instinct>=1?0:instinct+.25f);
                if (keys.digit5Key.wasPressedThisFrame) { elapsed=springSeconds; End(true,"벌집에 봄이 찾아왔습니다"); return; }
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
            if (sprinting) penalty+=sprintCostPerSecond*dt;
            target=null;
            if (practice) return;
            var cam=playerCamera?playerCamera:Camera.main;
            if (cam && Physics.Raycast(cam.ViewportPointToRay(new Vector3(.5f,.5f)),out var hit,reach,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide))
                target=hit.collider.GetComponentInParent<HivePickup>();
            if (target && keys!=null && keys.eKey.wasPressedThisFrame) TryCollect(target);
        }
    }
}
