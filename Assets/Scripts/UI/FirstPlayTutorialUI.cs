using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Clean two-part onboarding tutorial modal for first-time players:
    ///   1. First Gameplay Tutorial (2 concise pages: Controls & Exploration -> How Fishing Works)
    ///      shown automatically on a player's first entry into gameplay.
    ///   2. Post-First-Catch Upgrade & Selling Guide
    ///      pops up automatically right after resolving your very first catch!
    /// </summary>
    public class FirstPlayTutorialUI : MonoBehaviour
    {
        private enum TutorialMode
        {
            None = 0,
            FirstGameplay = 1,
            PostFirstCatchUpgrade = 2
        }

        [Header("Events")]
        public UnityEvent onGameplayTutorialClosed = new UnityEvent();
        public UnityEvent onUpgradeTutorialClosed = new UnityEvent();

        private bool _built;
        private bool _isOpen;
        private bool _canInput;
        private TutorialMode _mode = TutorialMode.None;
        private int _pageIndex;

        private CanvasGroup _rootGroup;
        private RectTransform _cardRect;
        private Image _topAccentBar;
        private TMP_Text _badgeText;
        private TMP_Text _titleText;
        private TMP_Text _bodyText;
        private TMP_Text _pageIndicatorText;
        private Button _backButton;
        private Button _nextButton;
        private TMP_Text _nextButtonLabel;
        private Coroutine _animRoutine;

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
            if (!_isOpen || !_canInput) return;

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
            {
                OnClickNextOrFinish();
            }
            else if (kb.escapeKey.wasPressedThisFrame)
            {
                CloseCurrentTutorial();
            }
        }

        public void ShowGameplayTutorial()
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            EnsureBuilt();

            _mode = TutorialMode.FirstGameplay;
            _pageIndex = 0;
            _isOpen = true;
            _canInput = false;

            RenderCurrentPage();
            transform.SetAsLastSibling();
            StartOpenAnim();
        }

        public void ShowUpgradeTutorial()
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            EnsureBuilt();

            _mode = TutorialMode.PostFirstCatchUpgrade;
            _pageIndex = 0;
            _isOpen = true;
            _canInput = false;

            RenderCurrentPage();
            transform.SetAsLastSibling();
            StartOpenAnim();
        }

        public void ForceClose()
        {
            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
            }
            SetInstantHidden();
            gameObject.SetActive(false);
        }

        private void OnClickBack()
        {
            if (!_isOpen || !_canInput) return;
            if (_pageIndex > 0)
            {
                _pageIndex--;
                RenderCurrentPage();
            }
        }

        private void OnClickNextOrFinish()
        {
            if (!_isOpen || !_canInput) return;

            if (_mode == TutorialMode.FirstGameplay && _pageIndex < 1)
            {
                _pageIndex++;
                RenderCurrentPage();
                return;
            }

            CloseCurrentTutorial();
        }

        private void CloseCurrentTutorial()
        {
            if (!_isOpen) return;
            _canInput = false;
            TutorialMode finishedMode = _mode;
            if (_animRoutine != null) StopCoroutine(_animRoutine);
            _animRoutine = StartCoroutine(CloseAnimCoroutine(finishedMode));
        }

        private void RenderCurrentPage()
        {
            if (_mode == TutorialMode.FirstGameplay)
            {
                Color accent = new Color(0.55f, 0.30f, 0.14f, 1f);
                if (_topAccentBar != null) _topAccentBar.color = accent;
                if (_badgeText != null)
                {
                    _badgeText.text = "ANGLER'S FIELD GUIDE  —  FIRST-TIME TUTORIAL";
                    _badgeText.color = accent;
                }

                if (_pageIndex == 0)
                {
                    if (_titleText != null) _titleText.text = "CONTROLS & EXPLORING THE LAKE";
                    if (_bodyText != null)
                    {
                        _bodyText.text =
                            "<b><color=#7A3B12>MOVEMENT</color></b>\n" +
                            "  •  <b>[A] / [D]</b> or <b>[Left] / [Right]</b> — Walk along the forest shoreline\n" +
                            "  •  <b>Hold [Shift]</b> — Run faster   |   <b>[Space]</b> — Light Hop   |   <b>[S]</b> — Crouch\n\n" +
                            "<b><color=#234E78>WORLD INTERACTIONS  [E]</color></b>\n" +
                            "  •  <b>Wooden Pier (Far Right)</b> — Press <b>[E]</b> to cast your fishing line\n" +
                            "  •  <b>The Mysterious Wanderer (Center)</b> — Press <b>[E]</b> to talk & sell fish\n" +
                            "  •  <b>Campfire & Van (Left)</b> — Press <b>[E]</b> to rest until the next day\n\n" +
                            "<b><color=#5A2C6F>QUICK MENUS & BOTTOM HOTBAR</color></b>\n" +
                            "  •  <b>[P] / [U]</b> Shop   |   <b>[J]</b> Journal   |   <b>[O] / [Esc]</b> Settings\n" +
                            "  •  <b>[1]</b> Rod   |   <b>[2]</b> Rod Skins   |   <b>[3] / [I]</b> Fish Inventory   |   <b>[4]–[7]</b> Hold Fish!";
                    }
                    if (_pageIndicatorText != null) _pageIndicatorText.text = "Page 1 of 2";
                    if (_backButton != null) _backButton.gameObject.SetActive(false);
                    if (_nextButtonLabel != null) _nextButtonLabel.text = "Next: How to Fish  [Space]  >";
                }
                else
                {
                    if (_titleText != null) _titleText.text = "HOW TO CATCH YOUR FIRST FISH";
                    if (_bodyText != null)
                    {
                        _bodyText.text =
                            "<b><color=#234E78>STEP 1 — CAST AT THE PIER</color></b>\n" +
                            "  •  Walk all the way right onto the <b>Wooden Pier</b> and press <b>[E]</b> to cast.\n\n" +
                            "<b><color=#9C341C>STEP 2 — HOOK THE BITE!</color></b>\n" +
                            "  •  Watch your bobber! When the <b>[!] Bite Alert</b> splashes, press <b>[E]</b> quickly to hook it.\n\n" +
                            "<b><color=#7A3B12>STEP 3 — REEL WITH THE FOCUS BAR</color></b>\n" +
                            "  •  Hold & release <b>[Space]</b> or <b>Left-Click</b> to keep the fish marker inside the Focus Bar until the gauge fills.\n\n" +
                            "<b><color=#5A2C6F>STEP 4 — STORE OR RELEASE</color></b>\n" +
                            "  •  <b>Store in Inventory:</b> Keep fish to sell to The Wanderer or lock in <b>★ Collection</b>.\n" +
                            "  •  <b>Release:</b> Restores Eco Balance & keeps Lake Haze low (+small coin bonus).";
                    }
                    if (_pageIndicatorText != null) _pageIndicatorText.text = "Page 2 of 2";
                    if (_backButton != null) _backButton.gameObject.SetActive(true);
                    if (_nextButtonLabel != null) _nextButtonLabel.text = "Start Fishing!  [Space]";
                }
            }
            else if (_mode == TutorialMode.PostFirstCatchUpgrade)
            {
                Color warmBronze = new Color(0.66f, 0.36f, 0.10f, 1f);
                if (_topAccentBar != null) _topAccentBar.color = warmBronze;
                if (_badgeText != null)
                {
                    _badgeText.text = "FIRST CATCH MILESTONE!";
                    _badgeText.color = warmBronze;
                }
                if (_titleText != null) _titleText.text = "SELLING FISH & UPGRADING YOUR GEAR";
                if (_bodyText != null)
                {
                    _bodyText.text =
                        "<b><color=#5A2C6F>1. SELL FISH TO THE MYSTERIOUS WANDERER</color></b>\n" +
                        "  •  Walk to <b>The Wanderer</b> in the center forest and press <b>[E]</b> to sell unlocked fish for <b>Coins (g)</b>.\n" +
                        "  •  Open Inventory <b>[I]</b> and click <b>★ Keep in Collection</b> to protect rare trophy fish from Sell All!\n\n" +
                        "<b><color=#7A3B12>2. UPGRADE YOUR ROD & ANGLER STATS  (Press [P] or Menu -> SHOP)</color></b>\n" +
                        "  •  <b>Fishing Rod</b> (<i>Driftwood -> Willow -> Ironwood -> Abyssal</i>): Boosts <b>Luck %</b>, widens your <b>Focus Bar</b>, increases <b>Sell Bonus %</b>, and visually upgrades the rod in your hand!\n" +
                        "  •  <b>Angler Luck & Focus Control:</b> Permanently stack even higher rare-fish odds & reeling control.\n\n" +
                        "<b><color=#234E78>3. COSMETIC ROD SKINS [2]  &  ENDGAME REMOTE SELL</color></b>\n" +
                        "  •  Press <b>[2]</b> anytime to attach Cosmetic Rod Skins without losing upgraded rod stats.\n" +
                        "  •  Reach the <b>MAX Fishing Rod</b> (<i>Abyssal Lantern Rod</i>) to unlock <b>Remote Sell & Release</b> inside Inventory (1,500g)!";
                }
                if (_pageIndicatorText != null) _pageIndicatorText.text = "Upgrade Guide";
                if (_backButton != null) _backButton.gameObject.SetActive(false);
                if (_nextButtonLabel != null) _nextButtonLabel.text = "Got It!  [Space]";
            }
        }

        private void StartOpenAnim()
        {
            if (_animRoutine != null) StopCoroutine(_animRoutine);
            _animRoutine = StartCoroutine(OpenAnimCoroutine());
        }

        private IEnumerator OpenAnimCoroutine()
        {
            _rootGroup.alpha = 0f;
            _rootGroup.interactable = true;
            _rootGroup.blocksRaycasts = true;

            float t = 0f;
            const float dur = 0.24f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                _rootGroup.alpha = k;
                if (_cardRect != null)
                {
                    float s = Mathf.Lerp(0.92f, 1f, k);
                    _cardRect.localScale = new Vector3(s, s, 1f);
                }
                yield return null;
            }
            _rootGroup.alpha = 1f;
            if (_cardRect != null) _cardRect.localScale = Vector3.one;

            // Brief beat so the keypress/click that triggered the popup never accidentally dismisses it
            yield return new WaitForSecondsRealtime(0.18f);
            _canInput = true;
        }

        private IEnumerator CloseAnimCoroutine(TutorialMode finishedMode)
        {
            _rootGroup.interactable = false;
            _rootGroup.blocksRaycasts = false;

            float t = 0f;
            const float dur = 0.20f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                _rootGroup.alpha = k;
                yield return null;
            }

            SetInstantHidden();
            gameObject.SetActive(false);

            if (finishedMode == TutorialMode.FirstGameplay)
                onGameplayTutorialClosed?.Invoke();
            else if (finishedMode == TutorialMode.PostFirstCatchUpgrade)
                onUpgradeTutorialClosed?.Invoke();
        }

        private void SetInstantHidden()
        {
            _isOpen = false;
            _canInput = false;
            _mode = TutorialMode.None;
            if (_rootGroup != null)
            {
                _rootGroup.alpha = 0f;
                _rootGroup.interactable = false;
                _rootGroup.blocksRaycasts = false;
            }
        }

        // -------------------------------------------------------------------------
        // Clean Self-Contained Tutorial Modal Layout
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

            Image backdrop = GetComponent<Image>();
            if (backdrop == null) backdrop = gameObject.AddComponent<Image>();
            backdrop.color = new Color(0.02f, 0.03f, 0.08f, 0.78f);

            _rootGroup = GetComponent<CanvasGroup>();
            if (_rootGroup == null) _rootGroup = gameObject.AddComponent<CanvasGroup>();

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            // Handcrafted Parchment Field-Notebook Card (Warm Cream Parchment + Oak Wood + Brass)
            GameObject card = new GameObject("TutorialCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(transform, false);
            _cardRect = card.GetComponent<RectTransform>();
            _cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            _cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            _cardRect.anchoredPosition = Vector2.zero;
            _cardRect.sizeDelta = new Vector2(860f, 540f);
            WildDriftDialogTheme.ApplyInstructionFrame(card.GetComponent<Image>());

            // Subtle Decorative Ink Divider under title
            GameObject topBar = new GameObject("TopAccent", typeof(RectTransform), typeof(Image));
            topBar.transform.SetParent(card.transform, false);
            RectTransform tbRt = topBar.GetComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0.5f, 1f);
            tbRt.anchorMax = new Vector2(0.5f, 1f);
            tbRt.pivot = new Vector2(0.5f, 1f);
            tbRt.anchoredPosition = new Vector2(0f, -92f);
            tbRt.sizeDelta = new Vector2(680f, 2f);
            _topAccentBar = topBar.GetComponent<Image>();
            _topAccentBar.color = new Color(0.55f, 0.30f, 0.14f, 0.55f);
            _topAccentBar.raycastTarget = false;

            _badgeText = CreateTmp(card.transform, "Badge",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(760f, 24f),
                "ANGLER'S FIELD GUIDE", 13, TextAlignmentOptions.Center);
            _badgeText.fontStyle = FontStyles.Bold;
            _badgeText.color = new Color(0.55f, 0.30f, 0.14f, 1f);

            _titleText = CreateTmp(card.transform, "Title",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(780f, 38f),
                "HOW TO PLAY", 25, TextAlignmentOptions.Center);
            _titleText.fontStyle = FontStyles.Bold;
            _titleText.color = WildDriftDialogTheme.ParchmentInk;

            // Soft inset warm paper-tint content block
            GameObject bodyBg = new GameObject("BodyBox", typeof(RectTransform), typeof(Image));
            bodyBg.transform.SetParent(card.transform, false);
            RectTransform bbRt = bodyBg.GetComponent<RectTransform>();
            bbRt.anchorMin = new Vector2(0.5f, 0.5f);
            bbRt.anchorMax = new Vector2(0.5f, 0.5f);
            bbRt.anchoredPosition = new Vector2(0f, -6f);
            bbRt.sizeDelta = new Vector2(772f, 316f);
            bodyBg.GetComponent<Image>().color = new Color(0.89f, 0.81f, 0.67f, 0.52f);
            bodyBg.GetComponent<Image>().raycastTarget = false;

            _bodyText = CreateTmp(bodyBg.transform, "BodyText",
                Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-36f, -22f),
                "", 16, TextAlignmentOptions.TopLeft);
            _bodyText.color = WildDriftDialogTheme.ParchmentInk;

            _pageIndicatorText = CreateTmp(card.transform, "PageIndicator",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(116f, 48f), new Vector2(160f, 28f),
                "Page 1 of 2", 14, TextAlignmentOptions.Left);
            _pageIndicatorText.fontStyle = FontStyles.Bold;
            _pageIndicatorText.color = WildDriftDialogTheme.ParchmentSubInk;

            // Back Button (Carved Wood)
            _backButton = CreateButton(card.transform, "BackBtn",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-148f, 48f), new Vector2(154f, 44f),
                "<  Back", WildDriftDialogTheme.BtnWoodFill, WildDriftDialogTheme.BtnWoodText, out _);
            _backButton.onClick.AddListener(OnClickBack);

            // Next / Got It Button (Antique Lantern Gold)
            _nextButton = CreateButton(card.transform, "NextBtn",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(96f, 48f), new Vector2(304f, 44f),
                "Got It!  [Space]", WildDriftDialogTheme.BtnGoldFill, WildDriftDialogTheme.BtnGoldText, out _nextButtonLabel);
            _nextButton.onClick.AddListener(OnClickNextOrFinish);
        }

        private static Button CreateButton(
            Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size,
            string label, Color bgCol, Color txtCol, out TMP_Text lblOut)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            WildDriftDialogTheme.ApplyCraftedButton(go.GetComponent<Image>(), bgCol);

            lblOut = CreateTmp(go.transform, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                label, 16, TextAlignmentOptions.Center);
            lblOut.fontStyle = FontStyles.Bold;
            lblOut.color = txtCol;
            return go.GetComponent<Button>();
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
            tmp.color = new Color(0.96f, 0.94f, 0.90f, 1f);
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
