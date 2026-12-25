using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using StrandedAngler.Core;
using StrandedAngler.Customization;
using StrandedAngler.Data;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Clean Hero Key-Art Title Dashboard:
    ///   - Static full-bleed 16:9 key-art illustration of the Stranded Angler & Mysterious Wanderer
    ///     with a soft left-side gradient scrim.
    ///   - Left-aligned title, synopsis, and vertically stacked rounded buttons:
    ///     Continue Story -> New Game -> Freeplay -> Settings -> Quit Game.
    /// </summary>
    public class TitleDashboardUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameHUDController hudController;
        [SerializeField] private AchievementsModalUI achievementsModalUi;

        [Header("Static Hero Key-Art Illustration")]
        [SerializeField] private Sprite heroIllustrationSprite;

        [Header("Events")]
        public UnityEvent onFreeplayStarted = new UnityEvent();
        public UnityEvent<bool> onStoryModeSelected = new UnityEvent<bool>();
        public UnityEvent onNewStoryGameRequested = new UnityEvent();

        private bool _built;
        private bool _isOpen = true;
        private bool _isFadingOut;
        private bool _newGameArmed;
        private float _newGameArmTimer;

        private CanvasGroup _rootGroup;
        private Image _heroIllustImg;
        private TMP_Text _pillBadgeText;
        private Button _continueBtn;
        private TMP_Text _continueBtnLabel;
        private TMP_Text _newGameBtnLabel;
        private Image _newGameBtnBg;
        private TMP_Text _freeplayBtnLabel;
        private TMP_Text _achievementsBtnLabel;
        private TMP_Text _statusNoticeText;
        private Coroutine _fadeRoutine;

        private Sprite _roundedRectSprite;
        private Sprite _circleSprite;
        private Sprite _leftScrimSprite;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            if (hudController == null) hudController = FindAnyObjectByType<GameHUDController>();
            EnsureBuilt();
            ShowImmediate();
        }

        private void Update()
        {
            if (!_isOpen || !_newGameArmed) return;
            _newGameArmTimer -= Time.unscaledDeltaTime;
            if (_newGameArmTimer <= 0f)
            {
                DisarmNewGameConfirm();
            }
        }

        public void ShowImmediate()
        {
            EnsureBuilt();
            if (_fadeRoutine != null)
            {
                StopCoroutine(_fadeRoutine);
                _fadeRoutine = null;
            }
            _isOpen = true;
            _isFadingOut = false;
            DisarmNewGameConfirm();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();

            if (_rootGroup != null)
            {
                _rootGroup.alpha = 1f;
                _rootGroup.interactable = true;
                _rootGroup.blocksRaycasts = true;
            }
            if (_heroIllustImg != null && heroIllustrationSprite != null)
            {
                _heroIllustImg.sprite = heroIllustrationSprite;
                _heroIllustImg.color = Color.white;
            }
            if (_statusNoticeText != null)
            {
                _statusNoticeText.text = "";
            }
            RefreshStoryProgressVisuals();
        }

        public void RefreshStoryProgressVisuals()
        {
            CustomizationManager cm = FindAnyObjectByType<CustomizationManager>();
            FishDatabase db = FindAnyObjectByType<FishDatabase>();
            AchievementManager.SyncFromExistingSave(cm, db);

            bool prologueDone = cm != null && cm.HasCompletedStoryPrologue;
            int storyDay = cm != null ? cm.GetModeDayCount(GameModeType.Story) : 1;
            int storyChapter = cm != null ? cm.CurrentStoryChapter : 1;
            int freeplayDay = cm != null ? cm.GetModeDayCount(GameModeType.Freeplay) : 1;
            bool storyCompleted = cm != null && (cm.HasReachedStoryEnding || storyDay >= CustomizationManager.StoryMaxDays);

            if (_pillBadgeText != null)
            {
                if (storyCompleted)
                    _pillBadgeText.text = $"STORY COMPLETED  •  ENDINGS: {AchievementManager.UnlockedEndingsCount}/{AchievementManager.TotalEndingsCount}";
                else if (prologueDone)
                    _pillBadgeText.text = $"STORY  •  CHAPTER {storyChapter}  •  DAY {storyDay}/50";
                else
                    _pillBadgeText.text = "COZY-HORROR FISHING  •  WILD DRIFT";
            }

            // Once Story Mode is completed, hide Continue Story so only New Game is offered for Story!
            if (_continueBtn != null)
            {
                _continueBtn.gameObject.SetActive(!storyCompleted);
            }

            if (_continueBtnLabel != null)
            {
                _continueBtnLabel.text = prologueDone
                    ? $"Continue Story  (Ch.{storyChapter})"
                    : "Continue  /  Start Story";
            }

            if (_freeplayBtnLabel != null)
            {
                _freeplayBtnLabel.text = $"Freeplay  (Day {freeplayDay})";
            }

            if (_achievementsBtnLabel != null)
            {
                _achievementsBtnLabel.text = $"Achievements  ({AchievementManager.UnlockedTotalCount}/{AchievementManager.TotalCount})";
            }

            if (!_newGameArmed)
            {
                if (_newGameBtnLabel != null) _newGameBtnLabel.text = "New Game";
                if (_newGameBtnBg != null)
                {
                    _newGameBtnBg.color = storyCompleted
                        ? new Color(0.91f, 0.22f, 0.34f, 1f)
                        : new Color(0.12f, 0.16f, 0.26f, 0.88f);
                }
            }
        }

        // ---- Button Actions ----

        public void OnClickContinueStory()
        {
            if (!_isOpen || _isFadingOut) return;
            DisarmNewGameConfirm();
            _isFadingOut = true;
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(FadeOutAndInvoke(() => onStoryModeSelected?.Invoke(false)));
        }

        public void OnClickNewGame()
        {
            if (!_isOpen || _isFadingOut) return;

            CustomizationManager cm = FindAnyObjectByType<CustomizationManager>();
            int storyDay = cm != null ? cm.GetModeDayCount(GameModeType.Story) : 1;
            bool storyCompleted = cm != null && (cm.HasReachedStoryEnding || storyDay >= CustomizationManager.StoryMaxDays);
            bool hasUnfinishedStorySave = cm != null && cm.HasCompletedStoryPrologue && !storyCompleted;

            if (hasUnfinishedStorySave && !_newGameArmed)
            {
                _newGameArmed = true;
                _newGameArmTimer = 4.0f;
                if (_newGameBtnBg != null) _newGameBtnBg.color = new Color(0.84f, 0.24f, 0.28f, 0.96f);
                if (_newGameBtnLabel != null) _newGameBtnLabel.text = "Confirm New Game?";
                if (_statusNoticeText != null)
                    _statusNoticeText.text = "<color=#FF9E80>Click New Game again within 4s to restart Story Mode from Day 1 (Freeplay & Achievements stay safe).</color>";
                return;
            }

            DisarmNewGameConfirm();
            _isFadingOut = true;
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(FadeOutAndInvoke(() => onNewStoryGameRequested?.Invoke()));
        }

        public void OnClickOpenAchievements()
        {
            if (!_isOpen || _isFadingOut) return;
            DisarmNewGameConfirm();
            if (achievementsModalUi != null)
            {
                achievementsModalUi.OpenModal();
            }
            else
            {
                hudController?.OnClickOpenAchievements();
            }
        }

        public void OnClickFreeplayMode()
        {
            if (!_isOpen || _isFadingOut) return;
            DisarmNewGameConfirm();
            _isFadingOut = true;
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(FadeOutToFreeplayCoroutine());
        }

        public void OnClickOpenSettingsFromTitle()
        {
            if (!_isOpen || _isFadingOut) return;
            DisarmNewGameConfirm();
            hudController?.OnClickMenuOpenSettings();
        }

        public void OnClickQuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void DisarmNewGameConfirm()
        {
            _newGameArmed = false;
            _newGameArmTimer = 0f;
            if (_newGameBtnBg != null) _newGameBtnBg.color = new Color(0.12f, 0.16f, 0.26f, 0.88f);
            if (_newGameBtnLabel != null) _newGameBtnLabel.text = "New Game";
        }

        private IEnumerator FadeOutToFreeplayCoroutine()
        {
            if (_rootGroup != null)
            {
                _rootGroup.interactable = false;
                _rootGroup.blocksRaycasts = false;
            }

            _isOpen = false;
            onFreeplayStarted?.Invoke();

            const float duration = 0.42f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                if (_rootGroup != null) _rootGroup.alpha = 1f - t;
                yield return null;
            }

            if (_rootGroup != null) _rootGroup.alpha = 0f;
            _isFadingOut = false;
            gameObject.SetActive(false);
        }

        private IEnumerator FadeOutAndInvoke(UnityAction afterFade)
        {
            if (_rootGroup != null)
            {
                _rootGroup.interactable = false;
                _rootGroup.blocksRaycasts = false;
            }

            const float duration = 0.38f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                if (_rootGroup != null) _rootGroup.alpha = 1f - t;
                yield return null;
            }

            if (_rootGroup != null) _rootGroup.alpha = 0f;
            _isOpen = false;
            _isFadingOut = false;
            gameObject.SetActive(false);
            afterFade?.Invoke();
        }

        // -------------------------------------------------------------------------
        // Clean Static Key-Art Hero Layout + Vertically Stacked Left Menu
        // -------------------------------------------------------------------------
        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            EnsureProceduralSprites();

            RectTransform rt = GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }

            Image rootBg = GetComponent<Image>();
            if (rootBg == null) rootBg = gameObject.AddComponent<Image>();
            rootBg.color = new Color(0.03f, 0.04f, 0.08f, 1f);

            _rootGroup = GetComponent<CanvasGroup>();
            if (_rootGroup == null) _rootGroup = gameObject.AddComponent<CanvasGroup>();

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            // 1. Static Full-Screen 16:9 Key-Art Illustration (aspect-preserved cover fill, zero motion)
            GameObject illustObj = new GameObject("HeroKeyArtIllustration", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
            illustObj.transform.SetParent(transform, false);
            StretchFill(illustObj.GetComponent<RectTransform>());
            _heroIllustImg = illustObj.GetComponent<Image>();
            _heroIllustImg.sprite = heroIllustrationSprite;
            _heroIllustImg.color = heroIllustrationSprite != null ? Color.white : new Color(0.05f, 0.07f, 0.14f, 1f);
            _heroIllustImg.raycastTarget = false;
            AspectRatioFitter arf = illustObj.GetComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            arf.aspectRatio = 16f / 9f;

            // 2. Smooth Left-to-Right Dark Gradient Scrim (left text readable, right artwork vibrant!)
            GameObject scrimObj = new GameObject("LeftGradientScrim", typeof(RectTransform), typeof(Image));
            scrimObj.transform.SetParent(transform, false);
            StretchFill(scrimObj.GetComponent<RectTransform>());
            Image scrimImg = scrimObj.GetComponent<Image>();
            scrimImg.sprite = _leftScrimSprite;
            scrimImg.color = Color.white;
            scrimImg.raycastTarget = false;

            // 3. LEFT-ALIGNED VERTICAL MENU COLUMN (Centered vertically on left, works at every resolution!)
            GameObject colObj = new GameObject("LeftMenuColumn", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            colObj.transform.SetParent(transform, false);
            RectTransform colRt = colObj.GetComponent<RectTransform>();
            colRt.anchorMin = new Vector2(0f, 0.5f);
            colRt.anchorMax = new Vector2(0f, 0.5f);
            colRt.pivot = new Vector2(0f, 0.5f);
            colRt.anchoredPosition = new Vector2(96f, 0f);
            colRt.sizeDelta = new Vector2(560f, 760f);

            VerticalLayoutGroup vlg = colObj.GetComponent<VerticalLayoutGroup>();
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.spacing = 14f;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = colObj.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 3a. Frosted Glass Pill Badge
            GameObject badgeObj = new GameObject("HeroTopPill", typeof(RectTransform), typeof(Image));
            badgeObj.transform.SetParent(colObj.transform, false);
            RectTransform bpRt = badgeObj.GetComponent<RectTransform>();
            bpRt.sizeDelta = new Vector2(320f, 36f);
            Image pillImg = badgeObj.GetComponent<Image>();
            pillImg.sprite = _roundedRectSprite;
            pillImg.type = Image.Type.Sliced;
            pillImg.color = new Color(1f, 1f, 1f, 0.14f);
            pillImg.raycastTarget = false;

            GameObject dotObj = new GameObject("AccentDot", typeof(RectTransform), typeof(Image));
            dotObj.transform.SetParent(badgeObj.transform, false);
            RectTransform dRt = dotObj.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0f, 0.5f);
            dRt.anchorMax = new Vector2(0f, 0.5f);
            dRt.anchoredPosition = new Vector2(18f, 0f);
            dRt.sizeDelta = new Vector2(12f, 12f);
            Image dImg = dotObj.GetComponent<Image>();
            dImg.sprite = _circleSprite;
            dImg.color = new Color(0.98f, 0.78f, 0.26f, 1f);
            dImg.raycastTarget = false;

            _pillBadgeText = CreateTmp(badgeObj.transform, "PillText",
                new Vector2(36f, 0f), new Vector2(276f, 36f),
                "COZY-HORROR FISHING  •  WILD DRIFT", 13, FontStyles.Bold, new Color(0.96f, 0.97f, 1f, 0.96f));
            _pillBadgeText.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _pillBadgeText.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            _pillBadgeText.rectTransform.pivot = new Vector2(0f, 0.5f);

            // 3b. Bold Two-Line Title on Left
            CreateStackedTmp(colObj.transform, "HeroTitle", new Vector2(600f, 122f),
                "Stranded Angler\n<color=#52E8A8><size=46>Wild Drift</size></color>",
                62, FontStyles.Bold, new Color(0.99f, 0.98f, 0.96f, 1f));

            // 3c. Atmospheric Synopsis
            CreateStackedTmp(colObj.transform, "HeroSynopsis", new Vector2(500f, 88f),
                "Stranded deep in a fogbound forest after a sudden breakdown, cast your line into mysterious waters, uncover rare Nusantara fish, and question the hooded stranger waiting in the mist.",
                17, FontStyles.Normal, new Color(0.84f, 0.89f, 0.95f, 0.90f));

            // Spacer before vertical button stack
            CreateSpacer(colObj.transform, 10f);

            // 3d. VERTICALLY STACKED BUTTONS (One Clean Column, Top-to-Bottom!)
            const float btnWidth = 340f;

            _continueBtn = CreateStackedButton(
                colObj.transform, "BtnContinueStory", new Vector2(btnWidth, 56f),
                "Continue Story", new Color(0.91f, 0.22f, 0.34f, 1f), Color.white, 20,
                out _continueBtnLabel, out _);
            _continueBtn.onClick.AddListener(OnClickContinueStory);

            Button btnNewGame = CreateStackedButton(
                colObj.transform, "BtnNewGame", new Vector2(btnWidth, 50f),
                "New Game", new Color(0.12f, 0.16f, 0.26f, 0.88f), new Color(0.96f, 0.95f, 0.92f, 1f), 18,
                out _newGameBtnLabel, out _newGameBtnBg);
            btnNewGame.onClick.AddListener(OnClickNewGame);

            Button btnFreeplay = CreateStackedButton(
                colObj.transform, "BtnFreeplay", new Vector2(btnWidth, 48f),
                "Freeplay", new Color(0.13f, 0.34f, 0.28f, 0.90f), new Color(0.86f, 1.0f, 0.93f, 1f), 18,
                out _freeplayBtnLabel, out _);
            btnFreeplay.onClick.AddListener(OnClickFreeplayMode);

            Button btnAchievements = CreateStackedButton(
                colObj.transform, "BtnAchievements", new Vector2(btnWidth, 48f),
                "Achievements", new Color(0.42f, 0.31f, 0.13f, 0.92f), new Color(0.99f, 0.94f, 0.80f, 1f), 17,
                out _achievementsBtnLabel, out _);
            btnAchievements.onClick.AddListener(OnClickOpenAchievements);

            Button btnSettings = CreateStackedButton(
                colObj.transform, "BtnSettings", new Vector2(btnWidth, 46f),
                "Settings", new Color(0.11f, 0.14f, 0.22f, 0.82f), new Color(0.88f, 0.91f, 0.97f, 1f), 17,
                out _, out _);
            btnSettings.onClick.AddListener(OnClickOpenSettingsFromTitle);

            Button btnQuit = CreateStackedButton(
                colObj.transform, "BtnQuit", new Vector2(btnWidth, 42f),
                "Quit Game", new Color(0.24f, 0.11f, 0.15f, 0.82f), new Color(0.96f, 0.84f, 0.86f, 1f), 16,
                out _, out _);
            btnQuit.onClick.AddListener(OnClickQuitGame);

            // 3e. Status / New Game Confirm Notice
            _statusNoticeText = CreateStackedTmp(colObj.transform, "StatusNotice", new Vector2(520f, 44f),
                "", 15, FontStyles.Normal, new Color(0.98f, 0.80f, 0.56f, 1f));
        }

        private Button CreateStackedButton(
            Transform parent, string name, Vector2 size,
            string label, Color bgCol, Color textCol, float fontSize,
            out TMP_Text labelOut, out Image bgImgOut)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;

            bgImgOut = go.GetComponent<Image>();
            bgImgOut.sprite = _roundedRectSprite;
            bgImgOut.type = Image.Type.Sliced;
            bgImgOut.color = bgCol;

            GameObject lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(go.transform, false);
            StretchFill(lblGo.GetComponent<RectTransform>());
            labelOut = lblGo.GetComponent<TextMeshProUGUI>();
            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
                labelOut.font = TMP_Settings.defaultFontAsset;
            labelOut.text = label;
            labelOut.fontSize = fontSize;
            labelOut.fontStyle = FontStyles.Bold;
            labelOut.alignment = TextAlignmentOptions.Center;
            labelOut.color = textCol;
            labelOut.raycastTarget = false;

            return go.GetComponent<Button>();
        }

        private static TMP_Text CreateStackedTmp(Transform parent, string name, Vector2 size,
            string text, float fontSize, FontStyles style, Color col)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            TMP_Text tmp = go.GetComponent<TextMeshProUGUI>();
            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
                tmp.font = TMP_Settings.defaultFontAsset;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.color = col;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static TMP_Text CreateTmp(Transform parent, string name, Vector2 pos, Vector2 size,
            string text, float fontSize, FontStyles style, Color col)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            TMP_Text tmp = go.GetComponent<TextMeshProUGUI>();
            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
                tmp.font = TMP_Settings.defaultFontAsset;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.Left;
            tmp.color = col;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void CreateSpacer(Transform parent, float height)
        {
            GameObject go = new GameObject("Spacer", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(10f, height);
        }

        private static RectTransform StretchFill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private void EnsureProceduralSprites()
        {
            if (_roundedRectSprite == null) _roundedRectSprite = BuildRoundedRectSprite(64, 18);
            if (_circleSprite == null)      _circleSprite      = BuildCircleSprite(48);
            if (_leftScrimSprite == null)   _leftScrimSprite   = BuildLeftGradientScrimSprite(128, 16);
        }

        private static Sprite BuildRoundedRectSprite(int size, int radius)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float r = radius;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(r - x, x - (size - 1 - r)));
                    float dy = Mathf.Max(0f, Mathf.Max(r - y, y - (size - 1 - r)));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(r - dist + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        private static Sprite BuildCircleSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float dy = y - half;
                    float a = Mathf.Clamp01(half - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildLeftGradientScrimSprite(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            for (int x = 0; x < width; x++)
            {
                float u = x / (float)(width - 1);
                float alpha = u < 0.34f
                    ? Mathf.Lerp(0.88f, 0.70f, u / 0.34f)
                    : Mathf.Lerp(0.70f, 0.0f, Mathf.SmoothStep(0f, 1f, (u - 0.34f) / 0.42f));
                Color c = new Color(0.03f, 0.05f, 0.10f, alpha);
                for (int y = 0; y < height; y++) tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
