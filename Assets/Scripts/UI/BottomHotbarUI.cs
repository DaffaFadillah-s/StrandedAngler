using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using StrandedAngler.Core;
using StrandedAngler.Customization;
using StrandedAngler.Data;
using StrandedAngler.Fishing;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Fish It! / Fisch-inspired bottom-center numbered quick-slot hotbar:
    ///   [1] Active Fishing Rod (click or press 1 to Equip / Unequip rod live in hand)
    ///   [2] Rod Skins (opens Inventory directly to the cosmetic-only ROD SKINS tab)
    ///   [3] Items (opens Fish Inventory & Collection, with red stored-fish count badge)
    ///   [4]-[7] Live quick-slots for your stored fish (click or press 4-7 to hold/put away in hand)
    /// </summary>
    public class BottomHotbarUI : MonoBehaviour
    {
        private const int FishQuickSlotCount = 4; // Slots [4], [5], [6], [7]

        [Header("References")]
        [SerializeField] private GameController gameController;
        [SerializeField] private CustomizationManager customizationManager;
        [SerializeField] private FishDatabase fishDatabase;
        [SerializeField] private FishingCatchVisual2D fishingCatchVisual;
        [SerializeField] private GameHUDController hudController;

        private bool _built;

        // Slot [1]: Equipped Rod
        private Image _rodBorder;
        private Image _rodBg;
        private Image _rodIcon;
        private TMP_Text _rodNameLabel;
        private TMP_Text _rodStateBadge;

        // Slot [2]: Rod Skins shortcut
        private Image _skinsBorder;
        private TMP_Text _skinsBadge;

        // Slot [3]: Items / Inventory shortcut
        private Image _itemsBorder;
        private GameObject _itemsCountPill;
        private TMP_Text _itemsCountText;

        // Slots [4]..[7]: Stored Fish quick slots
        private readonly Image[] _fishBorders = new Image[FishQuickSlotCount];
        private readonly Image[] _fishBgs = new Image[FishQuickSlotCount];
        private readonly Image[] _fishIcons = new Image[FishQuickSlotCount];
        private readonly TMP_Text[] _fishNames = new TMP_Text[FishQuickSlotCount];
        private readonly TMP_Text[] _fishMeta = new TMP_Text[FishQuickSlotCount];

        public void Initialize(
            GameController gc,
            CustomizationManager cm,
            FishDatabase db,
            FishingCatchVisual2D visual,
            GameHUDController hud)
        {
            gameController = gc;
            customizationManager = cm;
            fishDatabase = db;
            fishingCatchVisual = visual;
            hudController = hud;
        }

        private void Awake()
        {
            if (gameController == null) gameController = FindAnyObjectByType<GameController>();
            if (customizationManager == null) customizationManager = FindAnyObjectByType<CustomizationManager>();
            if (fishDatabase == null) fishDatabase = FindAnyObjectByType<FishDatabase>();
            if (fishingCatchVisual == null) fishingCatchVisual = FindAnyObjectByType<FishingCatchVisual2D>();
            if (hudController == null) hudController = FindAnyObjectByType<GameHUDController>();

            EnsureBuilt();
        }

        private void OnEnable()
        {
            if (customizationManager != null)
            {
                customizationManager.onSaveStateUpdated.AddListener(HandleSaveUpdated);
            }
            if (gameController != null)
            {
                gameController.onHotbarStateChanged.AddListener(RefreshHotbar);
            }
        }

        private void OnDisable()
        {
            if (customizationManager != null)
            {
                customizationManager.onSaveStateUpdated.RemoveListener(HandleSaveUpdated);
            }
            if (gameController != null)
            {
                gameController.onHotbarStateChanged.RemoveListener(RefreshHotbar);
            }
        }

        private void Start()
        {
            RefreshHotbar();
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            // Allow [2] and [3] to toggle/switch/close the Inventory modal even while it is open!
            bool invOpen = hudController != null && hudController.IsInventoryOpen;
            bool otherModalOpen = hudController != null && hudController.IsBlockingWorldInteract && !invOpen;
            if (otherModalOpen) return;

            if (kb.digit2Key.wasPressedThisFrame)
            {
                OnClickRodSkinsSlot();
                return;
            }
            if (kb.digit3Key.wasPressedThisFrame)
            {
                OnClickItemsSlot();
                return;
            }

            if (invOpen) return;

            if (kb.digit1Key.wasPressedThisFrame) OnClickRodSlot();
            else if (kb.digit4Key.wasPressedThisFrame) OnClickFishQuickSlot(0);
            else if (kb.digit5Key.wasPressedThisFrame) OnClickFishQuickSlot(1);
            else if (kb.digit6Key.wasPressedThisFrame) OnClickFishQuickSlot(2);
            else if (kb.digit7Key.wasPressedThisFrame) OnClickFishQuickSlot(3);
        }

        private void HandleSaveUpdated(SaveData _)
        {
            RefreshHotbar();
        }

        public void RefreshHotbar()
        {
            EnsureBuilt();
            if (customizationManager == null) customizationManager = FindAnyObjectByType<CustomizationManager>();
            if (fishingCatchVisual == null) fishingCatchVisual = FindAnyObjectByType<FishingCatchVisual2D>();
            if (fishDatabase == null) fishDatabase = FindAnyObjectByType<FishDatabase>();
            if (gameController == null) gameController = FindAnyObjectByType<GameController>();

            // 1. Update Slot [1] — Active Fishing Rod (Equip / Unequip)
            bool rodEquipped = gameController == null || gameController.IsRodEquipped;
            FishingRodData activeRod = customizationManager != null ? customizationManager.ActiveRod : null;
            string rodLabel = activeRod != null ? activeRod.displayName : "Driftwood Rod";
            if (rodLabel.EndsWith(" Rod")) rodLabel = rodLabel.Substring(0, rodLabel.Length - 4);
            if (rodLabel.Length > 12) rodLabel = rodLabel.Substring(0, 11) + ".";

            if (_rodIcon != null && fishingCatchVisual != null)
            {
                Sprite sp = fishingCatchVisual.GetActiveRodVisualSprite();
                _rodIcon.sprite = sp;
                _rodIcon.enabled = sp != null;
                _rodIcon.color = rodEquipped ? Color.white : new Color(0.68f, 0.72f, 0.80f, 0.78f);
            }
            if (_rodNameLabel != null) _rodNameLabel.text = rodLabel;
            if (_rodStateBadge != null)
            {
                _rodStateBadge.text = rodEquipped
                    ? "<color=#49E29A>ON</color>"
                    : "<color=#8E9BB0>OFF</color>";
            }
            if (_rodBorder != null)
            {
                _rodBorder.color = rodEquipped
                    ? new Color(0.98f, 0.94f, 0.72f, 1f)
                    : new Color(0.28f, 0.34f, 0.48f, 0.75f);
            }
            if (_rodBg != null)
            {
                _rodBg.color = rodEquipped
                    ? new Color(0.14f, 0.19f, 0.34f, 0.95f)
                    : new Color(0.06f, 0.08f, 0.16f, 0.88f);
            }

            // 2. Update Slot [2] — Cosmetic Rod Skins shortcut
            bool hasSkin = customizationManager != null && !string.IsNullOrEmpty(customizationManager.EquippedRodSkinId);
            if (_skinsBorder != null)
            {
                _skinsBorder.color = hasSkin
                    ? new Color(0.42f, 0.80f, 1.0f, 0.95f)
                    : new Color(0.28f, 0.38f, 0.56f, 0.82f);
            }
            if (_skinsBadge != null)
            {
                _skinsBadge.text = hasSkin ? "<color=#6BC7FF>★</color>" : "";
            }

            // 3. Update Slot [3] — Items / Inventory shortcut + Red Count Pill
            var bucket = customizationManager != null ? customizationManager.State.bucket : null;
            int fishCount = bucket != null ? bucket.Count : 0;
            if (_itemsCountPill != null) _itemsCountPill.SetActive(fishCount > 0);
            if (_itemsCountText != null) _itemsCountText.text = fishCount > 99 ? "99+" : fishCount.ToString();

            // 4. Update Slots [4]..[7] — Quick Fish Slots
            int heldIdx = gameController != null ? gameController.HeldBucketIndex : -1;
            for (int i = 0; i < FishQuickSlotCount; i++)
            {
                bool hasFish = bucket != null && i < bucket.Count && bucket[i] != null;
                bool isHeld = hasFish && heldIdx == i;

                if (!hasFish)
                {
                    if (_fishIcons[i] != null) { _fishIcons[i].sprite = null; _fishIcons[i].enabled = false; }
                    if (_fishNames[i] != null) _fishNames[i].text = "";
                    if (_fishMeta[i] != null) _fishMeta[i].text = "";
                    if (_fishBorders[i] != null) _fishBorders[i].color = new Color(0.22f, 0.26f, 0.38f, 0.58f);
                    if (_fishBgs[i] != null) _fishBgs[i].color = new Color(0.05f, 0.07f, 0.14f, 0.72f);
                    continue;
                }

                CaughtFishRecord rec = bucket[i];
                FishSpeciesData spData = fishDatabase != null ? fishDatabase.GetById(rec.speciesId) : null;
                Sprite fishSprite = fishingCatchVisual != null ? fishingCatchVisual.GetSpriteForSpecies(rec.speciesId) : null;

                if (_fishIcons[i] != null)
                {
                    _fishIcons[i].sprite = fishSprite;
                    _fishIcons[i].enabled = fishSprite != null;
                }

                string shortName = spData != null ? spData.commonName : rec.speciesId;
                if (shortName.Length > 11) shortName = shortName.Substring(0, 10) + ".";
                if (_fishNames[i] != null) _fishNames[i].text = shortName;

                string star = rec.isKeptForCollection ? "<color=#F5D76E>★</color>" : "";
                if (_fishMeta[i] != null) _fishMeta[i].text = $"{star}{rec.weightKg:0.0}kg";

                if (_fishBorders[i] != null)
                {
                    _fishBorders[i].color = isHeld
                        ? new Color(0.35f, 0.96f, 0.68f, 1f)
                        : (rec.isKeptForCollection
                            ? new Color(0.94f, 0.78f, 0.34f, 0.85f)
                            : new Color(0.32f, 0.40f, 0.56f, 0.80f));
                }
                if (_fishBgs[i] != null)
                {
                    _fishBgs[i].color = isHeld
                        ? new Color(0.12f, 0.24f, 0.30f, 0.95f)
                        : new Color(0.07f, 0.10f, 0.20f, 0.88f);
                }
            }
        }

        // ---- Click Handlers ----

        private void OnClickRodSlot()
        {
            gameController?.ToggleEquipRod();
            RefreshHotbar();
        }

        private void OnClickRodSkinsSlot()
        {
            hudController?.OnClickOpenRodSkinsInventory();
        }

        private void OnClickItemsSlot()
        {
            hudController?.OnClickMenuOpenInventory();
        }

        private void OnClickFishQuickSlot(int bucketIdx)
        {
            if (gameController == null || customizationManager == null) return;
            var bucket = customizationManager.State.bucket;
            if (bucket == null || bucketIdx < 0 || bucketIdx >= bucket.Count) return;

            gameController.ToggleHoldInventoryFish(bucketIdx);
            RefreshHotbar();
        }

        // -------------------------------------------------------------------------
        // Self-Contained Bottom Hotbar Layout (7 sleek numbered slots at bottom-center)
        // -------------------------------------------------------------------------
        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            RectTransform rootRt = GetComponent<RectTransform>();
            if (rootRt != null)
            {
                rootRt.anchorMin = new Vector2(0.5f, 0f);
                rootRt.anchorMax = new Vector2(0.5f, 0f);
                rootRt.pivot = new Vector2(0.5f, 0f);
                rootRt.anchoredPosition = new Vector2(0f, 14f);
                rootRt.sizeDelta = new Vector2(616f, 84f);
            }

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            const float slotSize = 78f;
            const float gap = 10f;
            const int totalSlots = 3 + FishQuickSlotCount; // 7 slots
            float totalW = totalSlots * slotSize + (totalSlots - 1) * gap;
            float startX = -totalW * 0.5f + slotSize * 0.5f;

            // Slot [1]: Active Rod (Equip / Unequip)
            Button btnRod = CreateSlotShell("Slot1_Rod", startX, slotSize, "1", out _rodBorder, out _rodBg);
            _rodIcon = CreateIcon(btnRod.transform, "RodIcon", new Vector2(0f, 4f), new Vector2(68f, 24f));
            _rodIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 36f);
            _rodNameLabel = CreateSlotLabel(btnRod.transform, "RodName", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 11f), new Vector2(72f, 18f), "Driftwood", 11, TextAlignmentOptions.Center);
            _rodStateBadge = CreateSlotLabel(btnRod.transform, "RodState", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -12f), new Vector2(30f, 16f), "ON", 10, TextAlignmentOptions.Right);
            btnRod.onClick.AddListener(OnClickRodSlot);

            // Slot [2]: Cosmetic Rod Skins (matches blue "Rods" button in screenshot!)
            Button btnSkins = CreateSlotShell("Slot2_Skins", startX + (slotSize + gap), slotSize, "2", out _skinsBorder, out _);
            TMP_Text skinsLbl = CreateSlotLabel(btnSkins.transform, "SkinsLbl", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(72f, 36f), "Rod\nSkins", 14, TextAlignmentOptions.Center);
            skinsLbl.color = new Color(0.45f, 0.80f, 1.0f, 1f);
            skinsLbl.fontStyle = FontStyles.Bold;
            _skinsBadge = CreateSlotLabel(btnSkins.transform, "SkinsStar", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -12f), new Vector2(20f, 16f), "", 12, TextAlignmentOptions.Right);
            btnSkins.onClick.AddListener(OnClickRodSkinsSlot);

            // Slot [3]: Items / Fish Bag + Red Count Pill (matches "Items" + red badge in screenshot!)
            Button btnItems = CreateSlotShell("Slot3_Items", startX + 2f * (slotSize + gap), slotSize, "3", out _itemsBorder, out _);
            TMP_Text itemsLbl = CreateSlotLabel(btnItems.transform, "ItemsLbl", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(72f, 26f), "Items", 15, TextAlignmentOptions.Center);
            itemsLbl.color = new Color(0.96f, 0.88f, 0.64f, 1f);
            itemsLbl.fontStyle = FontStyles.Bold;

            _itemsCountPill = new GameObject("CountBadge", typeof(RectTransform), typeof(Image));
            _itemsCountPill.transform.SetParent(btnItems.transform, false);
            RectTransform pillRt = _itemsCountPill.GetComponent<RectTransform>();
            pillRt.anchorMin = new Vector2(1f, 1f);
            pillRt.anchorMax = new Vector2(1f, 1f);
            pillRt.anchoredPosition = new Vector2(-4f, -4f);
            pillRt.sizeDelta = new Vector2(24f, 22f);
            _itemsCountPill.GetComponent<Image>().color = new Color(0.88f, 0.20f, 0.24f, 1f);
            _itemsCountText = CreateSlotLabel(_itemsCountPill.transform, "CountTxt", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, "0", 12, TextAlignmentOptions.Center);
            _itemsCountText.fontStyle = FontStyles.Bold;
            _itemsCountText.color = Color.white;
            _itemsCountPill.SetActive(false);
            btnItems.onClick.AddListener(OnClickItemsSlot);

            // Slots [4]..[7]: Live Stored Fish Quick-Slots!
            for (int i = 0; i < FishQuickSlotCount; i++)
            {
                float xPos = startX + (3 + i) * (slotSize + gap);
                Button btnFish = CreateSlotShell($"Slot{4 + i}_Fish", xPos, slotSize, (4 + i).ToString(), out _fishBorders[i], out _fishBgs[i]);
                _fishIcons[i] = CreateIcon(btnFish.transform, "FishIcon", new Vector2(0f, 3f), new Vector2(58f, 38f));
                _fishNames[i] = CreateSlotLabel(btnFish.transform, "FishName", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(72f, 18f), "", 10, TextAlignmentOptions.Center);
                _fishMeta[i] = CreateSlotLabel(btnFish.transform, "FishWeight", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -12f), new Vector2(46f, 16f), "", 9, TextAlignmentOptions.Right);
                _fishMeta[i].color = new Color(0.74f, 0.88f, 1f, 1f);

                int captured = i;
                btnFish.onClick.AddListener(() => OnClickFishQuickSlot(captured));
            }
        }

        private Button CreateSlotShell(string name, float xPos, float size, string keyNum, out Image borderImg, out Image bgImg)
        {
            GameObject outer = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            outer.transform.SetParent(transform, false);
            RectTransform oRt = outer.GetComponent<RectTransform>();
            oRt.anchorMin = new Vector2(0.5f, 0.5f);
            oRt.anchorMax = new Vector2(0.5f, 0.5f);
            oRt.anchoredPosition = new Vector2(xPos, 0f);
            oRt.sizeDelta = new Vector2(size, size);
            borderImg = outer.GetComponent<Image>();
            borderImg.color = new Color(0.28f, 0.34f, 0.48f, 0.80f);

            GameObject inner = new GameObject("InnerBg", typeof(RectTransform), typeof(Image));
            inner.transform.SetParent(outer.transform, false);
            RectTransform iRt = inner.GetComponent<RectTransform>();
            iRt.anchorMin = Vector2.zero;
            iRt.anchorMax = Vector2.one;
            iRt.offsetMin = new Vector2(3f, 3f);
            iRt.offsetMax = new Vector2(-3f, -3f);
            bgImg = inner.GetComponent<Image>();
            bgImg.color = new Color(0.06f, 0.08f, 0.16f, 0.90f);
            bgImg.raycastTarget = false;

            // Key number in top-left corner (1..7)
            TMP_Text numTxt = CreateSlotLabel(outer.transform, "KeyNum", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -12f), new Vector2(18f, 16f), keyNum, 11, TextAlignmentOptions.Left);
            numTxt.color = new Color(0.78f, 0.84f, 0.94f, 0.90f);
            numTxt.fontStyle = FontStyles.Bold;

            return outer.GetComponent<Button>();
        }

        private static Image CreateIcon(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private static TMP_Text CreateSlotLabel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size,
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
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
