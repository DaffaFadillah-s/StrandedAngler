using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace StrandedAngler.Data
{
    /// <summary>
    /// Central repository for fish species metadata, Indonesian endemic biodiversity facts,
    /// IUCN status, pixel-art 4-frame swim sprites, and weighted random spawn calculations.
    /// </summary>
    public class FishDatabase : MonoBehaviour
    {
        [Serializable]
        public struct SpeciesSpriteEntry
        {
            public string speciesId;
            public Sprite[] swimFrames;
        }

        [Header("JSON Source")]
        [SerializeField] private TextAsset fishDatabaseJson;

        [Header("Pixel-Art 4-Frame Swim Sprites (44 PPU, Point Filter)")]
        [SerializeField] private SpeciesSpriteEntry[] speciesSprites;

        private readonly Dictionary<string, FishSpeciesData> _byId = new Dictionary<string, FishSpeciesData>();
        private readonly Dictionary<string, Sprite[]> _spritesById = new Dictionary<string, Sprite[]>();
        private readonly List<FishSpeciesData> _allSpecies = new List<FishSpeciesData>();

        // Backward-compatibility map so pre-existing save files resolve seamlessly to the new Indonesian roster
        private static readonly Dictionary<string, string> LegacyIdAliases = new Dictionary<string, string>
        {
            { "fish_autumn_dace", "fish_nila_merah" },
            { "fish_brook_trout", "fish_gabus_haruan" },
            { "fish_storm_catfish", "fish_patin_sungai" },
            { "fish_lantern_pike", "fish_belida_sumatera" },
            { "fish_snow_sturgeon", "fish_frost_sturgeon" },
            { "fish_crimson_eel", "fish_arwana_super_red" },
            { "fish_emerald_coelacanth", "fish_raja_laut_coelacanth" }
        };

        public IReadOnlyList<FishSpeciesData> AllSpecies => _allSpecies;

        private void Awake()
        {
            LoadDatabase();
            RebuildSpriteLookup();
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

        public void RebuildSpriteLookup()
        {
            _spritesById.Clear();
            if (speciesSprites == null) return;
            for (int i = 0; i < speciesSprites.Length; i++)
            {
                string id = speciesSprites[i].speciesId;
                Sprite[] frames = speciesSprites[i].swimFrames;
                if (!string.IsNullOrEmpty(id) && frames != null && frames.Length > 0)
                {
                    _spritesById[id] = frames;
                }
            }
        }

        public string ResolveCanonicalId(string id)
        {
            if (string.IsNullOrEmpty(id)) return id;
            if (_byId.ContainsKey(id)) return id;
            return LegacyIdAliases.TryGetValue(id, out string mapped) ? mapped : id;
        }

        public FishSpeciesData GetById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            string canonical = ResolveCanonicalId(id);
            return _byId.TryGetValue(canonical, out FishSpeciesData found) ? found : null;
        }

        public Sprite[] GetSwimFrames(string id)
        {
            if (_spritesById.Count == 0 && speciesSprites != null && speciesSprites.Length > 0)
            {
                RebuildSpriteLookup();
            }
            string canonical = ResolveCanonicalId(id);
            return !string.IsNullOrEmpty(canonical) && _spritesById.TryGetValue(canonical, out Sprite[] frames)
                ? frames
                : null;
        }

        public Sprite GetRepresentativeIcon(string id)
        {
            Sprite[] frames = GetSwimFrames(id);
            return frames != null && frames.Length > 0 ? frames[0] : null;
        }

        public FishSpeciesData RollSpawn(WeatherType currentWeather, float totalLuckPercent, int ecosystemCorruption)
        {
            if (_allSpecies.Count == 0) return null;

            float totalWeight = 0f;
            List<(FishSpeciesData species, float weight)> candidates = new List<(FishSpeciesData, float)>();

            float luckBonus = Mathf.Max(0f, totalLuckPercent) / 100f * 2f;
            float corruptionFactor = Mathf.Clamp01(ecosystemCorruption / 100f);

            foreach (FishSpeciesData fish in _allSpecies)
            {
                bool weatherMatches = fish.anyWeather || fish.ParsedWeather == currentWeather;
                if (!weatherMatches) continue;

                float baseWeight = GetRarityBaseWeight(fish.ParsedRarity);

                if (fish.ParsedRarity >= FishRarity.Rare)
                {
                    baseWeight *= 1f + luckBonus * ((int)fish.ParsedRarity * 0.45f);
                }

                if (fish.isMutant)
                {
                    baseWeight *= Mathf.Lerp(0.18f, 2.6f, corruptionFactor);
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

        public CaughtFishRecord GenerateCatchInstance(FishSpeciesData species, float sellBonusPercent = 0f, int ecosystemCorruption = 0)
        {
            if (species == null) return null;
            float weight = Mathf.Round(UnityEngine.Random.Range(0.45f, 4.8f) * (1f + (int)species.ParsedRarity * 0.55f) * 100f) / 100f;

            // Every fish sold to The Wanderer increases ecosystemCorruption (Lake Haze),
            // increasing the chance that caught fish emerge visibly mutated!
            bool mutated = species.isMutant;
            if (!mutated && ecosystemCorruption >= 5)
            {
                float chance = Mathf.Lerp(0.22f, 0.80f, Mathf.Clamp01((ecosystemCorruption - 4f) / 75f));
                mutated = UnityEngine.Random.value < chance;
            }

            float mutantPriceMult = mutated ? 1.35f : 1.0f;
            int value = Mathf.RoundToInt(species.basePrice * (0.85f + weight * 0.12f) * (1f + Mathf.Max(0f, sellBonusPercent) / 100f) * mutantPriceMult);
            return new CaughtFishRecord
            {
                speciesId = species.id,
                weightKg = weight,
                sellPrice = Mathf.Max(5, value),
                isMutated = mutated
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
                FishRarity.Secret => 2.4f,
                FishRarity.Exotic => 1.1f,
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
