using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using StrandedAngler.Core;
using StrandedAngler.Customization;
using StrandedAngler.Data;
using StrandedAngler.Player;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Full visual Fish Inventory & Collection modal.
    /// Lets players browse all caught fish with their pixel-art sprites, filter by All / For Sale / Collection,
    /// hold any stored fish visibly in hand while walking around, mark favorite catches as ★ Collection
    /// (protecting them from Sell All), sell individual fish on demand, or release them for Eco Balance.
    /// </summary>
    public class FishInventoryUI : MonoBehaviour
    {
        private enum FilterTab
        {
            All = 0,
            ForSale = 1,
            Collection = 2,
            RodSkins = 3
        }

        private enum RodSelectionKind
        {
            None,
            OwnedRodTier,
            BaseLookDetach,
            CosmeticSkin
        }

        [Header("References")]
        [SerializeField] private ModalPopAnimator modalAnimator;
        [SerializeField] private GameController gameController;
        [SerializeField] private CustomizationManager customizationManager;
        [SerializeField] private FishDatabase fishDatabase;
        [SerializeField] private PlayerInventoryVisual2D inventoryVisual;
        [SerializeField] private GameHUDController hudController;

        private bool _uiBuilt;
        private FilterTab _activeTab = FilterTab.All;
        private int _selectedBucketIndex = -1;
        private RodSelectionKind _selectedRodKind = RodSelectionKind.None;
        private int _selectedRodTierIndex;
        private string _selectedSkinId = string.Empty;

        // Runtime UI references
        private TMP_Text _summaryText;
        private TMP_Text _feedbackText;
        private Button _tabAllBtn;
        private Button _tabSaleBtn;
        private Button _tabCollectionBtn;
        private Button _tabRodSkinsBtn;
        private TMP_Text _tabAllLabel;
        private TMP_Text _tabSaleLabel;
        private TMP_Text _tabCollectionLabel;
        private TMP_Text _tabRodSkinsLabel;

        private Transform _gridContent;
        private TMP_Text _emptyHintText;

        // Right-side inspector widgets
        private Image _detailIcon;
        private TMP_Text _detailTitle;
        private TMP_Text _detailMeta;
        private TMP_Text _detailFacts;
        private TMP_Text _detailStatusBadge;
        private Button _btnCollectionToggle;
        private TMP_Text _btnCollectionLabel;
        private Button _btnHoldToggle;
        private TMP_Text _btnHoldLabel;
        private Button _btnSellOne;
        private TMP_Text _btnSellOneLabel;
        private Button _btnReleaseOne;
        private TMP_Text _btnReleaseOneLabel;
        private Button _btnRodAction;
        private TMP_Text _btnRodActionLabel;
        private Button _btnSellAllUnlocked;
        private TMP_Text _btnSellAllLabel;

        private readonly List<GameObject> _spawnedSlots = new List<GameObject>();

        public bool IsOpen => modalAnimator != null && modalAnimator.IsOpen;
        public bool IsOnRodSkinsTab => _activeTab == FilterTab.RodSkins;

        public void Initialize(
            ModalPopAnimator modal,
            GameController gc,
            CustomizationManager cm,
            FishDatabase db,
            PlayerInventoryVisual2D visual,
            GameHUDController hud)
        {
            modalAnimator = modal;
            gameController = gc;
            customizationManager = cm;
            fishDatabase = db;
            inventoryVisual = visual;
            hudController = hud;
        }

        private void Awake()
        {
            if (modalAnimator == null) modalAnimator = GetComponent<ModalPopAnimator>();
            if (gameController == null) gameController = FindAnyObjectByType<GameController>();
            if (customizationManager == null) customizationManager = FindAnyObjectByType<CustomizationManager>();
            if (fishDatabase == null) fishDatabase = FindAnyObjectByType<FishDatabase>();
            if (inventoryVisual == null) inventoryVisual = FindAnyObjectByType<PlayerInventoryVisual2D>();
            if (hudController == null) hudController = FindAnyObjectByType<GameHUDController>();

            EnsureUiBuilt();
        }

        public void SetOpen(bool open, bool instant = false)
        {
            EnsureUiBuilt();
            if (open)
            {
                SetFeedback("Select any fish to Hold, mark as ★ Collection, or Sell. Use ROD SKINS tab for cosmetic skins.");
                RefreshInventory();
            }

            if (modalAnimator != null)
            {
                modalAnimator.SetOpen(open, instant);
            }
            else
            {
                gameObject.SetActive(open);
            }
        }

        public void OpenToRodSkinsTab()
        {
            _activeTab = FilterTab.RodSkins;
            SetOpen(true);
        }

        public void OpenToFishTab()
        {
            if (_activeTab == FilterTab.RodSkins) _activeTab = FilterTab.All;
            SetOpen(true);
        }

        public void RefreshInventory()
        {
            EnsureUiBuilt();
            if (customizationManager == null) customizationManager = FindAnyObjectByType<CustomizationManager>();
            if (fishDatabase == null) fishDatabase = FindAnyObjectByType<FishDatabase>();
            if (inventoryVisual == null) inventoryVisual = FindAnyObjectByType<PlayerInventoryVisual2D>();

            var bucket = customizationManager != null ? customizationManager.State.bucket : null;
            int totalCount = bucket != null ? bucket.Count : 0;
            int collectionCount = 0;
            int unlockedCount = 0;
            int unlockedValue = 0;

            if (bucket != null)
            {
                for (int i = 0; i < bucket.Count; i++)
                {
                    if (bucket[i] == null) continue;
                    if (bucket[i].isKeptForCollection)
                    {
                        collectionCount++;
                    }
                    else
                    {
                        unlockedCount++;
                        unlockedValue += bucket[i].sellPrice;
                    }
                }
            }

            int coins = customizationManager != null ? customizationManager.State.coins : 0;
            if (_summaryText != null)
            {
                _summaryText.text =
                    $"Stored: <b>{totalCount}</b>   |   <color=#F5D76E>★ Collection: {collectionCount}</color>   |   Unlocked Value: <color=#49E29A>{unlockedValue}g</color>   |   Coins: <b>{coins}g</b>";
            }

            if (_tabAllLabel != null) _tabAllLabel.text = $"ALL ({totalCount})";
            if (_tabSaleLabel != null) _tabSaleLabel.text = $"SALE ({unlockedCount})";
            if (_tabCollectionLabel != null) _tabCollectionLabel.text = $"★ KEPT ({collectionCount})";
            if (_tabRodSkinsLabel != null) _tabRodSkinsLabel.text = "ROD SKINS";

            UpdateTabColors();

            bool remoteUnlocked = customizationManager != null && customizationManager.IsRemoteSellReleaseUnlocked;
            bool maxRodReached = customizationManager != null && customizationManager.IsMaxRodUnlocked;
            int unlockCost = customizationManager != null ? customizationManager.RemoteSellReleaseUnlockCost : 1500;

            if (_btnSellAllUnlocked != null)
            {
                Image bulkImg = _btnSellAllUnlocked.GetComponent<Image>();
                if (remoteUnlocked)
                {
                    _btnSellAllUnlocked.interactable = unlockedCount > 0;
                    if (bulkImg != null) bulkImg.color = new Color(0.91f, 0.51f, 0.23f, 1f);
                    if (_btnSellAllLabel != null)
                    {
                        _btnSellAllLabel.color = new Color(0.05f, 0.06f, 0.14f, 1f);
                        _btnSellAllLabel.text = unlockedCount > 0
                            ? $"Sell All Unlocked ({unlockedCount} fish -> +{unlockedValue}g)"
                            : "No Unlocked Fish to Sell";
                    }
                }
                else if (maxRodReached)
                {
                    _btnSellAllUnlocked.interactable = true;
                    if (bulkImg != null) bulkImg.color = new Color(0.95f, 0.78f, 0.30f, 1f);
                    if (_btnSellAllLabel != null)
                    {
                        _btnSellAllLabel.color = new Color(0.05f, 0.06f, 0.14f, 1f);
                        _btnSellAllLabel.text = $"Unlock Remote Sell & Release ({unlockCost}g)";
                    }
                }
                else
                {
                    _btnSellAllUnlocked.interactable = true;
                    if (bulkImg != null) bulkImg.color = new Color(0.24f, 0.26f, 0.38f, 1f);
                    if (_btnSellAllLabel != null)
                    {
                        _btnSellAllLabel.color = new Color(0.86f, 0.88f, 0.94f, 1f);
                        _btnSellAllLabel.text = $"[LOCKED] Remote Sell & Release (MAX Rod + {unlockCost}g)";
                    }
                }
            }

            // Clear existing grid cards
            for (int i = 0; i < _spawnedSlots.Count; i++)
            {
                if (_spawnedSlots[i] != null) Destroy(_spawnedSlots[i]);
            }
            _spawnedSlots.Clear();

            // Branch cleanly when viewing the ROD SKINS tab!
            if (_activeTab == FilterTab.RodSkins)
            {
                PopulateRodSkinsGrid();
                RefreshRodSkinInspector();
                return;
            }

            // Fish tabs: build filtered index list
            var visibleIndices = new List<int>();
            if (bucket != null)
            {
                for (int i = 0; i < bucket.Count; i++)
                {
                    CaughtFishRecord rec = bucket[i];
                    if (rec == null) continue;
                    if (_activeTab == FilterTab.ForSale && rec.isKeptForCollection) continue;
                    if (_activeTab == FilterTab.Collection && !rec.isKeptForCollection) continue;
                    visibleIndices.Add(i);
                }
            }

            if (!visibleIndices.Contains(_selectedBucketIndex))
            {
                _selectedBucketIndex = visibleIndices.Count > 0 ? visibleIndices[0] : -1;
            }

            if (_emptyHintText != null)
            {
                _emptyHintText.gameObject.SetActive(visibleIndices.Count == 0);
                if (visibleIndices.Count == 0)
                {
                    _emptyHintText.text = _activeTab == FilterTab.Collection
                        ? "No fish marked for ★ Collection yet.\nSelect any fish in ALL and click '★ Keep in Collection' to protect it!"
                        : (_activeTab == FilterTab.ForSale
                            ? "No unlocked fish for sale.\nAll your stored catches are currently protected in ★ Collection!"
                            : "Your Fish Inventory is empty!\nWalk to the Pier, press [E] to fish, and choose 'Store in Inventory'.");
                }
            }

            for (int v = 0; v < visibleIndices.Count; v++)
            {
                int bucketIdx = visibleIndices[v];
                CaughtFishRecord rec = bucket[bucketIdx];
                FishSpeciesData species = fishDatabase != null ? fishDatabase.GetById(rec.speciesId) : null;
                CreateFishSlotCard(bucketIdx, rec, species);
            }

            RefreshInspectorPanel();
        }

        // -------------------------------------------------------------------------
        // ROD SKINS TAB (Cosmetic Rod Skins ONLY — never switches rod upgrade grade!)
        // -------------------------------------------------------------------------
        private void PopulateRodSkinsGrid()
        {
            if (_emptyHintText != null) _emptyHintText.gameObject.SetActive(false);
            if (customizationManager == null) return;

            int activeTier = customizationManager.ActiveRodIndex;
            string activeSkin = customizationManager.EquippedRodSkinId;

            if (_selectedRodKind == RodSelectionKind.None || _selectedRodKind == RodSelectionKind.OwnedRodTier)
            {
                if (!string.IsNullOrEmpty(activeSkin))
                {
                    _selectedRodKind = RodSelectionKind.CosmeticSkin;
                    _selectedSkinId = activeSkin;
                }
                else
                {
                    _selectedRodKind = RodSelectionKind.BaseLookDetach;
                }
            }

            // 1. Detach Cosmetic Skin card ("Base Rod Look" — displays your current upgraded rod grade!)
            {
                FishingRodData activeRod = customizationManager.ActiveRod;
                string rodName = activeRod != null ? activeRod.displayName : "Upgraded Rod";
                Sprite baseSp = inventoryVisual != null ? inventoryVisual.GetTierRodSprite(activeTier) : null;
                bool isSel = _selectedRodKind == RodSelectionKind.BaseLookDetach;
                bool isUsingBase = string.IsNullOrEmpty(activeSkin);
                string badge = isUsingBase ? "<color=#49E29A><b>ACTIVE</b></color>" : "<color=#B8D4F8>BASE</color>";
                CreateRodOrSkinSlotCard(
                    "RodSkin_Base", "Base Rod Look", rodName, badge, baseSp,
                    new Color(0.62f, 0.72f, 0.88f, 1f), isSel,
                    () =>
                    {
                        _selectedRodKind = RodSelectionKind.BaseLookDetach;
                        RefreshInventory();
                    });
            }

            // 2. All 4 Cosmetic Rod Skins (Attachable to your current upgraded rod!)
            for (int i = 0; i < RodSkinCatalog.AllSkins.Length; i++)
            {
                RodSkinDefinition def = RodSkinCatalog.AllSkins[i];
                bool owned = customizationManager.IsRodSkinOwned(def.id);
                bool attached = string.Equals(activeSkin, def.id, System.StringComparison.OrdinalIgnoreCase);
                bool isSel = _selectedRodKind == RodSelectionKind.CosmeticSkin &&
                             string.Equals(_selectedSkinId, def.id, System.StringComparison.OrdinalIgnoreCase);
                Sprite skinSp = inventoryVisual != null ? inventoryVisual.GetCosmeticRodSkinSprite(def.id) : null;

                string badge = attached
                    ? "<color=#F5D76E><b>★ ATTACHED</b></color>"
                    : (owned ? "<color=#49E29A><b>OWNED</b></color>" : $"<color=#FF9E80><b>{def.unlockCost}g</b></color>");
                string sub = owned ? "Cosmetic skin" : $"Unlock ({def.unlockCost}g)";

                string capturedId = def.id;
                CreateRodOrSkinSlotCard(
                    $"RodSkin_{def.id}", def.displayName, sub, badge, skinSp,
                    new Color(0.42f, 0.78f, 0.98f, 1f), isSel,
                    () =>
                    {
                        _selectedRodKind = RodSelectionKind.CosmeticSkin;
                        _selectedSkinId = capturedId;
                        RefreshInventory();
                    });
            }
        }

        private void CreateRodOrSkinSlotCard(
            string objName, string title, string subtitle, string topBadge, Sprite sprite,
            Color barColor, bool selected, UnityEngine.Events.UnityAction onClick)
        {
            GameObject card = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Button));
            card.transform.SetParent(_gridContent, false);
            _spawnedSlots.Add(card);

            card.GetComponent<Image>().color = selected
                ? new Color(0.18f, 0.27f, 0.46f, 1f)
                : new Color(0.10f, 0.13f, 0.28f, 0.96f);

            GameObject stripe = new GameObject("TopBar", typeof(RectTransform), typeof(Image));
            stripe.transform.SetParent(card.transform, false);
            RectTransform sRt = stripe.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 1f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.pivot = new Vector2(0.5f, 1f);
            sRt.anchoredPosition = Vector2.zero;
            sRt.sizeDelta = new Vector2(0f, selected ? 7f : 4f);
            stripe.GetComponent<Image>().color = selected ? new Color(0.98f, 0.85f, 0.38f, 1f) : barColor;

            GameObject iconObj = new GameObject("RodIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(card.transform, false);
            RectTransform iRt = iconObj.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.5f, 0.58f);
            iRt.anchorMax = new Vector2(0.5f, 0.58f);
            iRt.anchoredPosition = Vector2.zero;
            iRt.sizeDelta = new Vector2(148f, 48f);
            Image iconImg = iconObj.GetComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            iconImg.sprite = sprite;
            iconImg.enabled = sprite != null;

            TMP_Text badgeTxt = CreateTmp(card.transform, "Badge",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-50f, -18f), new Vector2(96f, 20f),
                topBadge, 11, TextAlignmentOptions.Right);
            badgeTxt.raycastTarget = false;

            string shortTitle = title.Length > 18 ? title.Substring(0, 16) + ".." : title;
            TMP_Text label = CreateTmp(card.transform, "Label",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(176f, 40f),
                $"<b>{shortTitle}</b>\n<color=#B8D4F8>{subtitle}</color>", 12, TextAlignmentOptions.Center);
            label.raycastTarget = false;

            card.GetComponent<Button>().onClick.AddListener(onClick);
        }

        private void RefreshRodSkinInspector()
        {
            SetFishActionButtonsVisible(false);
            if (_btnRodAction != null) _btnRodAction.gameObject.SetActive(true);
            if (customizationManager == null) return;

            FishingRodData activeRod = customizationManager.ActiveRod;
            string activeRodName = activeRod != null ? activeRod.displayName : "Driftwood Rod";
            RodSkinDefinition equippedSkin = customizationManager.EquippedRodSkin;
            string activeSkinName = equippedSkin != null ? equippedSkin.displayName : "Base Rod Look";

            if (_selectedRodKind == RodSelectionKind.BaseLookDetach)
            {
                Sprite sp = inventoryVisual != null ? inventoryVisual.GetTierRodSprite(customizationManager.ActiveRodIndex) : null;
                if (_detailIcon != null) { _detailIcon.sprite = sp; _detailIcon.enabled = sp != null; }
                if (_detailTitle != null) _detailTitle.text = "Base Rod Look";
                if (_detailMeta != null) _detailMeta.text = $"Active Rod: <b>{activeRodName}</b>\nShows your upgraded fishing rod's native appearance.";
                bool isBase = string.IsNullOrEmpty(customizationManager.EquippedRodSkinId);
                if (_detailStatusBadge != null)
                {
                    _detailStatusBadge.text = isBase
                        ? "<color=#49E29A>ACTIVE — Showing native upgraded rod look</color>"
                        : $"<color=#F5D76E>Current Skin: {activeSkinName} (Click below to detach)</color>";
                }
                if (_detailFacts != null) _detailFacts.text = "Detaches any cosmetic skin so your rod displays its Wanderer upgrade appearance (Driftwood, Willow, Ironwood, or Abyssal).";
                if (_btnRodAction != null) _btnRodAction.interactable = !isBase;
                if (_btnRodActionLabel != null) _btnRodActionLabel.text = isBase ? "Already Using Base Look" : "Detach Skin (Use Base Look)";
            }
            else if (_selectedRodKind == RodSelectionKind.CosmeticSkin)
            {
                RodSkinDefinition def = RodSkinCatalog.GetById(_selectedSkinId);
                if (def == null) return;
                Sprite sp = inventoryVisual != null ? inventoryVisual.GetCosmeticRodSkinSprite(def.id) : null;
                if (_detailIcon != null) { _detailIcon.sprite = sp; _detailIcon.enabled = sp != null; }
                if (_detailTitle != null) _detailTitle.text = $"{def.displayName}  <color=#6BC7FF>[Cosmetic Skin]</color>";
                if (_detailMeta != null) _detailMeta.text = $"Attachable to <b>ANY</b> fishing rod you own!\nActive Rod: <b>{activeRodName}</b> (keeps all upgraded stats)";

                bool owned = customizationManager.IsRodSkinOwned(def.id);
                bool attached = string.Equals(customizationManager.EquippedRodSkinId, def.id, System.StringComparison.OrdinalIgnoreCase);

                if (_detailStatusBadge != null)
                {
                    _detailStatusBadge.text = attached
                        ? $"<color=#F5D76E>★ ATTACHED TO {activeRodName.ToUpper()}</color>"
                        : (owned
                            ? "<color=#49E29A>Owned in Inventory — Ready to attach!</color>"
                            : $"<color=#FF9E80>Locked Cosmetic Skin — Unlock for {def.unlockCost}g</color>");
                }
                if (_detailFacts != null)
                {
                    _detailFacts.text = $"{def.description}\n\nCosmetic skins change your fishing rod & line appearance without replacing your upgraded rod stats!";
                }

                if (_btnRodAction != null) _btnRodAction.interactable = true;
                if (_btnRodActionLabel != null)
                {
                    if (attached) _btnRodActionLabel.text = "Detach Skin (Use Base Look)";
                    else if (owned) _btnRodActionLabel.text = $"Attach to {activeRodName}";
                    else _btnRodActionLabel.text = $"Unlock & Attach ({def.unlockCost}g)";
                }
            }
        }

        private void OnClickRodAction()
        {
            if (customizationManager == null) return;

            if (_selectedRodKind == RodSelectionKind.BaseLookDetach)
            {
                customizationManager.TryAttachRodSkin(string.Empty);
                SetFeedback($"<color=#9EC8FF>Detached cosmetic skin — showing {customizationManager.ActiveRod?.displayName}'s base look!</color>");
            }
            else if (_selectedRodKind == RodSelectionKind.CosmeticSkin)
            {
                RodSkinDefinition def = RodSkinCatalog.GetById(_selectedSkinId);
                if (def == null) return;

                bool attached = string.Equals(customizationManager.EquippedRodSkinId, def.id, System.StringComparison.OrdinalIgnoreCase);
                if (attached)
                {
                    customizationManager.TryAttachRodSkin(string.Empty);
                    SetFeedback($"<color=#9EC8FF>Detached {def.displayName} from {customizationManager.ActiveRod?.displayName}.</color>");
                }
                else if (customizationManager.IsRodSkinOwned(def.id))
                {
                    customizationManager.TryAttachRodSkin(def.id);
                    SetFeedback($"<color=#F5D76E>Attached {def.displayName} onto your {customizationManager.ActiveRod?.displayName}!</color>");
                }
                else
                {
                    bool ok = customizationManager.TryUnlockAndAttachRodSkin(def.id);
                    SetFeedback(ok
                        ? $"<color=#49E29A>Unlocked & attached {def.displayName} for {def.unlockCost}g!</color>"
                        : $"<color=#FF9E80>Not enough coins for {def.displayName} (need {def.unlockCost}g).</color>");
                }
            }

            RefreshInventory();
        }

        private void SetFishActionButtonsVisible(bool visible)
        {
            if (_btnCollectionToggle != null) _btnCollectionToggle.gameObject.SetActive(visible);
            if (_btnHoldToggle != null) _btnHoldToggle.gameObject.SetActive(visible);
            if (_btnSellOne != null) _btnSellOne.gameObject.SetActive(visible);
            if (_btnReleaseOne != null) _btnReleaseOne.gameObject.SetActive(visible);
        }

        private void RefreshInspectorPanel()
        {
            SetFishActionButtonsVisible(true);
            if (_btnRodAction != null) _btnRodAction.gameObject.SetActive(false);

            var bucket = customizationManager != null ? customizationManager.State.bucket : null;
            bool valid = bucket != null && _selectedBucketIndex >= 0 && _selectedBucketIndex < bucket.Count && bucket[_selectedBucketIndex] != null;

            if (!valid)
            {
                if (_detailIcon != null) { _detailIcon.sprite = null; _detailIcon.enabled = false; }
                if (_detailTitle != null) _detailTitle.text = "No Fish Selected";
                if (_detailMeta != null) _detailMeta.text = "Catch fish at the pier and store them here.";
                if (_detailFacts != null) _detailFacts.text = "Stored fish can be held in hand, locked safely into your ★ Collection, sold individually whenever you want, or released for Eco Balance.";
                if (_detailStatusBadge != null) _detailStatusBadge.text = "";

                SetInspectorButtonsInteractable(false);
                return;
            }

            CaughtFishRecord rec = bucket[_selectedBucketIndex];
            FishSpeciesData sp = fishDatabase != null ? fishDatabase.GetById(rec.speciesId) : null;
            Sprite fishSprite = fishDatabase != null ? fishDatabase.GetRepresentativeIcon(rec.speciesId) : null;

            bool isMut = rec.isMutated || (sp != null && sp.isMutant);
            if (_detailIcon != null)
            {
                _detailIcon.sprite = fishSprite;
                _detailIcon.color = isMut ? new Color(0.58f, 1.0f, 0.78f, 1f) : Color.white;
                _detailIcon.enabled = fishSprite != null;
            }

            string common = sp != null ? sp.commonName : rec.speciesId;
            string rarity = sp != null ? sp.rarity : "Common";
            Color rarityCol = GetRarityColor(sp != null ? sp.ParsedRarity : FishRarity.Common);
            string rarityHex = ColorUtility.ToHtmlStringRGB(rarityCol);

            if (_detailTitle != null)
            {
                string mutTag = isMut ? " <color=#5EF2B8>[MUTATED]</color>" : "";
                _detailTitle.text = $"{common}{mutTag}  <color=#{rarityHex}>[{rarity}]</color>";
            }

            if (_detailMeta != null)
            {
                string sci = sp != null ? sp.scientificName : "";
                string iucn = sp != null ? sp.iucnStatus : "";
                _detailMeta.text = $"<i>{sci}</i>\nWeight: <b>{rec.weightKg:0.00} kg</b>   |   Value: <color=#49E29A><b>+{rec.sellPrice}g</b></color>   |   IUCN: {iucn}";
            }

            if (_detailFacts != null)
            {
                _detailFacts.text = sp != null
                    ? $"{sp.habitatFact}\n{sp.ecologyFact}"
                    : "";
            }

            bool isKept = rec.isKeptForCollection;
            bool isHeld = gameController != null && gameController.HeldBucketIndex == _selectedBucketIndex;

            if (_detailStatusBadge != null)
            {
                _detailStatusBadge.text = isKept
                    ? "<color=#F5D76E>★ PROTECTED IN COLLECTION (Safe from Sell All)</color>"
                    : "<color=#9EC8FF>Unlocked — Available for Sale or Collection</color>";
            }

            SetInspectorButtonsInteractable(true);

            bool remoteUnlocked = customizationManager != null && customizationManager.IsRemoteSellReleaseUnlocked;
            bool maxRodReached = customizationManager != null && customizationManager.IsMaxRodUnlocked;
            int unlockCost = customizationManager != null ? customizationManager.RemoteSellReleaseUnlockCost : 1500;

            if (_btnCollectionLabel != null)
            {
                _btnCollectionLabel.text = isKept ? "Unlock from Collection" : "★ Keep in Collection";
            }
            if (_btnHoldLabel != null)
            {
                _btnHoldLabel.text = isHeld ? "Put Fish Away" : "Hold Fish in Hand";
            }

            if (_btnSellOne != null)
            {
                Image sellBg = _btnSellOne.GetComponent<Image>();
                if (sellBg != null)
                    sellBg.color = remoteUnlocked ? new Color(0.92f, 0.52f, 0.24f, 1f) : new Color(0.24f, 0.26f, 0.38f, 1f);
            }
            if (_btnSellOneLabel != null)
            {
                _btnSellOneLabel.color = remoteUnlocked ? new Color(0.05f, 0.06f, 0.14f, 1f) : new Color(0.84f, 0.86f, 0.92f, 1f);
                _btnSellOneLabel.text = remoteUnlocked
                    ? $"Sell This Fish (+{rec.sellPrice}g)"
                    : (maxRodReached ? $"Sell [Pay {unlockCost}g]" : "Sell [Need MAX Rod]");
            }

            if (_btnReleaseOne != null)
            {
                Image relBg = _btnReleaseOne.GetComponent<Image>();
                if (relBg != null)
                    relBg.color = remoteUnlocked ? new Color(0.29f, 0.89f, 0.60f, 1f) : new Color(0.24f, 0.26f, 0.38f, 1f);
            }
            if (_btnReleaseOneLabel != null)
            {
                _btnReleaseOneLabel.color = remoteUnlocked ? new Color(0.05f, 0.06f, 0.14f, 1f) : new Color(0.84f, 0.86f, 0.92f, 1f);
                _btnReleaseOneLabel.text = remoteUnlocked
                    ? "Release (+Eco)"
                    : (maxRodReached ? $"Release [Pay {unlockCost}g]" : "Release [Need MAX Rod]");
            }
        }

        private void SetInspectorButtonsInteractable(bool interactable)
        {
            if (_btnCollectionToggle != null) _btnCollectionToggle.interactable = interactable;
            if (_btnHoldToggle != null) _btnHoldToggle.interactable = interactable;
            if (_btnSellOne != null) _btnSellOne.interactable = interactable;
            if (_btnReleaseOne != null) _btnReleaseOne.interactable = interactable;
        }

        private void CreateFishSlotCard(int bucketIndex, CaughtFishRecord rec, FishSpeciesData species)
        {
            bool selected = bucketIndex == _selectedBucketIndex;
            bool isHeld = gameController != null && gameController.HeldBucketIndex == bucketIndex;
            Color rarityCol = GetRarityColor(species != null ? species.ParsedRarity : FishRarity.Common);

            GameObject card = new GameObject($"FishSlot_{bucketIndex}", typeof(RectTransform), typeof(Image), typeof(Button));
            card.transform.SetParent(_gridContent, false);
            _spawnedSlots.Add(card);

            Image bg = card.GetComponent<Image>();
            bg.color = selected
                ? new Color(0.18f, 0.27f, 0.46f, 1f)
                : new Color(0.10f, 0.13f, 0.28f, 0.96f);

            // Rarity top stripe
            GameObject stripe = new GameObject("RarityBar", typeof(RectTransform), typeof(Image));
            stripe.transform.SetParent(card.transform, false);
            RectTransform sRt = stripe.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 1f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.pivot = new Vector2(0.5f, 1f);
            sRt.anchoredPosition = Vector2.zero;
            sRt.sizeDelta = new Vector2(0f, selected ? 7f : 4f);
            stripe.GetComponent<Image>().color = selected ? new Color(0.98f, 0.85f, 0.38f, 1f) : rarityCol;

            // Pixel-art Fish Icon
            GameObject iconObj = new GameObject("FishIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(card.transform, false);
            RectTransform iRt = iconObj.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.5f, 0.62f);
            iRt.anchorMax = new Vector2(0.5f, 0.62f);
            iRt.anchoredPosition = Vector2.zero;
            iRt.sizeDelta = new Vector2(104f, 64f);
            Image iconImg = iconObj.GetComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            Sprite sp = fishDatabase != null ? fishDatabase.GetRepresentativeIcon(rec.speciesId) : null;
            bool isMutCard = rec.isMutated || (species != null && species.isMutant);
            iconImg.sprite = sp;
            iconImg.color = isMutCard ? new Color(0.58f, 1.0f, 0.78f, 1f) : Color.white;
            iconImg.enabled = sp != null;

            // Name & Price footer
            string shortName = species != null ? species.commonName : rec.speciesId;
            if (isMutCard) shortName = "[M] " + shortName;
            if (shortName.Length > 19) shortName = shortName.Substring(0, 17) + "..";
            TMP_Text label = CreateTmp(card.transform, "SlotLabel",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(174f, 40f),
                $"<b>{shortName}</b>\n<color=#B8D4F8>{rec.weightKg:0.00}kg</color>  <color=#49E29A>+{rec.sellPrice}g</color>",
                13, TextAlignmentOptions.Center);
            label.raycastTarget = false;

            if (rec.isKeptForCollection)
            {
                TMP_Text star = CreateTmp(card.transform, "StarBadge",
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -18f), new Vector2(54f, 22f),
                    "<color=#F5D76E><b>★ KEPT</b></color>", 11, TextAlignmentOptions.Right);
                star.raycastTarget = false;
            }

            if (isHeld)
            {
                TMP_Text hand = CreateTmp(card.transform, "HandBadge",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -18f), new Vector2(56f, 22f),
                    "<color=#49E29A><b>HAND</b></color>", 11, TextAlignmentOptions.Left);
                hand.raycastTarget = false;
            }

            int capturedIdx = bucketIndex;
            Button btn = card.GetComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                _selectedBucketIndex = capturedIdx;
                RefreshInventory();
            });
        }

        // ---- Button Handlers ----

        private void OnClickToggleCollection()
        {
            if (gameController == null || _selectedBucketIndex < 0) return;
            bool nowLocked = gameController.ToggleFishCollectionLock(_selectedBucketIndex);
            SetFeedback(nowLocked
                ? "<color=#F5D76E>Marked as ★ Collection! This fish is safe from Sell All.</color>"
                : "<color=#9EC8FF>Unlocked from Collection — now included in Sell All.</color>");
            RefreshInventory();
        }

        private void OnClickToggleHold()
        {
            if (gameController == null || _selectedBucketIndex < 0) return;
            bool nowHolding = gameController.ToggleHoldInventoryFish(_selectedBucketIndex);
            SetFeedback(nowHolding
                ? "<color=#49E29A>Holding fish in hand! Close inventory to walk around with your catch.</color>"
                : "<color=#B8D4F8>Tucked fish safely back into your inventory.</color>");
            RefreshInventory();
        }

        private void OnClickSellSelected()
        {
            if (gameController == null || _selectedBucketIndex < 0) return;
            if (customizationManager != null && !customizationManager.IsRemoteSellReleaseUnlocked)
            {
                ShowRemoteLockedMessage();
                return;
            }
            if (gameController.SellSingleFishFromInventory(_selectedBucketIndex, out FishSpeciesData sold, out int earned))
            {
                string name = sold != null ? sold.commonName : "Fish";
                SetFeedback($"<color=#49E29A>Sold {name} for +{earned}g!</color>");
                RefreshInventory();
            }
        }

        private void OnClickReleaseSelected()
        {
            if (gameController == null || _selectedBucketIndex < 0) return;
            if (customizationManager != null && !customizationManager.IsRemoteSellReleaseUnlocked)
            {
                ShowRemoteLockedMessage();
                return;
            }
            if (gameController.ReleaseFishFromInventory(_selectedBucketIndex, out FishSpeciesData released, out int reward))
            {
                string name = released != null ? released.commonName : "Fish";
                SetFeedback($"<color=#49E29A>Released {name} back to the wild (+Eco Balance & +{reward}g bonus)!</color>");
                RefreshInventory();
            }
        }

        private void OnClickSellAllUnlocked()
        {
            if (gameController == null) return;

            if (customizationManager != null && !customizationManager.IsRemoteSellReleaseUnlocked)
            {
                bool ok = customizationManager.TryUnlockRemoteSellRelease(out string msg);
                string hex = ok ? "#49E29A" : "#FF9E80";
                SetFeedback($"<color={hex}>{msg}</color>");
                RefreshInventory();
                return;
            }

            int earned = gameController.SellAllUnlockedFish(out int soldCount, out int keptCount);
            if (soldCount > 0)
            {
                string keptMsg = keptCount > 0 ? $" ({keptCount} ★ Collection fish kept safe!)" : "";
                SetFeedback($"<color=#49E29A>Sold {soldCount} unlocked fish for +{earned}g!{keptMsg}</color>");
            }
            else
            {
                SetFeedback("<color=#FF9E80>No unlocked fish to sell — unlock a fish first or sell individually.</color>");
            }
            RefreshInventory();
        }

        private void ShowRemoteLockedMessage()
        {
            int cost = customizationManager != null ? customizationManager.RemoteSellReleaseUnlockCost : 1500;
            bool maxRod = customizationManager != null && customizationManager.IsMaxRodUnlocked;
            if (!maxRod)
            {
                SetFeedback($"<color=#FF9E80>Locked! Max out your Fishing Rod first, then pay {cost}g to unlock Remote Sell & Release. Visit The Wanderer to sell fish!</color>");
            }
            else
            {
                SetFeedback($"<color=#F5D76E>MAX Rod owned! Click 'Unlock Remote Sell & Release ({cost}g)' below to buy it, or visit The Wanderer to sell fish.</color>");
            }
        }

        private void OnClickClose()
        {
            if (hudController != null) hudController.CloseAllModals();
            else SetOpen(false);
        }

        private void SetFeedback(string msg)
        {
            if (_feedbackText != null) _feedbackText.text = msg;
        }

        private void UpdateTabColors()
        {
            Color activeCol = new Color(0.29f, 0.89f, 0.60f, 1f);
            Color idleCol = new Color(0.18f, 0.22f, 0.38f, 1f);

            if (_tabAllBtn != null) _tabAllBtn.GetComponent<Image>().color = _activeTab == FilterTab.All ? activeCol : idleCol;
            if (_tabSaleBtn != null) _tabSaleBtn.GetComponent<Image>().color = _activeTab == FilterTab.ForSale ? activeCol : idleCol;
            if (_tabCollectionBtn != null) _tabCollectionBtn.GetComponent<Image>().color = _activeTab == FilterTab.Collection ? new Color(0.94f, 0.78f, 0.30f, 1f) : idleCol;
            if (_tabRodSkinsBtn != null) _tabRodSkinsBtn.GetComponent<Image>().color = _activeTab == FilterTab.RodSkins ? new Color(0.42f, 0.78f, 0.98f, 1f) : idleCol;

            if (_tabAllLabel != null) _tabAllLabel.color = _activeTab == FilterTab.All ? new Color(0.05f, 0.06f, 0.14f) : Color.white;
            if (_tabSaleLabel != null) _tabSaleLabel.color = _activeTab == FilterTab.ForSale ? new Color(0.05f, 0.06f, 0.14f) : Color.white;
            if (_tabCollectionLabel != null) _tabCollectionLabel.color = _activeTab == FilterTab.Collection ? new Color(0.05f, 0.06f, 0.14f) : new Color(0.98f, 0.90f, 0.56f);
            if (_tabRodSkinsLabel != null) _tabRodSkinsLabel.color = _activeTab == FilterTab.RodSkins ? new Color(0.05f, 0.06f, 0.14f) : new Color(0.68f, 0.90f, 1f);
        }

        private static Color GetRarityColor(FishRarity rarity)
        {
            switch (rarity)
            {
                case FishRarity.Rare:     return new Color(0.38f, 0.76f, 1.00f, 1f);
                case FishRarity.Epic:     return new Color(0.95f, 0.62f, 0.24f, 1f);
                case FishRarity.Mythical: return new Color(0.56f, 0.94f, 1.00f, 1f);
                case FishRarity.Secret:   return new Color(0.94f, 0.30f, 0.46f, 1f);
                case FishRarity.Exotic:   return new Color(0.32f, 0.96f, 0.72f, 1f);
                default:                  return new Color(0.62f, 0.70f, 0.82f, 1f);
            }
        }

        // -------------------------------------------------------------------------
        // Clean Self-Contained Modal Layout Builder (runs once on Awake)
        // -------------------------------------------------------------------------
        private void EnsureUiBuilt()
        {
            if (_uiBuilt) return;
            _uiBuilt = true;

            RectTransform rootRt = GetComponent<RectTransform>();
            if (rootRt != null)
            {
                rootRt.anchorMin = new Vector2(0.5f, 0.5f);
                rootRt.anchorMax = new Vector2(0.5f, 0.5f);
                rootRt.anchoredPosition = Vector2.zero;
                rootRt.sizeDelta = new Vector2(1060f, 620f);
            }

            // Clear any stale children if rebuilt
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            // Header
            TMP_Text header = CreateTmp(transform, "InvHeader",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(980f, 38f),
                "FISH INVENTORY & COLLECTION", 26, TextAlignmentOptions.Center);
            header.fontStyle = FontStyles.Bold;
            header.color = new Color(0.96f, 0.80f, 0.36f, 1f);

            _summaryText = CreateTmp(transform, "InvSummary",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(980f, 26f),
                "", 16, TextAlignmentOptions.Center);

            // 4 Filter Tabs (above left grid: ALL | SALE | ★ KEPT | ROD SKINS)
            _tabAllBtn = CreateBtn(transform, "TabAll", new Vector2(-434f, 214f), new Vector2(142f, 34f), "ALL (0)", Color.white, out _tabAllLabel);
            _tabSaleBtn = CreateBtn(transform, "TabForSale", new Vector2(-285f, 214f), new Vector2(142f, 34f), "SALE (0)", Color.white, out _tabSaleLabel);
            _tabCollectionBtn = CreateBtn(transform, "TabCollection", new Vector2(-136f, 214f), new Vector2(142f, 34f), "★ KEPT (0)", Color.white, out _tabCollectionLabel);
            _tabRodSkinsBtn = CreateBtn(transform, "TabRodSkins", new Vector2(13f, 214f), new Vector2(144f, 34f), "ROD SKINS", Color.white, out _tabRodSkinsLabel);

            _tabAllBtn.onClick.AddListener(() => { _activeTab = FilterTab.All; RefreshInventory(); });
            _tabSaleBtn.onClick.AddListener(() => { _activeTab = FilterTab.ForSale; RefreshInventory(); });
            _tabCollectionBtn.onClick.AddListener(() => { _activeTab = FilterTab.Collection; RefreshInventory(); });
            _tabRodSkinsBtn.onClick.AddListener(() => { _activeTab = FilterTab.RodSkins; RefreshInventory(); });

            // Left Scrollable Fish Grid Container
            GameObject gridBg = CreateBox(transform, "FishGridBox", new Vector2(-210f, -12f), new Vector2(596f, 404f), new Color(0.04f, 0.06f, 0.14f, 0.95f));
            ScrollRect scroll = gridBg.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 28f;

            GameObject viewport = CreateBox(gridBg.transform, "Viewport", Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.01f));
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(8f, 8f);
            vpRt.offsetMax = new Vector2(-8f, -8f);
            viewport.AddComponent<RectMask2D>();
            scroll.viewport = vpRt;

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform cRt = content.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = new Vector2(0f, 0f);

            GridLayoutGroup grid = content.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(184f, 122f);
            grid.spacing = new Vector2(10f, 10f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.padding = new RectOffset(4, 4, 4, 4);

            ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = cRt;
            _gridContent = content.transform;

            _emptyHintText = CreateTmp(gridBg.transform, "EmptyHint",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 120f),
                "", 18, TextAlignmentOptions.Center);
            _emptyHintText.color = new Color(0.70f, 0.78f, 0.90f, 0.90f);

            // Right Inspector Card
            GameObject detailBox = CreateBox(transform, "FishInspectorBox", new Vector2(304f, 8f), new Vector2(396f, 444f), new Color(0.08f, 0.11f, 0.24f, 0.96f));

            GameObject iconFrame = CreateBox(detailBox.transform, "IconFrame", new Vector2(0f, 154f), new Vector2(220f, 118f), new Color(0.04f, 0.06f, 0.14f, 0.92f));
            GameObject iconObj = new GameObject("DetailFishIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(iconFrame.transform, false);
            RectTransform dIconRt = iconObj.GetComponent<RectTransform>();
            dIconRt.anchorMin = new Vector2(0.5f, 0.5f);
            dIconRt.anchorMax = new Vector2(0.5f, 0.5f);
            dIconRt.sizeDelta = new Vector2(188f, 106f);
            _detailIcon = iconObj.GetComponent<Image>();
            _detailIcon.preserveAspect = true;
            _detailIcon.raycastTarget = false;

            _detailTitle = CreateTmp(detailBox.transform, "DetailTitle",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 74f), new Vector2(368f, 34f),
                "No Fish Selected", 20, TextAlignmentOptions.Center);
            _detailTitle.fontStyle = FontStyles.Bold;

            _detailMeta = CreateTmp(detailBox.transform, "DetailMeta",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(368f, 46f),
                "", 14, TextAlignmentOptions.Center);

            _detailStatusBadge = CreateTmp(detailBox.transform, "DetailStatus",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(368f, 24f),
                "", 13, TextAlignmentOptions.Center);

            _detailFacts = CreateTmp(detailBox.transform, "DetailFacts",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -52f), new Vector2(360f, 82f),
                "", 13, TextAlignmentOptions.TopLeft);
            _detailFacts.color = new Color(0.84f, 0.88f, 0.95f, 1f);

            // 4 Action Buttons for Selected Fish (2x2 clean grid)
            _btnCollectionToggle = CreateBtn(detailBox.transform, "KeepCollectionBtn", new Vector2(-92f, -134f), new Vector2(176f, 42f),
                "★ Keep in Collection", new Color(0.95f, 0.78f, 0.30f, 1f), out _btnCollectionLabel);
            _btnHoldToggle = CreateBtn(detailBox.transform, "HoldFishBtn", new Vector2(92f, -134f), new Vector2(176f, 42f),
                "Hold Fish in Hand", new Color(0.42f, 0.78f, 0.98f, 1f), out _btnHoldLabel);
            _btnSellOne = CreateBtn(detailBox.transform, "SellSingleBtn", new Vector2(-92f, -184f), new Vector2(176f, 42f),
                "Sell This Fish", new Color(0.92f, 0.52f, 0.24f, 1f), out _btnSellOneLabel);
            _btnReleaseOne = CreateBtn(detailBox.transform, "ReleaseSingleBtn", new Vector2(92f, -184f), new Vector2(176f, 42f),
                "Release (+Eco)", new Color(0.29f, 0.89f, 0.60f, 1f), out _btnReleaseOneLabel);

            _btnCollectionToggle.onClick.AddListener(OnClickToggleCollection);
            _btnHoldToggle.onClick.AddListener(OnClickToggleHold);
            _btnSellOne.onClick.AddListener(OnClickSellSelected);
            _btnReleaseOne.onClick.AddListener(OnClickReleaseSelected);

            // Rod Skins primary action button (shown when ROD SKINS tab is active)
            _btnRodAction = CreateBtn(detailBox.transform, "RodSkinActionBtn", new Vector2(0f, -158f), new Vector2(348f, 48f),
                "Attach Skin", new Color(0.42f, 0.78f, 0.98f, 1f), out _btnRodActionLabel);
            _btnRodAction.onClick.AddListener(OnClickRodAction);
            _btnRodAction.gameObject.SetActive(false);

            // Bottom Feedback & Bulk Action Row
            _feedbackText = CreateTmp(transform, "InvFeedback",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 76f), new Vector2(980f, 28f),
                "", 15, TextAlignmentOptions.Center);

            _btnSellAllUnlocked = CreateBtn(transform, "SellAllUnlockedBtn", new Vector2(-150f, -270f), new Vector2(450f, 44f),
                "Sell All Unlocked", new Color(0.91f, 0.51f, 0.23f, 1f), out _btnSellAllLabel);
            _btnSellAllUnlocked.onClick.AddListener(OnClickSellAllUnlocked);

            Button btnClose = CreateBtn(transform, "CloseInvBtn", new Vector2(285f, -270f), new Vector2(220f, 44f),
                "Close [I / Esc]", new Color(0.26f, 0.28f, 0.42f, 1f), out TMP_Text closeLbl);
            closeLbl.color = Color.white;
            btnClose.onClick.AddListener(OnClickClose);
        }

        private static GameObject CreateBox(Transform parent, string name, Vector2 pos, Vector2 size, Color col)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = col;
            return go;
        }

        private static TMP_Text CreateTmp(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size,
            string text, float fontSize, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            TMP_Text tmp = go.GetComponent<TextMeshProUGUI>();
            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
            {
                tmp.font = TMP_Settings.defaultFontAsset;
            }
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = new Color(0.96f, 0.94f, 0.90f, 1f);
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        private static Button CreateBtn(Transform parent, string name, Vector2 pos, Vector2 size, string label, Color bgCol, out TMP_Text labelTmp)
        {
            GameObject go = CreateBox(parent, name, pos, size, bgCol);
            Button btn = go.AddComponent<Button>();
            labelTmp = CreateTmp(go.transform, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, label, 14, TextAlignmentOptions.Center);
            labelTmp.color = new Color(0.05f, 0.06f, 0.14f, 1f);
            labelTmp.fontStyle = FontStyles.Bold;
            labelTmp.raycastTarget = false;
            return btn;
        }
    }
}
