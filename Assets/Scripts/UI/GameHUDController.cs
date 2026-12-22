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

        public bool IsTitleDashboardOpen => titleDashboardUi != null && titleDashboardUi.IsOpen;
        public bool IsDaySummaryOpen => daySummaryModalUi != null && daySummaryModalUi.IsOpen;
        public bool IsShopOpen => shopModal != null && shopModal.IsOpen;
        public bool IsInventoryOpen => fishInventoryUi != null && fishInventoryUi.IsOpen;
        public bool IsJournalOpen => journalModal != null && journalModal.IsOpen;
        public bool IsSettingsOpen => settingsModal != null && settingsModal.IsOpen;

        /// <summary>True while the NPC overhead speech bubble is open (drives Wanderer TALKING state).</summary>
        public bool IsWandererPanelOpen => wandererSpeechBubble != null && wandererSpeechBubble.IsOpen;

        /// <summary>True when a full modal, Sleep Summary, or Title Dashboard is open and world [E]/movement inputs should be blocked.</summary>
        public bool IsBlockingWorldInteract => IsTitleDashboardOpen || IsDaySummaryOpen || IsShopOpen || IsInventoryOpen || IsJournalOpen || IsSettingsOpen;

        /// <summary>True when floating proximity [E] badges should hide cleanly.</summary>
        public bool IsWorldPromptSuppressed =>
            IsBlockingWorldInteract ||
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
                titleDashboardUi.ShowImmediate();
                SetGameplayHudVisible(false);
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
            SetGameplayHudVisible(true);
            RefreshTopHud();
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

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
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
            }
        }

        // -------------------------------------------------------------------------
        // Hamburger Menu (3-Line Dropdown) & Exclusive Modals
        // -------------------------------------------------------------------------

        public void OnClickToggleHamburgerMenu()
        {
            if (IsFishingMinigameActive() || IsDaySummaryOpen) return;
            if (hamburgerDropdown != null)
            {
                hamburgerDropdown.ToggleDropdown();
            }
        }

        public void OnClickMenuOpenShop()
        {
            if (IsFishingMinigameActive() || IsDaySummaryOpen) return;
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
            if (IsFishingMinigameActive() || IsTitleDashboardOpen || IsDaySummaryOpen) return;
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
            if (IsFishingMinigameActive() || IsDaySummaryOpen) return;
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
            if (IsFishingMinigameActive() || IsTitleDashboardOpen || IsDaySummaryOpen) return;
            bool wasOpenOnFish = IsInventoryOpen && fishInventoryUi != null && !fishInventoryUi.IsOnRodSkinsTab;
            CloseAllOverlays();
            if (!wasOpenOnFish && fishInventoryUi != null)
            {
                fishInventoryUi.OpenToFishTab();
            }
        }

        public void OnClickOpenRodSkinsInventory()
        {
            if (IsFishingMinigameActive() || IsTitleDashboardOpen || IsDaySummaryOpen) return;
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

        public void OnClickReturnToDashboard()
        {
            if (IsFishingMinigameActive()) return;
            CloseAllOverlays();
            if (settingsModal != null) settingsModal.SetOpen(false, true);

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

            wandererSpeechBubble.OpenBubble(node.speaker, node.line, BuildBucketSummaryText());
        }

        public void OnClickSellBucket()
        {
            if (gameController == null) return;

            int earned = gameController.SellAllUnlockedFish(out int soldCount, out int keptCount);
            if (wandererSpeechBubble != null)
            {
                wandererSpeechBubble.UpdateBucketSummary(BuildBucketSummaryText());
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
            if (catchFishIconImage != null)
            {
                Sprite icon = fishDatabase != null ? fishDatabase.GetRepresentativeIcon(species.id) : null;
                catchFishIconImage.sprite = icon;
                catchFishIconImage.preserveAspect = true;
                catchFishIconImage.gameObject.SetActive(icon != null);
            }
            if (catchTitleText != null)
            {
                catchTitleText.text = $"{species.commonName} [{species.rarity}] — {record.weightKg:0.00} kg";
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
                dayWeatherText.text = $"Day {dayWeatherFsm.DayCount}  |  {dayWeatherFsm.CurrentWeather}  |  Lake Haze: {corruption}%";
            }

            if (coinsBucketText != null && customizationManager != null)
            {
                SaveData s = customizationManager.State;
                coinsBucketText.text = $"Coins: {s.coins}g  |  Inventory [I]: {s.bucket.Count}  |  Journal: {s.discoveredSpeciesIds.Count}/8";
            }
        }

        private void SetPromptMessage(string msg)
        {
            if (bottomPromptText != null) bottomPromptText.text = msg;
        }

        private void RebuildJournalText()
        {
            if (journalBodyText == null || fishDatabase == null || customizationManager == null) return;

            StringBuilder sb = new StringBuilder();
            var discovered = customizationManager.State.discoveredSpeciesIds;
            foreach (FishSpeciesData fish in fishDatabase.AllSpecies)
            {
                bool known = discovered.Contains(fish.id);
                if (known)
                {
                    sb.AppendLine($"<b>{fish.commonName}</b> (<i>{fish.scientificName}</i>) [{fish.rarity}] — IUCN: {fish.iucnStatus}");
                    sb.AppendLine($"  Weather: {fish.preferredWeather} | {fish.habitatFact}");
                }
                else
                {
                    sb.AppendLine($"<b>???</b> [{fish.rarity}] — Preferred Weather: {fish.preferredWeather}");
                }
            }
            journalBodyText.text = sb.ToString();
        }
    }
}
