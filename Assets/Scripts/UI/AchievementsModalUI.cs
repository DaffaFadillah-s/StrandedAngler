using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using StrandedAngler.Core;
using StrandedAngler.Customization;
using StrandedAngler.Data;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Fullscreen Achievements & Endings Gallery modal accessible from the Title Dashboard.
    /// Shows:
    ///   - All 4 Story Endings with key-art thumbnails (unfound endings appear GREYED OUT as "Ending ???")
    ///   - 10 Fishing & Progression Achievements (greyed out when locked, warm gold glow when unlocked)
    /// </summary>
    public class AchievementsModalUI : MonoBehaviour
    {
        [Header("Ending Thumbnail Art")]
        [SerializeField] private Sprite goodEndingSprite;
        [SerializeField] private Sprite badEndingSprite;
        [SerializeField] private Sprite secretEndingSprite;

        private bool _built;
        private bool _isOpen;
        private CanvasGroup _rootGroup;
        private TMP_Text _summaryHeaderText;
        private ScrollRect _scrollRect;
        private Transform _endingsRow;
        private Transform _fishingGrid;

        private readonly List<GameObject> _spawnedCards = new List<GameObject>();

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            EnsureBuilt();
            if (!_isOpen)
            {
                SetInstantHidden();
            }
        }

        private void Update()
        {
            if (!_isOpen) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                CloseModal();
            }
        }

        public void OpenModal()
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            EnsureBuilt();

            // Sync retroactive achievements from any existing save before rendering
            AchievementManager.SyncFromExistingSave(
                FindAnyObjectByType<CustomizationManager>(),
                FindAnyObjectByType<FishDatabase>());

            _isOpen = true;
            RebuildGalleryCards();
            transform.SetAsLastSibling();

            if (_rootGroup != null)
            {
                _rootGroup.alpha = 1f;
                _rootGroup.interactable = true;
                _rootGroup.blocksRaycasts = true;
            }
            if (_scrollRect != null) _scrollRect.verticalNormalizedPosition = 1f;
        }

        public void CloseModal()
        {
            SetInstantHidden();
            gameObject.SetActive(false);
        }

        public void ForceClose()
        {
            CloseModal();
        }

        private void SetInstantHidden()
        {
            _isOpen = false;
            if (_rootGroup != null)
            {
                _rootGroup.alpha = 0f;
                _rootGroup.interactable = false;
                _rootGroup.blocksRaycasts = false;
            }
        }

        private void RebuildGalleryCards()
        {
            for (int i = 0; i < _spawnedCards.Count; i++)
                if (_spawnedCards[i] != null) Destroy(_spawnedCards[i]);
            _spawnedCards.Clear();

            if (_summaryHeaderText != null)
            {
                _summaryHeaderText.text =
                    $"Endings Found: <b><color=#F5D76E>{AchievementManager.UnlockedEndingsCount} / {AchievementManager.TotalEndingsCount}</color></b>" +
                    $"     |     Total Achievements: <b><color=#F5D76E>{AchievementManager.UnlockedTotalCount} / {AchievementManager.TotalCount}</color></b>";
            }

            foreach (AchievementDefinition def in AchievementManager.AllDefinitions)
            {
                bool unlocked = AchievementManager.IsUnlocked(def.id);
                if (def.category == AchievementCategory.Ending)
                {
                    _spawnedCards.Add(CreateEndingCard(_endingsRow, def, unlocked));
                }
                else
                {
                    _spawnedCards.Add(CreateAchievementCard(_fishingGrid, def, unlocked));
                }
            }

            Canvas.ForceUpdateCanvases();
        }

        private GameObject CreateEndingCard(Transform parent, AchievementDefinition def, bool unlocked)
        {
            GameObject card = new GameObject($"EndingCard_{def.id}", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(parent, false);
            Image cardBg = card.GetComponent<Image>();
            cardBg.color = unlocked
                ? new Color(0.14f, 0.13f, 0.18f, 0.98f)
                : new Color(0.11f, 0.11f, 0.12f, 0.92f);

            // Top Gold vs Grey accent bar
            GameObject bar = new GameObject("TopBar", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(card.transform, false);
            RectTransform bRt = bar.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 1f);
            bRt.anchorMax = new Vector2(1f, 1f);
            bRt.pivot = new Vector2(0.5f, 1f);
            bRt.anchoredPosition = Vector2.zero;
            bRt.sizeDelta = new Vector2(0f, 4f);
            bar.GetComponent<Image>().color = unlocked
                ? WildDriftDialogTheme.BtnGoldFill
                : new Color(0.32f, 0.33f, 0.35f, 1f);
            bar.GetComponent<Image>().raycastTarget = false;

            // Ending Thumbnail Artwork (GREYED OUT dark silhouette when not yet unlocked!)
            GameObject thumbWrap = new GameObject("ThumbWrap", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            thumbWrap.transform.SetParent(card.transform, false);
            RectTransform twRt = thumbWrap.GetComponent<RectTransform>();
            twRt.anchorMin = new Vector2(0.5f, 1f);
            twRt.anchorMax = new Vector2(0.5f, 1f);
            twRt.pivot = new Vector2(0.5f, 1f);
            twRt.anchoredPosition = new Vector2(0f, -12f);
            twRt.sizeDelta = new Vector2(236f, 128f);
            thumbWrap.GetComponent<Image>().color = new Color(0.06f, 0.06f, 0.07f, 1f);

            GameObject artObj = new GameObject("Art", typeof(RectTransform), typeof(Image));
            artObj.transform.SetParent(thumbWrap.transform, false);
            StretchFill(artObj.GetComponent<RectTransform>());
            Image artImg = artObj.GetComponent<Image>();
            Sprite artSp = def.endingArtKey switch
            {
                "good" => goodEndingSprite,
                "bad" => badEndingSprite,
                _ => secretEndingSprite
            };
            artImg.sprite = artSp;
            artImg.preserveAspect = false;
            artImg.raycastTarget = false;

            if (unlocked)
            {
                artImg.color = Color.white;
            }
            else
            {
                // Heavy dark grey tint + translucent grey veil so unfound endings look unmistakably GREYED OUT!
                artImg.color = new Color(0.18f, 0.18f, 0.19f, 0.48f);

                GameObject veil = new GameObject("GreyLockedVeil", typeof(RectTransform), typeof(Image));
                veil.transform.SetParent(thumbWrap.transform, false);
                StretchFill(veil.GetComponent<RectTransform>());
                veil.GetComponent<Image>().color = new Color(0.14f, 0.14f, 0.15f, 0.62f);
                veil.GetComponent<Image>().raycastTarget = false;

                TMP_Text qMark = CreateTmp(veil.transform, "MysteryQ",
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    "???", 34f, TextAlignmentOptions.Center);
                qMark.fontStyle = FontStyles.Bold;
                qMark.color = new Color(0.55f, 0.56f, 0.58f, 0.92f);
            }

            // Status Badge
            TMP_Text status = CreateTmp(card.transform, "Status",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -152f), new Vector2(232f, 20f),
                unlocked ? "★  UNLOCKED" : "[ LOCKED ]", 12f, TextAlignmentOptions.Center);
            status.fontStyle = FontStyles.Bold;
            status.color = unlocked ? WildDriftDialogTheme.GoldAccent : new Color(0.50f, 0.52f, 0.55f, 1f);

            // Title
            TMP_Text title = CreateTmp(card.transform, "Title",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -176f), new Vector2(232f, 36f),
                unlocked ? def.title : def.hiddenTitle, 14.5f, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            title.color = unlocked ? WildDriftDialogTheme.IvoryText : new Color(0.54f, 0.55f, 0.58f, 1f);

            // Description / Hint
            TMP_Text desc = CreateTmp(card.transform, "Desc",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(228f, 52f),
                unlocked ? def.description : def.lockedHint, 12f, TextAlignmentOptions.Center);
            desc.color = unlocked ? new Color(0.84f, 0.85f, 0.88f, 1f) : new Color(0.46f, 0.47f, 0.50f, 1f);

            return card;
        }

        private GameObject CreateAchievementCard(Transform parent, AchievementDefinition def, bool unlocked)
        {
            GameObject card = new GameObject($"AchCard_{def.id}", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(parent, false);
            Image bg = card.GetComponent<Image>();
            bg.color = unlocked
                ? new Color(0.15f, 0.14f, 0.17f, 0.98f)
                : new Color(0.10f, 0.10f, 0.11f, 0.88f);

            // Left vertical accent stripe (Gold when unlocked, muted grey when locked)
            GameObject stripe = new GameObject("Stripe", typeof(RectTransform), typeof(Image));
            stripe.transform.SetParent(card.transform, false);
            RectTransform sRt = stripe.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(0f, 1f);
            sRt.pivot = new Vector2(0f, 0.5f);
            sRt.anchoredPosition = Vector2.zero;
            sRt.sizeDelta = new Vector2(6f, 0f);
            stripe.GetComponent<Image>().color = unlocked
                ? WildDriftDialogTheme.BtnGoldFill
                : new Color(0.32f, 0.33f, 0.35f, 1f);
            stripe.GetComponent<Image>().raycastTarget = false;

            // Star / Lock Icon Badge on left
            GameObject badge = new GameObject("IconBadge", typeof(RectTransform), typeof(Image));
            badge.transform.SetParent(card.transform, false);
            RectTransform biRt = badge.GetComponent<RectTransform>();
            biRt.anchorMin = new Vector2(0f, 0.5f);
            biRt.anchorMax = new Vector2(0f, 0.5f);
            biRt.anchoredPosition = new Vector2(36f, 0f);
            biRt.sizeDelta = new Vector2(40f, 40f);
            badge.GetComponent<Image>().color = unlocked
                ? new Color(0.92f, 0.74f, 0.34f, 0.22f)
                : new Color(0.24f, 0.25f, 0.27f, 0.35f);
            badge.GetComponent<Image>().raycastTarget = false;

            TMP_Text iconLbl = CreateTmp(badge.transform, "Icon",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                unlocked ? "★" : "—", 22f, TextAlignmentOptions.Center);
            iconLbl.fontStyle = FontStyles.Bold;
            iconLbl.color = unlocked ? WildDriftDialogTheme.GoldAccent : new Color(0.45f, 0.46f, 0.49f, 1f);

            // Title + Unlocked tag
            TMP_Text title = CreateTmp(card.transform, "Title",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -22f), new Vector2(-88f, 24f),
                unlocked ? $"{def.title}   <color=#F5D76E>[UNLOCKED]</color>" : $"{def.title}   <color=#7A7D85>[LOCKED]</color>",
                15f, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            title.color = unlocked ? WildDriftDialogTheme.IvoryText : new Color(0.56f, 0.58f, 0.61f, 1f);

            // Description / Hint
            TMP_Text body = CreateTmp(card.transform, "Body",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(28f, 24f), new Vector2(-88f, 34f),
                unlocked ? def.description : def.lockedHint,
                13f, TextAlignmentOptions.Left);
            body.color = unlocked ? new Color(0.84f, 0.85f, 0.88f, 1f) : new Color(0.46f, 0.48f, 0.51f, 1f);

            return card;
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            RectTransform rt = GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }

            Image backdrop = GetComponent<Image>();
            if (backdrop == null) backdrop = gameObject.AddComponent<Image>();
            backdrop.color = new Color(0.02f, 0.02f, 0.04f, 0.86f);

            _rootGroup = GetComponent<CanvasGroup>();
            if (_rootGroup == null) _rootGroup = gameObject.AddComponent<CanvasGroup>();

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            // Main Centered Gallery Panel (Sleek Rounded Matte Black)
            GameObject panel = new GameObject("AchievementsPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(transform, false);
            RectTransform pRt = panel.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(1140f, 680f);
            WildDriftDialogTheme.ApplyRoundedBlackBubble(panel.GetComponent<Image>());

            TMP_Text headerTitle = CreateTmp(panel.transform, "HeaderTitle",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -34f), new Vector2(560f, 40f),
                "ACHIEVEMENTS  &  ENDINGS", 28f, TextAlignmentOptions.Left);
            headerTitle.rectTransform.pivot = new Vector2(0f, 0.5f);
            headerTitle.fontStyle = FontStyles.Bold;
            headerTitle.color = WildDriftDialogTheme.IvoryText;

            _summaryHeaderText = CreateTmp(panel.transform, "SummaryHeader",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -66f), new Vector2(720f, 24f),
                "", 15f, TextAlignmentOptions.Left);
            _summaryHeaderText.rectTransform.pivot = new Vector2(0f, 0.5f);
            _summaryHeaderText.color = new Color(0.76f, 0.78f, 0.84f, 1f);

            // Top-Right Close Button
            GameObject closeObj = new GameObject("CloseAchievementsBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeObj.transform.SetParent(panel.transform, false);
            RectTransform clRt = closeObj.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(1f, 1f);
            clRt.anchorMax = new Vector2(1f, 1f);
            clRt.pivot = new Vector2(1f, 1f);
            clRt.anchoredPosition = new Vector2(-28f, -24f);
            clRt.sizeDelta = new Vector2(142f, 40f);
            WildDriftDialogTheme.ApplyCraftedButton(closeObj.GetComponent<Image>(), WildDriftDialogTheme.BtnCrimsonFill);
            TMP_Text closeLbl = CreateTmp(closeObj.transform, "Label",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "Close [Esc]", 15f, TextAlignmentOptions.Center);
            closeLbl.fontStyle = FontStyles.Bold;
            closeLbl.color = WildDriftDialogTheme.BtnCrimsonText;
            closeObj.GetComponent<Button>().onClick.AddListener(CloseModal);

            // ScrollView Area
            GameObject scrollObj = new GameObject("GalleryScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollObj.transform.SetParent(panel.transform, false);
            RectTransform sRt = scrollObj.GetComponent<RectTransform>();
            sRt.anchorMin = Vector2.zero;
            sRt.anchorMax = Vector2.one;
            sRt.offsetMin = new Vector2(28f, 22f);
            sRt.offsetMax = new Vector2(-28f, -92f);
            scrollObj.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.004f);

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewport.transform.SetParent(scrollObj.transform, false);
            StretchFill(viewport.GetComponent<RectTransform>());
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.004f);

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform cRt = content.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.padding = new RectOffset(4, 4, 4, 16);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = content.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Section 1 Label: Story Endings
            CreateSectionLabel(content.transform, "STORY ENDINGS   (Unfound endings stay grey until discovered)");

            GameObject endingsGridObj = new GameObject("EndingsGrid", typeof(RectTransform), typeof(GridLayoutGroup), typeof(LayoutElement));
            endingsGridObj.transform.SetParent(content.transform, false);
            GridLayoutGroup eGrid = endingsGridObj.GetComponent<GridLayoutGroup>();
            eGrid.cellSize = new Vector2(256f, 266f);
            eGrid.spacing = new Vector2(14f, 14f);
            eGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            eGrid.constraintCount = 4;
            endingsGridObj.GetComponent<LayoutElement>().minHeight = 270f;
            _endingsRow = endingsGridObj.transform;

            // Section 2 Label: Fishing & Journey Achievements
            CreateSectionLabel(content.transform, "FISHING  &  JOURNEY ACHIEVEMENTS");

            GameObject fishGridObj = new GameObject("FishingAchievementsGrid", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            fishGridObj.transform.SetParent(content.transform, false);
            GridLayoutGroup fGrid = fishGridObj.GetComponent<GridLayoutGroup>();
            fGrid.cellSize = new Vector2(526f, 78f);
            fGrid.spacing = new Vector2(14f, 12f);
            fGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            fGrid.constraintCount = 2;
            ContentSizeFitter fCsf = fishGridObj.GetComponent<ContentSizeFitter>();
            fCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _fishingGrid = fishGridObj.transform;

            _scrollRect = scrollObj.GetComponent<ScrollRect>();
            _scrollRect.viewport = viewport.GetComponent<RectTransform>();
            _scrollRect.content = cRt;
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect.scrollSensitivity = 36f;
        }

        private static void CreateSectionLabel(Transform parent, string title)
        {
            GameObject go = new GameObject("SectionLabel", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().minHeight = 26f;
            TMP_Text tmp = go.GetComponent<TextMeshProUGUI>();
            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
                tmp.font = TMP_Settings.defaultFontAsset;
            tmp.text = title;
            tmp.fontSize = 14f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = WildDriftDialogTheme.ChampagneAccent;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.raycastTarget = false;
        }

        private static RectTransform StretchFill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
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
                tmp.font = TMP_Settings.defaultFontAsset;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = WildDriftDialogTheme.IvoryText;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
