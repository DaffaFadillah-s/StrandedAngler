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
        public UnityEvent<string> onPromptHintChanged;

        private FishSpeciesData _pendingSpecies;
        private CaughtFishRecord _pendingRecord;
        private string _lastHint = "";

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
            if (hudController == null) hudController = FindAnyObjectByType<GameHUDController>();
        }

        private void OnEnable()
        {
            if (playerController != null)
            {
                playerController.onInteractTriggered.AddListener(HandleInteract);
                playerController.onJournalToggleTriggered.AddListener(HandleToggleJournal);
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
        }

        private void Update()
        {
            if (playerController == null || fishingController == null) return;
            if (fishingController.IsBusy) return;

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

            if (fishingController.IsBusy) return;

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

            ClearPendingCatchAndUnlock();
        }

        public void ReleaseCaughtFish()
        {
            if (_pendingSpecies == null) return;

            if (ecoHorrorManager != null)
            {
                ecoHorrorManager.RecordFishCatchAndRelease(_pendingSpecies);
            }

            if (customizationManager != null)
            {
                customizationManager.State.releasedCount++;
                customizationManager.State.ecosystemCorruption = ecoHorrorManager != null
                    ? ecoHorrorManager.EcosystemCorruption
                    : customizationManager.State.ecosystemCorruption;
                customizationManager.RegisterDiscoveredSpecies(_pendingSpecies.id);
                customizationManager.AddCoins(Mathf.Max(5, _pendingSpecies.basePrice / 4));
            }

            ClearPendingCatchAndUnlock();
        }

        public int SellAllBucketToWanderer(out int soldFishCount)
        {
            soldFishCount = 0;
            if (customizationManager == null || fishDatabase == null) return 0;

            var bucket = customizationManager.State.bucket;
            if (bucket.Count == 0) return 0;

            int totalEarned = 0;
            soldFishCount = bucket.Count;
            foreach (CaughtFishRecord rec in bucket)
            {
                totalEarned += rec.sellPrice;
                customizationManager.State.soldCount++;
                FishSpeciesData species = fishDatabase.GetById(rec.speciesId);
                if (ecoHorrorManager != null)
                {
                    ecoHorrorManager.RecordFishSoldToWanderer(species);
                }
            }

            bucket.Clear();
            if (ecoHorrorManager != null)
            {
                customizationManager.State.ecosystemCorruption = ecoHorrorManager.EcosystemCorruption;
            }
            customizationManager.AddCoins(totalEarned);
            return totalEarned;
        }

        public void ResetAllSaveData()
        {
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
            if (dayWeatherFsm == null) return;
            dayWeatherFsm.AdvanceToNextDay();
            if (customizationManager != null)
            {
                customizationManager.State.dayCount = dayWeatherFsm.DayCount;
                customizationManager.State.weatherIndex = (int)dayWeatherFsm.CurrentWeather;
                customizationManager.SaveProgress();
            }
            onPromptHintChanged?.Invoke($"Day {dayWeatherFsm.DayCount} begins — Weather: {dayWeatherFsm.CurrentWeather}");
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

        private void ClearPendingCatchAndUnlock()
        {
            _pendingSpecies = null;
            _pendingRecord = null;
            fishingController?.ResolveCatchDecision();
            playerController?.SetFishingLock(false);
        }
    }
}
