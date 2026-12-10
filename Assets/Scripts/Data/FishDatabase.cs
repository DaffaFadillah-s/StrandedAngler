using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace StrandedAngler.Data
{
    /// <summary>
    /// Central repository for fish species metadata, ecological facts, IUCN status,
    /// and weighted random spawn probability calculations.
    /// </summary>
    public class FishDatabase : MonoBehaviour
    {
        [Header("JSON Source")]
        [SerializeField] private TextAsset fishDatabaseJson;

        private readonly Dictionary<string, FishSpeciesData> _byId = new Dictionary<string, FishSpeciesData>();
        private readonly List<FishSpeciesData> _allSpecies = new List<FishSpeciesData>();

        public IReadOnlyList<FishSpeciesData> AllSpecies => _allSpecies;

        private void Awake()
        {
            LoadDatabase();
        }

        public void LoadDatabase()
        {
            _byId.Clear();
            _allSpecies.Clear();

            string json = fishDatabaseJson != null ? fishDatabaseJson.text : TryReadFallbackJson();
            if (string.IsNullOrEmpty(json))
            {
                Debug.LogWarning("[FishDatabase] No fish_database.json found.");
                return;
            }

            FishDatabaseRoot root = JsonUtility.FromJson<FishDatabaseRoot>(json);
            if (root?.species == null) return;

            foreach (FishSpeciesData item in root.species)
            {
                if (string.IsNullOrEmpty(item.id)) continue;
                _allSpecies.Add(item);
                _byId[item.id] = item;
            }
        }

        public FishSpeciesData GetById(string id)
        {
            return !string.IsNullOrEmpty(id) && _byId.TryGetValue(id, out FishSpeciesData found) ? found : null;
        }

        public FishSpeciesData RollSpawn(WeatherType currentWeather, float totalLuckPercent, int ecosystemCorruption)
        {
            if (_allSpecies.Count == 0) return null;

            float totalWeight = 0f;
            List<(FishSpeciesData species, float weight)> candidates = new List<(FishSpeciesData, float)>();

            float luckBonus = Mathf.Max(0f, totalLuckPercent) / 100f * 2f; // 10% luck = 0.2, 70% luck = 1.4
            float corruptionFactor = Mathf.Clamp01(ecosystemCorruption / 100f);

            foreach (FishSpeciesData fish in _allSpecies)
            {
                bool weatherMatches = fish.anyWeather
                    || fish.ParsedWeather == currentWeather
                    || (currentWeather == WeatherType.Normal && fish.ParsedWeather == WeatherType.Autumn);
                if (!weatherMatches) continue;

                float baseWeight = GetRarityBaseWeight(fish.ParsedRarity);

                if (fish.ParsedRarity >= FishRarity.Rare)
                {
                    baseWeight *= 1f + luckBonus * ((int)fish.ParsedRarity * 0.45f);
                }

                if (fish.isMutant)
                {
                    // Mutant / Secret anomalies appear rarely at low corruption and surge when corruption rises.
                    baseWeight *= Mathf.Lerp(0.15f, 2.6f, corruptionFactor);
                }

                if (fish.ParsedWeather == currentWeather)
                {
                    baseWeight *= 1.35f;
                }

                if (baseWeight <= 0.001f) continue;

                candidates.Add((fish, baseWeight));
                totalWeight += baseWeight;
            }

            if (candidates.Count == 0) return _allSpecies[0];

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float cursor = 0f;
            foreach (var entry in candidates)
            {
                cursor += entry.weight;
                if (roll <= cursor) return entry.species;
            }

            return candidates[candidates.Count - 1].species;
        }

        public CaughtFishRecord GenerateCatchInstance(FishSpeciesData species, float sellBonusPercent = 0f)
        {
            if (species == null) return null;
            float weight = Mathf.Round(UnityEngine.Random.Range(0.45f, 4.8f) * (1f + (int)species.ParsedRarity * 0.55f) * 100f) / 100f;
            int value = Mathf.RoundToInt(species.basePrice * (0.85f + weight * 0.12f) * (1f + Mathf.Max(0f, sellBonusPercent) / 100f));
            return new CaughtFishRecord
            {
                speciesId = species.id,
                weightKg = weight,
                sellPrice = value
            };
        }

        private static float GetRarityBaseWeight(FishRarity rarity)
        {
            return rarity switch
            {
                FishRarity.Common => 58f,
                FishRarity.Rare => 24f,
                FishRarity.Epic => 10f,
                FishRarity.Mythical => 4.8f,
                FishRarity.Secret => 2.2f,
                FishRarity.Exotic => 1.0f,
                _ => 10f
            };
        }

        private static string TryReadFallbackJson()
        {
            string path = Path.Combine(Application.dataPath, "Data", "fish_database.json");
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
    }
}
