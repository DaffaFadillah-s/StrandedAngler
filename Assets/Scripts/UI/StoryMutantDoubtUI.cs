using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using StrandedAngler.Data;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Story Mode First-Person POV Cutscene triggered the very first time the Traveler catches a Mutated Fish.
    /// Shows the glowing mutated specimen in first-person over the foggy pier while glancing back at
    /// The Mysterious Wanderer's distant lantern, as the Traveler begins doubting The Wanderer because
    /// selling fish to him makes the lake haze thicken and spawns more mutated fish.
    /// Uses separated Narrative (top-center) & Traveler POV (bottom-center) boxes with manual Continue [Space] advance.
    /// </summary>
    public class StoryMutantDoubtUI : MonoBehaviour
    {
        [Header("Visual References")]
        [SerializeField] private Sprite povBackgroundSprite;
        [SerializeField] private FishDatabase fishDatabase;

        [Header("Events")]
        public UnityEvent onSceneCompleted = new UnityEvent();

        private bool _built;
        private bool _isPlaying;
        private bool _skipRequested;
        private bool _advanceRequested;
        private float _animTime;
        private Coroutine _sceneRoutine;

        private CanvasGroup _rootGroup;
        private RectTransform _bgRect;
        private Image _bgImage;
        private RectTransform _fishHolderRect;
        private Image _fishAuraImg;
        private Image _fishIconImg;
        private TMP_Text _specimenCaption;

        private CanvasGroup _narrativeGroup;
        private TMP_Text _narrativeText;
        private Button _narrativeContinueBtn;
        private TMP_Text _narrativeContinueLbl;

        private CanvasGroup _travelerGroup;
        private TMP_Text _travelerText;
        private Button _travelerContinueBtn;
        private TMP_Text _travelerContinueLbl;

        private Button _skipButton;
        private CanvasGroup _chapter2CardGroup;

        private AudioSource _ambientSrc;
        private AudioClip _eerieDroneClip;
        private AudioClip _chapterUnlockClip;

        public bool IsPlaying => _isPlaying;

        private void Awake()
        {
            if (fishDatabase == null) fishDatabase = FindAnyObjectByType<FishDatabase>();
            EnsureBuilt();
            if (!_isPlaying)
            {
                SetInstantHidden();
            }
        }

        private void OnDestroy()
        {
            if (_ambientSrc != null) _ambientSrc.Stop();
            if (_eerieDroneClip != null) Destroy(_eerieDroneClip);
            if (_chapterUnlockClip != null) Destroy(_chapterUnlockClip);
        }

        private void Update()
        {
            if (!_isPlaying) return;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    RequestSkip();
                    return;
                }
                if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
                {
                    _advanceRequested = true;
                }
            }

            UpdateVisualPulse(Time.unscaledDeltaTime);
        }

        public void StartMutantDoubtScene(FishSpeciesData species, CaughtFishRecord record)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (fishDatabase == null) fishDatabase = FindAnyObjectByType<FishDatabase>();
            EnsureBuilt();
            EnsureAudio();

            _isPlaying = true;
            _skipRequested = false;
            _advanceRequested = false;
            _animTime = 0f;

            // Show the exact mutated fish the player just caught with an eerie bioluminescent tint!
            if (_bgImage != null)
            {
                _bgImage.sprite = povBackgroundSprite;
                _bgImage.color = povBackgroundSprite != null ? Color.white : new Color(0.03f, 0.08f, 0.10f, 1f);
            }

            Sprite fishSp = (fishDatabase != null && species != null)
                ? fishDatabase.GetRepresentativeIcon(species.id)
                : null;
            if (_fishIconImg != null)
            {
                _fishIconImg.sprite = fishSp;
                _fishIconImg.enabled = fishSp != null;
                _fishIconImg.color = new Color(0.62f, 1.0f, 0.78f, 1f);
            }

            string fishName = species != null ? species.commonName : "Mutated Specimen";
            float wt = record != null ? record.weightKg : 1.5f;
            if (_specimenCaption != null)
            {
                _specimenCaption.text = $"<color=#5EF2B8>[MUTATED SPECIMEN]</color>  {fishName}  ({wt:0.00} kg)";
            }

            if (_skipButton != null) _skipButton.gameObject.SetActive(true);
            transform.SetAsLastSibling();

            if (_sceneRoutine != null) StopCoroutine(_sceneRoutine);
            _sceneRoutine = StartCoroutine(RunDoubtSequence(fishName));
        }

        public void RequestAdvance()
        {
            if (!_isPlaying) return;
            _advanceRequested = true;
        }

        public void RequestSkip()
        {
            if (!_isPlaying) return;
            _skipRequested = true;
            _advanceRequested = true;
        }

        public void ForceClose()
        {
            if (_sceneRoutine != null)
            {
                StopCoroutine(_sceneRoutine);
                _sceneRoutine = null;
            }
            if (_ambientSrc != null) _ambientSrc.Stop();
            SetInstantHidden();
            gameObject.SetActive(false);
        }

        private IEnumerator RunDoubtSequence(string fishName)
        {
            _rootGroup.alpha = 0f;
            _rootGroup.interactable = true;
            _rootGroup.blocksRaycasts = true;
            HideBox(_narrativeGroup);
            HideBox(_travelerGroup);
            if (_chapter2CardGroup != null) _chapter2CardGroup.alpha = 0f;

            _ambientSrc.volume = 0f;
            _ambientSrc.Play();

            // Fade into First-Person POV over the misty pier
            float t = 0f;
            while (t < 0.75f && !_skipRequested)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 0.75f);
                _rootGroup.alpha = k;
                _ambientSrc.volume = k * 0.42f;
                yield return null;
            }
            _rootGroup.alpha = 1f;
            _ambientSrc.volume = 0.42f;

            if (!_skipRequested)
            {
                yield return ShowNarrativeBeat(
                    $"As you lift the {fishName} from the dark water, an unnatural emerald glow pulses beneath its twisted scales...");
            }

            if (!_skipRequested)
            {
                yield return ShowTravelerBeat(
                    "\"Wait... what happened to its scales? It's glowing—it's mutated. None of the fish in this lake looked like this when I first got here.\"");
            }

            if (!_skipRequested)
            {
                yield return ShowNarrativeBeat(
                    "You glance back along the fogbound shoreline toward the hooded figure by the glowing lantern. The haze over the water has grown noticeably thicker after every bucket you sold him.");
            }

            if (!_skipRequested)
            {
                yield return ShowTravelerBeat(
                    "\"Hold on... every time I sell fish to The Wanderer, the lake mist gets heavier—and now more mutated fish are showing up on my hook.\"");
            }

            if (!_skipRequested)
            {
                yield return ShowTravelerBeat(
                    "\"He told me they were just for 'taxonomy'... What is he actually doing with the fish I give him? I don't think I can trust him.\"");
            }

            if (!_skipRequested)
            {
                yield return ShowNarrativeBeat(
                    "A cold doubt lingers in the mist. Selling fish to The Wanderer yields richer mutated catches—while releasing fish back into the lake cleanses the spreading corruption.");
            }

            HideBox(_narrativeGroup);
            HideBox(_travelerGroup);
            if (_skipButton != null) _skipButton.gameObject.SetActive(false);

            // Dramatic CHAPTER 2 UNLOCKED card before returning to lakeside gameplay!
            if (!_skipRequested && _chapter2CardGroup != null)
            {
                if (_ambientSrc != null && _chapterUnlockClip != null)
                {
                    _ambientSrc.PlayOneShot(_chapterUnlockClip, 1.0f);
                }
                float ct = 0f;
                while (ct < 0.65f)
                {
                    ct += Time.unscaledDeltaTime;
                    _chapter2CardGroup.alpha = Mathf.SmoothStep(0f, 1f, ct / 0.65f);
                    yield return null;
                }
                _chapter2CardGroup.alpha = 1f;
                yield return new WaitForSecondsRealtime(1.85f);
            }

            _isPlaying = false;
            onSceneCompleted?.Invoke();

            float fadeOut = _skipRequested ? 0.25f : 0.65f;
            float ft = 0f;
            float startVol = _ambientSrc.volume;
            while (ft < fadeOut)
            {
                ft += Time.unscaledDeltaTime;
                float k = 1f - Mathf.SmoothStep(0f, 1f, ft / fadeOut);
                _rootGroup.alpha = k;
                _ambientSrc.volume = startVol * k;
                yield return null;
            }

            _ambientSrc.Stop();
            SetInstantHidden();
            gameObject.SetActive(false);
        }

        private IEnumerator ShowNarrativeBeat(string text)
        {
            HideBox(_travelerGroup);
            yield return RunManualBeat(_narrativeGroup, _narrativeText, _narrativeContinueBtn, _narrativeContinueLbl, text);
        }

        private IEnumerator ShowTravelerBeat(string text)
        {
            HideBox(_narrativeGroup);
            yield return RunManualBeat(_travelerGroup, _travelerText, _travelerContinueBtn, _travelerContinueLbl, text);
        }

        private IEnumerator RunManualBeat(CanvasGroup grp, TMP_Text body, Button btn, TMP_Text btnLbl, string fullText)
        {
            _advanceRequested = false;
            if (body != null) body.text = "";
            if (btn != null) btn.gameObject.SetActive(false);

            grp.interactable = true;
            grp.blocksRaycasts = true;
            float st = 0f;
            while (st < 0.20f && !_skipRequested)
            {
                st += Time.unscaledDeltaTime;
                grp.alpha = Mathf.Clamp01(st / 0.20f);
                yield return null;
            }
            grp.alpha = 1f;

            float shown = 0f;
            while (shown < fullText.Length && !_skipRequested)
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
            if (_skipRequested) yield break;

            yield return null;
            _advanceRequested = false;

            if (btn != null) btn.gameObject.SetActive(true);
            float pt = 0f;
            while (!_skipRequested && !_advanceRequested)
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

        private void UpdateVisualPulse(float dt)
        {
            _animTime += dt;

            if (_bgRect != null)
            {
                float s = 1.04f + Mathf.Sin(_animTime * 0.45f) * 0.015f;
                _bgRect.localScale = new Vector3(s, s, 1f);
                _bgRect.anchoredPosition = new Vector2(Mathf.Sin(_animTime * 0.35f) * 8f, Mathf.Cos(_animTime * 0.4f) * 4f);
            }

            if (_fishHolderRect != null)
            {
                float bob = Mathf.Sin(_animTime * 2.1f) * 9f;
                float tilt = Mathf.Sin(_animTime * 1.4f) * 4.5f;
                _fishHolderRect.anchoredPosition = new Vector2(0f, -12f + bob);
                _fishHolderRect.localRotation = Quaternion.Euler(0f, 0f, tilt);
            }

            if (_fishAuraImg != null)
            {
                float a = 0.26f + 0.16f * Mathf.Sin(_animTime * 3.6f);
                _fishAuraImg.color = new Color(0.24f, 0.96f, 0.64f, a);
                float glowScale = 1f + 0.08f * Mathf.Sin(_animTime * 3.6f);
                _fishAuraImg.rectTransform.localScale = Vector3.one * glowScale;
            }
        }

        private void EnsureAudio()
        {
            if (_ambientSrc == null)
            {
                GameObject go = new GameObject("MutantDoubt_EerieDrone");
                go.transform.SetParent(transform, false);
                _ambientSrc = go.AddComponent<AudioSource>();
                _ambientSrc.loop = true;
                _ambientSrc.playOnAwake = false;
                _ambientSrc.spatialBlend = 0f;
                _ambientSrc.volume = 0f;
            }
            if (_eerieDroneClip == null)
            {
                _eerieDroneClip = SynthEerieDoubtDroneClip();
            }
            if (_chapterUnlockClip == null)
            {
                _chapterUnlockClip = SynthChapterUnlockChime();
            }
            _ambientSrc.clip = _eerieDroneClip;
        }

        private static AudioClip SynthChapterUnlockChime()
        {
            const int sr = 22050;
            const float dur = 1.9f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Clamp01(t / 0.04f) * Mathf.Exp(-t * 1.65f);
                // Mysterious minor-ninth bell chord (D4 + A4 + F5 + E5)
                float s =
                    Mathf.Sin(2f * Mathf.PI * 146.83f * t) * 0.32f +
                    Mathf.Sin(2f * Mathf.PI * 293.66f * t) * 0.28f +
                    Mathf.Sin(2f * Mathf.PI * 440.00f * t) * 0.22f +
                    Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.16f +
                    Mathf.Sin(2f * Mathf.PI * 698.46f * t) * 0.12f * Mathf.Exp(-t * 2.8f);
                data[i] = Mathf.Clamp(s * env, -0.92f, 0.92f);
            }
            AudioClip clip = AudioClip.Create("Story_Chapter2Unlock", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthEerieDoubtDroneClip()
        {
            // Deep unsettling bass drone + slow anxious double-heartbeat + glassy shimmer
            const int sr = 22050;
            const float dur = 6.0f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;

                // Dark minor drone (D2 + Eb2 subtle tension beating + A2)
                float drone =
                    Mathf.Sin(2f * Mathf.PI * 73.42f * t) * 0.26f +
                    Mathf.Sin(2f * Mathf.PI * 77.78f * t) * 0.14f +
                    Mathf.Sin(2f * Mathf.PI * 110.00f * t) * 0.12f;

                // Eerie faint bioluminescent harmonic shimmer
                float shimmerEnv = 0.35f + 0.65f * Mathf.Sin(2f * Mathf.PI * (t / 3.0f));
                float shimmer = Mathf.Sin(2f * Mathf.PI * 587.33f * t) * shimmerEnv * 0.045f;

                // Subtle anxious double heartbeat every 1.5s
                float beatCycle = t % 1.5f;
                float hb = 0f;
                if (beatCycle < 0.16f)
                    hb = Mathf.Sin(2f * Mathf.PI * 52f * beatCycle) * Mathf.Exp(-beatCycle * 22f) * 0.42f;
                else if (beatCycle >= 0.24f && beatCycle < 0.40f)
                {
                    float b2 = beatCycle - 0.24f;
                    hb = Mathf.Sin(2f * Mathf.PI * 46f * b2) * Mathf.Exp(-b2 * 24f) * 0.32f;
                }

                data[i] = Mathf.Clamp((drone + shimmer + hb) * 0.85f, -0.92f, 0.92f);
            }

            AudioClip clip = AudioClip.Create("Story_MutantDoubtDrone", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void SetInstantHidden()
        {
            _isPlaying = false;
            _skipRequested = false;
            _advanceRequested = false;
            if (_rootGroup != null)
            {
                _rootGroup.alpha = 0f;
                _rootGroup.interactable = false;
                _rootGroup.blocksRaycasts = false;
            }
            HideBox(_narrativeGroup);
            HideBox(_travelerGroup);
            if (_chapter2CardGroup != null) _chapter2CardGroup.alpha = 0f;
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

            // 1. First-Person Misty Pier & Distant Wanderer Lantern Backdrop
            GameObject bgObj = new GameObject("MutantPOV_Backdrop", typeof(RectTransform), typeof(Image));
            bgObj.transform.SetParent(transform, false);
            _bgRect = StretchFill(bgObj.GetComponent<RectTransform>());
            _bgImage = bgObj.GetComponent<Image>();
            _bgImage.raycastTarget = false;

            // Subtle dark vignette tint
            GameObject vig = new GameObject("VignetteTint", typeof(RectTransform), typeof(Image));
            vig.transform.SetParent(transform, false);
            StretchFill(vig.GetComponent<RectTransform>());
            Image vigImg = vig.GetComponent<Image>();
            vigImg.color = new Color(0.01f, 0.04f, 0.06f, 0.34f);
            vigImg.raycastTarget = false;

            // 2. Center Foreground Glowing Mutated Fish Showcase
            GameObject fishHolder = new GameObject("MutatedFishShowcase", typeof(RectTransform));
            fishHolder.transform.SetParent(transform, false);
            _fishHolderRect = fishHolder.GetComponent<RectTransform>();
            _fishHolderRect.anchorMin = new Vector2(0.5f, 0.5f);
            _fishHolderRect.anchorMax = new Vector2(0.5f, 0.5f);
            _fishHolderRect.anchoredPosition = new Vector2(0f, -12f);
            _fishHolderRect.sizeDelta = new Vector2(360f, 240f);

            GameObject auraObj = new GameObject("MutantAura", typeof(RectTransform), typeof(Image));
            auraObj.transform.SetParent(fishHolder.transform, false);
            RectTransform aRt = auraObj.GetComponent<RectTransform>();
            aRt.anchorMin = new Vector2(0.5f, 0.5f);
            aRt.anchorMax = new Vector2(0.5f, 0.5f);
            aRt.sizeDelta = new Vector2(320f, 220f);
            _fishAuraImg = auraObj.GetComponent<Image>();
            _fishAuraImg.sprite = CreateGlowDisc();
            _fishAuraImg.color = new Color(0.24f, 0.96f, 0.64f, 0.32f);
            _fishAuraImg.raycastTarget = false;

            GameObject iconObj = new GameObject("MutantFishIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(fishHolder.transform, false);
            RectTransform iRt = iconObj.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.5f, 0.5f);
            iRt.anchorMax = new Vector2(0.5f, 0.5f);
            iRt.sizeDelta = new Vector2(260f, 160f);
            _fishIconImg = iconObj.GetComponent<Image>();
            _fishIconImg.preserveAspect = true;
            _fishIconImg.raycastTarget = false;

            _specimenCaption = CreateTmp(transform, "SpecimenCaption",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -124f), new Vector2(720f, 30f),
                "", 15, TextAlignmentOptions.Center);
            _specimenCaption.fontStyle = FontStyles.Bold;

            // 3. Top-Right Skip Button
            GameObject skipObj = new GameObject("SkipSceneBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            skipObj.transform.SetParent(transform, false);
            RectTransform skRt = skipObj.GetComponent<RectTransform>();
            skRt.anchorMin = new Vector2(1f, 1f);
            skRt.anchorMax = new Vector2(1f, 1f);
            skRt.pivot = new Vector2(1f, 1f);
            skRt.anchoredPosition = new Vector2(-24f, -20f);
            skRt.sizeDelta = new Vector2(154f, 38f);
            WildDriftDialogTheme.ApplyCraftedButton(skipObj.GetComponent<Image>(), WildDriftDialogTheme.BtnSlateFill);
            TMP_Text skipLbl = CreateTmp(skipObj.transform, "Label",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "Skip [Esc]", 14, TextAlignmentOptions.Center);
            skipLbl.fontStyle = FontStyles.Bold;
            skipLbl.color = WildDriftDialogTheme.BtnSlateText;
            _skipButton = skipObj.GetComponent<Button>();
            _skipButton.onClick.AddListener(RequestSkip);

            // 4A. Separate NARRATIVE Box (Upper-Center — Sleek Rounded Matte Black)
            _narrativeGroup = WildDriftDialogTheme.BuildMinimalNarrativeBox(
                transform, "NarrativeBox", RequestAdvance,
                out _narrativeText, out _narrativeContinueBtn, out _narrativeContinueLbl,
                topOffsetY: -62f);

            // 4B. Separate TRAVELER POV Box (Bottom-Center — Bust Portrait on Left + Rounded Matte-Black Bubble!)
            _travelerGroup = WildDriftDialogTheme.BuildPortraitDialogueBox(
                transform, "TravelerPovBox", "TRAVELER",
                WildDriftDialogTheme.TravelerPortrait, WildDriftDialogTheme.GoldAccent,
                RequestAdvance,
                out _travelerText, out _travelerContinueBtn, out _travelerContinueLbl, out _, bottomOffsetY: 26f);

            // 5. CHAPTER 2 UNLOCKED Fullscreen Transition Card
            GameObject ch2Obj = new GameObject("Chapter2UnlockOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            ch2Obj.transform.SetParent(transform, false);
            StretchFill(ch2Obj.GetComponent<RectTransform>());
            ch2Obj.GetComponent<Image>().color = new Color(0.05f, 0.04f, 0.09f, 0.96f);
            ch2Obj.GetComponent<Image>().raycastTarget = false;
            _chapter2CardGroup = ch2Obj.GetComponent<CanvasGroup>();
            _chapter2CardGroup.alpha = 0f;

            TMP_Text ch2Tag = CreateTmp(ch2Obj.transform, "Ch2Badge",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 44f), new Vector2(760f, 34f),
                "CHAPTER 2 UNLOCKED", 20, TextAlignmentOptions.Center);
            ch2Tag.fontStyle = FontStyles.Bold;
            ch2Tag.color = WildDriftDialogTheme.LavenderAccent;

            TMP_Text ch2Title = CreateTmp(ch2Obj.transform, "Ch2Title",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(860f, 62f),
                "SHADOWS IN THE MIST", 44, TextAlignmentOptions.Center);
            ch2Title.fontStyle = FontStyles.Bold;
            ch2Title.color = WildDriftDialogTheme.IvoryText;

            TMP_Text ch2Sub = CreateTmp(ch2Obj.transform, "Ch2Sub",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -56f), new Vector2(780f, 34f),
                "Doubt takes root — uncover what The Wanderer is truly hiding.", 17, TextAlignmentOptions.Center);
            ch2Sub.fontStyle = FontStyles.Italic;
            ch2Sub.color = WildDriftDialogTheme.ChampagneAccent;
        }

        private static RectTransform StretchFill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static Sprite CreateGlowDisc()
        {
            const int sz = 64;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 64f);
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
