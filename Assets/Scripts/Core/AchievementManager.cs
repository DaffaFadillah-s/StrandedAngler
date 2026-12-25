using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using StrandedAngler.Customization;
using StrandedAngler.Data;

namespace StrandedAngler.Core
{
    public enum AchievementCategory
    {
        Ending = 0,
        Fishing = 1
    }

    public class AchievementDefinition
    {
        public string id;
        public AchievementCategory category;
        public string title;
        public string hiddenTitle;
        public string description;
        public string lockedHint;
        public string endingArtKey; // "good", "bad", "secret"
    }

    [Serializable]
    public class AchievementSaveProfile
    {
        public List<string> unlockedIds = new List<string>();
        public int totalFishCaught;
        public int totalFishReleased;
    }

    /// <summary>
    /// Account-wide persistent Achievement & Story Ending tracker saved in its own JSON file
    /// (wild_drift_achievements.json) so clicking "New Game" in Story Mode NEVER wipes
    /// your unlocked endings or fishing achievements!
    /// </summary>
    public static class AchievementManager
    {
        public const string EndingGoodRescued  = "ending_good_rescued";
        public const string EndingBadFog       = "ending_bad_fog";
        public const string EndingSecretEscape = "ending_secret_escape";
        public const string EndingSecretLake   = "ending_secret_lake";

        public const string AchFirstCatch      = "ach_first_catch";
        public const string AchRareFish        = "ach_rare_fish";
        public const string AchEpicFish        = "ach_epic_fish";
        public const string AchMythicalFish    = "ach_mythical_fish";
        public const string AchSecretFish      = "ach_secret_fish";
        public const string AchExoticFish      = "ach_exotic_fish";
        public const string AchMutatedFish     = "ach_mutated_fish";
        public const string AchReleaseTen      = "ach_release_10";
        public const string AchMaxRod          = "ach_max_rod";
        public const string AchFullJournal     = "ach_full_journal";

        public static readonly AchievementDefinition[] AllDefinitions =
        {
            // ---- 4 STORY ENDINGS (Greyed out until discovered!) ----
            new AchievementDefinition
            {
                id = EndingGoodRescued,
                category = AchievementCategory.Ending,
                title = "Good Ending: Clear Waters",
                hiddenTitle = "Ending ???",
                description = "Kept the lake clean through Day 50 and were rescued at dawn.",
                lockedHint = "Reach Day 50 with low Lake Haze and minimal Wanderer deals.",
                endingArtKey = "good"
            },
            new AchievementDefinition
            {
                id = EndingBadFog,
                category = AchievementCategory.Ending,
                title = "Bad Ending: Swallowed by the Fog",
                hiddenTitle = "Ending ???",
                description = "Let Lake Haze & The Wanderer's trade consume the valley forever.",
                lockedHint = "Feed The Wanderer's missions or let Lake Haze overwhelm the lake.",
                endingArtKey = "bad"
            },
            new AchievementDefinition
            {
                id = EndingSecretEscape,
                category = AchievementCategory.Ending,
                title = "??? Ending: Escaped the Mist",
                hiddenTitle = "Ending ???",
                description = "Half-lost at ~50% haze, you chose to walk toward the rescue searchlights.",
                lockedHint = "Reach Day 50 on a knife's edge (~50% haze) and choose the light.",
                endingArtKey = "secret"
            },
            new AchievementDefinition
            {
                id = EndingSecretLake,
                category = AchievementCategory.Ending,
                title = "??? Ending: Returned to the Lake",
                hiddenTitle = "Ending ???",
                description = "Half-lost at ~50% haze, you let the rescue pass and returned to the pier.",
                lockedHint = "Reach Day 50 on a knife's edge (~50% haze) and choose the lake.",
                endingArtKey = "secret"
            },

            // ---- 10 FISHING & PROGRESSION ACHIEVEMENTS ----
            new AchievementDefinition
            {
                id = AchFirstCatch,
                category = AchievementCategory.Fishing,
                title = "First Catch",
                hiddenTitle = "First Catch",
                description = "Reeled in your very first fish from the forest lake.",
                lockedHint = "Cast your line at the Wooden Pier and catch any fish."
            },
            new AchievementDefinition
            {
                id = AchRareFish,
                category = AchievementCategory.Fishing,
                title = "Rare Angler",
                hiddenTitle = "Rare Angler",
                description = "Caught a Rare species from the misty waters.",
                lockedHint = "Catch any Rare fish species."
            },
            new AchievementDefinition
            {
                id = AchEpicFish,
                category = AchievementCategory.Fishing,
                title = "Epic Catch",
                hiddenTitle = "Epic Catch",
                description = "Landed a powerful Epic predator or giant fish.",
                lockedHint = "Catch any Epic fish species."
            },
            new AchievementDefinition
            {
                id = AchMythicalFish,
                category = AchievementCategory.Fishing,
                title = "Mythical Legend",
                hiddenTitle = "Mythical Legend",
                description = "Reeled in a Mythical deep-water creature.",
                lockedHint = "Catch a Mythical fish during Snow or Rainstorm."
            },
            new AchievementDefinition
            {
                id = AchSecretFish,
                category = AchievementCategory.Fishing,
                title = "Secret Collector",
                hiddenTitle = "Secret Collector",
                description = "Discovered a Secret endemic jewel fish.",
                lockedHint = "Catch a Secret-rarity species."
            },
            new AchievementDefinition
            {
                id = AchExoticFish,
                category = AchievementCategory.Fishing,
                title = "Abyssal Exotic",
                hiddenTitle = "Abyssal Exotic",
                description = "Caught a prehistoric or mistbound Exotic leviathan.",
                lockedHint = "Catch an Exotic-rarity species from the deep lake."
            },
            new AchievementDefinition
            {
                id = AchMutatedFish,
                category = AchievementCategory.Fishing,
                title = "Touched by the Mist",
                hiddenTitle = "Touched by the Mist",
                description = "Caught a glowing Mutated specimen altered by Lake Haze.",
                lockedHint = "Catch a fish visibly mutated by the lake's haze."
            },
            new AchievementDefinition
            {
                id = AchReleaseTen,
                category = AchievementCategory.Fishing,
                title = "Guardian of the Lake",
                hiddenTitle = "Guardian of the Lake",
                description = "Released 10 catches back into the water to heal the lake.",
                lockedHint = "Release 10 caught fish back into the lake."
            },
            new AchievementDefinition
            {
                id = AchMaxRod,
                category = AchievementCategory.Fishing,
                title = "Master Rodsmith",
                hiddenTitle = "Master Rodsmith",
                description = "Upgraded your fishing rod all the way to the Abyssal Lantern Rod.",
                lockedHint = "Upgrade your Fishing Rod to the maximum tier in the Shop."
            },
            new AchievementDefinition
            {
                id = AchFullJournal,
                category = AchievementCategory.Fishing,
                title = "Master Naturalist",
                hiddenTitle = "Master Naturalist",
                description = "Catalogued all 20 unique fish species in your Field Journal.",
                lockedHint = "Discover all 20 fish species across every weather."
            }
        };

        private static AchievementSaveProfile _profile;
        private static string ProfilePath => Path.Combine(Application.persistentDataPath, "wild_drift_achievements.json");

        public static void EnsureLoaded()
        {
            if (_profile != null) return;

            if (File.Exists(ProfilePath))
            {
                try
                {
                    _profile = JsonUtility.FromJson<AchievementSaveProfile>(File.ReadAllText(ProfilePath));
                }
                catch
                {
                    _profile = null;
                }
            }

            if (_profile == null)
                _profile = new AchievementSaveProfile();
            if (_profile.unlockedIds == null)
                _profile.unlockedIds = new List<string>();
        }

        public static bool IsUnlocked(string id)
        {
            EnsureLoaded();
            return !string.IsNullOrEmpty(id) && _profile.unlockedIds.Contains(id);
        }

        public static bool Unlock(string id)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(id) || _profile.unlockedIds.Contains(id)) return false;
            _profile.unlockedIds.Add(id);
            Save();
            return true;
        }

        public static int UnlockedTotalCount
        {
            get
            {
                EnsureLoaded();
                int count = 0;
                for (int i = 0; i < AllDefinitions.Length; i++)
                    if (_profile.unlockedIds.Contains(AllDefinitions[i].id)) count++;
                return count;
            }
        }

        public static int TotalCount => AllDefinitions.Length;

        public static int UnlockedEndingsCount
        {
            get
            {
                EnsureLoaded();
                int count = 0;
                for (int i = 0; i < AllDefinitions.Length; i++)
                    if (AllDefinitions[i].category == AchievementCategory.Ending && _profile.unlockedIds.Contains(AllDefinitions[i].id))
                        count++;
                return count;
            }
        }

        public static int TotalEndingsCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < AllDefinitions.Length; i++)
                    if (AllDefinitions[i].category == AchievementCategory.Ending) count++;
                return count;
            }
        }

        public static void RecordFishCaught(FishSpeciesData species, CaughtFishRecord record, int discoveredCount, int totalSpecies)
        {
            EnsureLoaded();
            _profile.totalFishCaught++;
            Unlock(AchFirstCatch);

            if (species != null)
            {
                switch (species.ParsedRarity)
                {
                    case FishRarity.Rare:     Unlock(AchRareFish); break;
                    case FishRarity.Epic:     Unlock(AchEpicFish); break;
                    case FishRarity.Mythical: Unlock(AchMythicalFish); break;
                    case FishRarity.Secret:   Unlock(AchSecretFish); break;
                    case FishRarity.Exotic:   Unlock(AchExoticFish); break;
                }
                if (species.isMutant) Unlock(AchMutatedFish);
            }

            if (record != null && record.isMutated)
                Unlock(AchMutatedFish);

            if (totalSpecies > 0 && discoveredCount >= totalSpecies)
                Unlock(AchFullJournal);

            Save();
        }

        public static void RecordFishReleased(int currentSaveReleasedCount)
        {
            EnsureLoaded();
            _profile.totalFishReleased++;
            if (_profile.totalFishReleased >= 10 || currentSaveReleasedCount >= 10)
            {
                Unlock(AchReleaseTen);
            }
            Save();
        }

        public static void RecordRodUpgradeCheck(CustomizationManager cm)
        {
            if (cm != null && cm.IsMaxRodUnlocked)
            {
                Unlock(AchMaxRod);
            }
        }

        public static void RecordEndingUnlocked(StoryEndingType endingType, int secretChoiceResult)
        {
            switch (endingType)
            {
                case StoryEndingType.GoodRescued:
                    Unlock(EndingGoodRescued);
                    break;
                case StoryEndingType.BadSwallowedByFog:
                    Unlock(EndingBadFog);
                    break;
                case StoryEndingType.SecretHalfLostChoice:
                    if (secretChoiceResult == 1) Unlock(EndingSecretEscape);
                    else if (secretChoiceResult == 2) Unlock(EndingSecretLake);
                    break;
            }
        }

        /// <summary>
        /// Retroactively unlocks achievements that the player already earned in their current save before this update.
        /// </summary>
        public static void SyncFromExistingSave(CustomizationManager cm, FishDatabase db)
        {
            EnsureLoaded();
            if (cm == null || cm.State == null) return;

            SaveData s = cm.State;
            if (cm.IsMaxRodUnlocked) Unlock(AchMaxRod);
            if (s.releasedCount >= 10) Unlock(AchReleaseTen);

            if (s.discoveredSpeciesIds != null && s.discoveredSpeciesIds.Count > 0)
            {
                Unlock(AchFirstCatch);
                if (db != null)
                {
                    if (db.AllSpecies != null && db.AllSpecies.Count > 0 && s.discoveredSpeciesIds.Count >= db.AllSpecies.Count)
                        Unlock(AchFullJournal);

                    for (int i = 0; i < s.discoveredSpeciesIds.Count; i++)
                    {
                        FishSpeciesData sp = db.GetById(s.discoveredSpeciesIds[i]);
                        if (sp == null) continue;
                        switch (sp.ParsedRarity)
                        {
                            case FishRarity.Rare:     Unlock(AchRareFish); break;
                            case FishRarity.Epic:     Unlock(AchEpicFish); break;
                            case FishRarity.Mythical: Unlock(AchMythicalFish); break;
                            case FishRarity.Secret:   Unlock(AchSecretFish); break;
                            case FishRarity.Exotic:   Unlock(AchExoticFish); break;
                        }
                        if (sp.isMutant) Unlock(AchMutatedFish);
                    }
                }
            }
        }

        private static void Save()
        {
            try
            {
                File.WriteAllText(ProfilePath, JsonUtility.ToJson(_profile, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AchievementManager] Failed to save achievements: " + ex.Message);
            }
        }
    }
}
