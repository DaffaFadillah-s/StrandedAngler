using System;
using System.Collections.Generic;

namespace StrandedAngler.Data
{
    public enum WeatherType
    {
        Autumn = 0,
        Snow = 1,
        Rainstorm = 2
    }

    public enum GameModeType
    {
        Freeplay = 0,
        Story = 1
    }

    public enum StoryEndingType
    {
        None = 0,
        GoodRescued = 1,
        BadSwallowedByFog = 2,
        SecretHalfLostChoice = 3
    }

    [Serializable]
    public class WandererMissionDefinition
    {
        public int index;
        public string title;
        public string description;
        public int targetCount;
        public int coinReward;
        public int hazePenalty;
        public bool requireMutated;
        public bool requireRareOrHigher;
    }

    public static class WandererMissionCatalog
    {
        public static readonly WandererMissionDefinition[] Missions =
        {
            new WandererMissionDefinition
            {
                index = 0,
                title = "First Offerings",
                description = "Sell 3 fish to The Wanderer.",
                targetCount = 3,
                coinReward = 90,
                hazePenalty = 6,
                requireMutated = false,
                requireRareOrHigher = false
            },
            new WandererMissionDefinition
            {
                index = 1,
                title = "Rare Lake Specimen",
                description = "Sell 2 Rare or higher fish to The Wanderer.",
                targetCount = 2,
                coinReward = 175,
                hazePenalty = 10,
                requireMutated = false,
                requireRareOrHigher = true
            },
            new WandererMissionDefinition
            {
                index = 2,
                title = "Glowing Scales",
                description = "Sell 2 Mutated fish for The Wanderer's lantern.",
                targetCount = 2,
                coinReward = 280,
                hazePenalty = 14,
                requireMutated = true,
                requireRareOrHigher = false
            },
            new WandererMissionDefinition
            {
                index = 3,
                title = "Feed the Jars",
                description = "Sell 6 more fish to The Wanderer.",
                targetCount = 6,
                coinReward = 400,
                hazePenalty = 18,
                requireMutated = false,
                requireRareOrHigher = false
            },
            new WandererMissionDefinition
            {
                index = 4,
                title = "The Deep Covenant",
                description = "Sell 3 Mutated fish from the thickening haze.",
                targetCount = 3,
                coinReward = 620,
                hazePenalty = 22,
                requireMutated = true,
                requireRareOrHigher = false
            }
        };

        public static WandererMissionDefinition GetMission(int index)
        {
            return index >= 0 && index < Missions.Length ? Missions[index] : null;
        }
    }

    public enum FishRarity
    {
        Common = 0,
        Rare = 1,
        Epic = 2,
        Mythical = 3,
        Secret = 4,
        Exotic = 5
    }

    [Serializable]
    public class FishSpeciesData
    {
        public string id;
        public string commonName;
        public string scientificName;
        public string rarity;
        public string preferredWeather;
        public bool anyWeather;
        public float minDepthMeters;
        public float maxDepthMeters;
        public int basePrice;
        public float difficulty;
        public string iucnStatus;
        public string habitatFact;
        public string ecologyFact;
        public bool isMutant;
        public int corruptionWeight;

        public FishRarity ParsedRarity =>
            Enum.TryParse(rarity, true, out FishRarity parsed) ? parsed : FishRarity.Common;

        public WeatherType ParsedWeather =>
            Enum.TryParse(preferredWeather, true, out WeatherType parsed) ? parsed : WeatherType.Autumn;
    }

    [Serializable]
    public class FishDatabaseRoot
    {
        public List<FishSpeciesData> species = new List<FishSpeciesData>();
    }

    [Serializable]
    public class DialogueChoiceData
    {
        public string label;
        public string action;
        public string nextNodeId;
    }

    [Serializable]
    public class DialogueNodeData
    {
        public string id;
        public int minDay;
        public int maxDay;
        public int minCorruption;
        public int maxCorruption;
        public string speaker;
        public string line;
        public List<DialogueChoiceData> choices = new List<DialogueChoiceData>();
    }

    [Serializable]
    public class DialogueTreeRoot
    {
        public List<DialogueNodeData> nodes = new List<DialogueNodeData>();
    }

    [Serializable]
    public class CaughtFishRecord
    {
        public string speciesId;
        public float weightKg;
        public int sellPrice;
        public bool isKeptForCollection;
        public bool isMutated;
    }

    [Serializable]
    public class FishingRodData
    {
        public string id;
        public string displayName;
        public float luckPercent;
        public float barWidthPercent;
        public float sellBonusPercent;
        public int upgradeCost;
        public string description;
    }

    [Serializable]
    public class RodDatabaseRoot
    {
        public List<FishingRodData> rods = new List<FishingRodData>();
    }

    [Serializable]
    public class RodSkinDefinition
    {
        public string id;
        public string displayName;
        public string description;
        public int unlockCost;
        public bool starterOwned;
    }

    public static class RodSkinCatalog
    {
        public static readonly RodSkinDefinition[] AllSkins =
        {
            new RodSkinDefinition
            {
                id = "skin_autumn_maple",
                displayName = "Autumn Maple Wrap",
                description = "Crimson-lacquered rod wound in gold silk with fluttering autumn maple charms.",
                unlockCost = 0,
                starterOwned = true
            },
            new RodSkinDefinition
            {
                id = "skin_frost_crystal",
                displayName = "Frostbite Crystal",
                description = "Faceted glacial ice crystal shaft with sapphire snowflake reel.",
                unlockCost = 0,
                starterOwned = true
            },
            new RodSkinDefinition
            {
                id = "skin_moonlit_spirit",
                displayName = "Moonlit Spirit",
                description = "Ghostly silver-lavender spirit rod crowned with a glowing crescent moon.",
                unlockCost = 110,
                starterOwned = false
            },
            new RodSkinDefinition
            {
                id = "skin_bloodmoon_charm",
                displayName = "Bloodmoon Charm",
                description = "Obsidian horror-shrine rod wrapped in crimson talisman silk and a red lantern.",
                unlockCost = 160,
                starterOwned = false
            }
        };

        public static RodSkinDefinition GetById(string skinId)
        {
            if (string.IsNullOrEmpty(skinId)) return null;
            for (int i = 0; i < AllSkins.Length; i++)
            {
                if (string.Equals(AllSkins[i].id, skinId, StringComparison.OrdinalIgnoreCase))
                    return AllSkins[i];
            }
            return null;
        }
    }

    [Serializable]
    public class PlayerUpgradeState
    {
        public int focusControlLevel = 1;
        public int luckLevel = 1;
        public int lineStrengthLevel = 1;
        public int rodIndex = 0;
        public string equippedRodSkinId = "";
        public bool unlockedRemoteSellRelease = false;
        public int accessoryIndex = 0;
        public int vanSkinIndex = 0;
    }

    [Serializable]
    public class DailySummaryReport
    {
        public int completedDay;
        public WeatherType completedWeather;
        public int nextDay;
        public WeatherType nextWeather;
        public int fishCaughtToday;
        public int fishKeptToday;
        public int fishReleasedToday;
        public int fishSoldToday;
        public int coinsEarnedToday;
        public int totalCoins;
        public int totalStoredFish;
        public int discoveredSpeciesCount;
        public int totalSpeciesCount;
        public int lakeHazePercent;
        public string biggestCatchSpeciesId;
        public string biggestCatchName;
        public float biggestCatchWeightKg;
    }

    [Serializable]
    public class SaveData
    {
        public int dayCount = 1;
        public int weatherIndex = 0;
        public int storyDayCount = 1;
        public int storyWeatherIndex = 0;
        public int freeplayDayCount = 1;
        public int freeplayWeatherIndex = 0;
        public int coins = 0;
        public int ecosystemCorruption = 0;
        public int releasedCount = 0;
        public int soldCount = 0;
        public bool hasCompletedStoryPrologue = false;
        public bool hasCompletedGameplayTutorial = false;
        public bool hasSeenUpgradeTutorial = false;
        public bool hasSeenMutantDoubtScene = false;
        public bool hasQuestionedWandererInCh2 = false;
        public int storyChapter = 1;
        public int wandererMissionIndex = 0;
        public int wandererMissionProgress = 0;
        public int wandererMissionsCompleted = 0;
        public int wandererInteractCount = 0;
        public bool hasReachedStoryEnding = false;
        public List<string> discoveredSpeciesIds = new List<string>();
        public List<CaughtFishRecord> bucket = new List<CaughtFishRecord>();
        public List<string> unlockedRodSkinIds = new List<string>();
        public PlayerUpgradeState upgrades = new PlayerUpgradeState();
    }
}
