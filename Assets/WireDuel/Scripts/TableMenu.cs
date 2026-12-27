using UnityEngine;

namespace WireDuel
{
    public sealed partial class DuelTable
    {
        string Best => Save.BestStage==0 ? "기록 없음" : $"{Save.BestStage}스테이지   {Save.BestRound}라운드";

        void DrawMenu()
        {
            Backdrop(true);
            const float x=66,w=310;
            Stripes(x+3,80,5,Amber);
            Text(x+56,70,300,28,"전선 절단 대결",16,Paper,0,true);
            Text(x-4,91,350,113,"WIRE",119,Paper,0,false,display);
            Text(x-4,183,350,113,"DUEL",119,Amber,0,false,display);
            Box(x,309,w,1,Edge);
            Button(x,340,w,56,"새 게임",()=>{
                if(Save.HasSave) modal=Overlay.Replace; else StartChallenge(false);
            },true);
            string resume=Save.HasSave ? $"이어하기     {Save.Stage} – {Save.Round}" : "이어하기";
            Button(x,407,w,56,resume,()=>StartChallenge(true),false,Save.HasSave);
            Button(x,474,151,48,"게임 방법",OpenGuide,false,true,16);
            Button(x+159,474,151,48,"종료",Quit,false,true,16);
            Box(x,552,w,1,Edge);
            Text(x,563,100,30,"최고 도달",15,Muted);
            Text(x+95,563,w-95,30,Best,15,Paper,2,true);
        }

        void DrawConfirm()
        {
            bool leave=modal==Overlay.Leave;
            Cover(.68f);
            Box(365,222,550,276,Panel);
            Border(365,222,550,276,Edge);
            Stripes(400,254,4,Amber);
            Text(400,277,480,48,leave ? "메인 메뉴로 돌아갈까요?" : "새 도전을 시작할까요?",27,Paper,0,true);
            string progress=$"{Save.Stage}스테이지 {Save.Round}라운드";
            Text(400,336,480,48,leave ? $"이어하기를 누르면 {progress} 시작으로 돌아갑니다." :
                $"현재 저장된 {progress} 진행은 사라집니다.\n최고 도달 기록은 유지됩니다.",16,Muted);
            Button(401,412,224,50,"취소",()=>modal=Overlay.None);
            Button(643,412,235,50,leave ? "메인 메뉴" : "새 게임",()=>{
                if(leave) MainMenu(); else StartChallenge(false);
            },true);
        }
        void OpenGuide() { guidePage=0; modal=Overlay.Guide; }

        void DrawGuide()
        {
            Cover(.75f);
            Box(192,68,896,584,Panel);
            Border(192,68,896,584,Edge);
            Text(230,90,500,50,guidePage==0 ? "게임 방법" : "스킬 안내",29,Paper,0,true);
            Text(822,96,225,40,$"0{guidePage+1}  /  03",17,Amber,2,true);
            Box(230,150,820,1,Edge);
            string[] titles={"내 차례","전선 선택","동시 판정","스킬 획득","도전 기록"};
            string[] tips={
                "보유한 스킬에 마우스를 올려 효과를 확인하고 클릭해 사용하세요.\n첫 턴에는 스킬이 없습니다. 준비되면 ‘전선 선택’을 누르세요.",
                "폭탄을 클릭해 확대하고 선택 단계에서 색이 있는 전선을 직접 클릭하세요.\n상대는 남은 전선 중에서 고릅니다. 위험한 위치는 매 턴 달라집니다.",
                "위험 전선 한 가닥마다 일반 1, 강화 2, 핵 3의 피해를 받습니다.\n상대의 목숨이 먼저 0이 되면 승리합니다. 동시에 0이 되면 패배합니다.",
                "직접 고른 전선마다 스킬 한 개를 받습니다. 최대 다섯 개를 보유할 수 있습니다.\n라운드가 끝나면 스킬은 사라지고 다음 라운드는 최대 목숨으로 시작합니다.",
                "스테이지마다 세 라운드를 모두 이기세요. 10스테이지에서 승리하면 최종 클리어입니다.\n라운드 시작마다 자동 저장됩니다. 한 번이라도 패배하면 처음부터 다시 도전합니다."
            };
            for(int i=0;i<5;i++)
            {
                int y=166+75*i;
                if(guidePage==0)
                {
                    Text(230,y,140,56,titles[i],18,Amber,0,true);
                    Text(370,y,686,56,tips[i],16,Paper);
                }
                else
                {
                    int id=(guidePage-1)*5+i+1;
                    Image(icons[id],230,y+14,30,30,Amber);
                    Text(275,y,154,56,$"{id:00}   {Skills[id]}",17,Amber,0,true);
                    Text(443,y,605,56,Descriptions[id],16,Paper);
                }
            }
            Box(230,548,820,1,Edge);
            Button(230,570,166,52,"닫기",()=>modal=Overlay.None);
            Button(696,570,164,52,"이전",()=>guidePage--,false,guidePage>0);
            Button(875,570,175,52,guidePage==2 ? "완료" : "다음",()=>{
                if(guidePage==2) modal=Overlay.None; else guidePage++;
            },true);
        }

        void DrawDiscard()
        {
            controls.Clear();
            tooltip=0;
            Cover(.73f);
            int count=Game.Hand.Count;
            int need=count-Duel.HandLimit;
            Box(84,152,1112,421,Panel); Border(84,152,1112,421,Edge);
            Text(132,184,620,42,"스킬 보관 한도 초과",29,Paper,0,true);
            Text(136,228,780,30,$"현재 {count}개를 보유하고 있습니다. 버릴 스킬 {need}개를 선택하세요.",17,Muted);
            Text(956,188,190,44,$"선택   {discard.Count} / {need}",20,Amber,2,true);
            for(int i=0;i<count;i++)
            {
                int slot=i, skill=Game.Hand[i];
                float x=640+(i-(count-1)*.5f)*144-65;
                bool chosen=discard.Contains(i);
                bool fresh=i>=count-Game.Gained.Count;
                var r=new Rect(x,280,130,148);
                bool over=r.Contains(mouse);
                if(over) tooltip=skill;
                controls.Add((r,()=>{
                    if(!discard.Remove(slot) && discard.Count<need) discard.Add(slot);
                }));
                Box(x,280,130,148,chosen ? Hex(0x482423) : ButtonFace);
                Border(x,280,130,148,chosen ? Red : over ? Amber : Edge);
                Text(x,288,130,23,chosen ? "버리기" : fresh ? "새로 획득" : $"보유 {i+1}",14,chosen ? Red : fresh ? Teal : Muted,1,true);
                Image(icons[skill],x+45,322,40,40,chosen ? Red : Amber);
                Text(x,372,130,40,Skills[skill],18,Paper,1,true);
            }
            Button(500,476,280,55,"선택한 스킬 버리기",()=>{
                Session.Discard(discard);
                Inspect(false);
                discard.Clear();
            },true,discard.Count==need,17);
        }

        void DrawTooltip()
        {
            float x=Mathf.Clamp(mouse.x-180,18,Width-480);
            float y=mouse.y>270 ? mouse.y-161 : mouse.y+24;
            if(Game.State==Phase.Discard) { x=409; y=14; }
            Box(x,y,462,128,Ink);
            Border(x,y,462,128,Edge);
            Box(x,y,4,128,Amber);
            Image(icons[tooltip],x+22,y+16,25,25,Amber);
            string suffix=tooltip==3 && Game.JamUsed && Game.State!=Phase.Discard ? "   ·   이번 턴 사용 완료" : "";
            Text(x+60,y+12,390,32,$"{tooltip:00}   {Skills[tooltip]}"+suffix,18,Amber,0,true);
            Text(x+22,y+49,432,64,Descriptions[tooltip],16,Paper);
        }
    }
}
