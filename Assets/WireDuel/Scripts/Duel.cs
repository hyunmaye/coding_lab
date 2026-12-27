using System;
using System.Collections.Generic;

namespace WireDuel
{
    public enum Phase { Skills, Scan, Pick, Result, Discard }
    public enum Outcome { Continue, RoundWin, StageWin, Loss, Overdose, Clear }

    /// <summary>
    /// A challenge. Wire and slot indices start at zero. Skill IDs start at one.
    /// The result remains available until the player chooses to advance.
    /// </summary>
    public sealed class Duel
    {
        public const int WireCount = 6;
        public const int HandLimit = 5;

        // Cumulative cutoffs on [0, 100), one row per pair of stages.
        static readonly int[,] BombCutoffs =
        {
            { 60, 90 }, { 50, 85 }, { 40, 80 }, { 30, 70 }, { 20, 60 }
        };
        readonly Random random;
        int scanSlot;

        public Duel(Random rng = null) => random = rng ?? new Random();

        public Phase State { get; private set; }
        public Outcome End { get; private set; }
        public int Stage { get; private set; }
        public int Round { get; private set; }
        public int Turn { get; private set; }
        public int Penalty { get; private set; }
        public int Hp { get; private set; }
        public int MaxHp => 10 + Stage - 1 - Penalty;
        public int EnemyHp { get; private set; }
        public int EnemyMax => 10 + 5 * (Stage - 1);
        public IList<int> Hand { get; } = new List<int>();
        public IList<int> Gained { get; } = new List<int>();
        public IList<int> PlayerPicks { get; } = new List<int>();
        public IList<int> EnemyPicks { get; } = new List<int>();
        public bool[] Known { get; } = new bool[WireCount];
        public bool[] Danger { get; } = new bool[WireCount];
        public int InitialDanger { get; private set; }
        public int BaseDamage { get; private set; }
        public int Multiplier { get; private set; }
        public int Damage => BaseDamage * Multiplier;
        public int PicksLeft { get; private set; }
        public int EnemyCount { get; private set; }
        public bool Absorb { get; private set; }
        public bool Transfer { get; private set; }
        public bool JamUsed { get; private set; }
        public bool Inverted { get; private set; }

        // Gross damage, signed effects after skills, and actual HP changes after limits.
        public int PlayerHit { get; private set; }
        public int EnemyHit { get; private set; }
        public int PlayerEffect { get; private set; }
        public int EnemyEffect { get; private set; }
        public int PlayerDelta { get; private set; }
        public int EnemyDelta { get; private set; }

        public void Start(int stage = 1, int round = 1, int penalty = 0)
        {
            if (stage < 1 || stage > 10) throw new ArgumentOutOfRangeException(nameof(stage));
            if (round < 1 || round > 3) throw new ArgumentOutOfRangeException(nameof(round));
            if (penalty < 0 || penalty >= 9 + stage) throw new ArgumentOutOfRangeException(nameof(penalty));

            Stage = stage;
            Round = round;
            Penalty = penalty;
            Hp = MaxHp;
            EnemyHp = EnemyMax;
            Hand.Clear();
            Turn = 0;
            NewTurn();
        }

        void NewTurn()
        {
            ++Turn;
            End = Outcome.Continue;
            State = Phase.Skills;
            Gained.Clear();
            PlayerPicks.Clear();
            EnemyPicks.Clear();
            Array.Clear(Known, 0, WireCount);
            Array.Clear(Danger, 0, WireCount);
            Absorb = Transfer = JamUsed = Inverted = false;
            EnemyCount = Multiplier = 1;
            PlayerHit = EnemyHit = PlayerEffect = EnemyEffect = PlayerDelta = EnemyDelta = 0;
            PicksLeft = 0;
            scanSlot = -1;

            int row = (Stage - 1) / 2;
            int roll = random.Next(100);
            BaseDamage = roll < BombCutoffs[row, 0] ? 1 : roll < BombCutoffs[row, 1] ? 2 : 3;
            InitialDanger = 2 + random.Next(4);
            var wires = AllWires();
            for (int i = 0; i < InitialDanger; ++i) Danger[Draw(wires)] = true;
        }

        static List<int> AllWires() => new List<int> { 0, 1, 2, 3, 4, 5 };

        int Draw(List<int> wires)
        {
            int index = random.Next(wires.Count);
            int wire = wires[index];
            wires.RemoveAt(index);
            return wire;
        }

        public bool CanUse(int slot) =>
            State == Phase.Skills && slot >= 0 && slot < Hand.Count && !(Hand[slot] == 3 && JamUsed);

        public void Use(int slot)
        {
            if (!CanUse(slot)) return;
            int skill = Hand[slot];
            if (skill == 1)
            {
                scanSlot = slot;
                State = Phase.Scan;
                return;
            }

            Hand.RemoveAt(slot);
            switch (skill)
            {
                case 2:
                    State = Phase.Pick;
                    PicksLeft = 2;
                    break;
                case 3:
                    JamUsed = true;
                    EnemyCount = random.Next(2) == 0 ? 2 : 1;
                    break;
                case 4:
                    Resolve();
                    break;
                case 5:
                    ++Penalty;
                    Hp = Math.Min(MaxHp, Hp + 3);
                    if (MaxHp <= 0) Finish(Outcome.Overdose);
                    break;
                case 6:
                    Absorb = true;
                    break;
                case 7:
                    BaseDamage = 3;
                    break;
                case 8:
                    Inverted = !Inverted;
                    for (int i = 0; i < WireCount; ++i) Danger[i] = !Danger[i];
                    break;
                case 9:
                    Transfer = true;
                    break;
                case 10:
                    Multiplier *= 3;
                    break;
            }
        }

        public void CancelScan()
        {
            if (State != Phase.Scan) return;
            scanSlot = -1;
            State = Phase.Skills;
        }

        public void BeginPick()
        {
            if (Stage == 0 || State != Phase.Skills) return;
            State = Phase.Pick;
            PicksLeft = 1;
        }

        public void Wire(int wire)
        {
            if (wire < 0 || wire >= WireCount) return;
            if (State == Phase.Scan)
            {
                if (Known[wire]) return;
                Known[wire] = true;
                Hand.RemoveAt(scanSlot);
                CancelScan();
                return;
            }
            if (State != Phase.Pick || PlayerPicks.Contains(wire)) return;
            PlayerPicks.Add(wire);
            if (--PicksLeft == 0) Resolve();
        }

        int Hits(IList<int> picks)
        {
            int total = 0;
            foreach (int wire in picks)
                if (Danger[wire]) total += Damage;
            return total;
        }

        void Resolve()
        {
            // No danger or scan data is consulted until both sides have committed.
            var wires = AllWires();
            foreach (int wire in PlayerPicks) wires.Remove(wire);
            for (int i = 0; i < EnemyCount; ++i) EnemyPicks.Add(Draw(wires));

            PlayerHit = Hits(PlayerPicks);
            EnemyHit = Hits(EnemyPicks);
            int effect = Absorb ? PlayerHit : -PlayerHit;
            PlayerEffect = Transfer ? 0 : effect;
            EnemyEffect = -EnemyHit + (Transfer ? effect : 0);
            PlayerDelta = Math.Max(-Hp, Math.Min(MaxHp - Hp, PlayerEffect));
            EnemyDelta = Math.Max(-EnemyHp, Math.Min(EnemyMax - EnemyHp, EnemyEffect));
            Hp += PlayerDelta;
            EnemyHp += EnemyDelta;

            Outcome outcome = Outcome.Continue;
            if (Hp <= 0) outcome = Outcome.Loss;
            else if (EnemyHp <= 0)
                outcome = Round < 3 ? Outcome.RoundWin : Stage < 10 ? Outcome.StageWin : Outcome.Clear;

            for (int i = 0; i < PlayerPicks.Count; ++i)
            {
                int skill = 1 + random.Next(10);
                Gained.Add(skill);
                Hand.Add(skill);
            }
            Finish(outcome);
        }

        void Finish(Outcome outcome)
        {
            State = Phase.Result;
            End = outcome;
            if (outcome != Outcome.Continue) Hand.Clear();
        }

        public void Advance()
        {
            if (State != Phase.Result) return;
            switch (End)
            {
                case Outcome.RoundWin:
                    Start(Stage, Round + 1, Penalty);
                    break;
                case Outcome.StageWin:
                    Start(Stage + 1, 1, Penalty);
                    break;
                case Outcome.Continue:
                    if (Hand.Count > HandLimit) State = Phase.Discard;
                    else NewTurn();
                    break;
            }
        }

        public void Discard(IList<int> selectedSlots)
        {
            if (State != Phase.Discard || selectedSlots == null || selectedSlots.Count != Hand.Count - HandLimit) return;
            var slots = new List<int>(selectedSlots);
            slots.Sort();
            for (int i = 0; i < slots.Count; ++i)
                if (slots[i] < 0 || slots[i] >= Hand.Count || (i > 0 && slots[i - 1] == slots[i])) return;
            for (int i = slots.Count - 1; i >= 0; --i) Hand.RemoveAt(slots[i]);
            NewTurn();
        }
    }
}
