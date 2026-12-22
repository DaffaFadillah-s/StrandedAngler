using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Atmospheric Title & Mode Selection Dashboard displayed when starting the game.
    /// Lets the player choose between STORY MODE (coming soon placeholder button) and FREEPLAY MODE,
    /// or open Settings / Quit, while keeping the live lakeside forest gently visible behind a dark mist vignette.
    /// </summary>
    public class TitleDashboardUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameHUDController hudController;

        [Header("Events")]
        public UnityEvent onFreeplayStarted = new UnityEvent();

        private bool _built;
        private bool _isOpen = true;
        private bool _isFadingOut;

        private CanvasGroup _rootGroup;
        private RectTransform _contentRoot;
        private TMP_Text _statusNoticeText;
        private Coroutine _fadeRoutine;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            if (hudController == null) hudController = FindAnyObjectByType<GameHUDController>();
            EnsureBuilt();
            ShowImmediate();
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
            gameObject.SetActive(true);
            transform.SetAsLastSibling();

            if (_rootGroup != null)
            {
                _rootGroup.alpha = 1f;
                _rootGroup.interactable = true;
                _rootGroup.blocksRaycasts = true;
            }
            if (_contentRoot != null)
            {
                _contentRoot.localScale = Vector3.one;
            }
            if (_statusNoticeText != null)
            {
                _statusNoticeText.text = "Select a game mode to begin.";
            }
        }

        public void OnClickStoryMode()
        {
            if (!_isOpen || _isFadingOut) return;
            if (_statusNoticeText != null)
            {
                _statusNoticeText.text =
                    "<color=#F5D76E>Story Mode is coming soon!</color>  Choose <color=#49E29A><b>FREEPLAY MODE</b></color> to explore & fish right now.";
            }
        }

        public void OnClickFreeplayMode()
        {
            if (!_isOpen || _isFadingOut) return;
            _isFadingOut = true;
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(FadeOutToFreeplayCoroutine());
        }

        public void OnClickOpenSettingsFromTitle()
        {
            if (!_isOpen || _isFadingOut) return;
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

        private IEnumerator FadeOutToFreeplayCoroutine()
        {
            if (_rootGroup != null)
            {
                _rootGroup.interactable = false;
                _rootGroup.blocksRaycasts = false;
            }

            // Reveal gameplay HUD right as the dashboard begins fading out
            _isOpen = false;
            onFreeplayStarted?.Invoke();

            const float duration = 0.45f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                if (_rootGroup != null) _rootGroup.alpha = 1f - t;
                if (_contentRoot != null)
                {
                    float s = Mathf.Lerp(1f, 1.05f, t);
                    _contentRoot.localScale = new Vector3(s, s, 1f);
                }
                yield return null;
            }

            if (_rootGroup != null) _rootGroup.alpha = 0f;
            _isFadingOut = false;
            gameObject.SetActive(false);
        }

        // -------------------------------------------------------------------------
        // Clean Self-Contained Title Dashboard Layout
        // -------------------------------------------------------------------------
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

            // Atmospheric translucent midnight mist backdrop so the live lakeside forest peeks softly behind!
            Image backdrop = GetComponent<Image>();
            if (backdrop == null) backdrop = gameObject.AddComponent<Image>();
            backdrop.color = new Color(0.03f, 0.05f, 0.12f, 0.78f);

            _rootGroup = GetComponent<CanvasGroup>();
            if (_rootGroup == null) _rootGroup = gameObject.AddComponent<CanvasGroup>();

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            // Centered content wrapper for smooth fade/scale animation
            GameObject content = new GameObject("DashboardContent", typeof(RectTransform));
            content.transform.SetParent(transform, false);
            _contentRoot = content.GetComponent<RectTransform>();
            _contentRoot.anchorMin = new Vector2(0.5f, 0.5f);
            _contentRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _contentRoot.anchoredPosition = Vector2.zero;
            _contentRoot.sizeDelta = new Vector2(960f, 640f);

            // ---- Title Emblem ----
            TMP_Text preTitle = CreateTmp(_contentRoot, "PreTitle", new Vector2(0f, 258f), new Vector2(820f, 28f),
                "A  COZY - HORROR  FISHING  ADVENTURE", 14, TextAlignmentOptions.Center);
            preTitle.color = new Color(0.68f, 0.80f, 0.94f, 0.88f);
            preTitle.fontStyle = FontStyles.Bold;

            TMP_Text title = CreateTmp(_contentRoot, "GameTitle", new Vector2(0f, 206f), new Vector2(900f, 72f),
                "STRANDED ANGLER", 58, TextAlignmentOptions.Center);
            title.color = new Color(0.98f, 0.88f, 0.66f, 1f);
            title.fontStyle = FontStyles.Bold;

            TMP_Text subTitle = CreateTmp(_contentRoot, "GameSubtitle", new Vector2(0f, 152f), new Vector2(760f, 36f),
                "W I L D   D R I F T", 24, TextAlignmentOptions.Center);
            subTitle.color = new Color(0.32f, 0.90f, 0.64f, 1f);
            subTitle.fontStyle = FontStyles.Bold;

            // Thin glowing divider line under title
            GameObject div = CreateBox(_contentRoot, "TitleDivider", new Vector2(0f, 122f), new Vector2(440f, 3f),
                new Color(0.32f, 0.90f, 0.64f, 0.45f));
            div.GetComponent<Image>().raycastTarget = false;

            // ---- Two Side-by-Side Mode Cards: STORY MODE & FREEPLAY MODE ----
            BuildModeCard(
                parent: _contentRoot,
                name: "StoryModeCard",
                pos: new Vector2(-218f, -34f),
                accentColor: new Color(0.92f, 0.54f, 0.26f, 1f),
                badgeText: "COMING SOON",
                badgeBg: new Color(0.56f, 0.24f, 0.24f, 1f),
                titleText: "STORY MODE",
                descText: "Uncover the mystery of the fogbound forest, repair your broken camper van, and survive the lake's dark secret.",
                ctaText: "STORY MODE",
                ctaBg: new Color(0.34f, 0.28f, 0.36f, 1f),
                ctaLightText: true,
                onClick: OnClickStoryMode);

            BuildModeCard(
                parent: _contentRoot,
                name: "FreeplayModeCard",
                pos: new Vector2(218f, -34f),
                accentColor: new Color(0.29f, 0.89f, 0.60f, 1f),
                badgeText: "PLAYABLE NOW",
                badgeBg: new Color(0.14f, 0.46f, 0.34f, 1f),
                titleText: "FREEPLAY MODE",
                descText: "Explore the lakeside at your own pace, catch rare Nusantara fish, build your collection, and customize your fishing rod.",
                ctaText: "PLAY FREEPLAY",
                ctaBg: new Color(0.29f, 0.89f, 0.60f, 1f),
                ctaLightText: false,
                onClick: OnClickFreeplayMode);

            // ---- Inline Status / Feedback Line ----
            _statusNoticeText = CreateTmp(_contentRoot, "StatusNotice", new Vector2(0f, -216f), new Vector2(820f, 32f),
                "Select a game mode to begin.", 16, TextAlignmentOptions.Center);
            _statusNoticeText.color = new Color(0.80f, 0.86f, 0.96f, 0.95f);

            // ---- Bottom Utility Buttons (Settings | Quit) ----
            Button btnSettings = CreateButton(_contentRoot, "TitleSettingsBtn", new Vector2(-106f, -268f), new Vector2(184f, 42f),
                "Settings", new Color(0.18f, 0.24f, 0.40f, 0.96f), lightText: true);
            btnSettings.onClick.AddListener(OnClickOpenSettingsFromTitle);

            Button btnQuit = CreateButton(_contentRoot, "TitleQuitBtn", new Vector2(106f, -268f), new Vector2(184f, 42f),
                "Quit Game", new Color(0.34f, 0.18f, 0.22f, 0.96f), lightText: true);
            btnQuit.onClick.AddListener(OnClickQuitGame);
        }

        private void BuildModeCard(
            Transform parent, string name, Vector2 pos, Color accentColor,
            string badgeText, Color badgeBg, string titleText, string descText,
            string ctaText, Color ctaBg, bool ctaLightText, UnityAction onClick)
        {
            // Outer accent frame
            GameObject frame = CreateBox(parent, name, pos, new Vector2(392f, 272f),
                new Color(accentColor.r, accentColor.g, accentColor.b, 0.55f));
            Button cardBtn = frame.AddComponent<Button>();
            cardBtn.onClick.AddListener(onClick);

            // Dark navy card body
            GameObject inner = new GameObject("InnerCard", typeof(RectTransform), typeof(Image));
            inner.transform.SetParent(frame.transform, false);
            RectTransform iRt = inner.GetComponent<RectTransform>();
            iRt.anchorMin = Vector2.zero;
            iRt.anchorMax = Vector2.one;
            iRt.offsetMin = new Vector2(3f, 3f);
            iRt.offsetMax = new Vector2(-3f, -3f);
            Image innerImg = inner.GetComponent<Image>();
            innerImg.color = new Color(0.06f, 0.08f, 0.19f, 0.96f);
            innerImg.raycastTarget = false;

            // Top colored accent stripe
            GameObject stripe = new GameObject("TopStripe", typeof(RectTransform), typeof(Image));
            stripe.transform.SetParent(inner.transform, false);
            RectTransform sRt = stripe.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 1f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.pivot = new Vector2(0.5f, 1f);
            sRt.anchoredPosition = Vector2.zero;
            sRt.sizeDelta = new Vector2(0f, 6f);
            Image sImg = stripe.GetComponent<Image>();
            sImg.color = accentColor;
            sImg.raycastTarget = false;

            // Pill badge (COMING SOON / PLAYABLE NOW)
            GameObject badge = CreateBox(inner.transform, "Badge", new Vector2(0f, 94f), new Vector2(162f, 26f), badgeBg);
            badge.GetComponent<Image>().raycastTarget = false;
            TMP_Text badgeLbl = CreateTmp(badge.transform, "BadgeText", Vector2.zero, new Vector2(156f, 24f),
                badgeText, 12, TextAlignmentOptions.Center);
            badgeLbl.fontStyle = FontStyles.Bold;
            badgeLbl.color = Color.white;
            badgeLbl.raycastTarget = false;

            // Mode Title
            TMP_Text title = CreateTmp(inner.transform, "ModeTitle", new Vector2(0f, 52f), new Vector2(340f, 38f),
                titleText, 26, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            title.color = accentColor;
            title.raycastTarget = false;

            // Description
            TMP_Text desc = CreateTmp(inner.transform, "ModeDesc", new Vector2(0f, -14f), new Vector2(336f, 84f),
                descText, 15, TextAlignmentOptions.Center);
            desc.color = new Color(0.84f, 0.88f, 0.95f, 0.95f);
            desc.raycastTarget = false;

            // Action Button
            Button cta = CreateButton(inner.transform, "ModeCtaBtn", new Vector2(0f, -92f), new Vector2(280f, 48f),
                ctaText, ctaBg, ctaLightText);
            cta.onClick.AddListener(onClick);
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

        private static TMP_Text CreateTmp(Transform parent, string name, Vector2 pos, Vector2 size,
            string text, float fontSize, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            TMP_Text tmp = go.GetComponent<TextMeshProUGUI>();
            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
                tmp.font = TMP_Settings.defaultFontAsset;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = new Color(0.96f, 0.94f, 0.90f, 1f);
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        private static Button CreateButton(Transform parent, string name, Vector2 pos, Vector2 size,
            string label, Color bg, bool lightText)
        {
            GameObject go = CreateBox(parent, name, pos, size, bg);
            Button btn = go.AddComponent<Button>();
            TMP_Text lbl = CreateTmp(go.transform, "Label", Vector2.zero, size, label, 17, TextAlignmentOptions.Center);
            lbl.fontStyle = FontStyles.Bold;
            lbl.color = lightText ? new Color(0.96f, 0.94f, 0.90f, 1f) : new Color(0.05f, 0.06f, 0.14f, 1f);
            lbl.raycastTarget = false;
            return btn;
        }
    }
}
