using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using StrandedAngler.Core;
using StrandedAngler.Customization;
using StrandedAngler.Data;
using StrandedAngler.Fishing;
using StrandedAngler.NPC;
using StrandedAngler.World;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Central UI presenter implementing clean UX separation:
    ///   - Top-left 3-Line Hamburger Dropdown -> standalone SHOP, JOURNAL, and SETTINGS modals
    ///   - World-tracked Speech Bubble above The Mysterious Wanderer -> strictly lore & selling fish
    ///   - Anti-overlap modal state machine so panels never collide with fishing or NPC conversation.
    /// </summary>
    public class GameHUDController : MonoBehaviour
    {
        [Header("System References")]
        [SerializeField] private GameController gameController;
        [SerializeField] private FishingMinigameController fishingController;
        [SerializeField] private DayWeatherFSM dayWeatherFsm;
        [SerializeField] private FishDatabase fishDatabase;
        [SerializeField] private CustomizationManager customizationManager;
        [SerializeField] private EcoHorrorManager ecoHorrorManager;

        [Header("Top HUD Texts")]
        [SerializeField] private TMP_Text dayWeatherText;
        [SerializeField] private TMP_Text coinsBucketText;
        [SerializeField] private TMP_Text statsHudText;
        [SerializeField] private TMP_Text bottomPromptText;

        [Header("Hamburger Menu (3-Line Dropdown)")]
        [SerializeField] private HamburgerDropdownUI hamburgerDropdown;

        [Header("Standalone Shop Modal (Opened from Hamburger Menu)")]
        [SerializeField] private ModalPopAnimator shopModal;
        [SerializeField] private TMP_Text shopStatsText;
        [SerializeField] private TMP_Text shopFeedbackText;

        [Header("Fish Inventory & Bottom Hotbar ([I] / [1-7])")]
        [SerializeField] private FishInventoryUI fishInventoryUi;
        [SerializeField] private BottomHotbarUI bottomHotbarUi;
        [SerializeField] private TitleDashboardUI titleDashboardUi;
        [SerializeField] private StoryPrologueUI storyPrologueUi;
        [SerializeField] private StoryCampfireEncounterUI storyEncounterUi;
        [SerializeField] private StoryMutantDoubtUI storyMutantDoubtUi;
        [SerializeField] private StoryEndingUI storyEndingUi;
        [SerializeField] private AchievementsModalUI achievementsModalUi;
        [SerializeField] private LakeHazeFogOverlayUI lakeHazeFogOverlay;
        [SerializeField] private FirstPlayTutorialUI tutorialUi;
        [SerializeField] private DaySummaryModalUI daySummaryModalUi;

        [Header("Field Journal Modal")]
        [SerializeField] private ModalPopAnimator journalModal;
        [SerializeField] private TMP_Text journalBodyText;

        [Header("Settings Modal (Opened from Hamburger Menu)")]
        [SerializeField] private ModalPopAnimator settingsModal;
        [SerializeField] private SettingsPanelUI settingsPanelUi;

        [Header("Wanderer Overhead Speech Bubble (Sell Fish Only)")]
        [SerializeField] private NpcSpeechBubbleUI wandererSpeechBubble;

        [Header("Focus Bar UI")]
        [SerializeField] private GameObject focusBarPanel;
        [SerializeField] private RectTransform focusZoneRect;
        [SerializeField] private RectTransform fishMarkerRect;
        [SerializeField] private Image catchProgressFill;

        [Header("Catch Decision Panel")]
        [SerializeField] private GameObject catchDecisionPanel;
        [SerializeField] private Image catchFishIconImage;
        [SerializeField] private TMP_Text catchTitleText;
        [SerializeField] private TMP_Text catchFactsText;

        private bool _playUpgradeAuraOnShopClose;
        private string _lastDisplayedTimePhase = "";

        public bool IsTitleDashboardOpen => titleDashboardUi != null && titleDashboardUi.IsOpen;
        public bool IsStoryProloguePlaying => storyPrologueUi != null && storyPrologueUi.IsPlaying;
        public bool IsStoryEncounterBlockingInput => storyEncounterUi != null && storyEncounterUi.IsBlockingMovement;
        public bool IsMutantDoubtScenePlaying => storyMutantDoubtUi != null && storyMutantDoubtUi.IsPlaying;
        public bool IsStoryEndingPlaying => storyEndingUi != null && storyEndingUi.IsPlaying;
        public bool IsAchievementsOpen => achievementsModalUi != null && achievementsModalUi.IsOpen;
        public bool IsStoryIntroActive => IsStoryProloguePlaying || IsMutantDoubtScenePlaying || IsStoryEndingPlaying || (storyEncounterUi != null && storyEncounterUi.IsStorySequenceActive);
        public bool IsTutorialOpen => tutorialUi != null && tutorialUi.IsOpen;
        public bool IsDaySummaryOpen => daySummaryModalUi != null && daySummaryModalUi.IsOpen;
        public bool IsShopOpen => shopModal != null && shopModal.IsOpen;
        public bool IsInventoryOpen => fishInventoryUi != null && fishInventoryUi.IsOpen;
        public bool IsJournalOpen => journalModal != null && journalModal.IsOpen;
        public bool IsSettingsOpen => settingsModal != null && settingsModal.IsOpen;

        /// <summary>True while the NPC overhead speech bubble is open (drives Wanderer TALKING state).</summary>
        public bool IsWandererPanelOpen => wandererSpeechBubble != null && wandererSpeechBubble.IsOpen;

        /// <summary>True when a full modal, Tutorial, Story Prologue, Mutant Doubt POV, Story Ending, Startle Dialogue, Sleep Summary, Achievements, or Title Dashboard is open and world [E]/movement inputs should be blocked.</summary>
        public bool IsBlockingWorldInteract => IsTitleDashboardOpen || IsAchievementsOpen || IsStoryProloguePlaying || IsMutantDoubtScenePlaying || IsStoryEndingPlaying || IsStoryEncounterBlockingInput || IsTutorialOpen || IsDaySummaryOpen || IsShopOpen || IsInventoryOpen || IsJournalOpen || IsSettingsOpen;

        /// <summary>True when floating proximity [E] badges should hide cleanly.</summary>
        public bool IsWorldPromptSuppressed =>
            IsBlockingWorldInteract ||
            IsStoryIntroActive ||
            IsWandererPanelOpen ||
            (fishingController != null && fishingController.IsBusy) ||
            (catchDecisionPanel != null && catchDecisionPanel.activeSelf);

        private void OnEnable()
        {
            if (dayWeatherFsm != null)
            {
                dayWeatherFsm.onDayChanged.AddListener(_ => RefreshTopHud());
                dayWeatherFsm.onWeatherChanged.AddListener(_ => RefreshTopHud());
            }

            if (customizationManager != null)
            {
                customizationManager.onSaveStateUpdated.AddListener(_ => RefreshTopHud());
            }

            if (fishingController != null)
            {
                fishingController.onStateChanged.AddListener(HandleFishingState);
                fishingController.onBarUpdated.AddListener(UpdateFocusBarVisuals);
                fishingController.onStatusMessage.AddListener(SetPromptMessage);
            }

            if (gameController != null)
            {
                gameController.onPresentCatchDecision.AddListener(ShowCatchDecision);
                gameController.onOpenWandererDialogue.AddListener(ShowWandererDialogue);
                gameController.onOpenJournalRequested.AddListener(ToggleJournal);
                gameController.onOpenInventoryRequested.AddListener(ToggleInventory);
                gameController.onDaySleepSummaryReady.AddListener(ShowDaySummaryModal);
                gameController.onFirstCatchUpgradeTutorialRequested.AddListener(ShowPostFirstCatchUpgradeTutorial);
                gameController.onFirstMutantCatchStoryTrigger.AddListener(ShowStoryMutantDoubtScene);
                gameController.onStoryEndingTriggered.AddListener(HandleStoryEndingTriggered);
                gameController.onPromptHintChanged.AddListener(SetPromptMessage);
            }
        }

        private void Start()
        {
            if (focusBarPanel != null) focusBarPanel.SetActive(false);
            if (catchDecisionPanel != null) catchDecisionPanel.SetActive(false);
            if (shopModal != null) shopModal.SetOpen(false, true);
            if (fishInventoryUi != null) fishInventoryUi.SetOpen(false, true);
            if (journalModal != null) journalModal.SetOpen(false, true);
            if (settingsModal != null) settingsModal.SetOpen(false, true);
            if (hamburgerDropdown != null) hamburgerDropdown.SetOpen(false, true);
            if (wandererSpeechBubble != null) wandererSpeechBubble.CloseBubble();
            if (daySummaryModalUi != null) daySummaryModalUi.ForceClose();
            if (storyPrologueUi != null) storyPrologueUi.ForceClose();
            if (storyEncounterUi != null) storyEncounterUi.ForceAbortAndRestore();
            if (storyMutantDoubtUi != null) storyMutantDoubtUi.ForceClose();
            if (storyEndingUi != null) storyEndingUi.ForceClose();
            if (achievementsModalUi != null) achievementsModalUi.ForceClose();
            if (tutorialUi != null) tutorialUi.ForceClose();
            UpdateHamburgerHotkeyLabels();
            EnsureTitleDashboardReady();
            RefreshTopHud();
        }

        private void EnsureTitleDashboardReady()
        {
            if (titleDashboardUi == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
                if (canvas != null)
                {
                    Transform existing = canvas.transform.Find("TitleDashboardModal");
                    GameObject go = existing != null
                        ? existing.gameObject
                        : new GameObject("TitleDashboardModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                    if (existing == null) go.transform.SetParent(canvas.transform, false);
                    titleDashboardUi = go.GetComponent<TitleDashboardUI>() ?? go.AddComponent<TitleDashboardUI>();
                }
            }

            if (titleDashboardUi != null)
            {
                titleDashboardUi.onFreeplayStarted.RemoveListener(HandleFreeplayStarted);
                titleDashboardUi.onFreeplayStarted.AddListener(HandleFreeplayStarted);
                titleDashboardUi.onStoryModeSelected.RemoveListener(HandleStoryModeSelected);
                titleDashboardUi.onStoryModeSelected.AddListener(HandleStoryModeSelected);
                titleDashboardUi.onNewStoryGameRequested.RemoveListener(HandleNewStoryGameRequested);
                titleDashboardUi.onNewStoryGameRequested.AddListener(HandleNewStoryGameRequested);
                titleDashboardUi.ShowImmediate();
                SetGameplayHudVisible(false);
            }
        }

        private void HandleNewStoryGameRequested()
        {
            customizationManager?.ResetStorySaveOnly();
            HandleStoryModeSelected(forceReplayPrologue: true);
        }

        private void HandleStoryModeSelected(bool forceReplayPrologue)
        {
            gameController?.ActivateGameMode(GameModeType.Story);

            bool shouldPlayPrologue = forceReplayPrologue ||
                                      customizationManager == null ||
                                      !customizationManager.HasCompletedStoryPrologue;

            if (!shouldPlayPrologue)
            {
                EnsureStoryEncounterReady();
                storyEncounterUi?.ApplyModeWorldState(storyModeActive: true);
                if (gameController != null && gameController.TriggerStoryEndingIfAtDayCap())
                {
                    return;
                }
                SetGameplayHudVisible(true);
                RefreshTopHud();
                SetPromptMessage("Story Mode — Chapter 1: Stranded at the Lake. Speak to The Wanderer or fish at the Pier.");
                TryShowFirstGameplayTutorial();
                return;
            }

            SetGameplayHudVisible(false);
            if (storyPrologueUi == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
                if (canvas != null)
                {
                    Transform existing = canvas.transform.Find("StoryPrologueModal");
                    GameObject go = existing != null
                        ? existing.gameObject
                        : new GameObject("StoryPrologueModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                    if (existing == null) go.transform.SetParent(canvas.transform, false);
                    storyPrologueUi = go.GetComponent<StoryPrologueUI>() ?? go.AddComponent<StoryPrologueUI>();
                }
            }

            if (storyPrologueUi != null)
            {
                storyPrologueUi.onPrologueCompleted.RemoveListener(HandleStoryPrologueCompleted);
                storyPrologueUi.onPrologueCompleted.AddListener(HandleStoryPrologueCompleted);
                storyPrologueUi.StartPrologue();
            }
            else
            {
                HandleStoryPrologueCompleted();
            }
        }

        private void EnsureStoryEncounterReady()
        {
            if (storyEncounterUi != null) return;
            Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
            if (canvas != null)
            {
                Transform existing = canvas.transform.Find("StoryCampfireEncounterModal");
                GameObject go = existing != null
                    ? existing.gameObject
                    : new GameObject("StoryCampfireEncounterModal", typeof(RectTransform));
                if (existing == null) go.transform.SetParent(canvas.transform, false);
                storyEncounterUi = go.GetComponent<StoryCampfireEncounterUI>() ?? go.AddComponent<StoryCampfireEncounterUI>();
            }
        }

        private void HandleStoryPrologueCompleted()
        {
            // Seamless transition from First-Person broken car -> Playable Third-Person walk to the Campfire!
            EnsureStoryEncounterReady();
            if (storyEncounterUi != null)
            {
                storyEncounterUi.onEncounterFinished.RemoveListener(HandleStoryEncounterFinished);
                storyEncounterUi.onEncounterFinished.AddListener(HandleStoryEncounterFinished);
                SetGameplayHudVisible(false);
                storyEncounterUi.BeginCampfireWalkSequence();
            }
            else
            {
                HandleStoryEncounterFinished();
            }
        }

        private void HandleStoryEncounterFinished()
        {
            customizationManager?.MarkStoryPrologueCompleted();
            SetGameplayHudVisible(true);
            RefreshTopHud();
            SetPromptMessage("Chapter 1: Stranded at the Lake — Fallen tree blocks the road behind your van. Walk right to meet The Wanderer or fish at the Pier!");
            TryShowFirstGameplayTutorial();
        }

        private void EnsureTutorialReady()
        {
            if (tutorialUi != null) return;
            Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
            if (canvas != null)
            {
                Transform existing = canvas.transform.Find("FirstPlayTutorialModal");
                GameObject go = existing != null
                    ? existing.gameObject
                    : new GameObject("FirstPlayTutorialModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                if (existing == null) go.transform.SetParent(canvas.transform, false);
                tutorialUi = go.GetComponent<FirstPlayTutorialUI>() ?? go.AddComponent<FirstPlayTutorialUI>();
            }
        }

        private void TryShowFirstGameplayTutorial()
        {
            if (customizationManager != null && customizationManager.HasCompletedGameplayTutorial)
                return;

            EnsureTutorialReady();
            if (tutorialUi == null) return;

            tutorialUi.onGameplayTutorialClosed.RemoveListener(HandleGameplayTutorialClosed);
            tutorialUi.onGameplayTutorialClosed.AddListener(HandleGameplayTutorialClosed);
            tutorialUi.ShowGameplayTutorial();
        }

        private void HandleGameplayTutorialClosed()
        {
            customizationManager?.MarkGameplayTutorialCompleted();
            SetPromptMessage("Walk right to the Wooden Pier and press [E] to catch your first fish!");
        }

        private void ShowPostFirstCatchUpgradeTutorial()
        {
            if (customizationManager != null && customizationManager.HasSeenUpgradeTutorial)
                return;

            CloseAllOverlays();
            EnsureTutorialReady();
            if (tutorialUi == null) return;

            tutorialUi.onUpgradeTutorialClosed.RemoveListener(HandleUpgradeTutorialClosed);
            tutorialUi.onUpgradeTutorialClosed.AddListener(HandleUpgradeTutorialClosed);
            tutorialUi.ShowUpgradeTutorial();
        }

        private void HandleUpgradeTutorialClosed()
        {
            customizationManager?.MarkUpgradeTutorialSeen();
            SetPromptMessage("Sell catches to The Wanderer (center), or open Top-Left Menu -> Shop to upgrade your Fishing Rod!");
        }

        private void ShowStoryMutantDoubtScene(FishSpeciesData species, CaughtFishRecord record)
        {
            if (customizationManager != null && customizationManager.HasSeenMutantDoubtScene)
                return;

            CloseAllOverlays();
            SetGameplayHudVisible(false);

            if (storyMutantDoubtUi == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
                if (canvas != null)
                {
                    Transform existing = canvas.transform.Find("StoryMutantDoubtModal");
                    GameObject go = existing != null
                        ? existing.gameObject
                        : new GameObject("StoryMutantDoubtModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                    if (existing == null) go.transform.SetParent(canvas.transform, false);
                    storyMutantDoubtUi = go.GetComponent<StoryMutantDoubtUI>() ?? go.AddComponent<StoryMutantDoubtUI>();
                }
            }

            if (storyMutantDoubtUi != null)
            {
                storyMutantDoubtUi.onSceneCompleted.RemoveListener(HandleMutantDoubtSceneCompleted);
                storyMutantDoubtUi.onSceneCompleted.AddListener(HandleMutantDoubtSceneCompleted);
                storyMutantDoubtUi.StartMutantDoubtScene(species, record);
            }
            else
            {
                HandleMutantDoubtSceneCompleted();
            }
        }

        private void HandleMutantDoubtSceneCompleted()
        {
            customizationManager?.MarkMutantDoubtSceneSeen();
            SetGameplayHudVisible(true);
            RefreshTopHud();
            SetPromptMessage("Chapter 2 Unlocked: Shadows in the Mist — You now doubt The Wanderer. Sell mutated fish for coin, or Release fish to cleanse the haze.");
        }

        private void HandleStoryEndingTriggered(StoryEndingType ending, bool earlyFogSwallow)
        {
            CloseAllOverlays();
            SetGameplayHudVisible(false);
            customizationManager?.MarkStoryEndingReached();

            if (storyEndingUi == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
                if (canvas != null)
                {
                    Transform existing = canvas.transform.Find("StoryEndingModal");
                    GameObject go = existing != null
                        ? existing.gameObject
                        : new GameObject("StoryEndingModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                    if (existing == null) go.transform.SetParent(canvas.transform, false);
                    storyEndingUi = go.GetComponent<StoryEndingUI>() ?? go.AddComponent<StoryEndingUI>();
                }
            }

            if (storyEndingUi != null)
            {
                storyEndingUi.onReturnToDashboardRequested.RemoveListener(OnClickReturnToDashboard);
                storyEndingUi.onReturnToDashboardRequested.AddListener(OnClickReturnToDashboard);
                storyEndingUi.onSwitchToFreeplayRequested.RemoveListener(HandleFreeplayStarted);
                storyEndingUi.onSwitchToFreeplayRequested.AddListener(HandleFreeplayStarted);

                int days = dayWeatherFsm != null ? dayWeatherFsm.DayCount : CustomizationManager.StoryMaxDays;
                int haze = ecoHorrorManager != null ? ecoHorrorManager.EcosystemCorruption : (customizationManager != null ? customizationManager.State.ecosystemCorruption : 0);
                int missionsDone = customizationManager != null ? customizationManager.WandererMissionsCompleted : 0;
                int sold = customizationManager != null && customizationManager.State != null ? customizationManager.State.soldCount : 0;
                int released = customizationManager != null && customizationManager.State != null ? customizationManager.State.releasedCount : 0;

                storyEndingUi.PlayEnding(ending, days, haze, missionsDone, sold, released, earlyFogSwallow);
            }
            else
            {
                OnClickReturnToDashboard();
            }
        }

        private void ShowDaySummaryModal(DailySummaryReport report)
        {
            if (report == null) return;
            CloseAllOverlays();

            if (daySummaryModalUi == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
                if (canvas != null)
                {
                    Transform existing = canvas.transform.Find("DaySummaryModal");
                    GameObject go = existing != null
                        ? existing.gameObject
                        : new GameObject("DaySummaryModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                    if (existing == null) go.transform.SetParent(canvas.transform, false);
                    daySummaryModalUi = go.GetComponent<DaySummaryModalUI>() ?? go.AddComponent<DaySummaryModalUI>();
                }
            }

            daySummaryModalUi?.ShowSummary(report);
        }

        private void HandleFreeplayStarted()
        {
            gameController?.ActivateGameMode(GameModeType.Freeplay);
            EnsureStoryEncounterReady();
            storyEncounterUi?.ApplyModeWorldState(storyModeActive: false);
            SetGameplayHudVisible(true);
            RefreshTopHud();
            TryShowFirstGameplayTutorial();
        }

        private void SetGameplayHudVisible(bool visible)
        {
            if (dayWeatherText != null) dayWeatherText.gameObject.SetActive(visible);
            if (coinsBucketText != null) coinsBucketText.gameObject.SetActive(visible);
            if (statsHudText != null) statsHudText.gameObject.SetActive(visible);
            if (bottomPromptText != null) bottomPromptText.gameObject.SetActive(visible);
            if (hamburgerDropdown != null) hamburgerDropdown.gameObject.SetActive(visible);
            if (bottomHotbarUi != null) bottomHotbarUi.gameObject.SetActive(visible);
        }

        private void UpdateHamburgerHotkeyLabels()
        {
            if (hamburgerDropdown == null) return;
            Transform tray = hamburgerDropdown.transform.Find("DropdownTray");
            if (tray == null) return;
            SetMenuButtonLabel(tray.Find("MenuInventoryBtn"), "INVENTORY [I]");
            SetMenuButtonLabel(tray.Find("MenuShopBtn"),      "SHOP [P]");
            SetMenuButtonLabel(tray.Find("MenuJournalBtn"),   "JOURNAL [J]");
            SetMenuButtonLabel(tray.Find("MenuSettingsBtn"),  "SETTINGS [O]");
        }

        private static void SetMenuButtonLabel(Transform btnT, string label)
        {
            if (btnT == null) return;
            TMP_Text txt = btnT.GetComponentInChildren<TMP_Text>();
            if (txt != null) txt.text = label;
        }

        private void Update()
        {
            if (dayWeatherFsm != null && dayWeatherText != null && dayWeatherText.gameObject.activeInHierarchy)
            {
                string phase = dayWeatherFsm.CurrentTimeOfDayLabel;
                if (phase != _lastDisplayedTimePhase)
                {
                    _lastDisplayedTimePhase = phase;
                    RefreshTopHudCore();
                }
            }

            if (IsStoryProloguePlaying || IsMutantDoubtScenePlaying || IsStoryEndingPlaying || IsTutorialOpen || IsDaySummaryOpen) return;

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (IsShopOpen || IsInventoryOpen || IsJournalOpen || IsSettingsOpen)
                {
                    CloseAllModals();
                }
                else if (hamburgerDropdown != null && hamburgerDropdown.IsOpen)
                {
                    hamburgerDropdown.SetOpen(false);
                }
                else if (IsWandererPanelOpen)
                {
                    OnClickCloseWanderer();
                }
                else if (!IsTitleDashboardOpen && !IsStoryIntroActive && !IsFishingMinigameActive())
                {
                    OnClickMenuOpenSettings();
                }
                return;
            }

            if (IsTitleDashboardOpen || IsStoryIntroActive || IsFishingMinigameActive()) return;

            // Quick keyboard shortcuts: [P] (or [U]) toggles Shop, [O] toggles Settings!
            if (kb.pKey.wasPressedThisFrame || kb.uKey.wasPressedThisFrame)
            {
                OnClickMenuOpenShop();
            }
            else if (kb.oKey.wasPressedThisFrame)
            {
                OnClickMenuOpenSettings();
            }
        }

        // -------------------------------------------------------------------------
        // Hamburger Menu (3-Line Dropdown) & Exclusive Modals
        // -------------------------------------------------------------------------

        public void OnClickToggleHamburgerMenu()
        {
            if (IsFishingMinigameActive() || IsDaySummaryOpen || IsStoryIntroActive || IsTutorialOpen) return;
            if (hamburgerDropdown != null)
            {
                hamburgerDropdown.ToggleDropdown();
            }
        }

        public void OnClickMenuOpenShop()
        {
            if (IsFishingMinigameActive() || IsDaySummaryOpen || IsStoryIntroActive || IsTutorialOpen) return;
            bool wasOpen = IsShopOpen;
            CloseAllOverlays();
            if (!wasOpen && shopModal != null)
            {
                shopModal.SetOpen(true);
                if (shopFeedbackText != null)
                    shopFeedbackText.text = "Upgrade your Rod or Angler Stats anytime. Sell fish to The Wanderer for coins!";
                RefreshShopStats();
            }
        }

        public void OnClickMenuOpenJournal()
        {
            if (IsFishingMinigameActive() || IsTitleDashboardOpen || IsDaySummaryOpen || IsStoryIntroActive || IsTutorialOpen) return;
            bool wasOpen = IsJournalOpen;
            CloseAllOverlays();
            if (!wasOpen && journalModal != null)
            {
                RebuildJournalText();
                journalModal.SetOpen(true);
            }
        }

        public void OnClickMenuOpenSettings()
        {
            if (IsFishingMinigameActive() || IsDaySummaryOpen || IsStoryIntroActive || IsTutorialOpen) return;
            bool wasOpen = IsSettingsOpen;
            CloseAllOverlays();
            if (!wasOpen && settingsModal != null)
            {
                settingsModal.transform.SetAsLastSibling();
                settingsPanelUi?.OnPanelOpened();
                settingsModal.SetOpen(true);
            }
        }

        public void OnClickMenuOpenInventory()
        {
            if (IsFishingMinigameActive() || IsTitleDashboardOpen || IsDaySummaryOpen || IsStoryIntroActive || IsTutorialOpen) return;
            bool wasOpenOnFish = IsInventoryOpen && fishInventoryUi != null && !fishInventoryUi.IsOnRodSkinsTab;
            CloseAllOverlays();
            if (!wasOpenOnFish && fishInventoryUi != null)
            {
                fishInventoryUi.OpenToFishTab();
            }
        }

        public void OnClickOpenRodSkinsInventory()
        {
            if (IsFishingMinigameActive() || IsTitleDashboardOpen || IsDaySummaryOpen || IsStoryIntroActive || IsTutorialOpen) return;
            bool wasOpenOnSkins = IsInventoryOpen && fishInventoryUi != null && fishInventoryUi.IsOnRodSkinsTab;
            CloseAllOverlays();
            if (!wasOpenOnSkins && fishInventoryUi != null)
            {
                fishInventoryUi.OpenToRodSkinsTab();
            }
        }

        public void ToggleInventory()
        {
            OnClickMenuOpenInventory();
        }

        public void ToggleJournal()
        {
            OnClickMenuOpenJournal();
        }

        public void OnClickOpenAchievements()
        {
            if (achievementsModalUi == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
                if (canvas != null)
                {
                    Transform existing = canvas.transform.Find("AchievementsModal");
                    GameObject go = existing != null
                        ? existing.gameObject
                        : new GameObject("AchievementsModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                    if (existing == null) go.transform.SetParent(canvas.transform, false);
                    achievementsModalUi = go.GetComponent<AchievementsModalUI>() ?? go.AddComponent<AchievementsModalUI>();
                }
            }
            achievementsModalUi?.OpenModal();
        }

        public void OnClickReturnToDashboard()
        {
            if (IsFishingMinigameActive()) return;
            CloseAllOverlays();
            if (settingsModal != null) settingsModal.SetOpen(false, true);
            if (storyPrologueUi != null) storyPrologueUi.ForceClose();
            if (storyEncounterUi != null) storyEncounterUi.ForceAbortAndRestore();
            if (storyMutantDoubtUi != null) storyMutantDoubtUi.ForceClose();
            if (storyEndingUi != null) storyEndingUi.ForceClose();
            if (achievementsModalUi != null) achievementsModalUi.ForceClose();
            if (tutorialUi != null) tutorialUi.ForceClose();

            if (titleDashboardUi == null)
            {
                EnsureTitleDashboardReady();
                return;
            }

            titleDashboardUi.ShowImmediate();
            SetGameplayHudVisible(false);
        }

        public void CloseAllModals()
        {
            bool shopWasOpen = IsShopOpen;
            if (shopModal != null) shopModal.SetOpen(false);
            if (fishInventoryUi != null) fishInventoryUi.SetOpen(false);
            if (journalModal != null) journalModal.SetOpen(false);
            if (settingsModal != null) settingsModal.SetOpen(false);

            if (shopWasOpen && _playUpgradeAuraOnShopClose)
            {
                _playUpgradeAuraOnShopClose = false;
                gameController?.TriggerPlayerUpgradeHealAura();
            }
        }

        private void CloseAllOverlays()
        {
            if (hamburgerDropdown != null) hamburgerDropdown.SetOpen(false);
            CloseAllModals();
            if (wandererSpeechBubble != null) wandererSpeechBubble.CloseBubble();
        }

        private bool IsFishingMinigameActive()
        {
            bool activePhase = fishingController != null &&
                               (fishingController.CurrentState == FishingMinigameController.FishingState.BiteAlert ||
                                fishingController.CurrentState == FishingMinigameController.FishingState.ReelingFocusBar);
            bool deciding = catchDecisionPanel != null && catchDecisionPanel.activeSelf;
            return activePhase || deciding;
        }

        // -------------------------------------------------------------------------
        // Catch Decision Actions
        // -------------------------------------------------------------------------

        public void OnClickKeepFish()
        {
            if (catchDecisionPanel != null) catchDecisionPanel.SetActive(false);
            gameController?.KeepCaughtFish();
        }

        public void OnClickReleaseFish()
        {
            if (catchDecisionPanel != null) catchDecisionPanel.SetActive(false);
            gameController?.ReleaseCaughtFish();
        }

        // -------------------------------------------------------------------------
        // Mysterious Wanderer Speech Bubble Actions (Strictly Sell Fish & Lore)
        // -------------------------------------------------------------------------

        private void ShowWandererDialogue(DialogueNodeData node)
        {
            if (node == null || wandererSpeechBubble == null) return;
            CloseAllModals();
            if (hamburgerDropdown != null) hamburgerDropdown.SetOpen(false);

            bool showCh2Identity = customizationManager != null &&
                                   customizationManager.ActiveGameMode == GameModeType.Story &&
                                   customizationManager.CurrentStoryChapter >= 2 &&
                                   !customizationManager.HasQuestionedWandererInCh2;
            wandererSpeechBubble.SetPrimaryCallbacks(OnClickSellBucket, OnClickAskWandererLore, OnClickCloseWanderer);
            wandererSpeechBubble.ConfigureChapter2IdentityButton(showCh2Identity, OnClickAskWandererIdentity);
            RefreshWandererMissionUi();
            wandererSpeechBubble.OpenBubble(node.speaker, node.line, BuildBucketSummaryText());
        }

        private void RefreshWandererMissionUi()
        {
            if (wandererSpeechBubble == null) return;
            bool isStory = customizationManager != null && customizationManager.ActiveGameMode == GameModeType.Story;
            if (!isStory)
            {
                wandererSpeechBubble.ConfigureWandererMissionStrip(false, "", false, "", null);
                return;
            }

            WandererMissionDefinition mission = customizationManager.ActiveWandererMission;
            if (mission == null)
            {
                wandererSpeechBubble.ConfigureWandererMissionStrip(
                    true,
                    "<color=#9EE8D0><b>WANDERER COVENANT COMPLETE (5/5)</b></color> — The mist remembers every catch you gave him.",
                    false,
                    "",
                    null);
                return;
            }

            int prog = customizationManager.WandererMissionProgress;
            bool ready = customizationManager.IsActiveWandererMissionReady;
            string progColor = ready ? "#5EF2B8" : "#F5D76E";
            string text = $"<color=#F5D76E><b>MISSION {mission.index + 1}/5: {mission.title}</b></color> — {mission.description}  <color={progColor}>({prog}/{mission.targetCount})</color>  <color=#FF9E80>[+{mission.hazePenalty}% Haze]</color>";
            wandererSpeechBubble.ConfigureWandererMissionStrip(
                true,
                text,
                ready,
                $"Claim (+{mission.coinReward}g)",
                OnClickClaimWandererMission);
        }

        public void OnClickClaimWandererMission()
        {
            if (gameController == null) return;
            if (!gameController.ClaimActiveWandererMission(out WandererMissionDefinition claimed, out int rewardCoins, out int hazePenalty))
                return;

            RefreshTopHud();
            RefreshWandererMissionUi();
            if (wandererSpeechBubble != null && claimed != null && !IsStoryEndingPlaying)
            {
                wandererSpeechBubble.PlayLine(
                    $"Magnificent devotion... '{claimed.title}' is complete! Take +{rewardCoins}g—feel how thick the lake's mist grows around us...");
                SetPromptMessage($"Mission '{claimed.title}' claimed: +{rewardCoins}g  (Lake Haze +{hazePenalty}% — the fog thickens!)");
            }
        }

        public void OnClickAskWandererIdentity()
        {
            if (customizationManager == null ||
                customizationManager.ActiveGameMode != GameModeType.Story ||
                customizationManager.CurrentStoryChapter < 2 ||
                customizationManager.HasQuestionedWandererInCh2)
            {
                return;
            }

            if (wandererSpeechBubble != null)
            {
                wandererSpeechBubble.ConfigureChapter2IdentityButton(false, null);
                wandererSpeechBubble.CloseBubble();
            }

            EnsureStoryEncounterReady();
            if (storyEncounterUi != null)
            {
                storyEncounterUi.BeginChapter2QuestioningScene(() =>
                {
                    customizationManager.MarkQuestionedWandererInCh2();
                    SetPromptMessage("Chapter 2 — The Wanderer dodged your questions... Keep exploring the lake's mystery.");
                });
            }
            else
            {
                customizationManager.MarkQuestionedWandererInCh2();
            }
        }

        public void OnClickSellBucket()
        {
            if (gameController == null) return;

            int earned = gameController.SellAllUnlockedFish(out int soldCount, out int keptCount);
            if (IsStoryEndingPlaying) return;
            if (wandererSpeechBubble != null)
            {
                wandererSpeechBubble.UpdateBucketSummary(BuildBucketSummaryText());
                RefreshWandererMissionUi();
                if (soldCount > 0)
                {
                    string keptNote = keptCount > 0 ? $" ({keptCount} ★ Collection fish kept safe!)" : "";
                    wandererSpeechBubble.PlayLine(
                        $"Magnificent... {soldCount} specimen(s) traded for +{earned}g!{keptNote}");
                    SetPromptMessage($"Sold {soldCount} fish to The Wanderer for +{earned}g!{keptNote}");
                }
                else if (keptCount > 0)
                {
                    wandererSpeechBubble.PlayLine(
                        $"All {keptCount} fish in your inventory are marked ★ Collection. Press [I] to unlock or sell individual fish.");
                    SetPromptMessage("All stored fish are protected in ★ Collection — press [I] for Inventory.");
                }
                else
                {
                    wandererSpeechBubble.PlayLine(
                        "Your inventory holds only lake water, angler. Catch fish at the pier on the right, then bring them to me.");
                    SetPromptMessage("Inventory is empty — catch fish at the Pier first.");
                }
            }
        }

        public void OnClickAskWandererLore()
        {
            if (wandererSpeechBubble == null) return;
            DialogueNodeData lore = ecoHorrorManager != null ? ecoHorrorManager.GetLoreNode() : null;
            string line = lore != null
                ? lore.line
                : "The mist thickens whenever rare fish vanish into my jars... release a few catches if you seek calmer waters.";
            wandererSpeechBubble.PlayLine(line);
        }

        public void OnClickCloseWanderer()
        {
            wandererSpeechBubble?.CloseBubble();
        }

        private string BuildBucketSummaryText()
        {
            if (customizationManager == null) return "Inventory: 0 fish";
            var bucket = customizationManager.State.bucket;
            if (bucket == null || bucket.Count == 0) return "Inventory: Empty (0g)";

            int unlockedCount = 0;
            int unlockedValue = 0;
            int keptCount = 0;
            for (int i = 0; i < bucket.Count; i++)
            {
                if (bucket[i].isKeptForCollection) keptCount++;
                else { unlockedCount++; unlockedValue += bucket[i].sellPrice; }
            }
            string keptStr = keptCount > 0 ? $"  |  ★ Kept: {keptCount}" : "";
            return $"For Sale: {unlockedCount} (+{unlockedValue}g){keptStr}";
        }

        // -------------------------------------------------------------------------
        // Standalone Shop Upgrade Actions
        // -------------------------------------------------------------------------

        public void OnClickUpgradeRod()
        {
            bool ok = customizationManager != null && customizationManager.TryUpgradeRod();
            if (ok) _playUpgradeAuraOnShopClose = true;
            SyncFishingStats();
            string msg = ok
                ? $"Upgraded to {customizationManager.ActiveRod?.displayName}! (Close Shop to watch Aura)"
                : UpgradeFailMessage(customizationManager != null ? customizationManager.GetRodUpgradeCost() : -1, "Rod");
            SetShopFeedback(msg, ok);
        }

        public void OnClickUpgradeFocusControl()
        {
            bool ok = customizationManager != null && customizationManager.TryUpgradeFocusControl();
            if (ok) _playUpgradeAuraOnShopClose = true;
            SyncFishingStats();
            string msg = ok
                ? $"Focus Control upgraded to Lv {customizationManager.State.upgrades.focusControlLevel}!"
                : UpgradeFailMessage(customizationManager != null ? customizationManager.GetFocusUpgradeCost() : -1, "Focus Control");
            SetShopFeedback(msg, ok);
        }

        public void OnClickUpgradeLuck()
        {
            bool ok = customizationManager != null && customizationManager.TryUpgradeLuck();
            if (ok) _playUpgradeAuraOnShopClose = true;
            string msg = ok
                ? $"Angler Luck upgraded to Lv {customizationManager.State.upgrades.luckLevel}!"
                : UpgradeFailMessage(customizationManager != null ? customizationManager.GetLuckUpgradeCost() : -1, "Luck");
            SetShopFeedback(msg, ok);
        }

        public void OnClickSwitchVanSkin()
        {
            int cost = customizationManager != null ? customizationManager.VanSkinCost : 80;
            bool ok = customizationManager != null && customizationManager.TryCycleVanSkin();
            string msg = ok
                ? $"Camper Van repainted to Style #{customizationManager.State.upgrades.vanSkinIndex + 1}!"
                : $"Not enough coins for Camper Van paint (need {cost}g).";
            SetShopFeedback(msg, ok);
        }

        private void SyncFishingStats()
        {
            if (fishingController != null && customizationManager != null)
            {
                fishingController.ConfigureStats(
                    customizationManager.TotalBarWidth01,
                    customizationManager.State.upgrades.rodIndex + 1);
            }
        }

        private void SetShopFeedback(string msg, bool success)
        {
            SetPromptMessage(msg);
            if (shopFeedbackText != null)
            {
                string hex = success ? "#49E29A" : "#FF9E80";
                shopFeedbackText.text = $"<color={hex}>{msg}</color>";
            }
            RefreshShopStats();
        }

        // -------------------------------------------------------------------------
        // Fishing Focus Bar & HUD Refresh
        // -------------------------------------------------------------------------

        private void HandleFishingState(FishingMinigameController.FishingState state)
        {
            if (state != FishingMinigameController.FishingState.Idle)
            {
                CloseAllOverlays();
            }

            if (focusBarPanel != null)
            {
                focusBarPanel.SetActive(state == FishingMinigameController.FishingState.ReelingFocusBar);
            }
        }

        private void UpdateFocusBarVisuals(float barCenter, float barWidth, float fishPos, float progress)
        {
            if (focusZoneRect != null)
            {
                float half = barWidth * 0.5f;
                focusZoneRect.anchorMin = new Vector2(Mathf.Clamp01(barCenter - half), 0f);
                focusZoneRect.anchorMax = new Vector2(Mathf.Clamp01(barCenter + half), 1f);
            }

            if (fishMarkerRect != null)
            {
                fishMarkerRect.anchorMin = new Vector2(fishPos, 0.5f);
                fishMarkerRect.anchorMax = new Vector2(fishPos, 0.5f);
            }

            if (catchProgressFill != null)
            {
                catchProgressFill.fillAmount = progress;
            }
        }

        private void ShowCatchDecision(FishSpeciesData species, CaughtFishRecord record)
        {
            CloseAllOverlays();
            if (catchDecisionPanel != null) catchDecisionPanel.SetActive(true);
            bool isMutated = (record != null && record.isMutated) || (species != null && species.isMutant);
            if (catchFishIconImage != null)
            {
                Sprite icon = fishDatabase != null ? fishDatabase.GetRepresentativeIcon(species.id) : null;
                catchFishIconImage.sprite = icon;
                catchFishIconImage.color = isMutated ? new Color(0.58f, 1.0f, 0.78f, 1f) : Color.white;
                catchFishIconImage.preserveAspect = true;
                catchFishIconImage.gameObject.SetActive(icon != null);
            }
            if (catchTitleText != null)
            {
                string mutTag = isMutated ? " <color=#5EF2B8>[MUTATED]</color>" : "";
                catchTitleText.text = $"{species.commonName}{mutTag} [{species.rarity}] — {record.weightKg:0.00} kg";
            }
            if (catchFactsText != null)
            {
                catchFactsText.text =
                    $"<i>{species.scientificName}</i> | IUCN: <b>{species.iucnStatus}</b>\n" +
                    $"{species.ecologyFact}\n" +
                    $"Sell Value: {record.sellPrice}g (Keep) or Release (+Eco Balance)";
            }
        }

        private void RefreshTopHud()
        {
            RefreshTopHudCore();
            RefreshStatsHud();
            if (IsShopOpen) RefreshShopStats();
            if (IsInventoryOpen && fishInventoryUi != null) fishInventoryUi.RefreshInventory();
            if (bottomHotbarUi != null) bottomHotbarUi.RefreshHotbar();
            if (IsWandererPanelOpen && wandererSpeechBubble != null)
            {
                wandererSpeechBubble.UpdateBucketSummary(BuildBucketSummaryText());
                RefreshWandererMissionUi();
            }
        }

        private void RefreshStatsHud()
        {
            if (statsHudText == null || customizationManager == null) return;
            FishingRodData rod = customizationManager.ActiveRod;
            string rodName = rod != null ? rod.displayName : "Rod";
            RodSkinDefinition skin = customizationManager.EquippedRodSkin;
            string skinTag = skin != null ? $" [{skin.displayName}]" : "";
            statsHudText.text = $"Rod: {rodName}{skinTag}   |   Luck {customizationManager.TotalLuckPercent:0}%   |   Focus Bar {customizationManager.TotalBarWidthPercent:0.#}%";
        }

        private void RefreshShopStats()
        {
            if (shopStatsText == null || customizationManager == null) return;

            CustomizationManager cm = customizationManager;
            PlayerUpgradeState u = cm.State.upgrades;
            FishingRodData rod = cm.ActiveRod;
            FishingRodData next = cm.NextRod;
            int maxLv = PlayerStatCalculator.MaxCharacterLevel;

            var sb = new StringBuilder();
            sb.AppendLine($"<b>Available Coins: <color=#49E29A>{cm.State.coins}g</color></b>");
            sb.AppendLine();

            if (rod != null)
            {
                int tier = Mathf.Min(u.rodIndex + 1, cm.RodCount);
                sb.AppendLine($"<b>1. FISHING ROD</b> — <color=#7CC6FE>{rod.displayName}</color>  (Tier {tier}/{cm.RodCount})");
                sb.AppendLine($"   Active Stats:  Luck <b>+{rod.luckPercent:0}%</b>   |   Focus Bar <b>{rod.barWidthPercent:0}%</b>   |   Sell Bonus <b>+{rod.sellBonusPercent:0}%</b>");
                if (next != null)
                {
                    sb.AppendLine($"   <color=#E8833A>Next Tier ({next.displayName} — {next.upgradeCost}g):</color>  Luck {rod.luckPercent:0}% -> <b>{next.luckPercent:0}%</b>   |   Bar {rod.barWidthPercent:0}% -> <b>{next.barWidthPercent:0}%</b>   |   Sell +{next.sellBonusPercent:0}%");
                }
                else
                {
                    sb.AppendLine("   <color=#49E29A>Maximum Rod Tier Equipped!</color>");
                }
            }

            sb.AppendLine();
            sb.AppendLine("<b>2. ANGLER STATS & CAMPER VAN</b>");
            sb.AppendLine($"   Angler Luck:       Lv {u.luckLevel}/{maxLv} (+{cm.CharacterLuckPercent:0}%)   {NextStatText(u.luckLevel, maxLv, PlayerStatCalculator.CharacterLuckPercentAtLevel(u.luckLevel + 1), cm.GetLuckUpgradeCost())}");
            sb.AppendLine($"   Focus Control:     Lv {u.focusControlLevel}/{maxLv} (+{cm.FocusBonusPercent:0.#}% bar)   {NextStatText(u.focusControlLevel, maxLv, PlayerStatCalculator.FocusBonusPercentAtLevel(u.focusControlLevel + 1), cm.GetFocusUpgradeCost())}");
            sb.AppendLine($"   Camper Van Paint:  Style #{u.vanSkinIndex + 1}/{cm.VanSkinVariantCount}   <color=#E8833A>Next Paint: {cm.VanSkinCost}g</color>");
            string remoteStatus = cm.IsRemoteSellReleaseUnlocked
                ? "<color=#49E29A>[UNLOCKED]</color>"
                : (cm.IsMaxRodUnlocked
                    ? $"<color=#F5D76E>[READY — Unlock in Inventory [I] for {cm.RemoteSellReleaseUnlockCost}g]</color>"
                    : $"<color=#FF9E80>[LOCKED — Need MAX Rod + {cm.RemoteSellReleaseUnlockCost}g]</color>");
            sb.AppendLine($"   Remote Sell/Release: {remoteStatus}");
            sb.AppendLine();
            sb.AppendLine($"<b>COMBINED TOTALS:</b>   Total Luck <color=#49E29A>{cm.TotalLuckPercent:0}%</color>   |   Focus Bar Width <color=#7CC6FE>{cm.TotalBarWidthPercent:0.#}%</color>   |   Sell Bonus <color=#E8833A>+{cm.ActiveSellBonusPercent:0}%</color>");

            shopStatsText.text = sb.ToString();
        }

        private static string NextStatText(int level, int maxLevel, float nextBonus, int cost)
        {
            if (level >= maxLevel || cost < 0) return "<color=#49E29A>[MAX]</color>";
            return $"<color=#E8833A>-> +{nextBonus:0.#}%  (Cost {cost}g)</color>";
        }

        private static string UpgradeFailMessage(int cost, string what)
        {
            return cost < 0
                ? $"{what} is already at max level."
                : $"Not enough coins for {what} upgrade (need {cost}g).";
        }

        private void RefreshTopHudCore()
        {
            if (dayWeatherText != null && dayWeatherFsm != null)
            {
                int corruption = ecoHorrorManager != null ? ecoHorrorManager.EcosystemCorruption : 0;
                bool isStory = customizationManager != null && customizationManager.ActiveGameMode == GameModeType.Story;
                string modeLabel = isStory
                    ? $"Story Ch.{customizationManager.CurrentStoryChapter}"
                    : "Freeplay";
                string dayLabel = isStory
                    ? $"Day {dayWeatherFsm.DayCount}/{CustomizationManager.StoryMaxDays}"
                    : $"Day {dayWeatherFsm.DayCount}";
                string phase = dayWeatherFsm.CurrentTimeOfDayLabel;
                _lastDisplayedTimePhase = phase;
                string timeTag = dayWeatherFsm.IsNight ? "Night (Sleep at Van)" : phase;
                dayWeatherText.text = $"{modeLabel}  |  {dayLabel} ({timeTag})  |  {dayWeatherFsm.CurrentWeather}  |  Lake Haze: {corruption}%";
            }

            if (coinsBucketText != null && customizationManager != null)
            {
                SaveData s = customizationManager.State;
                int totalSpecies = fishDatabase != null && fishDatabase.AllSpecies != null && fishDatabase.AllSpecies.Count > 0
                    ? fishDatabase.AllSpecies.Count
                    : 20;
                coinsBucketText.text = $"Coins: {s.coins}g  |  Inventory [I]: {s.bucket.Count}  |  Journal: {s.discoveredSpeciesIds.Count}/{totalSpecies}";
            }
        }

        private void SetPromptMessage(string msg)
        {
            if (bottomPromptText != null) bottomPromptText.text = msg;
        }

        private ScrollRect _journalScrollRect;

        private void EnsureJournalScrollable()
        {
            if (journalBodyText == null || journalModal == null) return;

            Transform modalT = journalModal.transform;
            Transform existingScroll = modalT.Find("JournalScrollView");
            if (existingScroll != null)
            {
                _journalScrollRect = existingScroll.GetComponent<ScrollRect>();
                return;
            }

            // Wrap JournalBody inside a clipped, vertical ScrollRect so entries NEVER overflow the modal box!
            GameObject scrollObj = new GameObject("JournalScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollObj.transform.SetParent(modalT, false);
            RectTransform srRt = scrollObj.GetComponent<RectTransform>();
            srRt.anchorMin = new Vector2(0.5f, 0.5f);
            srRt.anchorMax = new Vector2(0.5f, 0.5f);
            srRt.anchoredPosition = new Vector2(0f, 6f);
            srRt.sizeDelta = new Vector2(780f, 392f);
            scrollObj.GetComponent<Image>().color = new Color(0.04f, 0.05f, 0.14f, 0.92f);

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewport.transform.SetParent(scrollObj.transform, false);
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(14f, 10f);
            vpRt.offsetMax = new Vector2(-14f, -10f);
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.004f);

            journalBodyText.transform.SetParent(viewport.transform, false);
            RectTransform bodyRt = journalBodyText.rectTransform;
            bodyRt.anchorMin = new Vector2(0f, 1f);
            bodyRt.anchorMax = new Vector2(1f, 1f);
            bodyRt.pivot = new Vector2(0.5f, 1f);
            bodyRt.anchoredPosition = Vector2.zero;
            bodyRt.sizeDelta = new Vector2(0f, 372f);

            journalBodyText.fontSize = 15.5f;
            journalBodyText.textWrappingMode = TextWrappingModes.Normal;
            journalBodyText.overflowMode = TextOverflowModes.Overflow;
            journalBodyText.alignment = TextAlignmentOptions.TopLeft;

            ContentSizeFitter fitter = journalBodyText.GetComponent<ContentSizeFitter>() ?? journalBodyText.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _journalScrollRect = scrollObj.GetComponent<ScrollRect>();
            _journalScrollRect.viewport = vpRt;
            _journalScrollRect.content = bodyRt;
            _journalScrollRect.horizontal = false;
            _journalScrollRect.vertical = true;
            _journalScrollRect.movementType = ScrollRect.MovementType.Clamped;
            _journalScrollRect.scrollSensitivity = 32f;

            // Keep Close button in front
            Transform closeBtn = modalT.Find("CloseJournalBtn");
            if (closeBtn != null) closeBtn.SetAsLastSibling();
        }

        private void RebuildJournalText()
        {
            if (journalBodyText == null || fishDatabase == null || customizationManager == null) return;
            EnsureJournalScrollable();

            StringBuilder sb = new StringBuilder();
            var discovered = customizationManager.State.discoveredSpeciesIds;
            foreach (FishSpeciesData fish in fishDatabase.AllSpecies)
            {
                bool known = discovered.Contains(fish.id);
                if (known)
                {
                    sb.AppendLine($"<b><color=#7CC6FE>{fish.commonName}</color></b> (<i>{fish.scientificName}</i>) <color=#F5D76E>[{fish.rarity}]</color> — IUCN: <b>{fish.iucnStatus}</b>");
                    sb.AppendLine($"   <color=#C8D6EA>Weather: {fish.preferredWeather}  |  {fish.habitatFact}</color>");
                    sb.AppendLine();
                }
                else
                {
                    sb.AppendLine($"<b><color=#8E9BB0>???</color></b> [{fish.rarity}] — Preferred Weather: {fish.preferredWeather}");
                    sb.AppendLine();
                }
            }
            journalBodyText.text = sb.ToString().TrimEnd();
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(journalBodyText.rectTransform);
            if (_journalScrollRect != null) _journalScrollRect.verticalNormalizedPosition = 1f;
        }
    }
}
