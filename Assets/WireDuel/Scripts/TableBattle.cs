using System.Collections.Generic;
using UnityEngine;

namespace WireDuel
{
    public sealed partial class DuelTable
    {
        bool Terminal => Game.End==Outcome.Loss || Game.End==Outcome.Clear || Game.End==Outcome.Overdose;
        void DrawBattle()
        {
            Backdrop(false);
            DrawImpact();
            CameraControls();
            bool result=Game.State==Phase.Result;
            Block(30,24,337,80);
            Box(30,24,337,80,Panel);
            Box(30,24,4,80,Amber);
            Text(50,32,105,25,"스테이지",14,Muted,0,true);
            Text(50,53,110,42,$"{Game.Stage:00} / 10",24,Paper,0,true);
            Text(174,32,95,25,"라운드",14,Muted,0,true);
            Text(174,53,90,42,$"{Game.Round} / 3",24,Paper,0,true);
            Text(280,32,72,25,"턴",14,Muted,0,true);
            Text(280,53,72,42,$"{Game.Turn:00}",24,Amber,0,true);
            Box(152,43,1,42,Edge); Box(257,43,1,42,Edge);
            Box(1010,24,240,80,Panel);
            Box(1246,24,4,80,Red);
            Block(1010,24,240,80);
            Health(1028,33,Game.EnemyHp,Game.EnemyMax,true);
            DrawMarks();
            if(result) DrawResults();
            else
            {
                DrawStatus();
                DrawActions();
                DrawHand();
            }
            if(modal==Overlay.None && Game.State!=Phase.Discard && HoverWire>=0)
            {
                bool scanning=Game.State==Phase.Scan;
                float x=mouse.x+15,y=mouse.y-49;
                Box(x,y,143,36,Ink);
                Box(x,y,3,36,scanning ? Teal : Amber);
                Text(x+12,y,136,36,(scanning ? "탐지  " : "전선  ")+$"{HoverWire+1}   {WireLabels[HoverWire]}",16,
                    scanning ? Teal : Paper,0,true);
            }
        }

        void Health(float x,float y,int hp,int maximum,bool enemy)
        {
            Color color=enemy ? Red : Teal;
            Text(x,y,70,28,enemy ? "상대" : "나",17,Paper,0,true);
            Text(x+64,y,135,28,$"{hp} / {maximum}",21,color,2,true);
            int rows=maximum<=10 ? 1 : maximum<=26 ? 2 : 3;
            int cols=Mathf.Max(10,Mathf.CeilToInt(maximum/(float)rows));
            float step=200f/cols;
            float s=Mathf.Min(step-1,rows==1 ? 19 : rows==2 ? 14 : 10);
            for(int i=0;i<maximum;i++)
                Image(heart,x+(i%cols)*step,y+32+(i/cols)*(s+1),s,s,i<hp ? color : Hex(0x414c50));
        }

        void DrawStatus()
        {
            string type=Game.BaseDamage==1 ? "일반" : Game.BaseDamage==2 ? "강화" : "핵";
            Color accent=Game.BaseDamage==1 ? Paper : Game.BaseDamage==2 ? Amber : Red;
            const int x=30,y=179;
            Box(x,y,246,173,Panel);
            Block(x,y,246,173);
            Label(x+19,y+14,"폭탄 정보",Amber);
            Text(x+18,y+37,204,46,type+" 폭탄",27,accent,0,true);
            Box(x+18,y+91,208,1,Edge);
            Text(x+18,y+100,134,29,"최초 위험",16,Muted);
            Text(x+145,y+100,81,29,$"{Game.InitialDanger} / 6",18,Paper,2,true);
            Text(x+18,y+133,156,29,Game.Multiplier>1 ? $"전선당 피해  ×{Game.Multiplier}" : "전선당 피해",16,Muted);
            Text(x+168,y+133,58,29,Game.Damage.ToString(),18,Red,2,true);
            int row=0;
            void Status(string value,Color color)
            {
                int top=360+row++*32;
                Box(x,top,246,30,Panel);
                Text(x+18,top,222,30,value,15,color,0,true);
            }
            if(Game.JamUsed) Status(Game.EnemyCount==2 ? "교란 성공   ·   상대 2가닥" : "교란 실패   ·   상대 1가닥",Amber);
            if(Game.Inverted) Status("전체 반전 적용 중",Teal);
            if(Game.Absorb || Game.Transfer) Status(Game.Absorb && Game.Transfer ? "흡수 + 전가   ·   상대 회복" :
                Game.Absorb ? "흡수   ·   내 피해를 회복" : "전가   ·   내 피해를 상대에게",Teal);
            if(Game.Penalty>0) Status("최대 목숨 감소   −"+Game.Penalty,Red);
            if(row>0) Block(x,360,246,row*32);
            Button(30,538,116,39,"게임 방법",OpenGuide,false,true,14);
            Button(154,538,122,39,"메인 메뉴",()=>modal=Overlay.Leave,false,true,14);
        }

        void DrawActions()
        {
            bool scan=Game.State==Phase.Scan, pick=Game.State==Phase.Pick;
            Color tone=scan ? Teal : Amber;
            int top=406;
            string heading=scan ? "탐지할 전선" : pick ? $"전선 {Game.PicksLeft}가닥 선택" : "스킬 사용";
            string tip=scan ? "색이 있는 전선을 클릭하세요.\n탐지해도 끊어지지 않습니다." :
                pick ? "장치 가운데 색이 있는 전선을\n직접 클릭하세요." :
                Game.Hand.Count==0 ? "보유한 스킬이 없습니다.\n전선 선택을 눌러 시작하세요." :
                "스킬을 사용하거나 바로\n전선 선택으로 넘어가세요.";
            int known=0;
            for(int i=0;i<6;i++) if(Game.Known[i]) known++;
            top-=known*29;
            Box(968,top,282,163+known*29,Panel); Block(968,top,282,163+known*29);
            Label(988,top+15,scan ? "탐지 모드" : pick ? "선택 단계" : "준비 단계",tone);
            Text(988,top+39,255,43,heading,25,Paper,0,true);
            Text(988,top+89,255,54,tip,16,Muted);
            int n=0;
            for(int i=0;i<6;i++) if(Game.Known[i])
            {
                int y=top+134+29*n++;
                Text(988,y,133,28,$"탐지    {i+1}  {WireLabels[i]}",16,Paper);
                Text(1116,y,112,28,Game.Danger[i] ? "!   위험" : "✓   안전",16,Game.Danger[i] ? Red : Teal,2,true);
            }
            if(!scan && !pick && feedback!=null && Time.unscaledTime<feedbackEnd)
            {
                Box(918,top-44,332,36,Ink);
                Text(918,top-44,332,36,feedback,15,Teal,1,true);
            }
        }

        void DrawHand()
        {
            Box(30,594,1220,102,Panel);
            Block(30,594,1220,102);
            Box(30,594,4,102,Teal);
            Health(52,614,Game.Hp,Game.MaxHp,false);
            Box(272,612,1,65,Edge);
            for(int i=0;i<5;i++)
            {
                int slot=i, x=300+i*124;
                int id=i<Game.Hand.Count ? Game.Hand[i] : 0;
                bool active=Game.CanUse(slot);
                var r=new Rect(x,607,116,76);
                bool hot=id>0 && r.Contains(mouse);
                if(hot) tooltip=id;
                if(active) controls.Add((r,()=>UseSkill(slot)));
                bool armed=i==focusSkill && Game.State==Phase.Scan;
                Box(x,607,116,76,hot && active ? Hex(0x3c3529) : Hex(0x152022,.88f));
                Border(x,607,116,76,armed ? Teal : hot && active ? Amber : Edge);
                if(id==0)
                {
                    Box(x+50,644,16,2,Dim);
                    continue;
                }
                Color c=armed ? Teal : active ? Amber : Muted;
                Text(x+7,609,35,19,$"{id:00}",12,c,0,true);
                Image(icons[id],x+44,616,28,28,c);
                Text(x,647,116,30,Skills[id],16,active ? Paper : Muted,1,true);
            }
            if(Game.State==Phase.Pick)
            {
                Stripes(985,637,4,Amber);
                Text(1030,611,201,68,$"남은 선택   {Game.PicksLeft}개",20,Amber,1,true);
            }
            else if(Game.State==Phase.Scan)
                Button(970,615,256,60,"탐지 취소",()=>{Game.CancelScan();focusSkill=-1;feedback=null;});
            else Button(970,615,256,60,"전선 선택",()=>{feedback=null;Game.BeginPick();Inspect(true);},true);
        }

        void DrawMarks()
        {
            for(int id=0;id<6;id++)
            {
                bool mine=Game.PlayerPicks.Contains(id);
                bool cut=mine || Game.EnemyPicks.Contains(id);
                if(!cut && !Game.Known[id]) continue;
                var p=Project(cut ? device.CutPoint(id,mine) : device.anchors[id]);
                Color c=cut ? (mine ? Teal : Red) : (Game.Danger[id] ? Red : Teal);
                if(cut)
                {
                    Box(p.x-9,p.y-9,18,18,Ink);
                    Line(p.x-5,p.y-5,p.x+5,p.y+5,2.5f,c);
                    Line(p.x-5,p.y+5,p.x+5,p.y-5,2.5f,c);
                    // Distinct square and double bar identify the two owners without revealing risk.
                    if(mine) Box(p.x-8,p.y-13,16,2,c);
                    else {Box(p.x-8,p.y+11,16,2,c); Box(p.x-8,p.y+15,16,2,c);}
                }
                else
                {
                    Border(p.x-7,p.y-7,15,15,c);
                    Border(p.x-8,p.y-8,17,17,Ink);
                }
            }
        }

        void Summary(bool player)
        {
            IList<int> wires=player ? Game.PlayerPicks : Game.EnemyPicks;
            int hit=player ? Game.PlayerHit : Game.EnemyHit;
            int delta=player ? Game.PlayerDelta : Game.EnemyDelta;
            int effect=player ? Game.PlayerEffect : Game.EnemyEffect;
            float x=player ? 30 : 954;
            Color c=player ? Teal : Red;
            Box(x,273,296,253,Panel);
            Label(x+20,292,player ? "내 선택" : "상대 선택",c);
            if(wires.Count==0) Text(x+20,331,250,32,Game.End==Outcome.Overdose ? "선택 종료" : "건너뛰기",18,Muted);
            for(int j=0;j<wires.Count;j++)
            {
                int id=wires[j];
                int y=326+j*35;
                Text(x+20,y,155,33,$"{id+1}번   {WireLabels[id]}",18,Paper,0,true);
                Text(x+171,y,105,33,Game.Danger[id] ? "!  위험" : "✓  안전",17,Game.Danger[id] ? Red : Teal,2,true);
            }
            Box(x+20,407,256,1,Edge);
            Text(x+20,415,254,29,"전선 피해",15,Muted);
            Text(x+176,415,100,29,hit.ToString(),16,Paper,2,true);
            Text(x+20,448,260,28,"스킬 반영",15,Muted);
            Text(x+165,448,111,28,effect>0 ? $"회복 +{effect}" : effect==0 ? "0" : $"피해 {effect}",16,Paper,2,true);
            Text(x+20,479,170,32,"목숨 변화",18,Paper,0,true);
            Text(x+173,479,103,32,delta>0 ? $"+{delta}" : delta.ToString(),21,delta<0 ? Red : delta>0 ? Teal : Paper,2,true);
        }

        void DrawResults()
        {
            string title=Game.End switch {
                Outcome.Loss => "게임 오버", Outcome.Overdose => "약물 과다복용",
                Outcome.Clear => "최종 클리어", Outcome.RoundWin => "라운드 승리",
                Outcome.StageWin => "스테이지 승리", _ => "턴 결과"
            };
            Color c=Game.End==Outcome.Loss || Game.End==Outcome.Overdose ? Red : Amber;
            Box(30,147,296,102,Panel);
            Text(49,155,264,48,title,27,c,0,true);
            string subtitle=Game.End switch {
                Outcome.Loss => Game.EnemyHp<=0 ? "동시 사망으로 패배했습니다." : "목숨을 모두 잃었습니다.",
                Outcome.Overdose => "최대 목숨이 0이 되었습니다.",
                Outcome.RoundWin => $"{Game.Round+1}라운드부터 자동 저장됨",
                Outcome.StageWin => $"{Game.Stage+1}스테이지부터 자동 저장됨",
                Outcome.Clear => "30라운드 연속 승리",
                _ => $"전선당 피해 {Game.Damage}   /   최초 위험 {Game.InitialDanger}개"
            };
            Text(49,205,263,28,subtitle,16,Muted);
            if(Game.End==Outcome.Overdose)
            {
                Box(30,265,296,102,Panel);
                Text(50,275,250,36,"최대 목숨    1 → 0",20,Red,0,true);
                Text(50,313,260,40,"전선을 고르기 전에 종료됐습니다.",15,Muted);
            }
            else { Summary(true); Summary(false); }
            if(Terminal)
            {
                Box(954,540,296,38,Panel);
                Text(963,540,278,38,"최고 도달    "+Best,15,Paper,1,true);
            }
            Box(30,594,1220,102,Panel);
            Health(52,614,Game.Hp,Game.MaxHp,false);
            Box(272,612,1,65,Edge);
            Text(301,605,450,31,$"획득 스킬   {Game.Gained.Count}개"+(Game.End!=Outcome.Continue ? "    /    라운드 종료로 소멸" : ""),15,Muted);
            for(int i=0;i<Game.Gained.Count;i++)
            {
                int id=Game.Gained[i],x=301+i*186;
                Image(icons[id],x,646,28,28,Amber);
                Text(x+40,638,140,39,Skills[id],19,Paper,0,true);
                if(new Rect(x,638,175,40).Contains(mouse)) tooltip=id;
            }
            if(Game.Gained.Count==0) Text(301,638,480,39,"획득한 스킬이 없습니다",17,Paper);
            if(Terminal)
            {
                Button(771,615,180,60,"메인 메뉴",MainMenu);
                Button(970,615,256,60,"재시작",()=>StartChallenge(false),true);
            }
            else
            {
                string label=Game.End==Outcome.StageWin ? "다음 스테이지" : Game.End==Outcome.RoundWin ?
                    "다음 라운드" : Game.Hand.Count>5 ? "스킬 정리" : "다음 턴";
                Button(970,615,256,60,label,Advance,true);
            }
        }
    }
}

