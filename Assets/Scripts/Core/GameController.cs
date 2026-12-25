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
        public UnityEvent onFirstCatchUpgradeTutorialRequested = new UnityEvent();
        public UnityEvent<FishSpeciesData, CaughtFishRecord> onFirstMutantCatchStoryTrigger = new UnityEvent<FishSpeciesData, CaughtFishRecord>();
        public UnityEvent<StoryEndingType, bool> onStoryEndingTriggered = new UnityEvent<StoryEndingType, bool>();
        public UnityEvent<string> onPromptHintChanged;

        private FishSpeciesData _pendingSpecies;
        private CaughtFishRecord _pendingRecord;
        private string _lastHint = "";
        private int _heldBucketIndex = -1;
        private bool _isRodEquipped = true;
        private bool _isAwaitingDaySummaryConfirm;
        private bool _autoAdvanceBeforeSleep = true;
        private bool _isSwitchingMode;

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

            if (dayWeatherFsm != null)
            {
                dayWeatherFsm.onDayChanged.AddListener(HandleAutoDayChanged);
                dayWeatherFsm.onNightFallen.AddListener(HandleNightFallen);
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

            if (dayWeatherFsm != null)
            {
                dayWeatherFsm.onDayChanged.RemoveListener(HandleAutoDayChanged);
                dayWeatherFsm.onNightFallen.RemoveListener(HandleNightFallen);
            }
        }

        private void HandleNightFallen()
        {
            if (hudController != null && (hudController.IsTitleDashboardOpen || hudController.IsStoryIntroActive)) return;
            onPromptHintChanged?.Invoke("Night has fallen — head left to the Camper Van and press [E] to sleep for the next day.");
        }

        private void HandleAutoDayChanged(int newDay)
        {
            if (_isSwitchingMode || customizationManager == null || dayWeatherFsm == null) return;
            if (hudController != null && (hudController.IsTitleDashboardOpen || hudController.IsStoryIntroActive)) return;

            // Story Mode ends cleanly the moment Day 50 arrives — never allow Day 51+!
            if (customizationManager.ActiveGameMode == GameModeType.Story &&
                newDay >= CustomizationManager.StoryMaxDays)
            {
                _isSwitchingMode = true;
                dayWeatherFsm.LoadState(CustomizationManager.StoryMaxDays, dayWeatherFsm.CurrentWeather);
                _isSwitchingMode = false;
                customizationManager.SaveModeDayState(GameModeType.Story, CustomizationManager.StoryMaxDays, dayWeatherFsm.CurrentWeather);

                int haze = ecoHorrorManager != null ? ecoHorrorManager.EcosystemCorruption : customizationManager.State.ecosystemCorruption;
                TriggerStoryEnding(customizationManager.EvaluateStoryEnding(haze), earlyFogSwallow: false);
                return;
            }

            customizationManager.SaveModeDayState(customizationManager.ActiveGameMode, newDay, dayWeatherFsm.CurrentWeather);
        }

        /// <summary>
        /// Switches between Story Mode and Freeplay Mode, loading that mode's own completely independent
        /// save slot (Day, Weather, Rod, Stats, Coins, Inventory, Journal, and Lake Haze).
        /// </summary>
        public void ActivateGameMode(GameModeType mode)
        {
            if (customizationManager == null) return;
            _isSwitchingMode = true;
            _isAwaitingDaySummaryConfirm = false;
            ClearHeldFish();
            if (fishingController != null && fishingController.IsBusy)
            {
                fishingController.CancelFishing();
            }
            playerController?.SetFishingLock(false);
            ResetDailyStats();
            customizationManager.SetActiveGameMode(mode);

            SaveData save = customizationManager.State;
            if (dayWeatherFsm != null)
            {
                dayWeatherFsm.AutoAdvanceDays = true;
                int modeDay = customizationManager.GetModeDayCount(mode);
                if (mode == GameModeType.Story)
                {
                    modeDay = Mathf.Min(modeDay, CustomizationManager.StoryMaxDays);
                }
                WeatherType modeWeather = customizationManager.GetModeWeather(mode);
                dayWeatherFsm.LoadState(modeDay, modeWeather);
            }
            if (ecoHorrorManager != null && save != null)
            {
                ecoHorrorManager.SetCorruption(save.ecosystemCorruption);
            }
            if (fishingController != null && save != null)
            {
                fishingController.ConfigureStats(customizationManager.TotalBarWidth01, customizationManager.ActiveRodIndex + 1);
            }
            inventoryVisual?.RefreshActiveRodAppearance(force: true);
            _isSwitchingMode = false;
        }

        public void TriggerPlayerUpgradeHealAura()
        {
            AchievementManager.RecordRodUpgradeCheck(customizationManager);
            playerController?.PlayUpgradeHealAura();
        }

        /// <summary>Places the player right beside the broken-down Camper Van & Campfire after the Story Mode prologue.</summary>
        public void PositionPlayerByBrokenVanForStoryStart()
        {
            if (playerController == null) return;
            Vector3 pos = playerController.transform.position;
            playerController.transform.position = new Vector3(-14.5f, pos.y, pos.z);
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
                    _isSwitchingMode = true;
                    dayWeatherFsm.LoadState(
                        customizationManager.GetModeDayCount(customizationManager.ActiveGameMode),
                        customizationManager.GetModeWeather(customizationManager.ActiveGameMode));
                    _isSwitchingMode = false;
                }
                if (ecoHorrorManager != null)
                {
                    ecoHorrorManager.SetCorruption(save.ecosystemCorruption);
                }
                if (fishingController != null)
                {
                    fishingController.ConfigureStats(customizationManager.TotalBarWidth01, save.upgrades.rodIndex + 1);
                }
                AchievementManager.SyncFromExistingSave(customizationManager, fishDatabase);
            }

            inventoryVisual?.SetRodEquipped(_isRodEquipped);
            onHotbarStateChanged?.Invoke();
        }

        private void Update()
        {
            if (dayWeatherFsm != null)
            {
                bool pauseTime = _isAwaitingDaySummaryConfirm ||
                                 (hudController != null && (hudController.IsTitleDashboardOpen || hudController.IsStoryIntroActive || hudController.IsTutorialOpen));
                dayWeatherFsm.SetTimePaused(pauseTime);
            }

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

            // Anti-overlap: prevent world [E] triggers while modals, Title Dashboard, or Story intro sequence are active
            if (hudController != null && (hudController.IsBlockingWorldInteract || hudController.IsStoryIntroActive)) return;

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

            FishSpeciesData caughtSpecies = _pendingSpecies;
            CaughtFishRecord caughtRecord = _pendingRecord;

            if (customizationManager != null)
            {
                customizationManager.State.bucket.Add(caughtRecord);
                customizationManager.RegisterDiscoveredSpecies(caughtSpecies.id);
                customizationManager.SaveProgress();
            }

            int discovered = customizationManager != null && customizationManager.State.discoveredSpeciesIds != null
                ? customizationManager.State.discoveredSpeciesIds.Count
                : 0;
            int totalSp = fishDatabase != null && fishDatabase.AllSpecies != null ? fishDatabase.AllSpecies.Count : 20;
            AchievementManager.RecordFishCaught(caughtSpecies, caughtRecord, discovered, totalSp);

            RecordDailyCatch(caughtSpecies, caughtRecord, kept: true, releaseReward: 0);
            ClearPendingCatchAndUnlock();
            TriggerPostCatchStoryOrTutorial(caughtSpecies, caughtRecord);
        }

        public void ReleaseCaughtFish()
        {
            if (_pendingSpecies == null) return;

            FishSpeciesData caughtSpecies = _pendingSpecies;
            CaughtFishRecord caughtRecord = _pendingRecord;

            if (ecoHorrorManager != null)
            {
                ecoHorrorManager.RecordFishCatchAndRelease(caughtSpecies);
            }

            int releaseBonus = Mathf.Max(5, caughtSpecies.basePrice / 4);
            if (customizationManager != null)
            {
                customizationManager.State.releasedCount++;
                customizationManager.State.ecosystemCorruption = ecoHorrorManager != null
                    ? ecoHorrorManager.EcosystemCorruption
                    : customizationManager.State.ecosystemCorruption;
                customizationManager.RegisterDiscoveredSpecies(caughtSpecies.id);
                customizationManager.AddCoins(releaseBonus);
            }

            int discovered = customizationManager != null && customizationManager.State.discoveredSpeciesIds != null
                ? customizationManager.State.discoveredSpeciesIds.Count
                : 0;
            int totalSp = fishDatabase != null && fishDatabase.AllSpecies != null ? fishDatabase.AllSpecies.Count : 20;
            AchievementManager.RecordFishCaught(caughtSpecies, caughtRecord, discovered, totalSp);
            AchievementManager.RecordFishReleased(customizationManager != null ? customizationManager.State.releasedCount : 0);

            RecordDailyCatch(caughtSpecies, caughtRecord, kept: false, releaseReward: releaseBonus);
            ClearPendingCatchAndUnlock();
            TriggerPostCatchStoryOrTutorial(caughtSpecies, caughtRecord);
        }

        private void TriggerPostCatchStoryOrTutorial(FishSpeciesData species, CaughtFishRecord record)
        {
            bool isMutant = (record != null && record.isMutated) || (species != null && species.isMutant);
            if (isMutant &&
                customizationManager != null &&
                customizationManager.ActiveGameMode == GameModeType.Story &&
                !customizationManager.HasSeenMutantDoubtScene)
            {
                onFirstMutantCatchStoryTrigger?.Invoke(species, record);
                return;
            }

            CheckTriggerFirstCatchUpgradeTutorial();
        }

        private void CheckTriggerFirstCatchUpgradeTutorial()
        {
            if (customizationManager != null && !customizationManager.HasSeenUpgradeTutorial)
            {
                onFirstCatchUpgradeTutorialRequested?.Invoke();
            }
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
                customizationManager.RecordFishSoldForWandererMission(species, rec);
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
            CheckEarlyBadEndingFromFog();
            return totalEarned;
        }

        public bool ClaimActiveWandererMission(out WandererMissionDefinition claimed, out int rewardCoins, out int hazePenalty)
        {
            claimed = null;
            rewardCoins = 0;
            hazePenalty = 0;
            if (customizationManager == null) return false;

            if (!customizationManager.TryClaimWandererMission(out claimed, out rewardCoins, out hazePenalty))
                return false;

            _todayCoinsEarned += rewardCoins;
            if (ecoHorrorManager != null && hazePenalty > 0)
            {
                ecoHorrorManager.SetCorruption(ecoHorrorManager.EcosystemCorruption + hazePenalty);
                customizationManager.State.ecosystemCorruption = ecoHorrorManager.EcosystemCorruption;
                customizationManager.SaveProgress();
            }

            CheckEarlyBadEndingFromFog();
            return true;
        }

        private void CheckEarlyBadEndingFromFog()
        {
            if (customizationManager == null || customizationManager.ActiveGameMode != GameModeType.Story) return;
            if (customizationManager.HasReachedStoryEnding) return;

            int haze = ecoHorrorManager != null ? ecoHorrorManager.EcosystemCorruption : customizationManager.State.ecosystemCorruption;
            if (haze >= 100)
            {
                TriggerStoryEnding(StoryEndingType.BadSwallowedByFog, earlyFogSwallow: true);
            }
        }

        public bool TriggerStoryEndingIfAtDayCap()
        {
            if (customizationManager == null || customizationManager.ActiveGameMode != GameModeType.Story) return false;
            if (dayWeatherFsm == null || dayWeatherFsm.DayCount < CustomizationManager.StoryMaxDays) return false;

            _isSwitchingMode = true;
            dayWeatherFsm.LoadState(CustomizationManager.StoryMaxDays, dayWeatherFsm.CurrentWeather);
            _isSwitchingMode = false;
            customizationManager.SaveModeDayState(GameModeType.Story, CustomizationManager.StoryMaxDays, dayWeatherFsm.CurrentWeather);

            int haze = ecoHorrorManager != null ? ecoHorrorManager.EcosystemCorruption : customizationManager.State.ecosystemCorruption;
            TriggerStoryEnding(customizationManager.EvaluateStoryEnding(haze), earlyFogSwallow: false);
            return true;
        }

        private void TriggerStoryEnding(StoryEndingType ending, bool earlyFogSwallow)
        {
            if (fishingController != null && fishingController.IsBusy)
            {
                fishingController.CancelFishing();
            }
            if (dayWeatherFsm != null)
            {
                dayWeatherFsm.AutoAdvanceDays = false;
            }
            playerController?.SetFishingLock(true);
            onStoryEndingTriggered?.Invoke(ending, earlyFogSwallow);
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
            customizationManager.RecordFishSoldForWandererMission(soldSpecies, rec);

            if (ecoHorrorManager != null)
            {
                ecoHorrorManager.RecordFishSoldToWanderer(soldSpecies);
                customizationManager.State.ecosystemCorruption = ecoHorrorManager.EcosystemCorruption;
            }

            _todaySold++;
            _todayCoinsEarned += earnedCoins;
            customizationManager.AddCoins(earnedCoins);
            CheckEarlyBadEndingFromFog();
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
            AchievementManager.RecordFishReleased(customizationManager.State.releasedCount);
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

            CaughtFishRecord record = fishDatabase.GenerateCatchInstance(rolled, sellBonus, corruption);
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
            customizationManager?.RecordWandererInteraction();
            int day = dayWeatherFsm != null ? dayWeatherFsm.DayCount : 1;
            DialogueNodeData node = ecoHorrorManager.GetGreetingNode(day);
            if (node != null) onOpenWandererDialogue?.Invoke(node);
        }

        private void RestUntilNextDay()
        {
            if (dayWeatherFsm == null || _isAwaitingDaySummaryConfirm) return;

            // Story Mode never advances past Day 50 — resting at Day 50+ immediately triggers the finale!
            if (customizationManager != null &&
                customizationManager.ActiveGameMode == GameModeType.Story &&
                dayWeatherFsm.DayCount >= CustomizationManager.StoryMaxDays)
            {
                _isSwitchingMode = true;
                dayWeatherFsm.LoadState(CustomizationManager.StoryMaxDays, dayWeatherFsm.CurrentWeather);
                _isSwitchingMode = false;
                customizationManager.SaveModeDayState(GameModeType.Story, CustomizationManager.StoryMaxDays, dayWeatherFsm.CurrentWeather);

                int haze = ecoHorrorManager != null ? ecoHorrorManager.EcosystemCorruption : customizationManager.State.ecosystemCorruption;
                TriggerStoryEnding(customizationManager.EvaluateStoryEnding(haze), earlyFogSwallow: false);
                return;
            }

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

            int totalSpecies = fishDatabase != null && fishDatabase.AllSpecies != null && fishDatabase.AllSpecies.Count > 0
                ? fishDatabase.AllSpecies.Count
                : 20;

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

            // When Day 50 arrives in Story Mode, clamp cleanly at Day 50 and immediately trigger the Story Ending!
            if (customizationManager != null &&
                customizationManager.ActiveGameMode == GameModeType.Story &&
                dayWeatherFsm.DayCount + 1 >= CustomizationManager.StoryMaxDays)
            {
                _isSwitchingMode = true;
                dayWeatherFsm.LoadState(CustomizationManager.StoryMaxDays, dayWeatherFsm.CurrentWeather);
                _isSwitchingMode = false;
                customizationManager.SaveModeDayState(GameModeType.Story, CustomizationManager.StoryMaxDays, dayWeatherFsm.CurrentWeather);

                int haze = ecoHorrorManager != null ? ecoHorrorManager.EcosystemCorruption : customizationManager.State.ecosystemCorruption;
                TriggerStoryEnding(customizationManager.EvaluateStoryEnding(haze), earlyFogSwallow: false);
                return;
            }

            _isSwitchingMode = true;
            dayWeatherFsm.AdvanceToNextDay();
            _isSwitchingMode = false;

            if (customizationManager != null)
            {
                customizationManager.SaveModeDayState(
                    customizationManager.ActiveGameMode,
                    dayWeatherFsm.DayCount,
                    dayWeatherFsm.CurrentWeather);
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
