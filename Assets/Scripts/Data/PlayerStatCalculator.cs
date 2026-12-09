using UnityEngine;

namespace StrandedAngler.Data
{
    /// <summary>
    /// Single source of truth for stacking formulas:
    ///   Total Luck %       = Angler Luck bonus + Active Rod luck %
    ///   Total Focus Bar %  = Active Rod bar width % + Angler Focus Control bonus
    /// </summary>
    public static class PlayerStatCalculator
    {
        public const int MaxCharacterLevel = 10;
        public const float LuckPercentPerLevel = 4f;
        public const float BarWidthPercentPerFocusLevel = 1.5f;
        public const float MinBarWidthPercent = 10f;
        public const float MaxBarWidthPercent = 60f;

        public static float CharacterLuckPercentAtLevel(int level)
        {
            return Mathf.Max(0, level - 1) * LuckPercentPerLevel;
        }

        public static float FocusBonusPercentAtLevel(int level)
        {
            return Mathf.Max(0, level - 1) * BarWidthPercentPerFocusLevel;
        }

        public static float TotalLuckPercent(PlayerUpgradeState upgrades, FishingRodData rod)
        {
            float rodLuck = rod != null ? rod.luckPercent : 0f;
            return CharacterLuckPercentAtLevel(upgrades.luckLevel) + rodLuck;
        }

        public static float TotalBarWidthPercent(PlayerUpgradeState upgrades, FishingRodData rod)
        {
            float rodBar = rod != null ? rod.barWidthPercent : 18f;
            float total = rodBar + FocusBonusPercentAtLevel(upgrades.focusControlLevel);
            return Mathf.Clamp(total, MinBarWidthPercent, MaxBarWidthPercent);
        }
    }
}
