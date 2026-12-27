#if UNITY_EDITOR || WIRE_DUEL_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace WireDuel
{
    /// <summary>Opt-in playback in the Editor or a dedicated QA player. No native mouse or player saves.</summary>
    [DefaultExecutionOrder(-22000)]
    public sealed class PlayChecks : MonoBehaviour
    {
        static string Folder
        {
            get
            {
                var dir = Directory.GetParent(Application.dataPath);
                while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets", "WireDuel")))
                    dir = dir.Parent;
                return Path.Combine(dir?.FullName ?? Directory.GetCurrentDirectory(), "Logs", "WireQA");
            }
        }

        public static bool Requested =>
#if UNITY_EDITOR
            File.Exists(Path.Combine(Folder, "play.request"));
#else
            Environment.GetCommandLineArgs().Contains("-wireQA");
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!Requested) return;
#if UNITY_EDITOR
            File.Delete(Path.Combine(Folder, "play.request"));
#endif
            new GameObject("Wire Duel playback checks").AddComponent<PlayChecks>();
        }

        DuelTable table;
        Duel Game => table.Session.Game;
        DuelSave Save => table.Session.Save;
        Mouse mouse;
        string folder, resolution, log;
        MaterialPropertyBlock block;
        bool previousBackground;

        // A physical mouse moving outside the game should not displace the test device.
        void Update() { if (mouse != null) mouse.MakeCurrent(); }

        void OnDestroy()
        {
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            Application.runInBackground = previousBackground;
        }

        void Record(string line) => File.AppendAllText(log, line + Environment.NewLine);

        void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            Record("OK " + message);
        }

        IEnumerator Start()
        {
            // Native-backed objects must be constructed on the main thread after scene load.
            block = new MaterialPropertyBlock();
            previousBackground = Application.runInBackground;
            Application.runInBackground = true;
            yield return null;
            folder = Folder;
            Directory.CreateDirectory(folder);
            resolution = Screen.width + "x" + Screen.height;
            log = Path.Combine(folder, "play-" + resolution + ".log");
            File.WriteAllText(log, "START " + resolution + " " + Application.platform + Environment.NewLine);

            // Unroll nested enumerators to catch and record a failed assertion at any depth.
            var stack = new Stack<IEnumerator>();
            stack.Push(Play());
            Exception failure = null;
            while (stack.Count > 0)
            {
                object instruction;
                try
                {
                    var it = stack.Peek();
                    if (!it.MoveNext()) { stack.Pop(); continue; }
                    instruction = it.Current;
                    if (instruction is IEnumerator child) { stack.Push(child); continue; }
                }
                catch (Exception ex) { failure = ex; break; }
                yield return instruction;
            }
            if (failure == null)
            {
                Record("PASS " + resolution);
                Debug.Log("Wire Duel playback PASS " + resolution);
            }
            else
            {
                Record("FAIL " + failure);
                if (table && table.Session != null)
                    Record($"menu={table.Menu} state={Game.State} turn={Game.Turn} hover={table.HoverWire} mouse={mouse?.position.ReadValue()}");
                Debug.LogException(failure);
                yield return Shot("failure");
            }
            Destroy(gameObject);
#if !UNITY_EDITOR
            Application.Quit(failure == null ? 0 : 1);
#endif
        }

        static Vector2 Ui(float x, float y)
        {
            float s = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            return new Vector2(Screen.width * .5f + (x - 640) * s, Screen.height * .5f + (360 - y) * s);
        }

        Vector2 Wire(int id) => table.view.WorldToScreenPoint(table.device.anchors[id]);

        IEnumerator Pointer(Vector2 point, bool click = true)
        {
            var state = new MouseState { position = point };
            InputSystem.QueueStateEvent(mouse, state);
            yield return null;
            yield return null;
            if (!click) yield break;
            bool previousZoom = table.Zoomed;
            double pressed = Time.realtimeSinceStartupAsDouble;
            InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left, false));
            yield return null;
            yield return null;
            // Let both the camera and the last painted controls settle before projecting another anchor.
            if (previousZoom != table.Zoomed || table.Moving)
            {
                while (table.Moving || Time.realtimeSinceStartupAsDouble - pressed < .55)
                {
                    if (Time.realtimeSinceStartupAsDouble - pressed > 5)
                        throw new TimeoutException("Camera did not settle after click at " + point);
                    yield return null;
                }
                yield return null;
            }
        }

        IEnumerator MainButton() => Pointer(Ui(1110, 643));
        IEnumerator Slot(int i = 0, bool click = true) => Pointer(Ui(358 + i * 124, 650), click);

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D image = null;
            try
            {
                image = ScreenCapture.CaptureScreenshotAsTexture();
                if (!image) throw new InvalidOperationException("No rendered frame for " + name + ". Check window visibility.");
                File.WriteAllBytes(Path.Combine(folder, resolution + "-" + name + ".png"), image.EncodeToPNG());
                Record("PNG " + name);
            }
            catch (Exception ex) when (name == "failure")
            {
                Record("Failure screenshot unavailable: " + ex.Message);
            }
            finally { if (image) Destroy(image); }
            yield return null;
        }

        void Equip(params int[] skills)
        {
            Game.Hand.Clear();
            foreach (int skill in skills) Game.Hand.Add(skill);
        }

        bool MaterialsMatch()
        {
            var renderer = table.device.surface;
            var materials = renderer.sharedMaterials;
            for (int slot = 0; slot < materials.Length; ++slot)
            {
                int id = Array.IndexOf(WireDevice.Names, materials[slot].name);
                renderer.GetPropertyBlock(block, slot);
                bool cut = Game.PlayerPicks.Contains(id) || Game.EnemyPicks.Contains(id);
                bool lit = table.HoverWire == id && id >= 0 && !cut;
                if (block.isEmpty != (!cut && !lit)) return false;
                if (lit && block.GetColor("_EmissionColor").maxColorComponent < .01f) return false;
                if (cut && block.GetColor("_EmissionColor").maxColorComponent > .01f) return false;
            }
            return true;
        }

        // Find actual overlapping wire surfaces from this camera, without reading or changing mesh data.
        int FindCrossing(out Vector2 pixel)
        {
            var d = table.device;
            var a = Ui(465, 270);
            var b = Ui(850, 590);
            int step = Mathf.Max(1, Mathf.FloorToInt(Screen.height / 720f));
            for (int y = (int)b.y; y < a.y; y += step)
            for (int x = (int)a.x; x < b.x; x += step)
            {
                var ray = table.view.ScreenPointToRay(new Vector2(x,y));
                int front = d.Hit(ray, out Vector3 hit);
                if (front < 0) continue;
                int back = d.Hit(new Ray(hit + ray.direction * .001f, ray.direction), out _);
                if (back >= 0 && front != back)
                {
                    pixel = new Vector2(x,y);
                    Record($"Overlap {pixel}, front={front}, behind={back}");
                    return front;
                }
            }
            pixel = Wire(3);
            Record("SKIP overlap-specific ray (no projected crossing found), using anchor 3.");
            return 3;
        }

        IEnumerator Play()
        {
            table = FindAnyObjectByType<DuelTable>();
            mouse = InputSystem.AddDevice<Mouse>();
            yield return new WaitForSecondsRealtime(.85f);
            yield return Pointer(Ui(42, 60), false);
            Require(table && table.Menu && table.device && table.view && table.device.anchors.Length == 6, "Menu and scene references");
            yield return Shot("menu");
            yield return Pointer(Ui(150, 498));
            yield return Shot("help");
            yield return Pointer(Ui(950, 600));
            yield return Shot("help-skills-1");
            yield return Pointer(Ui(950, 600));
            yield return Shot("help-skills-2");
            yield return Pointer(Ui(300, 600));
            Require(table.Menu, "16 Return from guide");
            bool replace = Save.HasSave;
            yield return Pointer(Ui(220, 368));
            if (replace) yield return Pointer(Ui(760, 438));
            Require(!table.Menu && !table.Zoomed && Game.Hp == 10 && Game.EnemyHp == 10 && Game.Hand.Count == 0 && Save.HasSave, "16 New game in overview");
            yield return Shot("start");
            float projected = Vector2.Distance(Wire(0), Wire(4));
            yield return Pointer(Wire(0));
            Require(table.Zoomed && !table.Moving && Game.State == Phase.Skills && Game.PlayerPicks.Count == 0 &&
                Vector2.Distance(Wire(0), Wire(4)) > projected, "17 Device zooms in without a cut");
            yield return Pointer(Ui(440, 115), false);
            yield return Shot("close-up");
            yield return Pointer(Ui(855, 45));
            Require(!table.Zoomed && Game.PlayerPicks.Count == 0, "17 Zoom out");
            yield return Pointer(Wire(0));
            Require(table.Zoomed && Game.PlayerPicks.Count == 0 && !Game.Known.Any(x => x), "17 Zoom in again without selecting or scanning");

            Equip(1, 8, 2, 6, 9);
            yield return Slot(0, false);
            yield return Shot("tooltip");
            yield return Slot();
            Require(Game.State == Phase.Scan && Game.Hand.Count == 5 && !Game.Known.Any(x => x), "18 Scan armed, no click through");
            yield return MainButton();
            Require(Game.State == Phase.Skills && Game.Hand.Count == 5, "18 Cancel free");
            yield return Slot();
            yield return Pointer(Wire(0), false);
            yield return Shot("scan");
            yield return Pointer(Wire(0));
            Require(Game.Known[0] && Game.PlayerPicks.Count == 0 && Game.Hand.Count == 4 && MaterialsMatch(), "18 Scan without cut");
            int initial = Game.InitialDanger;
            bool danger = Game.Danger[0];
            yield return Slot();
            Require(Game.Known[0] && Game.Danger[0] != danger && Game.InitialDanger == initial, "18 Known wire follows inversion");
            yield return Shot("inverted");
            yield return Slot();
            Require(Game.State == Phase.Pick && Game.PicksLeft == 2 && Game.Hand.Count == 2, "17 Double pick");

            for (int i = 0; i < 6; i++)
            {
                yield return Pointer(Wire(i), false);
                Require(table.HoverWire == i && MaterialsMatch(), $"19 Hover {WireDevice.Names[i]} at {Wire(i)}");
                if (i == 2) yield return Shot("hover");
            }
            Vector2 center = table.view.WorldToScreenPoint(table.device.surface.bounds.center);
            bool found = false;
            for (int i = 0; i < 8; ++i)
            {
                var ray = table.view.ScreenPointToRay(center);
                if (table.device.target.Raycast(ray, out _, 40) && table.device.Hit(ray, out _) < 0) { found = true; break; }
                center += Vector2.up * (Screen.height / 60f);
            }
            Require(found, "19 Gray center located");
            yield return Pointer(center);
            Require(table.HoverWire == -1 && Game.PicksLeft == 2 && MaterialsMatch(), "19 Body ignored");
            yield return Slot();
            Require(Game.Hand.Count == 2 && Game.PicksLeft == 2 && !Game.Absorb, "20 Skill UI cannot pick a wire in pick phase");
            int first = FindCrossing(out Vector2 point);
            yield return Pointer(point);
            Require(Game.PicksLeft == 1 && Game.PlayerPicks.Single() == first && Game.EnemyPicks.Count == 0 &&
                Game.Hp == 10 && Game.Gained.Count == 0 && MaterialsMatch(), "17/20 Single visible cut, no early result");
            yield return Shot("first-cut");
            yield return Pointer(point);
            Require(Game.PicksLeft == 1 && Game.PlayerPicks.Count == 1, "17 Duplicate click ignored");
            yield return Pointer(Wire((first + 1) % 6));
            Require(Game.State == Phase.Result && Game.Gained.Count == 2 && Game.PlayerPicks.Union(Game.EnemyPicks).Count() == 3 &&
                MaterialsMatch(), "17 Both sides committed once");
            yield return Shot("result");
            yield return Pointer(Wire((first + 2) % 6));
            Require(Game.State == Phase.Result && Game.PlayerPicks.Count == 2 && Game.Gained.Count == 2 && Game.Turn == 1, "20 Result blocks clicks");
            yield return MainButton();
            Require(!table.Zoomed && Game.Turn == 2 && Game.State == Phase.Skills && !Game.Known.Any(x => x) && !Game.Inverted &&
                Game.PlayerPicks.Count + Game.EnemyPicks.Count == 0 && MaterialsMatch(), "18 Reset all wire states");
            yield return Shot("reset");

            Equip(1);
            yield return Slot();
            Require(table.Zoomed && Game.State == Phase.Scan && Game.PlayerPicks.Count == 0, "18 Scan auto-zoom");
            yield return MainButton();
            Equip(2, 4, 4, 6, 7);
            Array.Clear(Game.Danger, 0, 6);
            yield return Slot();
            yield return Pointer(Wire(0));
            yield return Pointer(Wire(5));
            Require(Game.Hand.Count == 6 && Game.End == Outcome.Continue, "16 Overflow");
            yield return MainButton();
            yield return Pointer(Ui(640, 504));
            Require(Game.State == Phase.Discard && Game.Hand.Count == 6, "16 Discard requires selection");
            var kept = Game.Hand.Take(5).ToArray();
            yield return Pointer(Ui(640 + 2.5f * 144, 350));
            yield return Shot("discard");
            yield return Pointer(Ui(640, 504));
            Require(!table.Zoomed && Game.State == Phase.Skills && Game.Hand.SequenceEqual(kept) && Game.Turn == 3, "16 Discard newest slot, overview");

            for (int i = 0; i < 6; i++)
            {
                Equip();
                Array.Clear(Game.Danger, 0, 6);
                yield return MainButton();
                Require(table.Zoomed && Game.State == Phase.Pick && Game.PicksLeft == 1, "17 Pick auto-zoom");
                yield return Pointer(Wire(i));
                Require(Game.State == Phase.Result && Game.PlayerPicks.Single() == i && !Game.EnemyPicks.Contains(i)
                    && MaterialsMatch(), $"19 Click {WireDevice.Names[i]}");
                yield return MainButton();
                Require(!table.Zoomed, "17 Next turn in overview");
            }

            Game.Start(1, 1, 9);
            Game.Danger[2] = true;
            yield return MainButton();
            Require(Game.State == Phase.Pick && Game.PicksLeft == 1, "16 Single selection");
            yield return Pointer(Wire(2));
            Require(Game.End == Outcome.Loss && !Save.HasSave, "16 Loss");
            yield return Shot("loss");
            yield return MainButton();
            Require(!table.Zoomed && Game.Hp == 10 && Game.Turn == 1 && Game.Penalty == 0 && Save.HasSave, "16 Restart in overview");
            Game.Start(1, 1, 9);
            Equip(5);
            yield return Slot();
            Require(Game.End == Outcome.Overdose && Game.EnemyPicks.Count == 0 && !Save.HasSave, "16 Special ending");
            yield return Shot("overdose");
            yield return Pointer(Ui(867, 643));
            Require(table.Menu, "16 Return to menu");
            Save.Checkpoint(1, 3, 0);
            yield return Pointer(Ui(220, 438));
            Require(!table.Menu && Game.Round == 3 && Game.Hp == 10, "16 Continue from checkpoint");
            yield return Win();
            Require(Game.End == Outcome.StageWin && Save.Stage == 2 && Save.Round == 1, "16 Stage checkpoint before next click");
            yield return Shot("stage-win");
            yield return MainButton();
            Require(!table.Zoomed && Game.Stage == 2 && Game.Hp == 11 && Game.EnemyHp == 15, "16 Next stage in overview");
            yield return Pointer(Ui(209, 554));
            Require(!table.Menu && Save.Stage == 2, "16 Leave confirmation keeps game");
            yield return Shot("leave");
            yield return Pointer(Ui(760, 438));
            Require(table.Menu && Save.Stage == 2, "16 Leave to menu");
            yield return Pointer(Ui(220, 368));
            Require(table.Menu && Save.Stage == 2, "16 Overwrite confirmation protects checkpoint");
            yield return Shot("overwrite");
            yield return Pointer(Ui(493, 438));
            yield return Pointer(Ui(220, 438));
            Require(!table.Menu && !table.Zoomed && Game.Stage == 2 && Game.Hp == 11, "16 Cancel overwrite and continue");
            Save.Checkpoint(10, 3, 0);
            Game.Start(10, 3);
            Require(Game.EnemyHp == 55, "16 Maximum enemy hearts");
            yield return Shot("stage-10");
            yield return Win();
            Require(Game.End == Outcome.Clear && !Save.HasSave && Save.BestStage == 10 && Save.BestRound == 3, "16 Clear");
            yield return Shot("clear");
            yield return MainButton();
            Require(Game.Stage == 1 && Game.Round == 1 && Save.BestStage == 10, "16 Restart keeps best");
        }

        IEnumerator Win()
        {
            Equip(7, 10, 10, 10, 4);
            Array.Fill(Game.Danger, true);
            for (int i = 0; i < 5; ++i) yield return Slot();
        }
    }
}
#endif

