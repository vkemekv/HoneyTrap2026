using UnityEngine;
namespace HoneyTrap
{
    public sealed partial class HiveUI
    {
        static readonly Color ink=new Color(.075f,.059f,.055f,.98f), panel=new Color(.14f,.115f,.10f,.94f),
            paper=new Color(1,.95f,.83f), gold=new Color(1,.72f,.25f), muted=new Color(.80f,.76f,.68f),
            danger=new Color(1,.49f,.39f), mint=new Color(.66f,.88f,.68f);
        GUIStyle style;
        static void Box(float x,float y,float w,float h,Color c)
        {
            var prev=GUI.color; GUI.color=c; GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture); GUI.color=prev;
        }
        void Text(float x,float y,float width,float height,string value,int size,Color color,bool bold=false,TextAnchor alignment=TextAnchor.MiddleLeft)
        {
            if(style==null) style=new GUIStyle(GUI.skin.label);
            style.font=koreanFont; style.fontSize=size; style.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            style.alignment=alignment; style.normal.textColor=color;
            GUI.Label(new Rect(x,y,width,height),value,style);
        }
        bool Action(float x,float y,float w,string value,bool main=false)
        {
            var rect=new Rect(x,y,w,50);
            bool hover=rect.Contains(Event.current.mousePosition);
            Box(x,y,w,50,main?(hover?paper:gold):(hover?new Color(.31f,.25f,.18f):panel));
            Box(x,y+49,w,1,main?gold:muted);
            Text(x+16,y,w-20,50,value,19,main?ink:paper,true);
            return Click(rect);
        }
        bool Click(Rect rect)
        {
            bool clicked=GUI.Button(rect,GUIContent.none,GUIStyle.none);
            if (clicked && clips) PlayEffect(clips.uiClick);
            return clicked;
        }
        static void Line(Vector2 a,Vector2 b,float thickness,Color color)
        {
            var old=GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg,a);
            Box(a.x,a.y,(b-a).magnitude,thickness,color); GUI.matrix=old;
        }
        static void Comb()
        {
            for(int row=0;row<5;row++)
                for(int col=0;col<4;col++)
                {
                    var center=new Vector2(900+col*104+(row%2)*52,65+row*90);
                    float radius=60;
                    Color c=(row+col)%4==0?new Color(.88f,.56f,.22f,.49f):new Color(.9f,.72f,.42f,.16f);
                    for(int i=0;i<6;i++)
                    {
                        float a=(i*60-90)*Mathf.Deg2Rad,b=a+Mathf.PI/3;
                        Line(center+radius*new Vector2(Mathf.Cos(a),Mathf.Sin(a)),center+radius*new Vector2(Mathf.Cos(b),Mathf.Sin(b)),2,c);
                    }
                }
        }
        static string Clock(float sec) {int s=Mathf.CeilToInt(sec);return $"{s/60:00}:{s%60:00}";}
        static void Bar(float x,float y,float w,float value,Color color,Color background,float height=12)
        {
            Box(x,y,w,height,background); Box(x,y,w*Mathf.Clamp01(value),height,color);
        }
        Texture2D damageMask;
        float caughtAt;

        void DrawDamage()
        {
            if (Event.current.type != EventType.Repaint || !duel || !duel.Active) return;
            if (!damageMask)
            {
                const int n = 192;
                damageMask = new Texture2D(n,n,TextureFormat.RGBA32,false)
                    { wrapMode=TextureWrapMode.Clamp, hideFlags=HideFlags.HideAndDontSave };
                var pixels = new Color32[n*n];
                for (int y=0; y<n; ++y)
                for (int x=0; x<n; ++x)
                {
                    float u=2f*x/(n-1)-1f, v=2f*y/(n-1)-1f;
                    float edge=Mathf.Sqrt(u*u+v*v);
                    float rim=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.46f,1.18f,edge));
                    float border=Mathf.Pow(Mathf.Max(Mathf.Abs(u),Mathf.Abs(v)),6f);
                    float alpha=Mathf.Clamp01(.78f*rim+.34f*border);
                    pixels[y*n+x]=new Color32(255,8,12,(byte)(255*alpha));
                }
                damageMask.SetPixels32(pixels);
                damageMask.Apply(false,true);
            }
            float t=Time.time-caughtAt;
            float wave=.5f+.5f*Mathf.Cos(t*2f*Mathf.PI/1.65f);
            float strength=.13f+.60f*wave+.12f*duel.Impact;
            Color previous=GUI.color;
            GUI.color=new Color(1f,1f,1f,strength);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),damageMask);
            GUI.color=previous;
        }

        void OnDestroy() { if(damageMask) Destroy(damageMask); }

        void OnGUI()
        {
            var prev=GUI.matrix;
            float s=Mathf.Min(Screen.safeArea.width/1280f,Screen.safeArea.height/720f);
            if(s<=0)return;
            bool hud=ScreenPage==Page.Play;
            if(hud) DrawDamage();
            else Box(0,0,Screen.width,Screen.height,ink);
            GUI.matrix=Matrix4x4.TRS(new Vector3(Screen.safeArea.center.x-640*s,Screen.height-Screen.safeArea.center.y-360*s,0),Quaternion.identity,new Vector3(s,s,1));
            if(hud) DrawHud(); else DrawMenu();
            GUI.matrix=prev;
        }
        void DrawMenu()
        {
            Comb();
            Box(64,57,36,4,gold);Text(113,33,540,52,"HONEY TRAP   /   꿀벌의 비행",18,gold,true);
            switch(ScreenPage)
            {
                case Page.Title:
                    Text(60,158,830,125,"HONEY TRAP",94,paper,true);
                    Text(65,286,800,58,"봄이 올 때까지, 벌집에서 살아남으세요.",28,paper);
                    if(Action(66,403,256,"생존 시작",true)) StartIntro();
                    if(Action(336,403,205,"게임 방법")) Change(Page.Help);
                    if(Action(66,469,475,"로컬 랭킹")) {rankBack=Page.Title;Change(Page.Ranking);}
                    break;
                case Page.Intro:
                    Box(0,0,1280,720,ink);
                    if(intro && intro.texture && !introFailed)
                        GUI.DrawTexture(new Rect(0,0,1280,720),intro.texture,ScaleMode.ScaleToFit,false);
                    else
                    {
                        Text(64,180,1100,85,"마지막 가을",55,paper,true);
                        bool unavailable=introFailed || Time.unscaledTime-introRequested>8;
                        Text(66,282,1120,106,unavailable?"여왕벌을 피해 달아난 내 뒤를 경비벌들이 쫓는다.\n봄까지 이 벌집에서 버텨야 한다.":"벌집의 가을을 여는 중…",26,paper);
                    }
                    if(Action(1010,30,215,"건너뛰기  ›")) Begin(false);
                    break;
                case Page.Help:
                    Text(64,110,750,82,"게임 방법",54,paper,true);
                    Text(66,202,1150,285,"01   미로 벌집에서 경비벌을 피해 봄까지 180초 동안 살아남으세요.\n02   여왕벌 근처에서는 페로몬 때문에 본능 게이지가 차고 조작이 어려워집니다.\n03   여왕벌과 직접 마주치면 즉시 게임이 끝납니다.\n04   벽면의 꿀과 로열젤리를 조준하고 E로 먹으세요. 꿀 +10점, 젤리 +50점.\n05   너무 빠르게 이동하면 초당 5점이 깎입니다. 생존하면 초당 2점을 얻습니다.\n06   경비벌에게 붙잡히면 Space를 연타해 탈출하세요. P는 일시정지입니다.",22,paper);
                    if(Action(66,510,240,"돌아가기",true)) Change(Page.Title);
                    break;
                case Page.Pause:
                    Text(64,100,800,90,"환경설정",60,paper,true);
                    VolumeRow("Sound  ·  배경음악",music,200,"HoneyTrap.Sound");
                    VolumeRow("SFX  ·  효과음",effects,302,"HoneyTrap.SFX");
                    if(Action(66,435,250,"계속하기",true)) Change(Page.Play);
                    if(Action(330,435,215,"이번 기록 포기")) {Change(Page.Title);onRunEnded.Invoke();}
                    break;
                case Page.Results:
                    Text(64,108,860,95,won?"봄에 도착했습니다":"생존 종료",55,won?mint:paper,true);
                    Text(66,207,850,45,result,24,muted);
                    Text(66,270,750,80,$"{Score:N0} 점",54,gold,true);
                    Text(66,361,975,84,$"꿀 {honey}개  ·  로열젤리 {jelly}개  ·  생존 {Clock(elapsed)}   ·   {rules.Season}, {rules.Day}일째\n채집 +{Coins}    생존 +{rules.TimePoints}    빠른 이동 −{rules.Penalty}    봄 보너스 +{(won?HiveRules.Clear:0)}",21,paper);
                    if(Action(66,511,215,"다시 도전",true)) Begin();
                    if(Action(296,511,185,"랭킹 보기")){rankBack=Page.Results;Change(Page.Ranking);}
                    if(Action(495,511,160,"첫 화면")) Change(Page.Title);
                    break;
                case Page.Ranking:
                    Text(64,110,800,84,"생존 기록",56,paper,true);
                    if(records.rows.Count==0)Text(66,232,840,70,"첫 생존 기록을 남겨 보세요.",25,muted);
                    for(int i=0;i<records.rows.Count;i++)
                    {
                        var row=records.rows[i];float y=210+55*i;
                        Text(68,y,90,50,$"{i+1:00}",24,gold,true);Text(160,y,280,50,row.ending,23,paper);
                        Text(445,y,230,50,$"{row.score:N0} 점",24,paper,true);Box(68,y+50,610,1,panel);
                    }
                    if(Action(66,525,215,"돌아가기",true)) Change(rankBack);
                    break;
            }
        }
        void VolumeRow(string label,AudioSource source,float y,string key)
        {
            Text(66,y,540,42,$"{label}     {Mathf.RoundToInt(source.volume*100)}%",23,paper);
            Rect hit=new Rect(70,y+40,420,40);
            var e=Event.current;
            int id=GUIUtility.GetControlID(FocusType.Passive,hit);
            if(e.type==EventType.MouseDown && e.button==0 && hit.Contains(e.mousePosition))
                GUIUtility.hotControl=id;
            if(GUIUtility.hotControl==id && (e.type==EventType.MouseDown || e.type==EventType.MouseDrag || e.type==EventType.MouseUp))
            {
                source.volume=Mathf.Clamp01((e.mousePosition.x-hit.x)/hit.width);
                PlayerPrefs.SetFloat(key,source.volume);
                if(e.type==EventType.MouseUp)
                {
                    GUIUtility.hotControl=0; PlayerPrefs.Save();
                    if(source==effects && clips && clips.pickup) effects.PlayOneShot(clips.pickup);
                }
                e.Use();
            }
            Bar(hit.x,hit.y+14,hit.width,source.volume,gold,muted);
            Box(hit.x+source.volume*hit.width-5,hit.y+6,10,28,paper);
        }
        static readonly string[] IconFiles={"honey","royal_jelly","score","gear"};
        static readonly string[] IconNames={"일반꿀","로열젤리","코인","환경설정"};
        Texture2D[] hudIcons;
        void DrawIconStrip()
        {
            if(hudIcons==null)
            {
                hudIcons=new Texture2D[IconFiles.Length];
                for(int i=0;i<hudIcons.Length;i++)
                    hudIcons[i]=Resources.Load<Texture2D>("HiveIcons/"+IconFiles[i]);
            }
            float x=882;
            for(int i=0;i<4;i++)
            {
                float width=i==2?112:i==3?68:88;
                string value=i==0?honey.ToString():i==1?jelly.ToString():i==2?Coins.ToString():"P";
                Rect bounds=new Rect(x,28,width,44);
                Box(x,28,width,44,new Color(.12f,.09f,.07f,.72f));
                if(hudIcons[i]) GUI.DrawTexture(new Rect(x+4,33,34,34),hudIcons[i],ScaleMode.ScaleToFit,true);
                Text(x+39,29,width-39,42,value,19,paper,true);
                if(bounds.Contains(Event.current.mousePosition) && Cursor.visible)
                    Text(x,73,width+16,28,IconNames[i],15,paper,true);
                if(i==3 && Click(bounds)) Change(Page.Pause);
                x+=width+4;
            }
        }
        Texture2D clockIcon;
        void DrawHud()
        {
            Box(32,28,270,83,panel);Box(32,28,4,83,gold);
            Text(49,33,235,30,$"{rules.Season}, {rules.Day}일째   /   봄까지",17,muted);
            if (!clockIcon) clockIcon=Resources.Load<Texture2D>("HiveIcons/time");
            if (clockIcon) GUI.DrawTexture(new Rect(49,65,32,32),clockIcon,ScaleMode.ScaleToFit,true);
            Text(88,55,208,51,Clock(springSeconds-elapsed),36,paper,true);
            float left = (float)rules.HungerLeft;
            Color warning = left <= 5f ? danger : gold;
            Box(32,117,270,44,panel);
            Box(32,117,4,44,warning);
            Text(49,119,240,39,$"허기까지   {Clock(left)}",21,warning,true);
            DrawIconStrip();
            if(sprinting) Text(984,114,264,40,$"속도 초과   −5점/초   누적 −{rules.Penalty}",17,danger,true);
            Text(1000,149,250,32,"Tab 커서   ·   P 설정",16,paper);
            if(captured && duel.Visible)
            {
                Box(283,486,714,202,panel);Text(317,497,665,62,duel.Prompt,36,duel.Power>=1?mint:danger,true);
                Text(318,560,322,49,"내 영역",24,paper);
                Text(640,560,322,49,"경비벌",24,paper,alignment:TextAnchor.MiddleRight);
                Bar(318,629,644,duel.Power,gold,danger,22);
            }
            else
            {
                Box(637,357,6,6,paper);
                if(target){Box(521,389,238,42,panel);Text(540,390,215,40,target.IsRoyal?$"[E]   로열젤리 +{jellyPoints}":$"[E]   꿀 +{honeyPoints}",18,paper,true);}
                if(chased||hidden){Box(506,32,268,42,panel);Text(526,33,235,40,hidden?"은신 중":"추격 중  ·  시야를 피하세요",18,hidden?mint:danger,true);}
            }
            if(elapsed<toastUntil){Box(510,455,260,45,panel);Text(535,455,230,45,message,22,gold,true);}
        }
    }
}







