using System;
using System.Collections.Generic;
using System.Linq;

namespace WireDuel
{
    /// <summary>Editor-only deterministic checks. No preferences, scenes or player files are changed.</summary>
    public static class RuleChecks
    {
        // Zeroes give a normal bomb, danger at 0 and 1, and the first available enemy pick.
        sealed class Rolls : Random
        {
            readonly Queue<int> queue;
            public Rolls(params int[] values) => queue = new Queue<int>(values);
            public override int Next(int maxValue)
            {
                int value = queue.Count == 0 ? 0 : queue.Dequeue();
                Check(value >= 0 && value < maxValue, "roll outside expected range");
                return value;
            }
        }

        static void Check(bool pass, string label)
        {
            if (!pass) throw new InvalidOperationException("Wire Duel: " + label);
        }

        static Duel Fresh(params int[] rolls)
        {
            var d = new Duel(new Rolls(rolls));
            d.Start();
            return d;
        }

        static void Equip(Duel d, params int[] skills)
        {
            d.Hand.Clear();
            foreach (int id in skills) d.Hand.Add(id);
        }

        static void Play(Duel d, int wire)
        {
            d.BeginPick();
            d.Wire(wire);
            Check(d.State == Phase.Result, "expected result");
        }

        static void Next(Duel d)
        {
            d.Advance();
            if (d.State == Phase.Discard) d.Discard(new[] { 0 });
            Check(d.State == Phase.Skills, "expected skills");
        }

        static void CheckBombs()
        {
            var d = Fresh();
            Check(d.Stage == 1 && d.Round == 1 && d.Turn == 1 && d.Hp == 10 && d.MaxHp == 10 &&
                  d.EnemyHp == 10 && d.EnemyMax == 10 && d.Hand.Count == 0 && d.Danger.Length == 6, "01 start");
            int[][] expected =
            {
                new[] { 60, 30, 10 }, new[] { 50, 35, 15 }, new[] { 40, 40, 20 },
                new[] { 30, 40, 30 }, new[] { 20, 40, 40 }
            };
            for (int stage = 1; stage <= 10; ++stage)
            {
                int[] counts = new int[3];
                for (int roll = 0; roll < 100; ++roll)
                {
                    d = new Duel(new Rolls(roll, roll % 4));
                    d.Start(stage);
                    ++counts[d.BaseDamage - 1];
                    Check(d.InitialDanger == 2 + roll % 4 && d.Danger.Count(x => x) == d.InitialDanger,
                          "02 distinct danger wires");
                }
                Check(counts.SequenceEqual(expected[(stage - 1) / 2]), "02 distribution " + stage);
            }
        }

        static void CheckPicks()
        {
            var d = Fresh(0, 0, 0, 0, 0, 3, 2, 9, 9);
            Equip(d, 3, 2, 4);
            d.Use(0);
            d.Use(0);
            d.Use(0);
            d.Wire(0);
            d.Wire(0);
            Check(d.PicksLeft == 1 && d.Hand.Single() == 4 && d.PlayerPicks.Count == 1 &&
                  d.EnemyPicks.Count == 0 && d.Hp == 10 && !d.Known.Any(x => x), "03 first pick stays hidden");
            d.Wire(5);
            d.Wire(3);
            d.BeginPick();
            d.Use(0);
            Check(d.PlayerPicks.Count == 2 && d.EnemyPicks.Count == 2 &&
                  d.PlayerPicks.Union(d.EnemyPicks).Count() == 4 && d.Hp == 9 &&
                  d.Gained.SequenceEqual(new[] { 10, 10 }) && d.Hand.Count == 3, "03 double vs double");
            d = Fresh();
            Equip(d, 3, 4, 2);
            d.Use(0);
            d.Use(0);
            d.Use(0);
            Check(d.EnemyPicks.Count == 2 && d.PlayerPicks.Count == 0 && d.Gained.Count == 0 &&
                  d.Hp == 10 && d.EnemyHp == 8 && d.Hand.Single() == 2, "04 jam and skip");
            d = Fresh(0, 0, 0, 0, 1);
            Equip(d, 3, 3);
            d.Use(0);
            d.Use(0);
            Check(!d.CanUse(0) && d.JamUsed && d.Hand.Single() == 3 && d.EnemyCount == 1, "05 jam failure");
            Play(d, 5);
            Next(d);
            Check(!d.JamUsed && d.CanUse(0) && d.Turn == 2, "05 jam reset");
            d = Fresh(0, 2);
            Equip(d, 1, 8, 8);
            d.Use(0);
            d.CancelScan();
            Check(d.Hand.Count == 3 && d.State == Phase.Skills, "06 cancel scan");
            d.Use(0);
            d.Wire(0);
            d.Use(0);
            Check(d.InitialDanger == 4 && d.Danger.Count(x => x) == 2 && d.Known[0] && !d.Danger[0] &&
                  d.Known.Count(x => x) == 1 && d.Inverted, "06 scan inversion");
            d.Use(0);
            Check(d.Danger.Count(x => x) == 4 && d.Danger[0] && !d.Inverted, "06 inverse restored");
            Play(d, 5);
            Check(d.EnemyPicks.Single() == 0, "06 enemy may still choose a scanned wire");
            Next(d);
            Check(!d.Known.Any(x => x) && d.PlayerPicks.Count == 0 && d.EnemyPicks.Count == 0, "06 turn reset");
        }

        static void CheckEffects()
        {
            foreach (bool reverse in new[] { false, true })
            {
                var d = Fresh();
                Equip(d, reverse ? 7 : 10, 10, reverse ? 10 : 7, 2);
                for (int i = 0; i < 4; ++i) d.Use(0);
                d.Wire(0);
                d.Wire(1);
                Check(d.BaseDamage == 3 && d.Multiplier == 9 && d.PlayerEffect == -54 && d.Hp == 0 &&
                      d.End == Outcome.Loss && d.Gained.Count == 2 && d.Hand.Count == 0, "07 nuclear amplification");
                d = Fresh();
                for (int i = 0; i < 5; ++i) { Play(d, 5); Next(d); }
                Check(d.EnemyHp == 5, "08 setup");
                Equip(d, 7, reverse ? 9 : 6, reverse ? 6 : 9, 2);
                d.Danger[2] = true;
                for (int i = 0; i < 4; ++i) d.Use(0);
                d.Wire(0);
                d.Wire(1);
                Check(d.PlayerHit == 6 && d.EnemyHit == 3 && d.PlayerDelta == 0 && d.EnemyDelta == 3 &&
                      d.EnemyHp == 8, "08 transfer and absorb");
                Next(d);
                Check(!d.Transfer && !d.Absorb && d.Multiplier == 1 && d.BaseDamage == 1, "08 effects reset");
            }
            var combo = Fresh();
            Equip(combo, 10, 10, 10, 10, 10);
            for (int i = 0; i < 5; ++i) combo.Use(0);
            Check(combo.Multiplier == 243, "07 maximum multiplier");
            Play(combo, 5);
            Check(combo.End == Outcome.RoundWin, "07 amplified win");
            Next(combo);
            Equip(combo, 9, 9);
            combo.Use(0);
            combo.Use(0);
            Play(combo, 0);
            Check(combo.Hp == 10 && combo.EnemyHp == 8, "08 transfer only, twice");
            Next(combo);
            Play(combo, 0);
            Next(combo);
            Equip(combo, 6, 6, 7);
            combo.Use(0);
            combo.Use(0);
            combo.Use(0);
            Play(combo, 0);
            Check(combo.PlayerEffect == 3 && combo.PlayerDelta == 1 && combo.Hp == 10 && combo.EnemyHp == 4,
                  "08 absorb only, twice, capped");
        }

        static void CheckRounds()
        {
            var d = Fresh(60);
            Play(d, 0);
            Next(d);
            Check(d.Hp == 8 && d.MaxHp == 10, "09 setup");
            Equip(d, 5);
            d.Use(0);
            Check(d.Hp == 9 && d.MaxHp == 9 && d.Penalty == 1, "09 heal and lower cap");
            for (int round = 1; round <= 3; ++round)
            {
                Equip(d, 10, 10, 7, 4);
                for (int i = 0; i < 4; ++i) d.Use(0);
                Next(d);
                Check(d.Hp == (round == 3 ? 10 : 9) && d.Hp == d.MaxHp && d.Penalty == 1, "09 persistent cap");
            }
            d.Start(1, 1, 9);
            Equip(d, 5, 4);
            d.Use(0);
            d.Advance();
            Check(d.End == Outcome.Overdose && d.MaxHp == 0 && d.EnemyPicks.Count == 0 &&
                  d.Gained.Count == 0 && d.Hand.Count == 0 && d.State == Phase.Result, "10 overdose");
            d.Start();
            for (int i = 0; i < 9; ++i) { Play(d, 0); Next(d); }
            Check(d.Hp == 1 && d.EnemyHp == 1 && d.Penalty == 0, "11 setup");
            Play(d, 0);
            d.Advance();
            Check(d.Hp == 0 && d.EnemyHp == 0 && d.End == Outcome.Loss && d.State == Phase.Result &&
                  d.Hand.Count == 0 && d.Gained.Count == 1, "11 simultaneous death");
            d.Start();
            Equip(d, 2, 4, 4, 4, 4);
            d.Use(0);
            d.Wire(0);
            d.Wire(1);
            d.Advance();
            d.Advance();
            d.Use(0);
            d.Discard(new[] { 6 });
            Check(d.State == Phase.Discard && d.Hand.Count == 6 && d.Turn == 1, "12 blocked while overflowing");
            d.Discard(new[] { 5 });
            Check(d.Hand.SequenceEqual(new[] { 4, 4, 4, 4, 1 }) && d.Turn == 2, "12 discard new skill");
            Equip(d, 2, 1, 2, 3, 4, 5);
            d.Use(0);
            d.Wire(4);
            d.Wire(5);
            d.Advance();
            d.Discard(new[] { 0, 0 });
            Check(d.Hand.Count == 7 && d.State == Phase.Discard, "12 duplicate discard rejected");
            d.Discard(new[] { 6, 0 });
            Check(d.Hand.SequenceEqual(new[] { 2, 3, 4, 5, 1 }) && d.Turn == 3, "12 discard old and new");
        }

        static void CheckChallenge()
        {
            var d = Fresh();
            for (int stage = 1; stage <= 10; ++stage)
            for (int round = 1; round <= 3; ++round)
            {
                Check(d.Stage == stage && d.Round == round && d.Turn == 1 && d.Hand.Count == 0 &&
                      d.Hp == 9 + stage && d.EnemyHp == 5 + 5 * stage, "13 stage and round start");
                for (int i = 1; i <= d.EnemyMax; ++i)
                {
                    Play(d, 5);
                    if (i < d.EnemyMax) Next(d);
                }
                var expected = round < 3 ? Outcome.RoundWin : stage < 10 ? Outcome.StageWin : Outcome.Clear;
                Check(d.End == expected && d.Gained.Count == 1 && d.Hand.Count == 0, "14 outcome");
                d.Advance();
            }
            Check(d.Stage == 10 && d.Round == 3 && d.State == Phase.Result && d.End == Outcome.Clear &&
                  d.EnemyMax == 55 && d.MaxHp == 19, "14 final clear stops at 10-3");
        }

        public static string Run()
        {
            CheckBombs();
            CheckPicks();
            CheckEffects();
            CheckRounds();
            CheckChallenge();
            return "Wire Duel rules 01-14 passed (gameplay only), including all 30 rounds and 1,000 bomb rolls.";
        }
    }
}
