using UnityEngine;
using UnityEngine.Events;
using StrandedAngler.Customization;
using StrandedAngler.Data;
using StrandedAngler.Fishing;
using StrandedAngler.NPC;
using StrandedAngler.Player;
using StrandedAngler.UI;
using StrandedAngler.World;

namespace StrandedAngler.Core
{
    /// <summary>
    /// Top-level coordinator wiring Player, Pier/Wanderer/Camp interaction zones,
    /// FishDatabase, DayWeatherFSM, FishingMinigameController, EcoHorrorManager, and Save state.
    /// </summary>
    public class GameController : MonoBehaviour
    {
        [Header("Core Managers")]
        [SerializeField] private PlayerController2D playerController;
        [SerializeField] private PlayerInventoryVisual2D inventoryVisual;
        [SerializeField] private FishingMinigameController fishingController;
        [SerializeField] private FishDatabase fishDatabase;
        [SerializeField] private DayWeatherFSM dayWeatherFsm;
        [SerializeField] private EcoHorrorManager ecoHorrorManager;
        [SerializeField] private CustomizationManager customizationManager;
        [SerializeField] private GameHUDController hudController;

        [Header("2D World Zone Bounds (X-Axis Side-Scrolling)")]
        [SerializeField] private float vanZoneMinX = -22f;
        [SerializeField] private float vanZoneMaxX = -9f;
        [SerializeField] private float wandererMinX = 2f;
        [SerializeField] private float wandererMaxX = 8f;
        [SerializeField] private float pierZoneMinX = 25.0f;

        [Header("Catch Decision Events")]
        public UnityEvent<FishSpeciesData, CaughtFishRecord> onPresentCatchDecision;
        public UnityEvent<DialogueNodeData> onOpenWandererDialogue;
        public UnityEvent onOpenJournalRequested;
        public UnityEvent onOpenInventoryRequested = new UnityEvent();
        public UnityEvent onHotbarStateChanged = new UnityEvent();
        public UnityEvent<DailySummaryReport> onDaySleepSummaryReady = new UnityEvent<DailySummaryReport>();
        public UnityEvent<string> onPromptHintChanged;

        private FishSpeciesData _pendingSpecies;
        private CaughtFishRecord _pendingRecord;
        private string _lastHint = "";
        private int _heldBucketIndex = -1;
        private bool _isRodEquipped = true;
        private bool _isAwaitingDaySummaryConfirm;
        private bool _autoAdvanceBeforeSleep = true;

        // Per-day statistics shown on the End-of-Day Summary after sleeping in the Camper Van
        private int _todayCaught;
        private int _todayKept;
        private int _todayReleased;
        private int _todaySold;
        private int _todayCoinsEarned;
        private string _todayBiggestSpeciesId = "";
        private string _todayBiggestName = "";
        private float _todayBiggestWeightKg;

        public int HeldBucketIndex => _heldBucketIndex;
        public bool IsRodEquipped => _isRodEquipped;

        public float VanZoneMinX => vanZoneMinX;
        public float VanZoneMaxX => vanZoneMaxX;
        public float WandererMinX => wandererMinX;
        public float WandererMaxX => wandererMaxX;
        public float PierZoneMinX => pierZoneMinX;

        private void Awake()
        {
            if (fishDatabase == null) fishDatabase = FindAnyObjectByType<FishDatabase>();
            if (dayWeatherFsm == null) dayWeatherFsm = FindAnyObjectByType<DayWeatherFSM>();
            if (ecoHorrorManager == null) ecoHorrorManager = FindAnyObjectByType<EcoHorrorManager>();
            if (customizationManager == null) customizationManager = FindAnyObjectByType<CustomizationManager>();
            if (fishingController == null) fishingController = FindAnyObjectByType<FishingMinigameController>();
            if (playerController == null) playerController = FindAnyObjectByType<PlayerController2D>();
            if (inventoryVisual == null) inventoryVisual = FindAnyObjectByType<PlayerInventoryVisual2D>();
            if (hudController == null) hudController = FindAnyObjectByType<GameHUDController>();
        }

        private void OnEnable()
        {
            if (playerController != null)
            {
                playerController.onInteractTriggered.AddListener(HandleInteract);
                playerController.onJournalToggleTriggered.AddListener(HandleToggleJournal);
                playerController.onInventoryToggleTriggered.AddListener(HandleToggleInventory);
            }

            if (fishingController != null)
            {
                fishingController.onFishHookedCompleted.AddListener(HandleCatchCompleted);
                fishingController.onStateChanged.AddListener(HandleFishingStateChanged);
            }

            if (customizationManager != null)
            {
                customizationManager.onCharacterOrRodUpgraded.AddListener(TriggerPlayerUpgradeHealAura);
            }
        }

        private void OnDisable()
        {
            if (playerController != null)
            {
                playerController.onInteractTriggered.RemoveListener(HandleInteract);
                playerController.onJournalToggleTriggered.RemoveListener(HandleToggleJournal);
                playerController.onInventoryToggleTriggered.RemoveListener(HandleToggleInventory);
            }

            if (fishingController != null)
            {
                fishingController.onFishHookedCompleted.RemoveListener(HandleCatchCompleted);
                fishingController.onStateChanged.RemoveListener(HandleFishingStateChanged);
            }

            if (customizationManager != null)
            {
                customizationManager.onCharacterOrRodUpgraded.RemoveListener(TriggerPlayerUpgradeHealAura);
            }
        }

        public void TriggerPlayerUpgradeHealAura()
        {
            playerController?.PlayUpgradeHealAura();
        }

        private void Start()
        {
            if (playerController != null)
            {
                playerController.SetUiBlockChecker(() => hudController != null && hudController.IsBlockingWorldInteract);
            }

            if (customizationManager != null)
            {
                customizationManager.LoadOrInitialize();
                SaveData save = customizationManager.State;

                if (dayWeatherFsm != null)
                {
                    dayWeatherFsm.LoadState(save.dayCount, (WeatherType)Mathf.Clamp(save.weatherIndex, 0, 2));
                }
                if (ecoHorrorManager != null)
                {
                    ecoHorrorManager.SetCorruption(save.ecosystemCorruption);
                }
                if (fishingController != null)
                {
                    fishingController.ConfigureStats(customizationManager.TotalBarWidth01, save.upgrades.rodIndex + 1);
                }
            }

            inventoryVisual?.SetRodEquipped(_isRodEquipped);
            onHotbarStateChanged?.Invoke();
        }

        private void Update()
        {
            if (playerController == null || fishingController == null) return;
            if (fishingController.IsBusy || _isAwaitingDaySummaryConfirm) return;

            float x = playerController.transform.position.x;
            string hint = x >= pierZoneMinX
                ? "Pier Zone — Press [E] to Cast Line   |   Top-Left [Menu] for Shop & Settings"
                : (x >= wandererMinX && x <= wandererMaxX)
                    ? "Mysterious Wanderer — Press [E] to Talk & Sell Fish"
                    : (x >= vanZoneMinX && x <= vanZoneMaxX)
                        ? "Campfire & Van — Press [E] to Rest Until Next Day"
                        : "Explore: Left to Campfire, Center to Wanderer, Right to Pier   |   [Menu] Shop & Settings";

            if (hint != _lastHint)
            {
                _lastHint = hint;
                onPromptHintChanged?.Invoke(hint);
            }
        }

        public void HandleInteract()
        {
            if (playerController == null || fishingController == null) return;

            // Anti-overlap: prevent world [E] triggers while Shop, Journal, or Settings modal is open
            if (hudController != null && hudController.IsBlockingWorldInteract) return;

            if (fishingController.CurrentState == FishingMinigameController.FishingState.BiteAlert)
            {
                fishingController.ConfirmBiteHook();
                return;
            }

            if (fishingController.CurrentState == FishingMinigameController.FishingState.CastingArc ||
                fishingController.CurrentState == FishingMinigameController.FishingState.WaitingForBite)
            {
                fishingController.CancelFishing();
                return;
            }

            if (fishingController.IsBusy || _isAwaitingDaySummaryConfirm) return;

            float x = playerController.transform.position.x;

            if (x >= pierZoneMinX)
            {
                StartFishingAttempt();
            }
            else if (x >= wandererMinX && x <= wandererMaxX)
            {
                if (hudController != null && hudController.IsWandererPanelOpen)
                {
                    hudController.OnClickCloseWanderer();
                }
                else
                {
                    OpenWandererInteraction();
                }
            }
            else if (x >= vanZoneMinX && x <= vanZoneMaxX)
            {
                RestUntilNextDay();
            }
        }

        public void KeepCaughtFish()
        {
            if (_pendingSpecies == null || _pendingRecord == null) return;

            if (customizationManager != null)
            {
                customizationManager.State.bucket.Add(_pendingRecord);
                customizationManager.RegisterDiscoveredSpecies(_pendingSpecies.id);
                customizationManager.SaveProgress();
            }

            RecordDailyCatch(_pendingSpecies, _pendingRecord, kept: true, releaseReward: 0);
            ClearPendingCatchAndUnlock();
        }

        public void ReleaseCaughtFish()
        {
            if (_pendingSpecies == null) return;

            if (ecoHorrorManager != null)
            {
                ecoHorrorManager.RecordFishCatchAndRelease(_pendingSpecies);
            }

            int releaseBonus = Mathf.Max(5, _pendingSpecies.basePrice / 4);
            if (customizationManager != null)
            {
                customizationManager.State.releasedCount++;
                customizationManager.State.ecosystemCorruption = ecoHorrorManager != null
                    ? ecoHorrorManager.EcosystemCorruption
                    : customizationManager.State.ecosystemCorruption;
                customizationManager.RegisterDiscoveredSpecies(_pendingSpecies.id);
                customizationManager.AddCoins(releaseBonus);
            }

            RecordDailyCatch(_pendingSpecies, _pendingRecord, kept: false, releaseReward: releaseBonus);
            ClearPendingCatchAndUnlock();
        }

        private void RecordDailyCatch(FishSpeciesData species, CaughtFishRecord record, bool kept, int releaseReward)
        {
            _todayCaught++;
            if (kept) _todayKept++;
            else _todayReleased++;
            _todayCoinsEarned += releaseReward;

            if (species != null && record != null && record.weightKg > _todayBiggestWeightKg)
            {
                _todayBiggestWeightKg = record.weightKg;
                _todayBiggestSpeciesId = species.id;
                _todayBiggestName = species.commonName;
            }
        }

        private void ResetDailyStats()
        {
            _todayCaught = 0;
            _todayKept = 0;
            _todayReleased = 0;
            _todaySold = 0;
            _todayCoinsEarned = 0;
            _todayBiggestSpeciesId = "";
            _todayBiggestName = "";
            _todayBiggestWeightKg = 0f;
        }

        public int SellAllBucketToWanderer(out int soldFishCount)
        {
            return SellAllUnlockedFish(out soldFishCount, out _);
        }

        public int SellAllUnlockedFish(out int soldFishCount, out int keptCollectionCount)
        {
            soldFishCount = 0;
            keptCollectionCount = 0;
            if (customizationManager == null || fishDatabase == null) return 0;

            var bucket = customizationManager.State.bucket;
            if (bucket == null || bucket.Count == 0) return 0;

            int totalEarned = 0;
            var remaining = new System.Collections.Generic.List<CaughtFishRecord>();

            for (int i = 0; i < bucket.Count; i++)
            {
                CaughtFishRecord rec = bucket[i];
                if (rec == null) continue;

                if (rec.isKeptForCollection)
                {
                    remaining.Add(rec);
                    keptCollectionCount++;
                    continue;
                }

                totalEarned += rec.sellPrice;
                soldFishCount++;
                customizationManager.State.soldCount++;
                FishSpeciesData species = fishDatabase.GetById(rec.speciesId);
                if (ecoHorrorManager != null)
                {
                    ecoHorrorManager.RecordFishSoldToWanderer(species);
                }
            }

            if (soldFishCount == 0) return 0;

            ClearHeldFish();
            bucket.Clear();
            bucket.AddRange(remaining);

            if (ecoHorrorManager != null)
            {
                customizationManager.State.ecosystemCorruption = ecoHorrorManager.EcosystemCorruption;
            }
            _todaySold += soldFishCount;
            _todayCoinsEarned += totalEarned;
            customizationManager.AddCoins(totalEarned);
            return totalEarned;
        }

        public bool ToggleFishCollectionLock(int bucketIndex)
        {
            if (customizationManager == null) return false;
            var bucket = customizationManager.State.bucket;
            if (bucket == null || bucketIndex < 0 || bucketIndex >= bucket.Count) return false;

            bucket[bucketIndex].isKeptForCollection = !bucket[bucketIndex].isKeptForCollection;
            customizationManager.SaveProgress();
            return bucket[bucketIndex].isKeptForCollection;
        }

        public bool SellSingleFishFromInventory(int bucketIndex, out FishSpeciesData soldSpecies, out int earnedCoins)
        {
            soldSpecies = null;
            earnedCoins = 0;
            if (customizationManager == null || fishDatabase == null) return false;
            if (!customizationManager.IsRemoteSellReleaseUnlocked) return false;

            var bucket = customizationManager.State.bucket;
            if (bucket == null || bucketIndex < 0 || bucketIndex >= bucket.Count) return false;

            CaughtFishRecord rec = bucket[bucketIndex];
            if (rec == null) return false;

            soldSpecies = fishDatabase.GetById(rec.speciesId);
            earnedCoins = rec.sellPrice;

            if (_heldBucketIndex == bucketIndex) ClearHeldFish();
            else if (_heldBucketIndex > bucketIndex) _heldBucketIndex--;

            bucket.RemoveAt(bucketIndex);
            customizationManager.State.soldCount++;

            if (ecoHorrorManager != null)
            {
                ecoHorrorManager.RecordFishSoldToWanderer(soldSpecies);
                customizationManager.State.ecosystemCorruption = ecoHorrorManager.EcosystemCorruption;
            }

            _todaySold++;
            _todayCoinsEarned += earnedCoins;
            customizationManager.AddCoins(earnedCoins);
            return true;
        }

        public bool ReleaseFishFromInventory(int bucketIndex, out FishSpeciesData releasedSpecies, out int rewardCoins)
        {
            releasedSpecies = null;
            rewardCoins = 0;
            if (customizationManager == null || fishDatabase == null) return false;
            if (!customizationManager.IsRemoteSellReleaseUnlocked) return false;

            var bucket = customizationManager.State.bucket;
            if (bucket == null || bucketIndex < 0 || bucketIndex >= bucket.Count) return false;

            CaughtFishRecord rec = bucket[bucketIndex];
            if (rec == null) return false;

            releasedSpecies = fishDatabase.GetById(rec.speciesId);
            rewardCoins = releasedSpecies != null ? Mathf.Max(5, releasedSpecies.basePrice / 4) : 5;

            if (_heldBucketIndex == bucketIndex) ClearHeldFish();
            else if (_heldBucketIndex > bucketIndex) _heldBucketIndex--;

            bucket.RemoveAt(bucketIndex);
            customizationManager.State.releasedCount++;

            if (ecoHorrorManager != null)
            {
                ecoHorrorManager.RecordFishCatchAndRelease(releasedSpecies);
                customizationManager.State.ecosystemCorruption = ecoHorrorManager.EcosystemCorruption;
            }

            _todayReleased++;
            _todayCoinsEarned += rewardCoins;
            customizationManager.AddCoins(rewardCoins);
            return true;
        }

        public void ToggleEquipRod()
        {
            if (fishingController != null && fishingController.IsBusy) return;
            SetRodEquipped(!_isRodEquipped);
        }

        public void SetRodEquipped(bool equipped)
        {
            if (_isRodEquipped == equipped) return;
            _isRodEquipped = equipped;
            if (_isRodEquipped) ClearHeldFish();
            inventoryVisual?.SetRodEquipped(_isRodEquipped);
            onHotbarStateChanged?.Invoke();

            string rodName = customizationManager != null && customizationManager.ActiveRod != null
                ? customizationManager.ActiveRod.displayName
                : "Fishing Rod";
            onPromptHintChanged?.Invoke(_isRodEquipped
                ? $"Equipped {rodName} [1]"
                : $"Unequipped {rodName} — press [1] to equip again");
        }

        public bool ToggleHoldInventoryFish(int bucketIndex)
        {
            if (customizationManager == null) return false;
            var bucket = customizationManager.State.bucket;
            if (bucket == null || bucketIndex < 0 || bucketIndex >= bucket.Count)
            {
                ClearHeldFish();
                return false;
            }

            if (_heldBucketIndex == bucketIndex)
            {
                ClearHeldFish();
                return false;
            }

            _isRodEquipped = false;
            inventoryVisual?.SetRodEquipped(false);

            _heldBucketIndex = bucketIndex;
            CaughtFishRecord rec = bucket[bucketIndex];
            inventoryVisual?.SetHeldFish(rec.speciesId, rec.weightKg);
            onHotbarStateChanged?.Invoke();
            return true;
        }

        public void ClearHeldFish()
        {
            _heldBucketIndex = -1;
            inventoryVisual?.ClearHeldFish();
            onHotbarStateChanged?.Invoke();
        }

        public void ResetAllSaveData()
        {
            ClearHeldFish();
            if (_isAwaitingDaySummaryConfirm && dayWeatherFsm != null)
            {
                dayWeatherFsm.AutoAdvanceDays = _autoAdvanceBeforeSleep;
            }
            _isAwaitingDaySummaryConfirm = false;
            ResetDailyStats();
            if (fishingController != null && fishingController.IsBusy)
            {
                fishingController.CancelFishing();
            }
            playerController?.SetFishingLock(false);

            if (customizationManager != null)
            {
                customizationManager.ResetSaveData();
            }
            if (dayWeatherFsm != null)
            {
                dayWeatherFsm.LoadState(1, WeatherType.Autumn);
            }
            if (ecoHorrorManager != null)
            {
                ecoHorrorManager.SetCorruption(0);
            }
            if (fishingController != null && customizationManager != null)
            {
                fishingController.ConfigureStats(customizationManager.TotalBarWidth01, 1);
            }

            onPromptHintChanged?.Invoke("Progress reset to Day 1 — Starter Driftwood Rod equipped!");
        }

        private void StartFishingAttempt()
        {
            WeatherType weather = dayWeatherFsm != null ? dayWeatherFsm.CurrentWeather : WeatherType.Autumn;
            float luck = customizationManager != null ? customizationManager.TotalLuckPercent : 10f;
            int rodTier = customizationManager != null ? customizationManager.State.upgrades.rodIndex + 1 : 1;
            float barWidth01 = customizationManager != null ? customizationManager.TotalBarWidth01 : 0.18f;
            float sellBonus = customizationManager != null ? customizationManager.ActiveSellBonusPercent : 0f;
            int corruption = ecoHorrorManager != null ? ecoHorrorManager.EcosystemCorruption : 0;

            FishSpeciesData rolled = fishDatabase != null ? fishDatabase.RollSpawn(weather, luck, corruption) : null;
            if (rolled == null) return;

            CaughtFishRecord record = fishDatabase.GenerateCatchInstance(rolled, sellBonus);
            ClearHeldFish();
            _isRodEquipped = true;
            inventoryVisual?.SetRodEquipped(true);
            onHotbarStateChanged?.Invoke();
            fishingController.ConfigureStats(barWidth01, rodTier);
            playerController.SetFishingPosePhase(PlayerController2D.FishingPosePhase.CastSwing, true);
            fishingController.BeginCast(rolled, record);
        }

        private void OpenWandererInteraction()
        {
            if (ecoHorrorManager == null) return;
            int day = dayWeatherFsm != null ? dayWeatherFsm.DayCount : 1;
            DialogueNodeData node = ecoHorrorManager.GetGreetingNode(day);
            if (node != null) onOpenWandererDialogue?.Invoke(node);
        }

        private void RestUntilNextDay()
        {
            if (dayWeatherFsm == null || _isAwaitingDaySummaryConfirm) return;

            _isAwaitingDaySummaryConfirm = true;
            _autoAdvanceBeforeSleep = dayWeatherFsm.AutoAdvanceDays;
            dayWeatherFsm.AutoAdvanceDays = false;

            int nextDay = dayWeatherFsm.DayCount + 1;
            WeatherType nextWeather = ((nextDay - 1) % 3) switch
            {
                0 => WeatherType.Autumn,
                1 => WeatherType.Snow,
                _ => WeatherType.Rainstorm
            };

            int totalSpecies = fishDatabase != null && fishDatabase.AllSpecies != null
                ? fishDatabase.AllSpecies.Count
                : 8;

            var report = new DailySummaryReport
            {
                completedDay = dayWeatherFsm.DayCount,
                completedWeather = dayWeatherFsm.CurrentWeather,
                nextDay = nextDay,
                nextWeather = nextWeather,
                fishCaughtToday = _todayCaught,
                fishKeptToday = _todayKept,
                fishReleasedToday = _todayReleased,
                fishSoldToday = _todaySold,
                coinsEarnedToday = _todayCoinsEarned,
                totalCoins = customizationManager != null ? customizationManager.State.coins : 0,
                totalStoredFish = customizationManager != null && customizationManager.State.bucket != null ? customizationManager.State.bucket.Count : 0,
                discoveredSpeciesCount = customizationManager != null && customizationManager.State.discoveredSpeciesIds != null ? customizationManager.State.discoveredSpeciesIds.Count : 0,
                totalSpeciesCount = totalSpecies,
                lakeHazePercent = ecoHorrorManager != null ? ecoHorrorManager.EcosystemCorruption : 0,
                biggestCatchSpeciesId = _todayBiggestSpeciesId,
                biggestCatchName = _todayBiggestName,
                biggestCatchWeightKg = _todayBiggestWeightKg
            };

            onDaySleepSummaryReady?.Invoke(report);
        }

        /// <summary>
        /// Called when the player clicks "Wake Up — Start Day X+1" on the End-of-Day Summary modal.
        /// Advances the day using DayWeatherFSM's untouched natural weather cycle.
        /// </summary>
        public void ConfirmWakeUpForNextDay()
        {
            if (dayWeatherFsm == null) return;

            _isAwaitingDaySummaryConfirm = false;
            dayWeatherFsm.AutoAdvanceDays = _autoAdvanceBeforeSleep;
            ResetDailyStats();
            dayWeatherFsm.AdvanceToNextDay();

            if (customizationManager != null)
            {
                customizationManager.State.dayCount = dayWeatherFsm.DayCount;
                customizationManager.State.weatherIndex = (int)dayWeatherFsm.CurrentWeather;
                customizationManager.SaveProgress();
            }

            onPromptHintChanged?.Invoke($"Good morning! Day {dayWeatherFsm.DayCount} begins — Weather: {dayWeatherFsm.CurrentWeather}");
        }

        private void HandleCatchCompleted(FishSpeciesData species, CaughtFishRecord record)
        {
            _pendingSpecies = species;
            _pendingRecord = record;
            onPresentCatchDecision?.Invoke(species, record);
        }

        private void HandleFishingStateChanged(FishingMinigameController.FishingState next)
        {
            if (playerController == null) return;

            switch (next)
            {
                case FishingMinigameController.FishingState.Idle:
                    playerController.SetFishingPosePhase(PlayerController2D.FishingPosePhase.None);
                    break;
                case FishingMinigameController.FishingState.CastingArc:
                    playerController.SetFishingPosePhase(PlayerController2D.FishingPosePhase.CastSwing, true);
                    break;
                case FishingMinigameController.FishingState.WaitingForBite:
                    playerController.SetFishingPosePhase(PlayerController2D.FishingPosePhase.CalmWaitingHold, true);
                    break;
                case FishingMinigameController.FishingState.BiteAlert:
                case FishingMinigameController.FishingState.ReelingFocusBar:
                    playerController.SetFishingPosePhase(PlayerController2D.FishingPosePhase.ActiveReeling, true);
                    break;
                case FishingMinigameController.FishingState.DecisionPrompt:
                    playerController.SetFishingPosePhase(PlayerController2D.FishingPosePhase.LandedDecision, true);
                    break;
            }
        }

        private void HandleToggleJournal()
        {
            onOpenJournalRequested?.Invoke();
        }

        private void HandleToggleInventory()
        {
            onOpenInventoryRequested?.Invoke();
        }

        private void ClearPendingCatchAndUnlock()
        {
            _pendingSpecies = null;
            _pendingRecord = null;
            fishingController?.ResolveCatchDecision();
            playerController?.SetFishingLock(false);
        }
    }
}
