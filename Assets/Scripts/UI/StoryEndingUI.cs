using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using StrandedAngler.Core;
using StrandedAngler.Data;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Cinematic Story Mode Finale supporting all 3 endings:
    ///   - Good Ending (Clear Waters — Rescued at Dawn)
    ///   - Bad Ending (Swallowed by the Fog)
    ///   - ??? Ending (Half-Lost in the Mist — Interactive choice: Rescue Light vs. Return to the Lake!)
    /// Uses separated Narrative & Traveler boxes with manual Continue [Space] advance and a final Ending Card.
    /// </summary>
    public class StoryEndingUI : MonoBehaviour
    {
        [Header("Ending Key-Art Illustrations")]
        [SerializeField] private Sprite goodEndingSprite;
        [SerializeField] private Sprite secretEndingSprite;
        [SerializeField] private Sprite badEndingSprite;

        [Header("Events")]
        public UnityEvent onReturnToDashboardRequested = new UnityEvent();
        public UnityEvent onSwitchToFreeplayRequested = new UnityEvent();

        private bool _built;
        private bool _isPlaying;
        private bool _advanceRequested;
        private int _secretChoiceResult; // 0 = waiting, 1 = rescue, 2 = return to lake
        private Coroutine _endingRoutine;

        private CanvasGroup _rootGroup;
        private Image _bgImage;

        private CanvasGroup _narrativeGroup;
        private TMP_Text _narrativeText;
        private Button _narrativeContinueBtn;
        private TMP_Text _narrativeContinueLbl;

        private CanvasGroup _travelerGroup;
        private TMP_Text _travelerText;
        private Button _travelerContinueBtn;
        private TMP_Text _travelerContinueLbl;

        private CanvasGroup _choiceGroup;
        private Button _btnChooseRescue;
        private Button _btnChooseLake;

        private CanvasGroup _summaryCardGroup;
        private TMP_Text _endingBadgeText;
        private TMP_Text _endingTitleText;
        private TMP_Text _endingBodyText;
        private TMP_Text _endingStatsText;

        private AudioSource _audioSrc;
        private AudioClip _goodChordClip;
        private AudioClip _eerieFogClip;

        public bool IsPlaying => _isPlaying;

        private void Awake()
        {
            EnsureBuilt();
            if (!_isPlaying)
            {
                SetInstantHidden();
            }
        }

        private void OnDestroy()
        {
            if (_audioSrc != null) _audioSrc.Stop();
            if (_goodChordClip != null) Destroy(_goodChordClip);
            if (_eerieFogClip != null) Destroy(_eerieFogClip);
        }

        private void Update()
        {
            if (!_isPlaying) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            {
                _advanceRequested = true;
            }
        }

        public void PlayEnding(
            StoryEndingType endingType,
            int daysSurvived,
            int lakeHazePercent,
            int missionsCompleted,
            int fishSold,
            int fishReleased,
            bool earlyFogSwallow)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            EnsureBuilt();
            EnsureAudio();

            _isPlaying = true;
            _advanceRequested = false;
            _secretChoiceResult = 0;

            if (_bgImage != null)
            {
                _bgImage.sprite = endingType switch
                {
                    StoryEndingType.GoodRescued => goodEndingSprite,
                    StoryEndingType.SecretHalfLostChoice => secretEndingSprite,
                    _ => badEndingSprite
                };
                _bgImage.color = _bgImage.sprite != null ? Color.white : new Color(0.03f, 0.05f, 0.09f, 1f);
            }

            transform.SetAsLastSibling();
            if (_endingRoutine != null) StopCoroutine(_endingRoutine);
            _endingRoutine = StartCoroutine(RunEndingSequence(
                endingType, daysSurvived, lakeHazePercent, missionsCompleted, fishSold, fishReleased, earlyFogSwallow));
        }

        public void ForceClose()
        {
            if (_endingRoutine != null)
            {
                StopCoroutine(_endingRoutine);
                _endingRoutine = null;
            }
            if (_audioSrc != null) _audioSrc.Stop();
            SetInstantHidden();
            gameObject.SetActive(false);
        }

        public void RequestAdvance()
        {
            if (!_isPlaying) return;
            _advanceRequested = true;
        }

        private void OnClickChooseRescue()
        {
            if (_secretChoiceResult == 0) _secretChoiceResult = 1;
        }

        private void OnClickChooseLake()
        {
            if (_secretChoiceResult == 0) _secretChoiceResult = 2;
        }

        private void OnClickReturnToDashboard()
        {
            ForceClose();
            onReturnToDashboardRequested?.Invoke();
        }

        private void OnClickContinueFreeplay()
        {
            ForceClose();
            onSwitchToFreeplayRequested?.Invoke();
        }

        private IEnumerator RunEndingSequence(
            StoryEndingType endingType,
            int daysSurvived,
            int lakeHaze,
            int missionsDone,
            int sold,
            int released,
            bool earlyFogSwallow)
        {
            _rootGroup.alpha = 0f;
            _rootGroup.interactable = true;
            _rootGroup.blocksRaycasts = true;
            HideBox(_narrativeGroup);
            HideBox(_travelerGroup);
            HideBox(_choiceGroup);
            HideBox(_summaryCardGroup);

            _audioSrc.clip = endingType == StoryEndingType.GoodRescued ? _goodChordClip : _eerieFogClip;
            _audioSrc.volume = 0f;
            _audioSrc.Play();

            float t = 0f;
            while (t < 1.0f)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 1.0f);
                _rootGroup.alpha = k;
                _audioSrc.volume = k * 0.42f;
                yield return null;
            }
            _rootGroup.alpha = 1f;
            _audioSrc.volume = 0.42f;

            string badge;
            string title;
            string epilogueSummary;
            Color accent;

            if (endingType == StoryEndingType.GoodRescued)
            {
                yield return ShowNarrative(
                    $"Day {daysSurvived}. Dawn breaks clear and golden over the pines. Because you protected the lake and resisted The Wanderer's temptation, the mist lifts cleanly from the valley.");
                yield return ShowTraveler(
                    "\"Wait... is that an engine? Flashing headlights through the trees—it's the rescue team!\"");
                yield return ShowNarrative(
                    "Red road flares crackle on the dirt track as rescuers reach the fallen pine. You glance back once toward the shoreline: the hooded stranger is gone, and the lake sparkles calm and healthy.");
                yield return ShowTraveler(
                    "\"My mind is clear... I made it out. Whatever waits beneath that water, it won't claim me today.\"");

                badge = "ENDING 1 / 3  —  GOOD ENDING";
                title = "CLEAR WATERS  (RESCUED)";
                epilogueSummary = "You kept the lake healthy and stayed sane by releasing catches and resisting The Wanderer's dark trade. The rescue team found you at dawn and brought you safely home.";
                accent = new Color(0.32f, 0.92f, 0.64f, 1f);
                AchievementManager.RecordEndingUnlocked(StoryEndingType.GoodRescued, 0);
            }
            else if (endingType == StoryEndingType.BadSwallowedByFog)
            {
                string triggerLine = earlyFogSwallow
                    ? "The Lake Haze has reached 100%. Thick emerald fog surges off the water, swallowing the trees, the van, and every last trace of the road."
                    : $"Day {daysSurvived}. Far beyond the ridge, faint rescue sirens echo—but the valley is completely buried under suffocating emerald fog.";
                yield return ShowNarrative(triggerLine);
                yield return ShowNarrative(
                    "After feeding so many catches and missions into The Wanderer's glowing jars, the haze has seeped deep into your mind. The sirens sound like distant rain... why were you ever trying to leave?");
                yield return ShowTraveler(
                    "\"The water is so quiet tonight... Look how bright the lantern is. Just one more cast...\"");
                yield return ShowNarrative(
                    "No rescue team ever finds the broken van. Only two still shadows remain at the end of the misty pier, watching emerald ripples in the dark.");

                badge = "ENDING 2 / 3  —  BAD ENDING";
                title = "SWALLOWED BY THE FOG";
                epilogueSummary = "Selling too many catches and serving The Wanderer's missions corrupted the lake and clouded your mind completely. The mist consumed the valley forever.";
                accent = new Color(0.95f, 0.34f, 0.36f, 1f);
                AchievementManager.RecordEndingUnlocked(StoryEndingType.BadSwallowedByFog, 0);
            }
            else // SecretHalfLostChoice (???)
            {
                yield return ShowNarrative(
                    $"Day {daysSurvived}. Through swirling, half-choking emerald mist, two lights split the dark forest.");
                yield return ShowNarrative(
                    "To your left, bright white rescue searchlights sweep across the pines, voices shouting your name. To your right, the misty pier hums softly beside a glowing green lantern.");
                yield return ShowTraveler(
                    "\"My head is spinning... half of me wants to run toward those headlights—but the lake is calling me back so softly...\"");
                yield return ShowNarrative(
                    "Your mind hangs on a razor's edge between the rescue light and the fogbound water. Choose where you walk.");

                HideBox(_narrativeGroup);
                HideBox(_travelerGroup);

                // Present the interactive 2-button choice!
                _secretChoiceResult = 0;
                _choiceGroup.alpha = 1f;
                _choiceGroup.interactable = true;
                _choiceGroup.blocksRaycasts = true;
                while (_secretChoiceResult == 0)
                {
                    yield return null;
                }
                HideBox(_choiceGroup);
                AchievementManager.RecordEndingUnlocked(StoryEndingType.SecretHalfLostChoice, _secretChoiceResult);

                if (_secretChoiceResult == 1)
                {
                    yield return ShowTraveler(
                        "\"No... I have to leave. Before the fog takes the rest of me.\"");
                    yield return ShowNarrative(
                        "You force your trembling legs toward the white searchlights and stumble into the rescuers' arms. You escape the forest—yet on quiet rainy nights, you still hear emerald ripples calling your name.");

                    badge = "ENDING 3A / 3  —  ??? ENDING";
                    title = "ESCAPED THE MIST";
                    epilogueSummary = "Half-sane in the lingering haze, you chose the rescue team's searchlights over the whispering lake. You survived—though a piece of the valley followed you home.";
                    accent = new Color(0.96f, 0.78f, 0.34f, 1f);
                }
                else
                {
                    yield return ShowTraveler(
                        "\"Let the headlights pass... The lake still has secrets left to show me.\"");
                    yield return ShowNarrative(
                        "You turn your back on the rescue beams as they fade behind the trees. Step by step, you walk back onto the misty wooden pier, picking up your fishing rod beside the glowing green lantern.");

                    badge = "ENDING 3B / 3  —  ??? ENDING";
                    title = "RETURNED TO THE LAKE";
                    epilogueSummary = "Caught between rescue and obsession, you willingly let the searchlights pass and walked back into the glowing mist to stay by the lake.";
                    accent = new Color(0.56f, 0.90f, 0.84f, 1f);
                }
            }

            // Show Final Ending Summary Card
            HideBox(_narrativeGroup);
            HideBox(_travelerGroup);

            if (_endingBadgeText != null)
            {
                _endingBadgeText.text = badge;
                _endingBadgeText.color = accent;
            }
            if (_endingTitleText != null) _endingTitleText.text = title;
            if (_endingBodyText != null) _endingBodyText.text = epilogueSummary;
            if (_endingStatsText != null)
            {
                _endingStatsText.text =
                    $"Days Survived: <b>{daysSurvived} / 50</b>   |   Final Lake Haze: <b>{lakeHaze}%</b>\n" +
                    $"Wanderer Missions Done: <b>{missionsDone} / 5</b>   |   Fish Sold: <b>{sold}</b>   |   Fish Released: <color=#49E29A><b>{released}</b></color>";
            }

            _summaryCardGroup.interactable = true;
            _summaryCardGroup.blocksRaycasts = true;
            t = 0f;
            while (t < 0.50f)
            {
                t += Time.unscaledDeltaTime;
                _summaryCardGroup.alpha = Mathf.SmoothStep(0f, 1f, t / 0.50f);
                yield return null;
            }
            _summaryCardGroup.alpha = 1f;
        }

        private IEnumerator ShowNarrative(string text)
        {
            HideBox(_travelerGroup);
            yield return RunManualLine(_narrativeGroup, _narrativeText, _narrativeContinueBtn, _narrativeContinueLbl, text);
        }

        private IEnumerator ShowTraveler(string text)
        {
            HideBox(_narrativeGroup);
            yield return RunManualLine(_travelerGroup, _travelerText, _travelerContinueBtn, _travelerContinueLbl, text);
        }

        private IEnumerator RunManualLine(CanvasGroup grp, TMP_Text body, Button btn, TMP_Text btnLbl, string fullText)
        {
            _advanceRequested = false;
            if (body != null) body.text = "";
            if (btn != null) btn.gameObject.SetActive(false);

            grp.interactable = true;
            grp.blocksRaycasts = true;
            float st = 0f;
            while (st < 0.22f)
            {
                st += Time.unscaledDeltaTime;
                grp.alpha = Mathf.Clamp01(st / 0.22f);
                yield return null;
            }
            grp.alpha = 1f;

            float shown = 0f;
            while (shown < fullText.Length)
            {
                if (_advanceRequested)
                {
                    _advanceRequested = false;
                    break;
                }
                shown += Time.unscaledDeltaTime * 42f;
                if (body != null) body.text = fullText.Substring(0, Mathf.Clamp(Mathf.FloorToInt(shown), 0, fullText.Length));
                yield return null;
            }
            if (body != null) body.text = fullText;

            yield return null;
            _advanceRequested = false;
            if (btn != null) btn.gameObject.SetActive(true);
            float pt = 0f;
            while (!_advanceRequested)
            {
                pt += Time.unscaledDeltaTime;
                if (btnLbl != null)
                {
                    Color c = btnLbl.color;
                    c.a = 0.72f + 0.28f * Mathf.Sin(pt * 4.4f);
                    btnLbl.color = c;
                }
                yield return null;
            }
            _advanceRequested = false;
            if (btn != null) btn.gameObject.SetActive(false);
        }

        private void EnsureAudio()
        {
            if (_audioSrc == null)
            {
                GameObject go = new GameObject("StoryEnding_Audio");
                go.transform.SetParent(transform, false);
                _audioSrc = go.AddComponent<AudioSource>();
                _audioSrc.loop = true;
                _audioSrc.playOnAwake = false;
                _audioSrc.spatialBlend = 0f;
                _audioSrc.volume = 0f;
            }
            if (_goodChordClip == null) _goodChordClip = SynthEndingClip(hopeful: true);
            if (_eerieFogClip == null)  _eerieFogClip  = SynthEndingClip(hopeful: false);
        }

        private static AudioClip SynthEndingClip(bool hopeful)
        {
            const int sr = 22050;
            const float dur = 6.0f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            float[] freqs = hopeful
                ? new[] { 196.00f, 246.94f, 293.66f, 369.99f } // Warm Gmaj7 sunrise pad
                : new[] { 65.41f,  69.30f,  98.00f,  233.08f }; // Haunting minor-second fog drone

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float swell = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * (t / dur));
                float s = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    s += Mathf.Sin(2f * Mathf.PI * freqs[k] * t) * (0.20f / (k * 0.25f + 1f));
                }
                data[i] = Mathf.Clamp(s * swell, -0.9f, 0.9f);
            }
            AudioClip clip = AudioClip.Create(hopeful ? "Ending_GoodPad" : "Ending_FogDrone", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void SetInstantHidden()
        {
            _isPlaying = false;
            _advanceRequested = false;
            _secretChoiceResult = 0;
            if (_rootGroup != null)
            {
                _rootGroup.alpha = 0f;
                _rootGroup.interactable = false;
                _rootGroup.blocksRaycasts = false;
            }
            HideBox(_narrativeGroup);
            HideBox(_travelerGroup);
            HideBox(_choiceGroup);
            HideBox(_summaryCardGroup);
        }

        private static void HideBox(CanvasGroup g)
        {
            if (g == null) return;
            g.alpha = 0f;
            g.interactable = false;
            g.blocksRaycasts = false;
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

            Image rootBg = GetComponent<Image>();
            if (rootBg == null) rootBg = gameObject.AddComponent<Image>();
            rootBg.color = Color.black;

            _rootGroup = GetComponent<CanvasGroup>();
            if (_rootGroup == null) _rootGroup = gameObject.AddComponent<CanvasGroup>();

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            // 1. Static Fullscreen Ending Illustration
            GameObject bgObj = new GameObject("EndingIllustration", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
            bgObj.transform.SetParent(transform, false);
            StretchFill(bgObj.GetComponent<RectTransform>());
            _bgImage = bgObj.GetComponent<Image>();
            _bgImage.raycastTarget = false;
            AspectRatioFitter arf = bgObj.GetComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            arf.aspectRatio = 16f / 9f;

            // 2. Narrative Box (Top-Center — Sleek Rounded Matte Black)
            _narrativeGroup = WildDriftDialogTheme.BuildMinimalNarrativeBox(
                transform, "EndingNarrativeBox", RequestAdvance,
                out _narrativeText, out _narrativeContinueBtn, out _narrativeContinueLbl,
                topOffsetY: -48f);

            // 3. Traveler Dialogue Box (Bottom-Center — Bust Portrait on Left + Rounded Matte-Black Bubble!)
            _travelerGroup = WildDriftDialogTheme.BuildPortraitDialogueBox(
                transform, "EndingTravelerBox", "TRAVELER",
                WildDriftDialogTheme.TravelerPortrait, WildDriftDialogTheme.GoldAccent,
                RequestAdvance,
                out _travelerText, out _travelerContinueBtn, out _travelerContinueLbl, out _, bottomOffsetY: 26f);

            // 4. Interactive ??? Ending Choice Panel (Reference Image 2 Vertical Stacked Choice Rows!)
            GameObject choiceObj = new GameObject("SecretEndingChoicePanel", typeof(RectTransform), typeof(CanvasGroup));
            choiceObj.transform.SetParent(transform, false);
            StretchFill(choiceObj.GetComponent<RectTransform>());
            _choiceGroup = choiceObj.GetComponent<CanvasGroup>();

            TMP_Text choicePrompt = CreateTmp(choiceObj.transform, "ChoicePrompt",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 84f), new Vector2(780f, 44f),
                "MAKE YOUR FINAL CHOICE", 26, TextAlignmentOptions.Center);
            choicePrompt.fontStyle = FontStyles.Bold;
            choicePrompt.color = new Color(0.98f, 0.94f, 0.80f, 1f);

            _btnChooseRescue = CreateActionBtn(choiceObj.transform, "ChooseRescueBtn",
                new Vector2(0f, 14f), new Vector2(680f, 54f),
                "Rescue       Walk toward the white rescue searchlights and escape the valley.", WildDriftDialogTheme.BtnGoldFill, WildDriftDialogTheme.BtnGoldText);
            _btnChooseRescue.onClick.AddListener(OnClickChooseRescue);

            _btnChooseLake = CreateActionBtn(choiceObj.transform, "ChooseLakeBtn",
                new Vector2(0f, -52f), new Vector2(680f, 54f),
                "Stay           Turn back from the headlights and return to the misty pier.", WildDriftDialogTheme.BtnSlateFill, WildDriftDialogTheme.IvoryText);
            _btnChooseLake.onClick.AddListener(OnClickChooseLake);

            // 5. Final Ending Card Overlay (Sleek Rounded Matte Black)
            GameObject cardWrap = new GameObject("EndingSummaryOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            cardWrap.transform.SetParent(transform, false);
            StretchFill(cardWrap.GetComponent<RectTransform>());
            cardWrap.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.05f, 0.82f);
            _summaryCardGroup = cardWrap.GetComponent<CanvasGroup>();

            GameObject card = new GameObject("EndingCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(cardWrap.transform, false);
            RectTransform cRt = card.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(840f, 460f);
            WildDriftDialogTheme.ApplyRoundedBlackBubble(card.GetComponent<Image>());

            _endingBadgeText = CreateTmp(card.transform, "Badge",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(760f, 30f),
                "ENDING", 17, TextAlignmentOptions.Center);
            _endingBadgeText.fontStyle = FontStyles.Bold;

            _endingTitleText = CreateTmp(card.transform, "Title",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(760f, 52f),
                "TITLE", 36, TextAlignmentOptions.Center);
            _endingTitleText.fontStyle = FontStyles.Bold;
            _endingTitleText.color = new Color(0.98f, 0.94f, 0.82f, 1f);

            _endingBodyText = CreateTmp(card.transform, "Summary",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(720f, 110f),
                "", 18, TextAlignmentOptions.Center);

            _endingStatsText = CreateTmp(card.transform, "Stats",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -78f), new Vector2(740f, 58f),
                "", 16, TextAlignmentOptions.Center);
            _endingStatsText.color = WildDriftDialogTheme.ChampagneAccent;

            Button btnDash = CreateActionBtn(card.transform, "ReturnDashboardBtn",
                new Vector2(-168f, -172f), new Vector2(296f, 48f),
                "Return to Title Dashboard", WildDriftDialogTheme.BtnCrimsonFill, WildDriftDialogTheme.BtnCrimsonText);
            btnDash.onClick.AddListener(OnClickReturnToDashboard);

            Button btnFree = CreateActionBtn(card.transform, "ContinueFreeplayBtn",
                new Vector2(168f, -172f), new Vector2(296f, 48f),
                "Continue in Freeplay", WildDriftDialogTheme.BtnGoldFill, WildDriftDialogTheme.BtnGoldText);
            btnFree.onClick.AddListener(OnClickContinueFreeplay);
        }

        private static Button CreateActionBtn(Transform parent, string name, Vector2 pos, Vector2 size, string label, Color bg, Color txtCol)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            WildDriftDialogTheme.ApplyCraftedButton(go.GetComponent<Image>(), bg);
            TMP_Text lbl = CreateTmp(go.transform, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                label, 17, TextAlignmentOptions.Center);
            lbl.fontStyle = FontStyles.Bold;
            lbl.color = txtCol;
            return go.GetComponent<Button>();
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
            tmp.color = new Color(0.96f, 0.94f, 0.90f, 1f);
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
