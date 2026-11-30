using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace WhenElephantsFly.Game
{
    /// <summary>
    /// Progression saved locally as JSON (the app's data folder): unlocked levels, what was collected in the
    /// current run of each level, best scores, time, collisions, attempts. Points are never removed.
    /// </summary>
    [Serializable]
    public class GameProgress
    {
        [Serializable]
        public class LevelRecord
        {
            public List<int> required = new List<int>();
            public List<int> bonus = new List<int>();
            public bool complete;
            public int best;
            public float seconds;
            public int collisions, attempts, recoveries;
        }

        public int version = 1;
        public int currentLevel;
        public int unlocked = 1;
        public bool finished;
        public List<LevelRecord> levels = new List<LevelRecord>();

        public LevelRecord Level(int i)
        {
            while (levels.Count <= i) levels.Add(new LevelRecord());
            return levels[i];
        }

        public int RunPoints(int i, GameLevelSet set) =>
            Level(i).required.Count * set.requiredPoints + Level(i).bonus.Count * set.bonusPoints;

        /// <summary>Total score: the best run of every level (a replay in progress counts if it is already better).</summary>
        public int Score(GameLevelSet set)
        {
            int total = 0;
            for (int i = 0; i < levels.Count; i++) total += Mathf.Max(levels[i].best, RunPoints(i, set));
            return total;
        }

        /// <summary>Records a collectible. Returns false if it was already counted in this run (no duplicates).</summary>
        public bool Collect(int level, int index, bool bonus)
        {
            var list = bonus ? Level(level).bonus : Level(level).required;
            if (list.Contains(index)) return false;
            list.Add(index);
            return true;
        }

        /// <summary>Start (or restart) a run of a level: its collected lists are cleared, best stays.</summary>
        public void BeginRun(int level)
        {
            var r = Level(level);
            r.required.Clear(); r.bonus.Clear();
            r.attempts++;
            currentLevel = level;
        }

        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "when-elephants-fly-progress.json");

        public void Save(string path = null)
        {
            try { File.WriteAllText(path ?? DefaultPath, JsonUtility.ToJson(this, true)); }
            catch (Exception e) { Debug.LogWarning("Game progress not saved: " + e.Message); }
        }

        public static GameProgress Load(string path = null)
        {
            try
            {
                path = path ?? DefaultPath;
                if (File.Exists(path)) return JsonUtility.FromJson<GameProgress>(File.ReadAllText(path)) ?? new GameProgress();
            }
            catch (Exception e) { Debug.LogWarning("Game progress not loaded: " + e.Message); }
            return new GameProgress();
        }
    }
}
