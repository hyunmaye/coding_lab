using System;
using System.Collections.Generic;

namespace WireDuel
{
    /// <summary>Coordinates a challenge and its round-start checkpoint.</summary>
    public sealed class DuelSession
    {
        public Duel Game { get; }
        public DuelSave Save { get; }

        public DuelSession(string directory, Random rng = null)
        {
            Save = new DuelSave(directory);
            Game = new Duel(rng);
        }

        public void NewGame()
        {
            Game.Start();
            Save.Checkpoint(Game.Stage, Game.Round, Game.Penalty);
        }

        public void Resume()
        {
            if (Save.HasSave) Game.Start(Save.Stage, Save.Round, Save.Penalty);
        }

        public void Use(int slot)
        {
            if (!Game.CanUse(slot)) return;
            Game.Use(slot);
            // Skip and recovery can end the round without a click on a wire.
            CommitResult();
        }

        public void Wire(int wire)
        {
            if (Game.State != Phase.Pick && Game.State != Phase.Scan) return;
            Game.Wire(wire);
            CommitResult();
        }

        void CommitResult()
        {
            // Persist the next round before displaying a victory. Closing on
            // the result screen must have the same effect as advancing first.
            if (Game.State != Phase.Result) return;
            switch (Game.End)
            {
                case Outcome.RoundWin:
                    Save.Checkpoint(Game.Stage, Game.Round + 1, Game.Penalty);
                    break;
                case Outcome.StageWin:
                    Save.Checkpoint(Game.Stage + 1, 1, Game.Penalty);
                    break;
                case Outcome.Loss:
                case Outcome.Overdose:
                case Outcome.Clear:
                    Save.Finish();
                    break;
            }
        }

        public void Advance() => Game.Advance();
        public void Discard(IList<int> slots) => Game.Discard(slots);
    }
}
