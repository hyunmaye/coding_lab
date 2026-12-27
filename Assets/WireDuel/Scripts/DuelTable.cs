using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WireDuel
{
    [DisallowMultipleComponent]
    public sealed partial class DuelTable : MonoBehaviour
    {
        public Camera view;
        public WireDevice device;
        public Font regular, bold, display;
        public DuelSession Session { get; private set; }
        public bool Menu { get; private set; } = true;
        public int HoverWire { get; private set; } = -1;
        Duel Game => Session.Game;
        DuelSave Save => Session.Save;
        const int Width=1280, Height=720;
        enum Overlay { None, Replace, Leave, Guide }
        Overlay modal;
        Vector2 mouse;
        float scale;
        Vector2 origin;
        readonly List<int> discard = new();
        readonly List<(Rect area, Action click)> controls = new();
        int tooltip;
        string feedback;
        float feedbackEnd;
        int guidePage;
        int lastTurn;
        int focusSkill = -1;
        static readonly string[] Skills =
        {
            "", "탐지", "이중 선택", "교란", "건너뛰기", "회복", "흡수", "핵 변환", "전체 반전", "전가", "증폭"
        };
        static readonly string[] Descriptions =
        {
            "", "전선 한 가닥의 위험 여부를 확인합니다.\n대상을 고르기 전에는 취소할 수 있습니다.",
            "즉시 서로 다른 전선 두 가닥을 고릅니다.\n두 번째 선택 후 한꺼번에 판정합니다.",
            "50% 확률로 상대가 두 가닥을 고릅니다.\n성공 여부와 관계없이 턴마다 한 번만 사용합니다.",
            "전선을 고르지 않고 상대만 선택합니다.\n이번 턴에는 스킬을 얻지 못합니다.",
            "도전이 끝날 때까지 최대 목숨이 1 줄고 3 회복합니다.\n최대 목숨이 0이 되면 즉시 패배합니다.",
            "이번 턴 내 피해를 회복으로 바꿉니다.\n전가와 함께 쓰면 상대가 회복합니다.",
            "이번 폭탄을 핵으로 바꿉니다. 기본 피해는 3입니다.\n전선 배치와 증폭 배율은 유지됩니다.",
            "모든 전선의 안전과 위험을 뒤바꿉니다.\n최초 위험 수는 그대로이며 탐지 결과는 갱신됩니다.",
            "이번 턴에 내가 받을 피해를 상대에게 넘깁니다.\n흡수와 함께 쓰면 상대가 회복합니다.",
            "이번 턴 양쪽의 전선 피해가 3배가 됩니다.\n여러 번 쓰면 배율이 3, 9, 27, 81, 243으로 늘어납니다."
        };
        static readonly string[] WireLabels = { "빨강", "노랑", "파랑", "초록", "보라", "주황" };

        void Awake()
        {
            string dir=Path.Combine(Application.persistentDataPath,"WireDuel3D");
#if UNITY_EDITOR || WIRE_DUEL_QA
            if (PlayChecks.Requested) dir=Path.Combine(Path.GetTempPath(),"WireDuel-Play-"+Guid.NewGuid().ToString("N"));
#endif
            Session=new DuelSession(dir);
            Application.targetFrameRate=90;
            BuildArt();
            Layout();
            device.Display(null,-1);
        }

        void Layout()
        {
            scale=Mathf.Max(.01f,Mathf.Min(Screen.width/(float)Width,Screen.height/(float)Height));
            origin=new Vector2((Screen.width-scale*Width)/2,(Screen.height-scale*Height)/2);
            float aspect=Screen.width / (float)Mathf.Max(1,Screen.height);
            zoom=Mathf.MoveTowards(zoom,Zoomed ? 1 : 0,Time.unscaledDeltaTime/.43f);
            Frame(view,device.transform.position,zoom,aspect);
        }

        // Each click is consumed exactly once, against the controls actually painted last frame.
        // All pointer input, including the overlay, comes from the new Input System.
        void Update()
        {
            Layout();
            var pointer=Mouse.current;
            HoverWire=-1;
            overDevice=false;
            Vector3 point=default;
            if (pointer!=null)
            {
                var pos=pointer.position.ReadValue();
                mouse=(new Vector2(pos.x,Screen.height-pos.y)-origin)/scale;
                bool down=pointer.leftButton.wasPressedThisFrame;
                bool blocked=false;
                for(int i=controls.Count-1;i>=0;i--)
                {
                    var h=controls[i];
                    if(!h.area.Contains(mouse)) continue;
                    blocked=true;
                    if(down && h.click!=null)
                    {
                        controls.Clear();
                        Sound(buttonClick,.44f);
                        h.click();
                    }
                    break;
                }
                if(!blocked && !Menu && !Moving && modal==Overlay.None &&
                    (Game.State==Phase.Pick || Game.State==Phase.Scan || Game.State==Phase.Skills))
                {
                    var ray=view.ScreenPointToRay(pos);
                    if(!Zoomed)
                    {
                        overDevice=device.target.Raycast(ray,out _,40);
                        if(overDevice && down) { Inspect(true); Sound(buttonClick,.55f); }
                    }
                    int id=Zoomed && !Moving ? device.Hit(ray,out point) : -1;
                    if(id>=0 && !Game.PlayerPicks.Contains(id) && !(Game.State==Phase.Scan && Game.Known[id]))
                    {
                        HoverWire=id;
                        if(down && Game.State!=Phase.Skills)
                        {
                            if(Game.State==Phase.Pick)
                            {
                                device.Mark(id,point);
                                Sound(snip,.92f);
                            }
                            else Sound(scanner,.17f);
                            Session.Wire(id);
                            Impact();
                            HoverWire=-1;
                            feedback=null;
                            focusSkill=-1;
                        }
                    }
                }
            }
            if (!Menu && Game.Turn!=lastTurn)
            {
                lastTurn=Game.Turn;
                feedback=null;
            }
            device.Display(Menu ? null : Game,HoverWire);
        }

        void StartChallenge(bool resume)
        {
            if(resume) Session.Resume(); else Session.NewGame();
            Menu=false;
            Inspect(false);
            modal=Overlay.None;
            feedback=null; focusSkill=-1;
            discard.Clear();
        }

        void MainMenu()
        {
            Menu=true;
            Inspect(false);
            modal=Overlay.None;
            discard.Clear();
            feedback=null; focusSkill=-1;
        }

        void UseSkill(int index)
        {
            if(!Game.CanUse(index)) return;
            int skill=Game.Hand[index];
            focusSkill=skill==1 ? index : -1;
            Session.Use(index);
            if(Game.State==Phase.Scan || Game.State==Phase.Pick) Inspect(true);
            Impact();
            feedback=skill switch
            {
                3 => Game.EnemyCount==2 ? "교란 성공  ·  상대가 두 가닥을 고릅니다" : "교란 실패  ·  상대가 한 가닥을 고릅니다",
                5 => "회복  ·  최대 목숨이 1 줄었습니다",
                8 => Game.Inverted ? "모든 전선의 상태가 반전됐습니다" : "원래 전선 상태로 돌아왔습니다",
                10 => $"증폭  ·  피해 ×{Game.Multiplier}",
                _ => Skills[skill]+" 사용"
            };
            feedbackEnd=Time.unscaledTime+2.3f;
        }

        void Advance()
        {
            discard.Clear();
            feedback=null;
            Session.Advance();
            if(Game.State!=Phase.Discard) Inspect(false);
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }

        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint || Session==null) return;
            controls.Clear();
            tooltip=0;
            Color original=GUI.color;
            GUI.color=Color.white;
            if(Menu) DrawMenu();
            else
            {
                DrawBattle();
                if(Game.State==Phase.Discard) DrawDiscard();
            }
            if(modal!=Overlay.None)
            {
                controls.Clear();
                tooltip=0;
                if(modal==Overlay.Guide) DrawGuide(); else DrawConfirm();
            }
            if(tooltip>0) DrawTooltip();
            if(!string.IsNullOrEmpty(Save.Error))
            {
                Box(405,3,470,28,Ink);
                Text(412,3,456,28,Save.Error,15,Red,1);
            }
            GUI.color=original;
        }

        Vector2 Project(Vector3 world)
        {
            var p=view.WorldToScreenPoint(world);
            return (new Vector2(p.x,Screen.height-p.y)-origin)/scale;
        }
    }
}
