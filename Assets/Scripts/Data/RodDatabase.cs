using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace StrandedAngler.Data
{
    /// <summary>
    /// Loads the tiered fishing rod list (luck %, focus bar width %, sell bonus, upgrade cost)
    /// from rod_database.json so balance can be tuned without touching code.
    /// </summary>
    public class RodDatabase : MonoBehaviour
    {
        [Header("JSON Source")]
        [SerializeField] private TextAsset rodDatabaseJson;

        private readonly List<FishingRodData> _rods = new List<FishingRodData>();

        public int Count => _rods.Count;

        private void Awake()
        {
            Load();
        }

        public void Load()
        {
            _rods.Clear();

            string json = rodDatabaseJson != null ? rodDatabaseJson.text : TryReadFallbackJson();
            if (!string.IsNullOrEmpty(json))
            {
                RodDatabaseRoot root = JsonUtility.FromJson<RodDatabaseRoot>(json);
                if (root?.rods != null) _rods.AddRange(root.rods);
            }

            if (_rods.Count == 0)
            {
                Debug.LogWarning("[RodDatabase] rod_database.json missing or empty. Using built-in starter rod.");
                _rods.Add(new FishingRodData
                {
                    id = "rod_driftwood",
                    displayName = "Driftwood Rod",
                    luckPercent = 10f,
                    barWidthPercent = 18f,
                    sellBonusPercent = 0f,
                    upgradeCost = 0,
                    description = "A bent branch and old line."
                });
            }
        }

        public FishingRodData GetRod(int index)
        {
            if (_rods.Count == 0) return null;
            return _rods[Mathf.Clamp(index, 0, _rods.Count - 1)];
        }

        /// <summary>Returns the next rod tier, or null if the player already owns the best rod.</summary>
        public FishingRodData GetNextRod(int index)
        {
            int next = index + 1;
            return next >= 0 && next < _rods.Count ? _rods[next] : null;
        }

        private static string TryReadFallbackJson()
        {
            string path = Path.Combine(Application.dataPath, "Data", "rod_database.json");
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
    }
}
