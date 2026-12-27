using System;
using System.IO;

namespace WireDuel
{
    /// <summary>A round-start checkpoint and an independent furthest-round record.</summary>
    public sealed class DuelSave
    {
        const byte Version = 1;
        readonly string runPath;
        readonly string bestPath;

        public int Stage { get; private set; }
        public int Round { get; private set; }
        public int Penalty { get; private set; }
        public int BestStage { get; private set; }
        public int BestRound { get; private set; }
        public bool HasSave => Stage != 0;
        public string Error { get; private set; } = "";

        public DuelSave(string directory)
        {
            runPath = Path.Combine(directory, "wireduel-run.dat");
            bestPath = Path.Combine(directory, "wireduel-best.dat");
            if (Read(bestPath, out int best, out int round, out _))
            {
                BestStage = best;
                BestRound = round;
            }
            if (Read(runPath, out int stage, out round, out int penalty))
            {
                Stage = stage;
                Round = round;
                Penalty = penalty;
                // Repair a missing or older record if the last save was interrupted.
                UpdateBest();
            }
        }

        public void Checkpoint(int stage, int round, int penalty)
        {
            if (!Valid(stage, round, penalty))
                throw new ArgumentException("Invalid Wire Duel round checkpoint.");
            Error = "";
            Stage = stage;
            Round = round;
            Penalty = penalty;
            Store(runPath, stage, round, penalty);
            UpdateBest();
        }

        void UpdateBest()
        {
            if (Stage < BestStage || (Stage == BestStage && Round <= BestRound)) return;
            BestStage = Stage;
            BestRound = Round;
            Store(bestPath, Stage, Round, 0);
        }

        public void Finish()
        {
            Error = "";
            Stage = Round = Penalty = 0;
            try
            {
                if (File.Exists(runPath)) File.Delete(runPath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Error = "이전 진행을 삭제할 수 없습니다.";
            }
        }

        static bool Valid(int stage, int round, int penalty) =>
            stage >= 1 && stage <= 10 && round >= 1 && round <= 3 &&
            penalty >= 0 && penalty < 9 + stage;

        // Four bytes followed by their complements detect partial and damaged saves.
        bool Read(string path, out int stage, out int round, out int penalty)
        {
            stage = round = penalty = 0;
            try
            {
                if (!File.Exists(path)) return false;
                byte[] data = new FileInfo(path).Length == 8 ? File.ReadAllBytes(path) : null;
                if (!ValidData(data) || (path == bestPath && data[3] != 0))
                {
                    Error = path == runPath ? "이어하기 데이터가 손상되었습니다." : "최고 기록이 손상되었습니다.";
                    return false;
                }
                stage = data[1];
                round = data[2];
                penalty = data[3];
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Error = "저장 파일을 읽을 수 없습니다.";
                return false;
            }
        }

        static bool ValidData(byte[] data)
        {
            if (data == null || data.Length != 8 || data[0] != Version) return false;
            for (int i = 0; i < 4; i++)
                if (data[i] + data[i + 4] != 255) return false;
            return Valid(data[1], data[2], data[3]);
        }

        void Store(string path, int stage, int round, int penalty)
        {
            byte[] data = { Version, (byte)stage, (byte)round, (byte)penalty, 0, 0, 0, 0 };
            for (int i = 0; i < 4; i++) data[i + 4] = (byte)(255 - data[i]);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + ".tmp";
                File.WriteAllBytes(temp, data);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Error = path == runPath ? "진행을 저장할 수 없습니다." : "최고 기록을 저장할 수 없습니다.";
            }
        }
    }
}
