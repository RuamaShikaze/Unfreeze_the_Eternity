using System.Collections.Generic;

namespace Unfreeze.Eternity.BattleUI
{
    /// <summary>One entry shown in the level-select screen.</summary>
    public sealed class LifecycleLevelInfo
    {
        public int Index { get; set; }
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string Subtitle { get; set; }
        public bool Unlocked { get; set; }
        public bool Cleared { get; set; }
        public bool IsCurrent { get; set; }
    }

    /// <summary>
    /// Placeholder level directory and unlock state. The current run's deck, currency and
    /// stage-clear rewards are owned by com.unfreeze.eternity.run's RunSession; this type only
    /// covers the still-placeholder five-level selection/unlock layer.
    /// </summary>
    public static class LifecycleRunState
    {
        public const int LevelCount = 5;

        private static readonly HashSet<int> ClearedLevels = new HashSet<int>();

        public static int UnlockedLevelIndex { get; private set; } = 1;
        public static int CurrentLevelIndex { get; private set; } = 1;

        /// <summary>Resets only the placeholder level-selection progress.</summary>
        public static void ResetLevelProgress()
        {
            UnlockedLevelIndex = 1;
            CurrentLevelIndex = 1;
            ClearedLevels.Clear();
        }

        public static bool IsLevelUnlocked(int levelIndex)
        {
            return levelIndex >= 1 && levelIndex <= LevelCount && levelIndex <= UnlockedLevelIndex;
        }

        public static bool IsLevelCleared(int levelIndex)
        {
            return ClearedLevels.Contains(levelIndex);
        }

        public static string GetLevelId(int levelIndex)
        {
            return "level_" + ClampLevel(levelIndex).ToString("00");
        }

        public static IReadOnlyList<LifecycleLevelInfo> GetLevels()
        {
            var levels = new List<LifecycleLevelInfo>();
            for (int levelIndex = 1; levelIndex <= LevelCount; levelIndex++)
            {
                levels.Add(new LifecycleLevelInfo
                {
                    Index = levelIndex,
                    Id = GetLevelId(levelIndex),
                    DisplayName = "第 " + levelIndex + " 关",
                    Subtitle = "占位关卡",
                    Unlocked = IsLevelUnlocked(levelIndex),
                    Cleared = IsLevelCleared(levelIndex),
                    IsCurrent = CurrentLevelIndex == levelIndex
                });
            }
            return levels;
        }

        public static bool TrySetCurrentLevel(int levelIndex)
        {
            if (!IsLevelUnlocked(levelIndex))
            {
                return false;
            }
            CurrentLevelIndex = levelIndex;
            return true;
        }

        /// <summary>
        /// Marks a level cleared and unlocks the next one. Called by the UI after the run-flow
        /// session has accepted the selected stage-clear reward.
        /// </summary>
        public static void CompleteLevel(int levelIndex)
        {
            if (levelIndex < 1 || levelIndex > LevelCount)
            {
                return;
            }
            ClearedLevels.Add(levelIndex);
            if (levelIndex >= UnlockedLevelIndex && UnlockedLevelIndex < LevelCount)
            {
                UnlockedLevelIndex = levelIndex + 1;
            }
        }

        private static int ClampLevel(int levelIndex)
        {
            if (levelIndex < 1)
            {
                return 1;
            }
            if (levelIndex > LevelCount)
            {
                return LevelCount;
            }
            return levelIndex;
        }
    }
}
