using System;
using System.IO;

namespace WireDuel
{
    public static class SaveChecks
    {
        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("Save check failed: " + message);
        }

        public static string Run()
        {
            string dir = Path.Combine(Path.GetTempPath(), "WireDuel-" + Guid.NewGuid().ToString("N"));
            string run = Path.Combine(dir, "wireduel-run.dat");
            string best = Path.Combine(dir, "wireduel-best.dat");
            try
            {
                var save = new DuelSave(dir);
                Check(!save.HasSave && save.BestStage == 0 && save.Error == "", "clean start");
                save.Checkpoint(1, 1, 0);
                save.Checkpoint(3, 3, 1);
                save.Checkpoint(4, 1, 2);
                save.Checkpoint(4, 2, 3);
                save = new DuelSave(dir);
                Check(save.HasSave && save.Stage == 4 && save.Round == 2 && save.Penalty == 3, "reload");
                Check(save.BestStage == 4 && save.BestRound == 2, "reached record");
                save.Finish();
                save = new DuelSave(dir);
                Check(!save.HasSave && !File.Exists(run), "terminal result");
                save.Checkpoint(1, 1, 0);
                save = new DuelSave(dir);
                Check(save.Stage == 1 && save.Round == 1 && save.Penalty == 0, "restart");
                Check(save.BestStage == 4 && save.BestRound == 2, "retain record");
                save.Checkpoint(10, 3, 18);
                save = new DuelSave(dir);
                Check(save.Stage == 10 && save.Round == 3 && save.Penalty == 18, "upper bounds");

                // Even correctly complemented fields must be range-checked.
                foreach (byte[] invalid in new[]
                {
                    new byte[] { 1, 2 },
                    new byte[] { 1, 2, 3, 0, 254, 253, 252, 254 },
                    new byte[] { 2, 2, 3, 0, 253, 253, 252, 255 },
                    new byte[] { 1, 11, 1, 0, 254, 244, 254, 255 },
                    new byte[] { 1, 1, 4, 0, 254, 254, 251, 255 },
                    new byte[] { 1, 1, 1, 10, 254, 254, 254, 245 }
                })
                {
                    File.WriteAllBytes(run, invalid);
                    save = new DuelSave(dir);
                    Check(!save.HasSave && save.Error != "", "reject invalid data");
                    Check(save.BestStage == 10 && save.BestRound == 3, "keep independent record");
                }
                save.Checkpoint(1, 1, 0);
                save = new DuelSave(dir);
                Check(save.HasSave && save.Error == "" && save.BestStage == 10, "replace damaged save");
                File.Delete(best);
                save = new DuelSave(dir);
                Check(save.BestStage == 1 && File.Exists(best), "recover missing record");
                return "15 PASS: round checkpoint, reload, finish, restart, record, invalid saves.";
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
