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
    public class PlayerUpgradeState
    {
        public int focusControlLevel = 1;
        public int luckLevel = 1;
        public int lineStrengthLevel = 1;
        public int rodIndex = 0;
        public int accessoryIndex = 0;
        public int vanSkinIndex = 0;
    }

    [Serializable]
    public class SaveData
    {
        public int dayCount = 1;
        public int weatherIndex = 0;
        public int coins = 0;
        public int ecosystemCorruption = 0;
        public int releasedCount = 0;
        public int soldCount = 0;
        public List<string> discoveredSpeciesIds = new List<string>();
        public List<CaughtFishRecord> bucket = new List<CaughtFishRecord>();
        public PlayerUpgradeState upgrades = new PlayerUpgradeState();
    }
}
