using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StrandedAngler.UI
{
    /// <summary>
    /// First-person in-car Story Mode Prologue cutscene:
    ///   - Separates atmospheric NARRATION (top-center cinema caption box, italic silver)
    ///     from the TRAVELER's spoken dialogue (bottom-center speech box with TRAVELER nameplate).
    ///   - Waits for explicit Continue / [Space] / [Enter] input after each beat finishes typing.
    ///   - Full 5-act sequence with synthesized audio: cozy car radio -> radio static & darkening forest ->
    ///     endless dark trees & night insects -> sudden engine breakdown (clank, sputter, steam hiss,
    ///     cockpit shake, warning lamp, rising hood smoke) -> Chapter 1 transition by the broken van.
    /// </summary>
    public class StoryPrologueUI : MonoBehaviour
    {
        [Header("Pixel-Art Prologue Layers")]
        [SerializeField] private Sprite roadTwilightSprite;
        [SerializeField] private Sprite roadDarkNightSprite;
        [SerializeField] private Sprite vanCockpitSprite;

        [Header("Events")]
        public UnityEvent onPrologueCompleted = new UnityEvent();

        private bool _built;
        private bool _isPlaying;
        private bool _skipRequested;
        private bool _advanceRequested;

        // Visual Scene Layers
        private CanvasGroup _rootGroup;
        private RectTransform _roadRoot;
        private Image _roadTwilightImg;
        private Image _roadDarkImg;
        private Image _headlightDarkenOverlay;
        private RectTransform _cockpitRoot;
        private Image _cockpitImg;
        private Image _radioGlowOverlay;
        private Image _warningLightOverlay;
        private readonly RectTransform[] _smokePuffs = new RectTransform[6];
        private readonly Image[] _smokeImgs = new Image[6];
        private readonly float[] _smokePhases = new float[6];

        // Separate Narrative Box (Upper-Center)
        private CanvasGroup _narrativeGroup;
        private TMP_Text _narrativeText;
        private Button _narrativeContinueBtn;
        private TMP_Text _narrativeContinueLabel;

        // Separate Traveler Dialogue Box (Bottom-Center)
        private CanvasGroup _travelerGroup;
        private TMP_Text _travelerSpeakerLabel;
        private TMP_Text _travelerDialogueText;
        private Button _travelerContinueBtn;
        private TMP_Text _travelerContinueLabel;

        // Top HUD Controls & Chapter Card
        private TMP_Text _radioStatusBadge;
        private Button _skipButton;
        private CanvasGroup _chapterCardGroup;
        private TMP_Text _chapterTitleText;
        private TMP_Text _chapterSubText;

        // Procedural Audio Sources & Clips
        private AudioSource _srcRadioMusic;
        private AudioSource _srcEngineHum;
        private AudioSource _srcStatic;
        private AudioSource _srcInsects;
        private AudioSource _srcSfx;

        private AudioClip _clipRadioMusic;
        private AudioClip _clipEngineHum;
        private AudioClip _clipStatic;
        private AudioClip _clipInsects;
        private AudioClip _clipBreakdown;
        private AudioClip _clipIgnitionFail;

        // Live Cutscene Animation Parameters
        private float _driveSpeed = 1f;
        private float _darkness01;
        private float _shakeIntensity;
        private float _radioFlickerMode; // 0 = cozy steady, 1 = static glitch, 2 = dead off
        private bool _warningLightActive;
        private bool _smokeActive;
        private float _headlightFlickerAlpha;
        private float _animTime;
        private Coroutine _prologueRoutine;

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
            StopAllAudio();
            if (_clipRadioMusic != null) Destroy(_clipRadioMusic);
            if (_clipEngineHum != null) Destroy(_clipEngineHum);
            if (_clipStatic != null) Destroy(_clipStatic);
            if (_clipInsects != null) Destroy(_clipInsects);
            if (_clipBreakdown != null) Destroy(_clipBreakdown);
            if (_clipIgnitionFail != null) Destroy(_clipIgnitionFail);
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

            UpdateLiveMotion(Time.unscaledDeltaTime);
        }

        public void StartPrologue()
        {
            // Activate FIRST so Unity's lazy Awake() runs before _isPlaying = true
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            EnsureBuilt();
            EnsureProceduralAudio();

            _isPlaying = true;
            _skipRequested = false;
            _advanceRequested = false;
            _driveSpeed = 1f;
            _darkness01 = 0f;
            _shakeIntensity = 0f;
            _radioFlickerMode = 0f;
            _warningLightActive = false;
            _smokeActive = false;
            _headlightFlickerAlpha = 0f;
            _animTime = 0f;

            ApplyVisualSprites();
            if (_skipButton != null) _skipButton.gameObject.SetActive(true);
            transform.SetAsLastSibling();

            if (_prologueRoutine != null) StopCoroutine(_prologueRoutine);
            _prologueRoutine = StartCoroutine(RunPrologueSequence());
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
            if (_prologueRoutine != null)
            {
                StopCoroutine(_prologueRoutine);
                _prologueRoutine = null;
            }
            StopAllAudio();
            SetInstantHidden();
            gameObject.SetActive(false);
        }

        // -------------------------------------------------------------------------
        // 5-Act Cinematic Prologue Coroutine (Separated Narrative vs Traveler Speech)
        // -------------------------------------------------------------------------
        private IEnumerator RunPrologueSequence()
        {
            _rootGroup.alpha = 0f;
            _rootGroup.interactable = true;
            _rootGroup.blocksRaycasts = true;
            HideBoxImmediate(_narrativeGroup);
            HideBoxImmediate(_travelerGroup);
            _chapterCardGroup.alpha = 0f;

            // Start Act 1 Audio: soft cozy car radio + warm engine hum
            _srcRadioMusic.volume = 0f;
            _srcEngineHum.volume = 0f;
            _srcStatic.volume = 0f;
            _srcInsects.volume = 0f;
            _srcRadioMusic.Play();
            _srcEngineHum.Play();
            _srcStatic.Play();
            _srcInsects.Play();

            SetRadioBadge("FM 98.4  —  SOFT EVENING BROADCAST", new Color(0.98f, 0.84f, 0.44f, 0.92f));

            // Fade in from black into the first-person camper van interior
            float t = 0f;
            while (t < 1.1f && !_skipRequested)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 1.1f);
                _rootGroup.alpha = k;
                _srcRadioMusic.volume = k * 0.42f;
                _srcEngineHum.volume = k * 0.24f;
                yield return null;
            }
            _rootGroup.alpha = 1f;

            // ---- ACT 1: Cozy Drive Through the Twilight Forest ----
            if (!_skipRequested)
            {
                yield return ShowNarrativeBeat(
                    "Late twilight settles over a lonely dirt road winding deep through the forest. Soft music drifts from the old dashboard radio...");
            }

            if (!_skipRequested)
            {
                yield return ShowTravelerDialogueBeat(
                    "\"Just a quiet drive away from everything... miles from the nearest town.\"");
            }

            // ---- ACT 2: Radio Turns Static & The Forest Darkens ----
            if (!_skipRequested)
            {
                _radioFlickerMode = 1f;
                SetRadioBadge("FM 98.4  —  SIGNAL LOST // STATIC", new Color(1.0f, 0.56f, 0.42f, 0.95f));
                StartCoroutine(FadeAudioAndDarkness(
                    radioTarget: 0.05f, engineTarget: 0.24f, staticTarget: 0.34f, insectsTarget: 0.14f,
                    darkTarget: 0.62f, duration: 2.4f));

                yield return ShowNarrativeBeat(
                    "Suddenly, the radio fractures into harsh static. Outside the windshield, the fading twilight drains away into deep shadow.");
            }

            if (!_skipRequested)
            {
                yield return ShowTravelerDialogueBeat(
                    "\"Wait... the signal's gone. Nothing but static on every channel. How far out did I drive?\"");
            }

            // ---- ACT 3: Pitch-Dark Endless Trees & Sound of Insects ----
            if (!_skipRequested)
            {
                _radioFlickerMode = 2f;
                SetRadioBadge("RADIO  —  NO SIGNAL", new Color(0.58f, 0.64f, 0.76f, 0.78f));
                StartCoroutine(FadeAudioAndDarkness(
                    radioTarget: 0.0f, engineTarget: 0.20f, staticTarget: 0.03f, insectsTarget: 0.48f,
                    darkTarget: 1.0f, duration: 2.2f));
                _driveSpeed = 0.65f;

                yield return ShowNarrativeBeat(
                    "The radio falls silent. Beyond the narrow headlights, nothing stretches as far as the eye can reach—only towering dark trees and the rising hum of night insects.");
            }

            if (!_skipRequested)
            {
                yield return ShowTravelerDialogueBeat(
                    "\"No road signs, no streetlights... just endless trees. I should turn back before—\"");
            }

            // ---- ACT 4: Sudden Broken Car Sound & Engine Breakdown! ----
            if (!_skipRequested)
            {
                HideBoxImmediate(_narrativeGroup);
                HideBoxImmediate(_travelerGroup);
                _srcStatic.volume = 0f;
                _srcSfx.volume = 1.0f;
                _srcSfx.PlayOneShot(_clipBreakdown, 1.0f);
                _warningLightActive = true;
                _smokeActive = true;
                SetRadioBadge("WARNING  —  ENGINE FAILURE", new Color(1.0f, 0.28f, 0.28f, 1.0f));

                // Dramatic 2.4s breakdown shudder, headlight flicker & stall
                float bt = 0f;
                while (bt < 2.4f && !_skipRequested)
                {
                    bt += Time.unscaledDeltaTime;
                    if (bt < 0.45f)
                    {
                        _shakeIntensity = 20f;
                        _headlightFlickerAlpha = (Mathf.Sin(bt * 65f) > 0f) ? 0.58f : 0.05f;
                    }
                    else if (bt < 1.70f)
                    {
                        _shakeIntensity = Mathf.Lerp(15f, 3.5f, (bt - 0.45f) / 1.25f);
                        _driveSpeed = Mathf.Lerp(0.65f, 0f, (bt - 0.45f) / 1.25f);
                        _srcEngineHum.volume = Mathf.Lerp(0.20f, 0f, (bt - 0.45f) / 1.10f);
                        _headlightFlickerAlpha = (Mathf.Sin(bt * 38f) > 0.35f) ? 0.46f : 0.14f;
                    }
                    else
                    {
                        _shakeIntensity = 0f;
                        _driveSpeed = 0f;
                        _srcEngineHum.volume = 0f;
                        _headlightFlickerAlpha = 0.24f;
                    }
                    yield return null;
                }
                _shakeIntensity = 0f;
                _driveSpeed = 0f;
                _srcEngineHum.volume = 0f;
                _headlightFlickerAlpha = 0.24f;
            }

            if (!_skipRequested)
            {
                yield return ShowNarrativeBeat(
                    "—CRASH! A massive pine tree slams down right behind the van! The engine violently coughs, shudders, and dies as thick smoke pours from the hood.");
            }

            // ---- ACT 5: Stranded in the Middle of the Forest (Failed Key-Turn Starter Clicks!) ----
            if (!_skipRequested)
            {
                _srcSfx.volume = 1.0f;
                _srcSfx.PlayOneShot(_clipIgnitionFail, 0.92f);
                yield return ShowTravelerDialogueBeat(
                    "\"No, come on—start! Dead engine, no phone signal... and that fallen tree completely blocked the road behind me.\"");
            }

            if (!_skipRequested)
            {
                yield return ShowTravelerDialogueBeat(
                    "\"Wait... is that a faint campfire glowing ahead through the trees? I'm getting out to check.\"");
            }

            // ---- Smooth Fade Directly from First-Person Cabin into Playable Third-Person Forest ----
            HideBoxImmediate(_narrativeGroup);
            HideBoxImmediate(_travelerGroup);
            if (_skipButton != null) _skipButton.gameObject.SetActive(false);

            // Spawn player right beside the broken van & start playable third-person campfire walk!
            _isPlaying = false;
            onPrologueCompleted?.Invoke();
            transform.SetAsLastSibling();

            float fadeOut = _skipRequested ? 0.30f : 0.85f;
            float ft = 0f;
            float startInsects = _srcInsects.volume;
            float startRadio = _srcRadioMusic.volume;
            float startEngine = _srcEngineHum.volume;
            float startStatic = _srcStatic.volume;
            while (ft < fadeOut)
            {
                ft += Time.unscaledDeltaTime;
                float k = 1f - Mathf.SmoothStep(0f, 1f, ft / fadeOut);
                _rootGroup.alpha = k;
                _srcInsects.volume = startInsects * k;
                _srcRadioMusic.volume = startRadio * k;
                _srcEngineHum.volume = startEngine * k;
                _srcStatic.volume = startStatic * k;
                yield return null;
            }

            StopAllAudio();
            SetInstantHidden();
            gameObject.SetActive(false);
        }

        private IEnumerator ShowNarrativeBeat(string text)
        {
            // Hide Traveler speech box so Narrative stands cleanly in its own upper-center cinema box!
            HideBoxImmediate(_travelerGroup);
            yield return RunManualBeat(_narrativeGroup, _narrativeText, _narrativeContinueBtn, _narrativeContinueLabel, text);
        }

        private IEnumerator ShowTravelerDialogueBeat(string line)
        {
            // Hide Narrative box so Traveler's spoken dialogue stands cleanly in its own bottom speech box!
            HideBoxImmediate(_narrativeGroup);
            if (_travelerSpeakerLabel != null) _travelerSpeakerLabel.text = "TRAVELER";
            yield return RunManualBeat(_travelerGroup, _travelerDialogueText, _travelerContinueBtn, _travelerContinueLabel, line);
        }

        /// <summary>
        /// Types out text smoothly, then WAITS indefinitely until the player clicks Continue or presses [Space]/[Enter].
        /// Pressing Space/Continue mid-type reveals the full line first, then waits for a second press to advance.
        /// </summary>
        private IEnumerator RunManualBeat(CanvasGroup group, TMP_Text bodyText, Button continueBtn, TMP_Text continueLabel, string fullText)
        {
            _advanceRequested = false;
            if (bodyText != null) bodyText.text = "";
            if (continueBtn != null) continueBtn.gameObject.SetActive(false);

            group.interactable = true;
            group.blocksRaycasts = true;

            float st = 0f;
            float startAlpha = group.alpha;
            while (st < 0.20f && !_skipRequested)
            {
                st += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(startAlpha, 1f, st / 0.20f);
                yield return null;
            }
            group.alpha = 1f;

            // 1. Typewriter reveal (clicking/Space skips straight to full sentence, NEVER skips past the beat)
            float charsPerSec = 42f;
            float shown = 0f;
            while (shown < fullText.Length && !_skipRequested)
            {
                if (_advanceRequested)
                {
                    _advanceRequested = false;
                    break;
                }
                shown += Time.unscaledDeltaTime * charsPerSec;
                int count = Mathf.Clamp(Mathf.FloorToInt(shown), 0, fullText.Length);
                if (bodyText != null) bodyText.text = fullText.Substring(0, count);
                yield return null;
            }

            if (bodyText != null) bodyText.text = fullText;
            if (_skipRequested) yield break;

            // Consume one frame so a fast press that finished typing doesn't immediately advance
            yield return null;
            _advanceRequested = false;

            // 2. Show clickable Continue [Space] button and wait strictly for user input!
            if (continueBtn != null) continueBtn.gameObject.SetActive(true);
            float pulseT = 0f;
            while (!_skipRequested && !_advanceRequested)
            {
                pulseT += Time.unscaledDeltaTime;
                if (continueLabel != null)
                {
                    float a = 0.72f + 0.28f * Mathf.Sin(pulseT * 4.2f);
                    Color c = continueLabel.color;
                    c.a = a;
                    continueLabel.color = c;
                }
                yield return null;
            }

            _advanceRequested = false;
            if (continueBtn != null) continueBtn.gameObject.SetActive(false);
        }

        private static void HideBoxImmediate(CanvasGroup group)
        {
            if (group == null) return;
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        private IEnumerator FadeAudioAndDarkness(
            float radioTarget, float engineTarget, float staticTarget, float insectsTarget,
            float darkTarget, float duration)
        {
            float r0 = _srcRadioMusic.volume;
            float e0 = _srcEngineHum.volume;
            float s0 = _srcStatic.volume;
            float i0 = _srcInsects.volume;
            float d0 = _darkness01;

            float t = 0f;
            while (t < duration && !_skipRequested)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                _srcRadioMusic.volume = Mathf.Lerp(r0, radioTarget, k);
                _srcEngineHum.volume  = Mathf.Lerp(e0, engineTarget, k);
                _srcStatic.volume     = Mathf.Lerp(s0, staticTarget, k);
                _srcInsects.volume    = Mathf.Lerp(i0, insectsTarget, k);
                _darkness01           = Mathf.Lerp(d0, darkTarget, k);
                yield return null;
            }

            _srcRadioMusic.volume = radioTarget;
            _srcEngineHum.volume  = engineTarget;
            _srcStatic.volume     = staticTarget;
            _srcInsects.volume    = insectsTarget;
            _darkness01           = darkTarget;
        }

        // -------------------------------------------------------------------------
        // Per-Frame Cockpit Motion, Driving Sway, Darkness, Warning Lights & Smoke
        // -------------------------------------------------------------------------
        private void UpdateLiveMotion(float dt)
        {
            _animTime += dt;

            if (_roadDarkImg != null)
            {
                Color c = _roadDarkImg.color;
                c.a = Mathf.Clamp01(_darkness01);
                _roadDarkImg.color = c;
            }

            if (_roadRoot != null)
            {
                float surge = _driveSpeed > 0.01f ? Mathf.Sin(_animTime * 2.4f) * 0.025f * _driveSpeed : 0f;
                float scale = 1.14f + surge + (_darkness01 * 0.04f);
                float swayX = Mathf.Sin(_animTime * 0.85f) * 14f * _driveSpeed;
                float bobY  = 46f + Mathf.Sin(_animTime * 7.8f) * 3.5f * _driveSpeed;
                Vector2 shake = _shakeIntensity > 0.1f
                    ? new Vector2(Random.Range(-_shakeIntensity, _shakeIntensity), Random.Range(-_shakeIntensity, _shakeIntensity))
                    : Vector2.zero;

                _roadRoot.localScale = new Vector3(scale, scale, 1f);
                _roadRoot.anchoredPosition = new Vector2(swayX, bobY) + shake * 0.6f;
            }

            if (_cockpitRoot != null)
            {
                float cabinBobY = Mathf.Sin(_animTime * 8.4f + 0.5f) * 3.2f * _driveSpeed;
                float cabinTilt = Mathf.Sin(_animTime * 1.1f) * 0.45f * _driveSpeed;
                Vector2 shake = _shakeIntensity > 0.1f
                    ? new Vector2(Random.Range(-_shakeIntensity, _shakeIntensity), Random.Range(-_shakeIntensity, _shakeIntensity))
                    : Vector2.zero;
                _cockpitRoot.anchoredPosition = new Vector2(0f, cabinBobY) + shake;
                _cockpitRoot.localRotation = Quaternion.Euler(0f, 0f, cabinTilt + shake.x * 0.08f);
            }

            if (_headlightDarkenOverlay != null)
            {
                float ambientDim = _darkness01 * 0.16f + _headlightFlickerAlpha;
                _headlightDarkenOverlay.color = new Color(0.01f, 0.02f, 0.05f, Mathf.Clamp01(ambientDim));
            }

            if (_radioGlowOverlay != null)
            {
                if (_radioFlickerMode < 0.5f)
                {
                    float warmPulse = 0.22f + Mathf.Sin(_animTime * 3.0f) * 0.05f;
                    _radioGlowOverlay.color = new Color(1.0f, 0.78f, 0.28f, warmPulse);
                }
                else if (_radioFlickerMode < 1.5f)
                {
                    float glitch = Random.value > 0.45f ? Random.Range(0.28f, 0.62f) : 0.04f;
                    _radioGlowOverlay.color = new Color(0.95f, 0.98f, 1.0f, glitch);
                }
                else
                {
                    _radioGlowOverlay.color = new Color(0f, 0f, 0f, 0.45f);
                }
            }

            if (_warningLightOverlay != null)
            {
                if (_warningLightActive)
                {
                    float blink = Mathf.Sin(_animTime * 9.5f) > 0f ? 0.85f : 0.12f;
                    _warningLightOverlay.color = new Color(1.0f, 0.14f, 0.12f, blink);
                }
                else
                {
                    _warningLightOverlay.color = Color.clear;
                }
            }

            for (int i = 0; i < _smokePuffs.Length; i++)
            {
                if (_smokePuffs[i] == null || _smokeImgs[i] == null) continue;
                if (!_smokeActive)
                {
                    _smokeImgs[i].color = Color.clear;
                    continue;
                }

                _smokePhases[i] = (_smokePhases[i] + dt * (0.28f + i * 0.03f)) % 1f;
                float p = _smokePhases[i];
                float x = (i - 2.5f) * 72f + Mathf.Sin(_animTime * 1.4f + i * 1.7f) * 36f + p * 42f;
                float y = Mathf.Lerp(-80f, 260f, p);
                float sz = Mathf.Lerp(120f, 340f, p);
                float alpha = Mathf.Sin(p * Mathf.PI) * 0.42f;
                _smokePuffs[i].anchoredPosition = new Vector2(x, y);
                _smokePuffs[i].sizeDelta = new Vector2(sz, sz * 0.72f);
                _smokeImgs[i].color = new Color(0.68f, 0.72f, 0.78f, alpha);
            }
        }

        private void SetRadioBadge(string text, Color col)
        {
            if (_radioStatusBadge == null) return;
            _radioStatusBadge.text = text;
            _radioStatusBadge.color = col;
        }

        private void StopAllAudio()
        {
            if (_srcRadioMusic != null) _srcRadioMusic.Stop();
            if (_srcEngineHum != null) _srcEngineHum.Stop();
            if (_srcStatic != null) _srcStatic.Stop();
            if (_srcInsects != null) _srcInsects.Stop();
            if (_srcSfx != null) _srcSfx.Stop();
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
            HideBoxImmediate(_narrativeGroup);
            HideBoxImmediate(_travelerGroup);
            if (_chapterCardGroup != null) _chapterCardGroup.alpha = 0f;
        }

        private void ApplyVisualSprites()
        {
            if (_roadTwilightImg != null)
            {
                _roadTwilightImg.sprite = roadTwilightSprite;
                _roadTwilightImg.color = roadTwilightSprite != null ? Color.white : new Color(0.10f, 0.13f, 0.22f, 1f);
            }
            if (_roadDarkImg != null)
            {
                _roadDarkImg.sprite = roadDarkNightSprite;
                _roadDarkImg.color = new Color(1f, 1f, 1f, 0f);
            }
            if (_cockpitImg != null)
            {
                _cockpitImg.sprite = vanCockpitSprite;
                _cockpitImg.color = vanCockpitSprite != null ? Color.white : Color.clear;
            }
        }

        // -------------------------------------------------------------------------
        // Procedural Cozy-Horror Audio Synthesizer (Radio, Static, Insects, Breakdown)
        // -------------------------------------------------------------------------
        private void EnsureProceduralAudio()
        {
            if (_srcRadioMusic == null) _srcRadioMusic = CreateAudioSource("Prologue_RadioMusic", loop: true);
            if (_srcEngineHum == null)  _srcEngineHum  = CreateAudioSource("Prologue_EngineHum", loop: true);
            if (_srcStatic == null)     _srcStatic     = CreateAudioSource("Prologue_RadioStatic", loop: true);
            if (_srcInsects == null)    _srcInsects    = CreateAudioSource("Prologue_ForestInsects", loop: true);
            if (_srcSfx == null)        _srcSfx        = CreateAudioSource("Prologue_BreakdownSfx", loop: false);
            _srcSfx.volume = 1.0f;

            if (_clipRadioMusic == null)   _clipRadioMusic   = SynthCozyCarRadioClip();
            if (_clipEngineHum == null)    _clipEngineHum    = SynthEngineHumClip();
            if (_clipStatic == null)       _clipStatic       = SynthRadioStaticClip();
            if (_clipInsects == null)      _clipInsects      = SynthForestInsectsClip();
            if (_clipBreakdown == null)    _clipBreakdown    = SynthEngineBreakdownClip();
            if (_clipIgnitionFail == null) _clipIgnitionFail = SynthIgnitionFailClip();

            _srcRadioMusic.clip = _clipRadioMusic;
            _srcEngineHum.clip  = _clipEngineHum;
            _srcStatic.clip     = _clipStatic;
            _srcInsects.clip    = _clipInsects;
        }

        private AudioSource CreateAudioSource(string childName, bool loop)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            return src;
        }

        private static AudioClip SynthCozyCarRadioClip()
        {
            const int sr = 22050;
            const float dur = 8.0f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];

            float[][] chords =
            {
                new[] { 174.61f, 220.00f, 261.63f, 329.63f },
                new[] { 164.81f, 196.00f, 246.94f, 293.66f },
                new[] { 146.83f, 174.61f, 220.00f, 261.63f },
                new[] { 130.81f, 164.81f, 196.00f, 246.94f }
            };
            float[] melody =
            {
                329.63f, 392.00f, 440.00f, 392.00f,
                329.63f, 293.66f, 246.94f, 293.66f,
                261.63f, 329.63f, 349.23f, 329.63f,
                293.66f, 261.63f, 196.00f, 246.94f
            };

            System.Random rng = new System.Random(101);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                int bar = Mathf.Clamp((int)(t / 2.0f), 0, 3);
                float barLocal = t - bar * 2.0f;
                float padEnv = Mathf.Sin(Mathf.Clamp01(barLocal / 2.0f) * Mathf.PI);
                padEnv = 0.35f + 0.65f * padEnv;

                float wobble = 1f + 0.0022f * Mathf.Sin(2f * Mathf.PI * 0.65f * t);

                float pad = 0f;
                float[] ch = chords[bar];
                for (int n = 0; n < ch.Length; n++)
                {
                    float f = ch[n] * wobble;
                    pad += Mathf.Sin(2f * Mathf.PI * f * t) * 0.14f;
                    pad += Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.03f;
                }

                int step = Mathf.Clamp((int)(t / 0.5f), 0, melody.Length - 1);
                float stepLocal = t - step * 0.5f;
                float noteEnv = Mathf.Exp(-stepLocal * 4.5f) * Mathf.Clamp01(stepLocal * 45f);
                float mf = melody[step] * wobble;
                float lead = (Mathf.Sin(2f * Mathf.PI * mf * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * mf * 2f * t)) * noteEnv * 0.22f;

                float hiss = ((float)rng.NextDouble() * 2f - 1f) * 0.012f;
                float raw = pad * padEnv + lead + hiss;

                lp += 0.22f * (raw - lp);
                data[i] = Mathf.Clamp(lp * 0.85f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("Prologue_RadioMusic", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthEngineHumClip()
        {
            const int sr = 22050;
            const float dur = 3.0f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(202);
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float lfo = 1f + 0.08f * Mathf.Sin(2f * Mathf.PI * 1.0f * t);
                float hum =
                    Mathf.Sin(2f * Mathf.PI * 56f * t) * 0.34f +
                    Mathf.Sin(2f * Mathf.PI * 112f * t) * 0.16f +
                    Mathf.Sin(2f * Mathf.PI * 84f * t) * 0.10f;
                float rumble = ((float)rng.NextDouble() * 2f - 1f) * 0.22f;
                lp += 0.06f * (rumble - lp);
                data[i] = Mathf.Clamp((hum * lfo + lp) * 0.55f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("Prologue_EngineHum", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthRadioStaticClip()
        {
            const int sr = 22050;
            const float dur = 4.0f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(303);
            float prev = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float white = (float)rng.NextDouble() * 2f - 1f;
                float shaped = (white - prev * 0.45f) * 0.38f;
                prev = white;

                float pop = rng.NextDouble() > 0.996 ? ((float)rng.NextDouble() * 2f - 1f) * 0.85f : 0f;
                float burst = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 1.25f * t + Mathf.Sin(2f * Mathf.PI * 0.5f * t) * 2f);
                float carrier = Mathf.Sin(2f * Mathf.PI * (1380f + 90f * Mathf.Sin(2f * Mathf.PI * 0.75f * t)) * t) * 0.04f;

                data[i] = Mathf.Clamp((shaped * burst + pop + carrier) * 0.8f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("Prologue_RadioStatic", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthForestInsectsClip()
        {
            const int sr = 22050;
            const float dur = 6.0f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(404);
            float windLp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;

                float c1Cycle = t % 1.0f;
                float c1Env = 0f;
                if (c1Cycle < 0.24f)
                {
                    float sub = (c1Cycle % 0.08f) / 0.08f;
                    c1Env = Mathf.Sin(sub * Mathf.PI) * 0.28f;
                }
                float cricketA = Mathf.Sin(2f * Mathf.PI * 4150f * t) * c1Env;

                float c2Cycle = (t + 0.55f) % 1.5f;
                float c2Env = 0f;
                if (c2Cycle < 0.30f)
                {
                    float sub = (c2Cycle % 0.075f) / 0.075f;
                    c2Env = Mathf.Sin(sub * Mathf.PI) * 0.20f;
                }
                float cricketB = Mathf.Sin(2f * Mathf.PI * 4480f * t) * c2Env;

                float cicadaMod = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 18f * t);
                float cicadaSwell = 0.45f + 0.55f * Mathf.Sin(2f * Mathf.PI * (t / 6.0f));
                float cicada = Mathf.Sin(2f * Mathf.PI * 3260f * t) * cicadaMod * cicadaSwell * 0.06f;

                float noise = (float)rng.NextDouble() * 2f - 1f;
                windLp += 0.035f * (noise - windLp);
                float wind = windLp * (0.14f + 0.08f * Mathf.Sin(2f * Mathf.PI * 0.33f * t));

                data[i] = Mathf.Clamp((cricketA + cricketB + cicada + wind) * 0.9f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("Prologue_ForestInsects", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthEngineBreakdownClip()
        {
            const int sr = 22050;
            const float dur = 4.2f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(505);
            float hissLp = 0f;
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float s = 0f;

                // 1. Heavy engine backfire + metallic CLANK & belt snap (0.00s..0.48s)
                if (t < 0.48f)
                {
                    float bangEnv = Mathf.Exp(-t * 11f);
                    float thumpFreq = Mathf.Lerp(95f, 32f, Mathf.Clamp01(t / 0.25f));
                    float bang =
                        Mathf.Sin(2f * Mathf.PI * thumpFreq * t) * 0.72f +
                        Mathf.Sin(2f * Mathf.PI * 246f * t) * 0.45f +
                        Mathf.Sin(2f * Mathf.PI * 528f * t) * 0.32f +
                        Mathf.Sin(2f * Mathf.PI * 1120f * t) * 0.18f * Mathf.Exp(-t * 22f) +
                        ((float)rng.NextDouble() * 2f - 1f) * 0.65f * Mathf.Exp(-t * 18f);
                    s += bang * bangEnv;
                }

                // 2. Heavy sputtering / knocking engine stall slowing down (0.28s..1.95s)
                if (t >= 0.28f && t < 1.95f)
                {
                    float lt = t - 0.28f;
                    float frac = lt / 1.67f;
                    float rpmHz = Mathf.Lerp(11.5f, 2.0f, frac);
                    phase += (2f * Mathf.PI * rpmHz) / sr;
                    float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(phase)), 1.6f);
                    float env = Mathf.Clamp01(1f - frac * 0.92f);

                    // Low knocking pistons + metallic rattle
                    float baseF = Mathf.Lerp(82f, 28f, frac);
                    float knock =
                        Mathf.Sin(2f * Mathf.PI * baseF * t) * 0.55f +
                        Mathf.Sin(2f * Mathf.PI * baseF * 2.02f * t) * 0.30f +
                        Mathf.Sin(2f * Mathf.PI * 340f * t) * 0.18f +
                        ((float)rng.NextDouble() * 2f - 1f) * 0.25f;
                    s += knock * pulse * env * 0.78f;
                }

                // 3. Final heavy mechanical stall clunk at t = 1.85s
                if (t >= 1.85f && t < 2.25f)
                {
                    float ct = t - 1.85f;
                    float cEnv = Mathf.Exp(-ct * 16f);
                    float clunk = (Mathf.Sin(2f * Mathf.PI * 64f * ct) * 0.65f +
                                   Mathf.Sin(2f * Mathf.PI * 192f * ct) * 0.35f) * cEnv;
                    s += clunk;
                }

                // 4. Loud radiator steam HSSSSSS + faint coolant hiss (1.45s..4.15s)
                if (t >= 1.45f)
                {
                    float ht = t - 1.45f;
                    float attack = Mathf.Clamp01(ht / 0.18f);
                    float decay = Mathf.Exp(-ht * 0.85f);
                    float white = (float)rng.NextDouble() * 2f - 1f;
                    hissLp += 0.28f * (white - hissLp);
                    float steam = (white - hissLp * 0.45f) * attack * decay * 0.62f;
                    s += steam;
                }

                data[i] = Mathf.Clamp(s, -0.96f, 0.96f);
            }

            AudioClip clip = AudioClip.Create("Prologue_BreakdownSfx", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthIgnitionFailClip()
        {
            // Realistic dead-van starter attempt: "whir-chug... whir-chug... click-click-click!"
            const int sr = 22050;
            const float dur = 1.85f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(606);

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float s = 0f;

                // Two sluggish starter crank attempts (0.05..0.85s)
                if (t >= 0.05f && t < 0.88f)
                {
                    float lt = t - 0.05f;
                    float crank = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 3.4f * lt)), 1.4f);
                    float whine = Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.25f +
                                  Mathf.Sin(2f * Mathf.PI * 96f * t) * 0.45f +
                                  ((float)rng.NextDouble() * 2f - 1f) * 0.16f;
                    s += whine * crank * 0.72f;
                }

                // Rapid dead-battery relay clicks (1.00s, 1.18s, 1.36s, 1.54s)
                float[] clickTimes = { 1.00f, 1.18f, 1.36f, 1.54f };
                for (int c = 0; c < clickTimes.Length; c++)
                {
                    float dt = t - clickTimes[c];
                    if (dt >= 0f && dt < 0.05f)
                    {
                        float env = Mathf.Exp(-dt * 95f);
                        float click = (Mathf.Sin(2f * Mathf.PI * 1450f * dt) * 0.5f +
                                       ((float)rng.NextDouble() * 2f - 1f) * 0.6f) * env;
                        s += click * 0.82f;
                    }
                }

                data[i] = Mathf.Clamp(s, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("Prologue_IgnitionFailSfx", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        // -------------------------------------------------------------------------
        // Self-Contained Fullscreen First-Person Cutscene UI Layout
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

            Image bg = GetComponent<Image>();
            if (bg == null) bg = gameObject.AddComponent<Image>();
            bg.color = Color.black;

            _rootGroup = GetComponent<CanvasGroup>();
            if (_rootGroup == null) _rootGroup = gameObject.AddComponent<CanvasGroup>();

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            // 1. Exterior Forest Road Container
            GameObject roadObj = new GameObject("Prologue_RoadContainer", typeof(RectTransform));
            roadObj.transform.SetParent(transform, false);
            _roadRoot = StretchFill(roadObj.GetComponent<RectTransform>());
            _roadRoot.localScale = new Vector3(1.14f, 1.14f, 1f);
            _roadRoot.anchoredPosition = new Vector2(0f, 46f);

            _roadTwilightImg = CreateStretchImg(_roadRoot, "Road_Twilight", Color.white);
            _roadTwilightImg.preserveAspect = false;
            _roadDarkImg = CreateStretchImg(_roadRoot, "Road_DarkNight", new Color(1f, 1f, 1f, 0f));
            _roadDarkImg.preserveAspect = false;

            // 2. Headlight Dim / Flicker tint over windshield
            _headlightDarkenOverlay = CreateStretchImg(transform, "Windshield_DarkOverlay", Color.clear);

            // 3. Rising Radiator Smoke Puffs (behind cockpit frame, in front of windshield road!)
            GameObject smokeRoot = new GameObject("EngineSmokeLayer", typeof(RectTransform));
            smokeRoot.transform.SetParent(transform, false);
            StretchFill(smokeRoot.GetComponent<RectTransform>());
            Sprite softDisc = CreateSoftSmokeSprite();
            for (int i = 0; i < _smokePuffs.Length; i++)
            {
                GameObject p = new GameObject($"SmokePuff_{i}", typeof(RectTransform), typeof(Image));
                p.transform.SetParent(smokeRoot.transform, false);
                RectTransform pRt = p.GetComponent<RectTransform>();
                pRt.anchorMin = new Vector2(0.5f, 0.5f);
                pRt.anchorMax = new Vector2(0.5f, 0.5f);
                pRt.sizeDelta = new Vector2(180f, 130f);
                Image pImg = p.GetComponent<Image>();
                pImg.sprite = softDisc;
                pImg.color = Color.clear;
                pImg.raycastTarget = false;
                _smokePuffs[i] = pRt;
                _smokeImgs[i] = pImg;
                _smokePhases[i] = i / (float)_smokePuffs.Length;
            }

            // 4. First-Person Camper Van Cockpit Overlay (transparent windshield cutout!)
            GameObject cockpitObj = new GameObject("Prologue_VanCockpitFPV", typeof(RectTransform), typeof(Image));
            cockpitObj.transform.SetParent(transform, false);
            _cockpitRoot = StretchFill(cockpitObj.GetComponent<RectTransform>());
            _cockpitRoot.localScale = new Vector3(1.045f, 1.045f, 1f);
            _cockpitImg = cockpitObj.GetComponent<Image>();
            _cockpitImg.raycastTarget = false;

            GameObject radioGlow = new GameObject("Dashboard_RadioGlow", typeof(RectTransform), typeof(Image));
            radioGlow.transform.SetParent(_cockpitRoot, false);
            RectTransform rgRt = radioGlow.GetComponent<RectTransform>();
            rgRt.anchorMin = new Vector2(0.468f, 0.210f);
            rgRt.anchorMax = new Vector2(0.542f, 0.246f);
            rgRt.offsetMin = Vector2.zero;
            rgRt.offsetMax = Vector2.zero;
            _radioGlowOverlay = radioGlow.GetComponent<Image>();
            _radioGlowOverlay.color = Color.clear;
            _radioGlowOverlay.raycastTarget = false;

            GameObject warnObj = new GameObject("Dashboard_CheckEngineLight", typeof(RectTransform), typeof(Image));
            warnObj.transform.SetParent(_cockpitRoot, false);
            RectTransform wRt = warnObj.GetComponent<RectTransform>();
            wRt.anchorMin = new Vector2(0.285f, 0.268f);
            wRt.anchorMax = new Vector2(0.304f, 0.296f);
            wRt.offsetMin = Vector2.zero;
            wRt.offsetMax = Vector2.zero;
            _warningLightOverlay = warnObj.GetComponent<Image>();
            _warningLightOverlay.sprite = softDisc;
            _warningLightOverlay.color = Color.clear;
            _warningLightOverlay.raycastTarget = false;

            // 5. Top-Left Radio / Vehicle Status Pill (Carved Wood Plaque)
            GameObject badgeBg = new GameObject("RadioStatusPill", typeof(RectTransform), typeof(Image));
            badgeBg.transform.SetParent(transform, false);
            RectTransform bbRt = badgeBg.GetComponent<RectTransform>();
            bbRt.anchorMin = new Vector2(0f, 1f);
            bbRt.anchorMax = new Vector2(0f, 1f);
            bbRt.pivot = new Vector2(0f, 1f);
            bbRt.anchoredPosition = new Vector2(24f, -20f);
            bbRt.sizeDelta = new Vector2(376f, 40f);
            WildDriftDialogTheme.ApplyPromptFrame(badgeBg.GetComponent<Image>());
            badgeBg.GetComponent<Image>().raycastTarget = false;

            _radioStatusBadge = CreateTmp(badgeBg.transform, "RadioBadgeText",
                Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-28f, 0f),
                "FM 98.4  —  SOFT EVENING BROADCAST", 13, TextAlignmentOptions.Left);
            _radioStatusBadge.fontStyle = FontStyles.Bold;

            // 6. Top-Right Skip Prologue Button
            GameObject skipObj = new GameObject("SkipPrologueBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            skipObj.transform.SetParent(transform, false);
            RectTransform skRt = skipObj.GetComponent<RectTransform>();
            skRt.anchorMin = new Vector2(1f, 1f);
            skRt.anchorMax = new Vector2(1f, 1f);
            skRt.pivot = new Vector2(1f, 1f);
            skRt.anchoredPosition = new Vector2(-24f, -20f);
            skRt.sizeDelta = new Vector2(182f, 38f);
            WildDriftDialogTheme.ApplyCraftedButton(skipObj.GetComponent<Image>(), WildDriftDialogTheme.BtnSlateFill);
            TMP_Text skipLbl = CreateTmp(skipObj.transform, "Label",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "Skip Prologue [Esc]", 14, TextAlignmentOptions.Center);
            skipLbl.fontStyle = FontStyles.Bold;
            skipLbl.color = WildDriftDialogTheme.BtnSlateText;
            _skipButton = skipObj.GetComponent<Button>();
            _skipButton.onClick.AddListener(RequestSkip);

            // 7A. SEPARATE NARRATIVE CAPTION BOX (Upper-Center — Sleek Rounded Matte Black)
            _narrativeGroup = WildDriftDialogTheme.BuildMinimalNarrativeBox(
                transform, "NarrativeCaptionBox", RequestAdvance,
                out _narrativeText, out _narrativeContinueBtn, out _narrativeContinueLabel,
                topOffsetY: -66f);

            // 7B. SEPARATE TRAVELER DIALOGUE BOX (Bottom-Center — Bust Portrait on Left + Rounded Matte-Black Bubble!)
            _travelerGroup = WildDriftDialogTheme.BuildPortraitDialogueBox(
                transform, "TravelerDialogueBox", "TRAVELER",
                WildDriftDialogTheme.TravelerPortrait, WildDriftDialogTheme.GoldAccent,
                RequestAdvance,
                out _travelerDialogueText, out _travelerContinueBtn, out _travelerContinueLabel,
                out _travelerSpeakerLabel, bottomOffsetY: 26f);

            // 8. Chapter 1 Transition Overlay
            GameObject chapObj = new GameObject("ChapterCardOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            chapObj.transform.SetParent(transform, false);
            StretchFill(chapObj.GetComponent<RectTransform>());
            chapObj.GetComponent<Image>().color = new Color(0.05f, 0.04f, 0.08f, 0.97f);
            chapObj.GetComponent<Image>().raycastTarget = false;
            _chapterCardGroup = chapObj.GetComponent<CanvasGroup>();
            _chapterCardGroup.alpha = 0f;

            _chapterTitleText = CreateTmp(chapObj.transform, "ChapterTitle",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 26f), new Vector2(760f, 44f),
                "CHAPTER 1", 22, TextAlignmentOptions.Center);
            _chapterTitleText.fontStyle = FontStyles.Bold;
            _chapterTitleText.color = WildDriftDialogTheme.GoldAccent;

            _chapterSubText = CreateTmp(chapObj.transform, "ChapterSub",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(860f, 62f),
                "STRANDED IN THE FOREST", 42, TextAlignmentOptions.Center);
            _chapterSubText.fontStyle = FontStyles.Bold;
            _chapterSubText.color = WildDriftDialogTheme.IvoryText;

            ApplyVisualSprites();
        }

        private static RectTransform StretchFill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static Image CreateStretchImg(Transform parent, string name, Color col)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            StretchFill(go.GetComponent<RectTransform>());
            Image img = go.GetComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
            return img;
        }

        private static Sprite CreateSoftSmokeSprite()
        {
            const int sz = 48;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 48f);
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
