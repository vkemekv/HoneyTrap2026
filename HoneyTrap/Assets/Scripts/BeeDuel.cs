using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// One contest per player. The opponent keeps animating while input is captured.
[DefaultExecutionOrder(100)]
public sealed class BeeDuel : MonoBehaviour
{
    EnemyBeeRoam enemy;
    float started, power, flash, resultUntil;
    const float TurnSeconds = 0.55f;
    float turnStart, showAt;
    Quaternion startView;
    PlayerMoving player;
    bool won;
    HoneyTrap.HiveUI hud;
    public float Power => power;
    public float Impact => Active ? enemy.AttackIntensity : 0f;
    public bool Visible => Busy && Time.time >= showAt;
    public string Prompt => !Active ? (won ? "탈출 성공" : "대결 패배")
        : Time.time < started ? "준비" : "붙잡힘   ·   Space 연타";
    int taps;
    float lastTap;
    float drainPerSecond;
    bool spaceHeld;
    void Tap()
    {
        if (!Active || Time.time < started || Time.time - lastTap < 0.045f) return;
        lastTap = Time.time;
        taps++;
        flash = Time.time + 0.105f;
    }
    const float Ready = 0.65f;
    public bool Active => enemy && enemy.isActiveAndEnabled && resultUntil == 0;
    public bool Busy => Active || Time.time < resultUntil;

    public void Begin(EnemyBeeRoam bee)
    {
        if (Busy) return;
        hud = FindAnyObjectByType<HoneyTrap.HiveUI>();
        if (hud && hud.isActiveAndEnabled)
        {
            if (!hud.InSession) return;
            hud.ShowDuel(this);
        }
        // Keep the difficulty fixed for the duration of this contest.
        drainPerSecond = Mathf.Lerp(0.125f, 0.175f, hud ? hud.GuardProgress : 0f);
        enemy = bee;
        player = GetComponent<PlayerMoving>();
        turnStart = Time.time;
        startView = transform.rotation;
        showAt = started = float.PositiveInfinity;
        resultUntil = flash = taps = 0;
        power = 0.5f;
    }

    // Run after both the player and the bee have applied their hover offsets.
    void LateUpdate()
    {
        if (!Active) return;
        if (!float.IsPositiveInfinity(showAt))
        {
            enemy.AnimateDuel(Time.time - showAt + 1f);
            return;
        }
        float fraction = Mathf.Clamp01((Time.time - turnStart) / TurnSeconds);
        float t = Mathf.SmoothStep(0, 1, fraction);
        enemy.FrameDuel(t);
        Vector3 look = enemy.DuelFocus - transform.position;
        if (look.sqrMagnitude > 0.0001f)
            player.SetDuelView(Quaternion.Slerp(startView, Quaternion.LookRotation(look), t));
        if (fraction >= 1)
        {
            showAt = Time.time + 1f;
            started = showAt + Ready;
        }
    }

    void Update()
    {
        if (!Active || Time.timeScale == 0f) return;
        float elapsed = Time.time - started;
        if (elapsed < 0) return;
#if ENABLE_INPUT_SYSTEM
        bool press = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            || (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame);
#else
        bool press = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space);
#endif
        if (press) Tap();
        power = Mathf.Clamp01(0.5f + taps * 0.04f - elapsed * drainPerSecond);
        if (power > 0f && power < 1f) return;
        won = power >= 1f;
        resultUntil = Time.time + 1.1f;
        enemy.EndDuel(won);
        if (won && hud) hud.onEscaped.Invoke();
        else if (!won && hud && hud.isActiveAndEnabled && hud.InSession)
        {
            // Results pause the clock. Clear the duel before a retry.
            enemy = null;
            resultUntil = 0f;
            hud.LoseDuel();
        }
#if UNITY_EDITOR
        Debug.Log($"Bee duel: {(won ? "win" : "loss")} ({taps} taps)");
#endif
    }

    internal void CancelForResults()
    {
        if (Active) enemy.EndDuel(false);
        enemy = null;
        resultUntil = 0;
    }

    void OnDisable() { enemy = null; resultUntil = 0; }

    static readonly Color Ink = new Color32(31,15,44,255);
    static readonly Color Gold = new Color32(255,197,38,255);
    static readonly Color Red = new Color32(255,69,104,255);
    static readonly Color Milk = new Color32(255,249,220,255);
    GUIStyle style;
    Font font;

    void OnDestroy() { if (font) Destroy(font); }

    void Box(float x,float y,float w,float h,Color c,float r=0)
    {
        if (w <= 0 || h <= 0) return;
        GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture,ScaleMode.StretchToFill,
            true,0,c,0,r);
    }

    void Label(string text,float x,float y,float w,float h,int size,Color color)
    {
        style.normal.textColor = color;
        style.fontSize = size;
        GUI.Label(new Rect(x,y,w,h),text,style);
    }

    void Slash(float x,float y,float w,float h,float angle,Color color)
    {
        Matrix4x4 old = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle,new Vector2(x,y));
        Box(x-w/2,y-h/2,w,h,color, h/2);
        GUI.matrix = old;
    }

    void Face(float x,float y,int side,Color color)
    {
        for (int i=-1;i<=1;i+=2)
        {
            Slash(x+i*26,y-50,46,7,i*55,Ink);
            Box(x+i*39-8,y-78,16,16,color,8);
        }
        Box(x-73,y-55,146,118,Ink,56);
        Box(x-66,y-49,132,105,color,49);
        for (int i=-1;i<=1;i+=2)
        {
            float eye = x+i*29+side*8;
            Box(eye-15,y-12,30,43,Ink,15);
            Box(eye-7,y-6,10,12,Milk,5);
            Slash(eye,y-15,41,9,-i*23,Ink);
        }
        Slash(x+side*8,y+35,20,5,0,Ink);
    }

    void OnGUI()
    {
        if (hud && hud.isActiveAndEnabled) return;
        var ev = Event.current;
        if (ev.type == EventType.KeyUp && ev.keyCode == KeyCode.Space) spaceHeld = false;
        if (!Busy || (Active && Time.time < showAt)) return;
        if (ev.type == EventType.MouseDown && ev.button == 0) Tap();
        if (ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Space && !spaceHeld)
        {
            spaceHeld = true;
            Tap();
        }
        if (ev.type != EventType.Repaint) return;
        if (style == null)
        {
            font = Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Apple SD Gothic Neo","Noto Sans CJK KR","Arial"},36);
            style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold, font = font, padding = new RectOffset() };
        }
        Matrix4x4 old = GUI.matrix;
        int depth = GUI.depth;
        GUI.depth = -500;
        float s = Mathf.Min(Screen.width/1280f,Screen.height/720f);
        GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width/2f,Screen.height/2f,0),
            Quaternion.identity,new Vector3(s,s,1));
        if (!Active)
        {
            Box(-245,-220,490,78,Ink,36);
            Label(won ? "승리!  적 벌을 밀쳐냈어요" : "패배!  잠시 거리를 벌리세요",-245,-220,490,78,30,won ? Gold : Milk);
        }
        else
        {
            float elapsed = Time.time-started;
            bool hit = Time.time < flash;
            Box(-Screen.width/(2*s),-Screen.height/(2*s),Screen.width/s,Screen.height/s,new Color(.07f,.02f,.13f,.69f));
            for (int i=0;i<10;i++)
            {
                float y = -135+i*30;
                float len = 130+60*Mathf.Sin(i*3.5f+Time.time*7);
                Slash(-525,y,len,5,-y*.08f,Gold);
                Slash(525,y,len,5,y*.08f,Red);
            }
            Box(-472,-221,944,461,Ink,42);
            Box(-460,-209,920,437,new Color32(66,35,73,255),34);
            Box(-450,-199,900,417,Ink,29);
            Label("꿀벌 대결",-230,-181,460,58,43,Milk);
            float bounce = 5*Mathf.Sin(Time.time*9);
            Face(-310+(hit?18:0),-63+bounce,1,Gold);
            Face(310+(hit?12:0),-63-bounce,-1,Red);
            Label("나",-391,4,170,42,24,Gold);
            Label("적 벌",221,4,170,42,24,Red);
            Label("VS",-90,-98,180,96,66,Milk);
            Box(-382,57,764,48,Milk,12);
            Box(-376,63,752,36,Red);
            Box(-376,63,752*power,36,Gold);
            Box(-3,50,6,62,Ink);
            Slash(752*power-376,81,32,32,45,Milk);
            Slash(752*power-376,81,17,17,45,Ink);
            Label(elapsed<0 ? "준비!" : "왼쪽 클릭  /  스페이스바  연타!",-430,115,860,54,hit?36:32,hit?Gold:Milk);
            Label("노란 게이지를 끝까지 채우면 승리!",-420,166,840,36,21,new Color32(220,202,230,255));
        }
        GUI.matrix = old;
        GUI.depth = depth;
    }
}
