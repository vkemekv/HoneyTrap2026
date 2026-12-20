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
        void Text(float x,float y,float width,float height,string value,int size,Color color,bool bold=false)
        {
            if(style==null) style=new GUIStyle(GUI.skin.label);
            style.font=koreanFont; style.fontSize=size; style.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            style.alignment=TextAnchor.MiddleLeft; style.normal.textColor=color;
            GUI.Label(new Rect(x,y,width,height),value,style);
        }
        bool Action(float x,float y,float w,string value,bool main=false)
        {
            var rect=new Rect(x,y,w,50);
            bool hover=rect.Contains(Event.current.mousePosition);
            Box(x,y,w,50,main?(hover?paper:gold):(hover?new Color(.31f,.25f,.18f):panel));
            Box(x,y+49,w,1,main?gold:muted);
            Text(x+16,y,w-20,50,value,19,main?ink:paper,true);
            return GUI.Button(rect,GUIContent.none,GUIStyle.none);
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
        static void Bar(float x,float y,float w,float value,Color color,Color background)
        {
            Box(x,y,w,12,background); Box(x,y,w*Mathf.Clamp01(value),12,color);
        }
        void OnGUI()
        {
            var prev=GUI.matrix;
            float s=Mathf.Min(Screen.safeArea.width/1280f,Screen.safeArea.height/720f);
            if(s<=0)return;
            bool hud=ScreenPage==Page.Play;
            if(!hud) Box(0,0,Screen.width,Screen.height,ink);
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
                    if(Action(66,403,256,"생존 시작",true)) Change(Page.Intro);
                    if(Action(336,403,205,"게임 방법")) Change(Page.Help);
                    if(Action(66,469,256,"UI 연습")) Begin(true);
                    if(Action(336,469,205,"로컬 랭킹")) {rankBack=Page.Title;Change(Page.Ranking);}
                    break;
                case Page.Intro:
                    Text(64,135,790,80,"마지막 가을",60,paper,true);
                    Text(66,245,890,112,"찬바람이 불자 경비벌이 숫벌들을 몰아내기 시작했습니다.\n밀랍 통로를 건너 꿀을 모으고, 봄까지 버티세요.",25,paper);
                    if(Action(66,435,260,"벌집으로 들어가기",true)) Begin(false);
                    if(Action(340,435,190,"돌아가기")) Change(Page.Title);
                    break;
                case Page.Help:
                    Text(64,110,750,82,"게임 방법",54,paper,true);
                    Text(66,207,950,260,"01   경비벌을 피해 봄까지 생존하세요.\n02   중앙 점을 꿀이나 로열젤리에 맞추고 E를 눌러 섭취하세요.\n03   본능 게이지가 높아지면 여왕벌에게서 멀어지세요.\n04   붙잡히면 Space를 반복해서 눌러 내 영역을 채우세요.\n05   빠른 이동은 점수를 소모합니다. P 또는 Esc로 쉬어 가세요.",22,paper);
                    if(Action(66,510,240,"돌아가기",true)) Change(Page.Title);
                    break;
                case Page.Pause:
                    Text(64,125,800,90,"일시정지",60,paper,true);
                    Text(66,240,560,50,$"전체 음량   {Mathf.RoundToInt(AudioListener.volume*100)}%",23,paper);
                    float volume=GUI.HorizontalSlider(new Rect(68,311,360,30),AudioListener.volume,0,1);
                    if(!Mathf.Approximately(volume,AudioListener.volume)){AudioListener.volume=volume;PlayerPrefs.SetFloat("HoneyTrap.UI.Volume",volume);}
                    if(Action(66,435,250,"계속하기",true)) Change(Page.Play);
                    if(Action(330,435,215,"이번 기록 포기")) {RestoreItems();Change(Page.Title);if(!practice)onRunEnded.Invoke();}
                    break;
                case Page.Results:
                    Text(64,108,860,95,won?"봄에 도착했습니다":"생존 종료",55,won?mint:paper,true);
                    Text(66,207,850,45,result,24,muted);
                    Text(66,270,750,80,$"{Score:N0} 점",54,gold,true);
                    Text(66,361,975,84,$"꿀 {honey}개  ·  로열젤리 {jelly}개  ·  생존 {Clock(elapsed)}\n채집 +{honey*honeyPoints+jelly*jellyPoints}    생존 +{Mathf.FloorToInt(elapsed)*survivalPerSecond}    빠른 이동 −{Mathf.FloorToInt(penalty)}",21,paper);
                    if(practice) Text(66,447,760,38,"연습 결과는 랭킹에서 제외됩니다.",18,muted);
                    if(Action(66,511,215,"다시 도전",true)) Begin(practice);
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
        void DrawHud()
        {
            Box(32,28,270,83,panel);Box(32,28,4,83,gold);
            Text(49,33,235,30,$"{(elapsed<springSeconds*.5f?"가을":"겨울")}   /   봄까지",17,muted);
            Text(48,55,240,51,Clock(springSeconds-elapsed),36,paper,true);
            Box(984,28,264,83,panel);Text(1002,33,238,32,$"꿀 {honey}   ·   로열젤리 {jelly}",17,muted);
            Text(1002,58,230,45,$"{Score:N0} 점",32,gold,true);
            Box(32,604,317,84,panel);Text(49,609,286,38,$"본능   {instinct:P0}     {(instinct>=.75f?"위험":"")}",19,instinct>=.75f?danger:paper,true);
            Bar(50,659,279,instinct,instinct>=.75f?danger:gold,ink);
            if(captured)
            {
                Box(385,544,510,144,panel);Text(409,552,475,44,"붙잡힘   ·   Space 연타",26,danger,true);
                Text(409,597,460,35,"내 영역                                      경비벌",17,paper);
                Bar(410,648,460,resistance,gold,danger);
            }
            else
            {
                Box(637,357,6,6,paper);
                if(target){Box(521,389,238,42,panel);Text(540,390,215,40,target.IsRoyal?"[E]   로열젤리 먹기":"[E]   꿀 먹기",18,paper,true);}
                if(chased||hidden){Box(506,32,268,42,panel);Text(526,33,235,40,hidden?"은신 중":"추격 중  ·  시야를 피하세요",18,hidden?mint:danger,true);}
            }
            if(elapsed<toastUntil){Box(510,455,260,45,panel);Text(535,455,230,45,message,22,gold,true);}
            if(practice){Box(32,123,260,100,panel);Text(48,126,240,94,"연습   1 꿀   2 젤리   3 포획\n4 본능   5 봄   6 여왕벌\nP 일시정지",16,paper);}
        }
    }
}
