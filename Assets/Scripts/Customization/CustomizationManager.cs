using System.IO;
using UnityEngine;
using UnityEngine.Events;
using StrandedAngler.Data;

namespace StrandedAngler.Customization
{
    /// <summary>
    /// Lightweight 2D layered sprite swapping for van skins, rods, and angler accessories,
    /// tiered rod stats, angler stat upgrades, and clean local JSON persistence.
    /// </summary>
    public class CustomizationManager : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private RodDatabase rodDatabase;

        [Header("Layered Sprite Renderers")]
        [SerializeField] private SpriteRenderer vanBodyRenderer;
        [SerializeField] private SpriteRenderer activeRodRenderer;
        [SerializeField] private SpriteRenderer accessoryRenderer;

        [Header("Visual Sprite Variants")]
        [SerializeField] private Sprite[] vanSkinSprites;
        [SerializeField] private Sprite[] rodSprites;
        [SerializeField] private Sprite[] accessorySprites;

        [Header("Fallback Camper Van Paint Palette")]
        [SerializeField] private Color[] vanPaintPalette =
        {
            new Color(0.91f, 0.51f, 0.23f, 1f), // Classic Autumn Orange
            new Color(0.26f, 0.68f, 0.48f, 1f), // Pine Forest Teal
            new Color(0.32f, 0.52f, 0.82f, 1f), // Midnight Lake Cobalt
            new Color(0.90f, 0.84f, 0.72f, 1f)  // Vintage Camper Cream
        };

        [Header("Upgrade Pricing (Angler Stats)")]
        [SerializeField] private int baseControlUpgradeCost = 45;
        [SerializeField] private int baseLuckUpgradeCost = 55;
        [SerializeField] private int vanSkinCost = 80;
        [SerializeField] private int remoteSellReleaseUnlockCost = 1500;

        [Header("Events")]
        public UnityEvent<SaveData> onSaveStateUpdated;
        public UnityEvent onCharacterOrRodUpgraded;

        private SaveData _save = new SaveData();

        public SaveData State => _save;
        public int VanSkinCost => vanSkinCost;
        public int VanSkinVariantCount =>
            (vanSkinSprites != null && vanSkinSprites.Length > 0)
                ? vanSkinSprites.Length
                : (vanPaintPalette != null && vanPaintPalette.Length > 0 ? vanPaintPalette.Length : 1);

        // ---- Derived stats (read by fishing, spawn roll, HUD, shop) ----
        public int RodCount => rodDatabase != null ? rodDatabase.Count : 1;
        public int ActiveRodIndex => Mathf.Clamp(_save.upgrades.rodIndex, 0, Mathf.Max(0, RodCount - 1));
        public bool IsMaxRodUnlocked => RodCount > 0 && ActiveRodIndex >= RodCount - 1;
        public bool IsRemoteSellReleaseUnlocked => _save.upgrades != null && _save.upgrades.unlockedRemoteSellRelease;
        public int RemoteSellReleaseUnlockCost => remoteSellReleaseUnlockCost;
        public FishingRodData ActiveRod => rodDatabase != null ? rodDatabase.GetRod(ActiveRodIndex) : null;
        public FishingRodData NextRod => rodDatabase != null ? rodDatabase.GetNextRod(ActiveRodIndex) : null;
        public string EquippedRodSkinId => _save.upgrades != null ? (_save.upgrades.equippedRodSkinId ?? string.Empty) : string.Empty;
        public RodSkinDefinition EquippedRodSkin => RodSkinCatalog.GetById(EquippedRodSkinId);
        public float CharacterLuckPercent => PlayerStatCalculator.CharacterLuckPercentAtLevel(_save.upgrades.luckLevel);
        public float FocusBonusPercent => PlayerStatCalculator.FocusBonusPercentAtLevel(_save.upgrades.focusControlLevel);
        public float TotalLuckPercent => PlayerStatCalculator.TotalLuckPercent(_save.upgrades, ActiveRod);
        public float TotalBarWidthPercent => PlayerStatCalculator.TotalBarWidthPercent(_save.upgrades, ActiveRod);
        public float TotalBarWidth01 => TotalBarWidthPercent / 100f;
        public float ActiveSellBonusPercent => ActiveRod != null ? ActiveRod.sellBonusPercent : 0f;

        private string SaveFilePath => Path.Combine(Application.persistentDataPath, "wild_drift_save.json");

        public void LoadOrInitialize()
        {
            if (File.Exists(SaveFilePath))
            {
                string json = File.ReadAllText(SaveFilePath);
                SaveData loaded = JsonUtility.FromJson<SaveData>(json);
                if (loaded != null) _save = loaded;
            }

            EnsureStarterRodSkins();
            ApplyAllVisualLayers();
            onSaveStateUpdated?.Invoke(_save);
        }

        private void EnsureStarterRodSkins()
        {
            if (_save.unlockedRodSkinIds == null)
                _save.unlockedRodSkinIds = new System.Collections.Generic.List<string>();

            for (int i = 0; i < RodSkinCatalog.AllSkins.Length; i++)
            {
                RodSkinDefinition def = RodSkinCatalog.AllSkins[i];
                if (def.starterOwned && !_save.unlockedRodSkinIds.Contains(def.id))
                {
                    _save.unlockedRodSkinIds.Add(def.id);
                }
            }
        }

        public void SaveProgress()
        {
            string json = JsonUtility.ToJson(_save, true);
            File.WriteAllText(SaveFilePath, json);
            onSaveStateUpdated?.Invoke(_save);
        }

        public void ResetSaveData()
        {
            if (File.Exists(SaveFilePath))
            {
                File.Delete(SaveFilePath);
            }

            _save = new SaveData();
            EnsureStarterRodSkins();
            ApplyAllVisualLayers();
            SaveProgress();
        }

        // ---- Upgrade costs (-1 means already at max) ----
        public int GetRodUpgradeCost()
        {
            FishingRodData next = NextRod;
            return next != null ? next.upgradeCost : -1;
        }

        public int GetFocusUpgradeCost()
        {
            int level = _save.upgrades.focusControlLevel;
            return level >= PlayerStatCalculator.MaxCharacterLevel ? -1 : baseControlUpgradeCost * level;
        }

        public int GetLuckUpgradeCost()
        {
            int level = _save.upgrades.luckLevel;
            return level >= PlayerStatCalculator.MaxCharacterLevel ? -1 : baseLuckUpgradeCost * level;
        }

        public bool TryUpgradeRod()
        {
            int cost = GetRodUpgradeCost();
            if (cost < 0 || _save.coins < cost) return false;

            _save.coins -= cost;
            _save.upgrades.rodIndex++;
            _save.upgrades.lineStrengthLevel++;
            _save.upgrades.equippedRodSkinId = string.Empty;
            ApplyAllVisualLayers();
            SaveProgress();
            onCharacterOrRodUpgraded?.Invoke();
            return true;
        }

        /// <summary>
        /// Endgame convenience unlock: lets the player Sell & Release fish directly from Inventory
        /// instead of walking to The Wanderer. Requires MAX Rod Upgrade first, then paying the unlock cost.
        /// </summary>
        public bool TryUnlockRemoteSellRelease(out string message)
        {
            if (IsRemoteSellReleaseUnlocked)
            {
                message = "Remote Sell & Release is already unlocked!";
                return true;
            }

            if (!IsMaxRodUnlocked)
            {
                FishingRodData maxRod = rodDatabase != null ? rodDatabase.GetRod(RodCount - 1) : null;
                string maxRodName = maxRod != null ? maxRod.displayName : "Max Fishing Rod";
                message = $"Locked! Upgrade your rod to MAX ({maxRodName}) first, then pay {remoteSellReleaseUnlockCost}g. Visit The Wanderer to sell fish!";
                return false;
            }

            if (_save.coins < remoteSellReleaseUnlockCost)
            {
                message = $"Not enough coins to unlock Remote Sell & Release (need {remoteSellReleaseUnlockCost}g, you have {_save.coins}g). Sell fish to The Wanderer!";
                return false;
            }

            _save.coins -= remoteSellReleaseUnlockCost;
            _save.upgrades.unlockedRemoteSellRelease = true;
            SaveProgress();
            onCharacterOrRodUpgraded?.Invoke();
            message = $"Unlocked Remote Sell & Release for {remoteSellReleaseUnlockCost}g! You can now Sell & Release directly from Inventory.";
            return true;
        }

        public bool IsRodSkinOwned(string skinId)
        {
            if (string.IsNullOrEmpty(skinId)) return true;
            EnsureStarterRodSkins();
            return _save.unlockedRodSkinIds.Contains(skinId);
        }

        public bool TryAttachRodSkin(string skinId)
        {
            if (string.IsNullOrEmpty(skinId))
            {
                _save.upgrades.equippedRodSkinId = string.Empty;
                ApplyAllVisualLayers();
                SaveProgress();
                return true;
            }

            if (!IsRodSkinOwned(skinId)) return false;
            _save.upgrades.equippedRodSkinId = skinId;
            ApplyAllVisualLayers();
            SaveProgress();
            return true;
        }

        public bool TryUnlockAndAttachRodSkin(string skinId)
        {
            RodSkinDefinition def = RodSkinCatalog.GetById(skinId);
            if (def == null) return false;
            if (IsRodSkinOwned(skinId)) return TryAttachRodSkin(skinId);
            if (_save.coins < def.unlockCost) return false;

            _save.coins -= def.unlockCost;
            _save.unlockedRodSkinIds.Add(def.id);
            _save.upgrades.equippedRodSkinId = def.id;
            ApplyAllVisualLayers();
            SaveProgress();
            onCharacterOrRodUpgraded?.Invoke();
            return true;
        }

        public bool TryUpgradeFocusControl()
        {
            int cost = GetFocusUpgradeCost();
            if (cost < 0 || _save.coins < cost) return false;

            _save.coins -= cost;
            _save.upgrades.focusControlLevel++;
            SaveProgress();
            onCharacterOrRodUpgraded?.Invoke();
            return true;
        }

        public bool TryUpgradeLuck()
        {
            int cost = GetLuckUpgradeCost();
            if (cost < 0 || _save.coins < cost) return false;

            _save.coins -= cost;
            _save.upgrades.luckLevel++;
            SaveProgress();
            onCharacterOrRodUpgraded?.Invoke();
            return true;
        }

        public bool TryCycleVanSkin()
        {
            int totalVariants = VanSkinVariantCount;
            if (totalVariants <= 1 || _save.coins < vanSkinCost) return false;

            _save.coins -= vanSkinCost;
            _save.upgrades.vanSkinIndex = (_save.upgrades.vanSkinIndex + 1) % totalVariants;
            ApplyAllVisualLayers();
            SaveProgress();
            return true;
        }

        public void CycleAccessoryVisualOnly()
        {
            if (accessorySprites == null || accessorySprites.Length == 0) return;
            _save.upgrades.accessoryIndex = (_save.upgrades.accessoryIndex + 1) % accessorySprites.Length;
            ApplyAllVisualLayers();
            SaveProgress();
        }

        public void AddCoins(int amount)
        {
            _save.coins = Mathf.Max(0, _save.coins + amount);
            SaveProgress();
        }

        public void RegisterDiscoveredSpecies(string speciesId)
        {
            if (string.IsNullOrEmpty(speciesId)) return;
            if (!_save.discoveredSpeciesIds.Contains(speciesId))
            {
                _save.discoveredSpeciesIds.Add(speciesId);
                SaveProgress();
            }
        }

        private void ApplyAllVisualLayers()
        {
            if (vanSkinSprites != null && vanSkinSprites.Length > 0)
            {
                ApplySpriteVariant(vanBodyRenderer, vanSkinSprites, _save.upgrades.vanSkinIndex);
            }
            else if (vanBodyRenderer != null && vanPaintPalette != null && vanPaintPalette.Length > 0)
            {
                int idx = Mathf.Clamp(_save.upgrades.vanSkinIndex, 0, vanPaintPalette.Length - 1);
                vanBodyRenderer.color = vanPaintPalette[idx];
            }

            ApplySpriteVariant(activeRodRenderer, rodSprites, _save.upgrades.rodIndex);
            ApplySpriteVariant(accessoryRenderer, accessorySprites, _save.upgrades.accessoryIndex);
        }

        private static void ApplySpriteVariant(SpriteRenderer renderer, Sprite[] variants, int index)
        {
            if (renderer == null || variants == null || variants.Length == 0) return;
            int safeIndex = Mathf.Clamp(index, 0, variants.Length - 1);
            if (variants[safeIndex] != null) { renderer.sprite = variants[safeIndex]; renderer.color = Color.white; }
        }
    }
}
