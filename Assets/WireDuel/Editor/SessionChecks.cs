using System;
using System.IO;

namespace WireDuel
{
    /// <summary>Round transitions and saves in an isolated, disposable directory.</summary>
    public static class SessionChecks
    {
        // Normal bomb, danger at 0 and 1, first free wire for the opponent.
        sealed class FirstChoice : Random
        {
            public override int Next(int maxValue) => 0;
        }

        static void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("Session check failed: " + label);
        }

        static void Equip(DuelSession session, params int[] ids)
        {
            session.Game.Hand.Clear();
            foreach (int id in ids) session.Game.Hand.Add(id);
        }

        static void Pick(DuelSession session, int wire)
        {
            session.Game.BeginPick();
            session.Wire(wire);
            Check(session.Game.State == Phase.Result, "expected result");
        }

        static DuelSession Load(string dir)
        {
            var session = new DuelSession(dir, new FirstChoice());
            Check(session.Save.Error == "", "read failed");
            session.Resume();
            return session;
        }

        static void CheckStart(Duel d, int stage, int round, int penalty)
        {
            Check(d.Stage == stage && d.Round == round && d.Penalty == penalty &&
                  d.Turn == 1 && d.State == Phase.Skills && d.Hand.Count == 0 &&
                  d.Hp == 9 + stage - penalty && d.EnemyHp == 5 + 5 * stage, "round start");
        }

        static void CheckEnd(string dir, int stage, int round)
        {
            var session = Load(dir);
            Check(!session.Save.HasSave && session.Game.Stage == 0 &&
                  session.Save.BestStage == stage && session.Save.BestRound == round,
                  "terminal result cleared run and retained record");
        }

        static void CheckRecovery(string dir)
        {
            var session = Load(dir);
            session.NewGame();
            for (int turn = 0; turn < 2; ++turn)
            {
                Pick(session, 0);
                session.Advance();
            }
            Equip(session, 5, 7, 10, 10, 4);
            session.Use(0);
            Check(session.Game.Hp == 9 && session.Game.MaxHp == 9, "09 heal");
            CheckStart(Load(dir).Game, 1, 1, 0); // Mid-round progress is intentionally transient.
            for (int i = 0; i < 4; ++i) session.Use(0);
            Check(session.Game.End == Outcome.RoundWin, "09 skip victory");
            CheckStart(Load(dir).Game, 1, 2, 1);
            session.Advance();
            CheckStart(session.Game, 1, 2, 1);

            session.Save.Checkpoint(4, 2, 12);
            session = Load(dir);
            Equip(session, 5);
            session.Use(0);
            Check(session.Game.End == Outcome.Overdose && session.Game.EnemyPicks.Count == 0,
                  "10 no opponent action");
            CheckEnd(dir, 4, 2);

            session.NewGame();
            for (int turn = 1; turn <= 10; ++turn)
            {
                Pick(session, 0);
                session.Advance();
                if (session.Game.State == Phase.Discard) session.Discard(new[] { 5 });
            }
            Check(session.Game.End == Outcome.Loss && session.Game.EnemyHp == 0, "11 simultaneous loss");
            CheckEnd(dir, 4, 2);
            session.NewGame();
            CheckStart(Load(dir).Game, 1, 1, 0);
            Check(session.Save.BestStage == 4 && session.Save.BestRound == 2, "15 restart preserves best");

            Equip(session, 2, 5, 6, 7, 8);
            session.Use(0);
            session.Wire(0);
            session.Wire(0);
            Check(session.Game.PicksLeft == 1, "12 duplicate blocked");
            session.Wire(1);
            session.Advance();
            Check(session.Game.State == Phase.Discard, "12 manual discard required");
            session.Discard(new[] { 5 });
            Check(session.Game.Hand.Count == 5 && session.Game.Turn == 2, "12 overflow resolved");
            CheckStart(Load(dir).Game, 1, 1, 0);
        }

        static void CheckCampaign(string dir)
        {
            var session = Load(dir);
            session.NewGame();
            for (int stage = 1; stage <= 10; ++stage)
            for (int round = 1; round <= 3; ++round)
            {
                CheckStart(session.Game, stage, round, stage == 1 && round == 1 ? 0 : 1);
                if (stage == 1 && round == 1)
                {
                    Equip(session, 5);
                    session.Use(0);
                }
                Equip(session, 7, 10, 10, 10);
                for (int i = 0; i < 4; ++i) session.Use(0);
                Pick(session, 5);
                if (stage == 10 && round == 3)
                {
                    Check(session.Game.End == Outcome.Clear, "14 final victory");
                    CheckEnd(dir, 10, 3);
                    session.Advance();
                    Check(session.Game.Stage == 10 && session.Game.Round == 3, "14 final stop");
                    break;
                }
                // Reopen from disk while the victory screen is still visible.
                CheckStart(Load(dir).Game, round < 3 ? stage : stage + 1, round < 3 ? round + 1 : 1, 1);
                session.Advance();
            }
        }

        public static string Run()
        {
            string dir = Path.Combine(Path.GetTempPath(), "WireDuelSession-" + Guid.NewGuid().ToString("N"));
            try
            {
                CheckRecovery(dir);
                CheckCampaign(dir);
                return "09-15 PASS: session checkpoints before advance, all 30 rounds, three endings and restart.";
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
