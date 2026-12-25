using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using StrandedAngler.NPC;
using StrandedAngler.Player;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Playable Third-Person Story Mode post-breakdown sequence:
    ///   1. Player steps out of the broken Camper Van (x = -16.8) with the fallen pine tree blocking the road behind her.
    ///   2. Player walks right in real time toward the glowing Campfire (left blocked at the fallen tree!).
    ///   3. Upon reaching the Campfire (x >= -13.2), The Mysterious Wanderer suddenly appears out of the mist
    ///      with a horror-startle audio sting, screen flash, camera shake, "!" pop-up, and startled recoil hop!
    ///   4. Plays the first-encounter dialogue (separate Traveler & Wanderer boxes with manual Continue [Space] advance),
    ///      then releases the player into full Chapter 1 Story Mode gameplay.
    /// </summary>
    public class StoryCampfireEncounterUI : MonoBehaviour
    {
        public enum EncounterPhase
        {
            Inactive = 0,
            WalkingToCampfire = 1,
            StartleAndDialogue = 2,
            Completed = 3
        }

        [Header("References")]
        [SerializeField] private PlayerController2D playerController;
        [SerializeField] private WandererNpcController wandererNpc;
        [SerializeField] private GameObject fallenTreeRoadblock;

        [Header("World Coordinates")]
        [SerializeField] private float vanExitSpawnX = -16.8f;
        [SerializeField] private float fallenTreeBlockMinX = -17.8f;
        [SerializeField] private float campfireTriggerX = -13.15f;
        [SerializeField] private float wandererAmbushX = -9.5f;

        [Header("Events")]
        public UnityEvent onEncounterFinished = new UnityEvent();

        private bool _built;
        private EncounterPhase _phase = EncounterPhase.Inactive;
        private bool _advanceRequested;
        private float _blockedHintTimer;
        private Coroutine _encounterRoutine;

        // UI Elements
        private CanvasGroup _objectiveGroup;
        private TMP_Text _objectiveText;
        private TMP_Text _blockedNoteText;
        private Image _flashOverlay;

        // Exclamation "!" Startle Badge above player
        private RectTransform _alertBadgeRect;
        private CanvasGroup _alertBadgeGroup;

        // Separate Traveler Box (Bottom-Center, Warm Amber-Gold)
        private CanvasGroup _travelerGroup;
        private TMP_Text _travelerText;
        private Button _travelerContinueBtn;
        private TMP_Text _travelerContinueLbl;

        // Separate Mysterious Wanderer Box (Bottom-Center, Eerie Emerald-Violet)
        private CanvasGroup _wandererGroup;
        private TMP_Text _wandererText;
        private Button _wandererContinueBtn;
        private TMP_Text _wandererContinueLbl;

        // Brief Chapter 1 Banner after dialogue
        private CanvasGroup _chapterBannerGroup;

        // Procedural Startle Audio
        private AudioSource _sfxSource;
        private AudioClip _startleStingClip;
        private AudioClip _mistVanishClip;

        public EncounterPhase Phase => _phase;
        public bool IsWalkingToCampfire => _phase == EncounterPhase.WalkingToCampfire;
        public bool IsBlockingMovement => _phase == EncounterPhase.StartleAndDialogue;
        public bool IsStorySequenceActive => _phase == EncounterPhase.WalkingToCampfire || _phase == EncounterPhase.StartleAndDialogue;

        private void Awake()
        {
            ResolveReferences();
            EnsureBuilt();
            if (_phase == EncounterPhase.Inactive)
            {
                HideAllImmediate();
            }
        }

        private void OnDestroy()
        {
            if (_startleStingClip != null) Destroy(_startleStingClip);
            if (_mistVanishClip != null) Destroy(_mistVanishClip);
        }

        private void ResolveReferences()
        {
            if (playerController == null) playerController = FindAnyObjectByType<PlayerController2D>();
            if (wandererNpc == null) wandererNpc = FindAnyObjectByType<WandererNpcController>();
            if (fallenTreeRoadblock == null)
            {
                GameObject found = GameObject.Find("Prop_FallenTree_Roadblock");
                if (found != null) fallenTreeRoadblock = found;
            }
        }

        /// <summary>Shows or hides the fallen pine tree behind the van and sets Story vs Freeplay movement bounds.</summary>
        public void ApplyModeWorldState(bool storyModeActive)
        {
            ResolveReferences();
            if (fallenTreeRoadblock != null)
            {
                fallenTreeRoadblock.SetActive(storyModeActive);
            }
            if (playerController != null)
            {
                if (storyModeActive)
                    playerController.SetWorldXBounds(fallenTreeBlockMinX, 28f);
                else
                    playerController.ResetWorldXBounds();
            }
            if (!storyModeActive && wandererNpc != null)
            {
                wandererNpc.RestoreHomePosition();
            }
        }

        /// <summary>Starts the playable third-person post-breakdown walk from the Camper Van to the Campfire.</summary>
        public void BeginCampfireWalkSequence()
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            ResolveReferences();
            EnsureBuilt();
            EnsureAudio();

            if (_encounterRoutine != null)
            {
                StopCoroutine(_encounterRoutine);
                _encounterRoutine = null;
            }

            _phase = EncounterPhase.WalkingToCampfire;
            _advanceRequested = false;
            _blockedHintTimer = 0f;

            // Place fallen pine tree behind the van & lock left bound so she can ONLY walk forward toward the campfire!
            if (fallenTreeRoadblock != null) fallenTreeRoadblock.SetActive(true);
            if (playerController != null)
            {
                playerController.SetWorldXBounds(fallenTreeBlockMinX, campfireTriggerX + 0.8f);
                playerController.TeleportToX(vanExitSpawnX, faceRight: true);
            }

            // Hide Wanderer until she reaches the campfire!
            if (wandererNpc != null)
            {
                wandererNpc.SetStoryVisibility(false);
            }

            HideAllImmediate();
            _phase = EncounterPhase.WalkingToCampfire; // Re-assert after HideAllImmediate
            if (_objectiveGroup != null) _objectiveGroup.alpha = 1f;
            if (_objectiveText != null) _objectiveText.text = "Walk forward  [D / Right Arrow]  toward the glowing campfire...";
            if (_blockedNoteText != null) _blockedNoteText.text = "";

            transform.SetAsLastSibling();
        }

        /// <summary>
        /// Chapter 2 Story questioning dialogue: Traveler confronts The Mysterious Wanderer about who he is,
        /// and he gives chillingly vague, evasive answers.
        /// </summary>
        public void BeginChapter2QuestioningScene(UnityAction onComplete)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            ResolveReferences();
            EnsureBuilt();
            EnsureAudio();

            if (_encounterRoutine != null)
            {
                StopCoroutine(_encounterRoutine);
                _encounterRoutine = null;
            }

            HideAllImmediate();
            _phase = EncounterPhase.StartleAndDialogue;
            _advanceRequested = false;
            transform.SetAsLastSibling();
            _encounterRoutine = StartCoroutine(RunChapter2QuestioningCoroutine(onComplete));
        }

        private IEnumerator RunChapter2QuestioningCoroutine(UnityAction onComplete)
        {
            if (wandererNpc != null) wandererNpc.SetStoryTalkingOverride(false);
            yield return ShowTravelerLine(
                "\"Wait. Before I trade you another fish... who are you, really? Why are you out here alone in this valley?\"");

            if (wandererNpc != null) wandererNpc.SetStoryTalkingOverride(true);
            yield return ShowWandererLine(
                "\"Heh... names lose their shape when the mist lingers long enough, little traveler. Let's just say I am a caretaker of things this lake tried to forget.\"");

            if (wandererNpc != null) wandererNpc.SetStoryTalkingOverride(false);
            yield return ShowTravelerLine(
                "\"That's not an answer. Every time I sell you fish, the fog grows thicker—and the fish are mutating. What are you actually doing with them?\"");

            if (wandererNpc != null) wandererNpc.SetStoryTalkingOverride(true);
            yield return ShowWandererLine(
                "\"The lake was hungry long before your van broke down. A few scales, a little coin... we each take what we need to survive the night. Don't peer too closely into the jars—just keep casting.\"");

            if (wandererNpc != null) wandererNpc.SetStoryTalkingOverride(false);
            yield return ShowTravelerLine(
                "\"He's dodging every single question... Whatever he's hiding, it's tied to whatever sleeps beneath that water.\"");

            HideDialogueBoxes();
            _phase = EncounterPhase.Completed;
            onComplete?.Invoke();
            gameObject.SetActive(false);
        }

        public void ForceAbortAndRestore()
        {
            if (_encounterRoutine != null)
            {
                StopCoroutine(_encounterRoutine);
                _encounterRoutine = null;
            }
            _phase = EncounterPhase.Inactive;
            HideAllImmediate();
            if (wandererNpc != null) wandererNpc.RestoreHomePosition();
            gameObject.SetActive(false);
        }

        public void RequestAdvance()
        {
            if (_phase != EncounterPhase.StartleAndDialogue) return;
            _advanceRequested = true;
        }

        private void Update()
        {
            if (_phase == EncounterPhase.WalkingToCampfire)
            {
                UpdateWalkingToCampfire();
            }
            else if (_phase == EncounterPhase.StartleAndDialogue)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                {
                    _advanceRequested = true;
                }
                UpdateAlertBadgeScreenPosition();
            }
        }

        private void UpdateWalkingToCampfire()
        {
            if (playerController == null) return;

            float px = playerController.transform.position.x;

            // Feedback if player tries walking left into the fallen tree behind her car
            Keyboard kb = Keyboard.current;
            bool pressingLeft = kb != null && (kb.aKey.isPressed || kb.leftArrowKey.isPressed);
            if (pressingLeft && px <= fallenTreeBlockMinX + 0.35f)
            {
                _blockedHintTimer = 2.6f;
                if (_blockedNoteText != null)
                {
                    _blockedNoteText.text = "<color=#FFBE76>The fallen pine tree blocks the road behind my van... I can only go forward.</color>";
                }
            }
            else if (_blockedHintTimer > 0f)
            {
                _blockedHintTimer -= Time.unscaledDeltaTime;
                if (_blockedHintTimer <= 0f && _blockedNoteText != null)
                {
                    _blockedNoteText.text = "";
                }
            }

            // Trigger Wanderer startle ambush upon reaching the Campfire!
            if (px >= campfireTriggerX)
            {
                _phase = EncounterPhase.StartleAndDialogue;
                _encounterRoutine = StartCoroutine(RunWandererStartleEncounter());
            }
        }

        private IEnumerator RunWandererStartleEncounter()
        {
            if (_objectiveGroup != null) _objectiveGroup.alpha = 0f;
            if (_blockedNoteText != null) _blockedNoteText.text = "";

            // 1. SUDDEN STARTLE! Wanderer materializes across the campfire + horror stinger + camera shake + recoil hop!
            if (wandererNpc != null)
            {
                wandererNpc.SetStoryOverridePosition(new Vector3(wandererAmbushX, -1.5f, 0f), faceLeft: true);
                wandererNpc.SetStoryVisibility(true);
                wandererNpc.SetStoryTalkingOverride(true);
            }

            if (_sfxSource != null && _startleStingClip != null)
            {
                _sfxSource.volume = 1.0f;
                _sfxSource.PlayOneShot(_startleStingClip, 1.0f);
            }

            if (playerController != null)
            {
                playerController.TriggerStartleRecoil(0.75f);
            }

            // Flash + "!" alert pop-up + micro camera shake
            if (_alertBadgeGroup != null) _alertBadgeGroup.alpha = 1f;
            Camera mainCam = Camera.main;
            Vector3 camBasePos = mainCam != null ? mainCam.transform.position : Vector3.zero;

            float t = 0f;
            while (t < 0.55f)
            {
                t += Time.unscaledDeltaTime;
                if (_flashOverlay != null)
                {
                    float flashA = t < 0.14f
                        ? Mathf.Lerp(0.45f, 0f, t / 0.14f)
                        : 0f;
                    _flashOverlay.color = new Color(0.28f, 0.96f, 0.66f, flashA);
                }
                if (mainCam != null && t < 0.36f)
                {
                    float mag = Mathf.Lerp(0.24f, 0f, t / 0.36f);
                    mainCam.transform.position = camBasePos + new Vector3(
                        Random.Range(-mag, mag), Random.Range(-mag * 0.6f, mag * 0.6f), 0f);
                }
                if (_alertBadgeRect != null)
                {
                    float bounce = 1f + Mathf.Sin(Mathf.Clamp01(t / 0.25f) * Mathf.PI) * 0.45f;
                    _alertBadgeRect.localScale = Vector3.one * bounce;
                }
                yield return null;
            }
            if (_flashOverlay != null) _flashOverlay.color = Color.clear;
            if (mainCam != null) mainCam.transform.position = camBasePos;

            yield return new WaitForSecondsRealtime(0.20f);
            if (_alertBadgeGroup != null) _alertBadgeGroup.alpha = 0f;

            // 2. First-Meeting Dialogue (Separate Traveler vs Mysterious Wanderer boxes, manual Continue [Space]!)
            if (wandererNpc != null) wandererNpc.SetStoryTalkingOverride(false);
            yield return ShowTravelerLine(
                "\"Gah—!! Who's there?! You scared me half to death!\"");

            if (wandererNpc != null) wandererNpc.SetStoryTalkingOverride(true);
            yield return ShowWandererLine(
                "\"Easy, little traveler... I heard that old pine snap and your engine die from all the way down by the pier.\"");

            yield return ShowWandererLine(
                "\"That fallen tree won't budge tonight, and no phone signal reaches this valley. Stay by the fire—cast a line at the lake ahead, trade your catches with me, and we'll see about getting you out of here.\"");

            if (wandererNpc != null) wandererNpc.SetStoryTalkingOverride(false);
            yield return ShowTravelerLine(
                "\"A lake... and I still have my fishing rod in the van. Looks like I don't have much choice tonight.\"");

            // 3. Wanderer mist-steps back to his lakeside trading post & open full Chapter 1 world!
            HideDialogueBoxes();
            if (_sfxSource != null && _mistVanishClip != null)
            {
                _sfxSource.volume = 0.85f;
                _sfxSource.PlayOneShot(_mistVanishClip, 0.85f);
            }

            // Brief emerald mist flash as Wanderer returns to his lakeside post
            t = 0f;
            while (t < 0.28f)
            {
                t += Time.unscaledDeltaTime;
                if (_flashOverlay != null)
                    _flashOverlay.color = new Color(0.22f, 0.86f, 0.58f, Mathf.Sin((t / 0.28f) * Mathf.PI) * 0.28f);
                yield return null;
            }
            if (_flashOverlay != null) _flashOverlay.color = Color.clear;

            if (wandererNpc != null) wandererNpc.RestoreHomePosition();

            // Keep fallen tree behind van as left boundary, unlock full world to the right (Campfire -> Wanderer -> Pier!)
            if (playerController != null)
            {
                playerController.SetWorldXBounds(fallenTreeBlockMinX, 28f);
            }

            _phase = EncounterPhase.Completed;
            onEncounterFinished?.Invoke();

            // Subtle non-blocking Chapter 1 banner floating cleanly at top-center
            if (_chapterBannerGroup != null)
            {
                t = 0f;
                while (t < 0.45f)
                {
                    t += Time.unscaledDeltaTime;
                    _chapterBannerGroup.alpha = Mathf.SmoothStep(0f, 1f, t / 0.45f);
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(1.8f);
                t = 0f;
                while (t < 0.65f)
                {
                    t += Time.unscaledDeltaTime;
                    _chapterBannerGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, t / 0.65f);
                    yield return null;
                }
                _chapterBannerGroup.alpha = 0f;
            }

            gameObject.SetActive(false);
        }

        private IEnumerator ShowTravelerLine(string text)
        {
            HideBox(_wandererGroup);
            yield return RunManualLine(_travelerGroup, _travelerText, _travelerContinueBtn, _travelerContinueLbl, text);
        }

        private IEnumerator ShowWandererLine(string text)
        {
            HideBox(_travelerGroup);
            yield return RunManualLine(_wandererGroup, _wandererText, _wandererContinueBtn, _wandererContinueLbl, text);
        }

        private IEnumerator RunManualLine(CanvasGroup group, TMP_Text bodyText, Button continueBtn, TMP_Text continueLbl, string fullText)
        {
            _advanceRequested = false;
            if (bodyText != null) bodyText.text = "";
            if (continueBtn != null) continueBtn.gameObject.SetActive(false);

            group.interactable = true;
            group.blocksRaycasts = true;
            float st = 0f;
            while (st < 0.18f)
            {
                st += Time.unscaledDeltaTime;
                group.alpha = Mathf.Clamp01(st / 0.18f);
                yield return null;
            }
            group.alpha = 1f;

            float shown = 0f;
            while (shown < fullText.Length)
            {
                if (_advanceRequested)
                {
                    _advanceRequested = false;
                    break;
                }
                shown += Time.unscaledDeltaTime * 44f;
                if (bodyText != null) bodyText.text = fullText.Substring(0, Mathf.Clamp(Mathf.FloorToInt(shown), 0, fullText.Length));
                yield return null;
            }
            if (bodyText != null) bodyText.text = fullText;

            yield return null;
            _advanceRequested = false;

            if (continueBtn != null) continueBtn.gameObject.SetActive(true);
            float pt = 0f;
            while (!_advanceRequested)
            {
                pt += Time.unscaledDeltaTime;
                if (continueLbl != null)
                {
                    Color c = continueLbl.color;
                    c.a = 0.72f + 0.28f * Mathf.Sin(pt * 4.5f);
                    continueLbl.color = c;
                }
                yield return null;
            }
            _advanceRequested = false;
            if (continueBtn != null) continueBtn.gameObject.SetActive(false);
        }

        private void UpdateAlertBadgeScreenPosition()
        {
            if (_alertBadgeRect == null || _alertBadgeGroup == null || _alertBadgeGroup.alpha <= 0.01f) return;
            if (playerController == null || Camera.main == null) return;
            Canvas rootCanvas = GetComponentInParent<Canvas>();
            RectTransform canvasRt = rootCanvas != null ? rootCanvas.GetComponent<RectTransform>() : null;
            if (canvasRt == null) return;

            Vector3 worldHead = playerController.transform.position + new Vector3(0f, 3.05f, 0f);
            Vector3 screenPt = Camera.main.WorldToScreenPoint(worldHead);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screenPt, null, out Vector2 localPt))
            {
                _alertBadgeRect.anchoredPosition = localPt;
            }
        }

        private void HideDialogueBoxes()
        {
            HideBox(_travelerGroup);
            HideBox(_wandererGroup);
        }

        private void HideAllImmediate()
        {
            if (_objectiveGroup != null) _objectiveGroup.alpha = 0f;
            if (_blockedNoteText != null) _blockedNoteText.text = "";
            if (_flashOverlay != null) _flashOverlay.color = Color.clear;
            if (_alertBadgeGroup != null) _alertBadgeGroup.alpha = 0f;
            if (_chapterBannerGroup != null) _chapterBannerGroup.alpha = 0f;
            HideDialogueBoxes();
        }

        private static void HideBox(CanvasGroup g)
        {
            if (g == null) return;
            g.alpha = 0f;
            g.interactable = false;
            g.blocksRaycasts = false;
        }

        // -------------------------------------------------------------------------
        // Procedural Startle Stinger & Mist Vanish Audio
        // -------------------------------------------------------------------------
        private void EnsureAudio()
        {
            if (_sfxSource == null)
            {
                GameObject go = new GameObject("StoryEncounter_Sfx");
                go.transform.SetParent(transform, false);
                _sfxSource = go.AddComponent<AudioSource>();
                _sfxSource.playOnAwake = false;
                _sfxSource.loop = false;
                _sfxSource.spatialBlend = 0f;
                _sfxSource.volume = 1.0f;
            }
            if (_startleStingClip == null) _startleStingClip = SynthStartleStingerClip();
            if (_mistVanishClip == null) _mistVanishClip = SynthMistVanishClip();
        }

        private static AudioClip SynthStartleStingerClip()
        {
            // Sharp twig snap + classic eerie cozy-horror dissonant chord sting!
            const int sr = 22050;
            const float dur = 1.65f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(707);

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float s = 0f;

                // Sharp branch snap / sudden thump (0.0..0.14s)
                if (t < 0.16f)
                {
                    float snapEnv = Mathf.Exp(-t * 36f);
                    float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 48f, t / 0.16f) * t) * 0.65f;
                    float crack = ((float)rng.NextDouble() * 2f - 1f) * 0.72f;
                    s += (thump + crack) * snapEnv;
                }

                // Dissonant minor-second eerie string sting (E5 + F5 + B4)
                float attack = Mathf.Clamp01(t / 0.03f);
                float decay = Mathf.Exp(-t * 2.1f);
                float vib = 1f + 0.008f * Mathf.Sin(2f * Mathf.PI * 6.5f * t);
                float sting =
                    Mathf.Sin(2f * Mathf.PI * 329.63f * vib * t) * 0.30f +
                    Mathf.Sin(2f * Mathf.PI * 349.23f * vib * t) * 0.30f +
                    Mathf.Sin(2f * Mathf.PI * 659.25f * vib * t) * 0.22f +
                    Mathf.Sin(2f * Mathf.PI * 698.46f * vib * t) * 0.20f +
                    Mathf.Sin(2f * Mathf.PI * 110.00f * t) * 0.28f;
                s += sting * attack * decay;

                data[i] = Mathf.Clamp(s * 0.92f, -0.96f, 0.96f);
            }

            AudioClip clip = AudioClip.Create("Story_StartleSting", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthMistVanishClip()
        {
            const int sr = 22050;
            const float dur = 0.85f;
            int samples = (int)(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(808);
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI);
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.14f * (noise - lp);
                float chime = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(520f, 360f, t / dur) * t) * 0.18f;
                data[i] = Mathf.Clamp((lp * 0.65f + chime) * env, -0.9f, 0.9f);
            }

            AudioClip clip = AudioClip.Create("Story_MistVanish", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        // -------------------------------------------------------------------------
        // Clean Self-Contained UI Builder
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

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            // 1. Fullscreen Startle Flash Overlay (non-blocking)
            GameObject flashObj = new GameObject("StartleFlashOverlay", typeof(RectTransform), typeof(Image));
            flashObj.transform.SetParent(transform, false);
            StretchFill(flashObj.GetComponent<RectTransform>());
            _flashOverlay = flashObj.GetComponent<Image>();
            _flashOverlay.color = Color.clear;
            _flashOverlay.raycastTarget = false;

            // 2. Top-Center Walking Objective Banner (Carved Wood Plaque)
            GameObject objBanner = new GameObject("CampfireWalkObjective", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            objBanner.transform.SetParent(transform, false);
            RectTransform obRt = objBanner.GetComponent<RectTransform>();
            obRt.anchorMin = new Vector2(0.5f, 1f);
            obRt.anchorMax = new Vector2(0.5f, 1f);
            obRt.pivot = new Vector2(0.5f, 1f);
            obRt.anchoredPosition = new Vector2(0f, -22f);
            obRt.sizeDelta = new Vector2(650f, 52f);
            WildDriftDialogTheme.ApplyPromptFrame(objBanner.GetComponent<Image>());
            objBanner.GetComponent<Image>().raycastTarget = false;
            _objectiveGroup = objBanner.GetComponent<CanvasGroup>();
            _objectiveGroup.interactable = false;
            _objectiveGroup.blocksRaycasts = false;

            _objectiveText = CreateTmp(objBanner.transform, "ObjectiveText",
                Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-36f, 0f),
                "Walk forward  [D / Right Arrow]  toward the glowing campfire...", 16.5f, TextAlignmentOptions.Center);
            _objectiveText.fontStyle = FontStyles.Bold;
            _objectiveText.color = WildDriftDialogTheme.IvoryText;

            _blockedNoteText = CreateTmp(transform, "BlockedRoadNote",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(820f, 34f),
                "", 17, TextAlignmentOptions.Center);
            _blockedNoteText.fontStyle = FontStyles.Bold;

            // 3. Overhead "!" Startle Exclamation Badge
            GameObject alertObj = new GameObject("PlayerStartleAlert", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            alertObj.transform.SetParent(transform, false);
            _alertBadgeRect = alertObj.GetComponent<RectTransform>();
            _alertBadgeRect.anchorMin = new Vector2(0.5f, 0.5f);
            _alertBadgeRect.anchorMax = new Vector2(0.5f, 0.5f);
            _alertBadgeRect.sizeDelta = new Vector2(46f, 46f);
            WildDriftDialogTheme.ApplyCraftedButton(alertObj.GetComponent<Image>(), WildDriftDialogTheme.BtnCrimsonFill);
            alertObj.GetComponent<Image>().raycastTarget = false;
            _alertBadgeGroup = alertObj.GetComponent<CanvasGroup>();
            _alertBadgeGroup.alpha = 0f;
            _alertBadgeGroup.interactable = false;
            _alertBadgeGroup.blocksRaycasts = false;

            TMP_Text bang = CreateTmp(alertObj.transform, "Bang",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "!", 28, TextAlignmentOptions.Center);
            bang.fontStyle = FontStyles.Bold;
            bang.color = Color.white;

            // 4. Separate TRAVELER Dialogue Box (Bust Portrait on Left + Sleek Rounded Black Bubble!)
            _travelerGroup = WildDriftDialogTheme.BuildPortraitDialogueBox(
                transform, "StoryTravelerBox", "TRAVELER",
                WildDriftDialogTheme.TravelerPortrait, WildDriftDialogTheme.GoldAccent,
                RequestAdvance,
                out _travelerText, out _travelerContinueBtn, out _travelerContinueLbl, out _, bottomOffsetY: 26f);
            HideBox(_travelerGroup);

            // 5. Separate MYSTERIOUS WANDERER Dialogue Box (Bust Portrait on Left + Sleek Rounded Black Bubble!)
            _wandererGroup = WildDriftDialogTheme.BuildPortraitDialogueBox(
                transform, "StoryWandererBox", "THE MYSTERIOUS WANDERER",
                WildDriftDialogTheme.WandererPortrait, WildDriftDialogTheme.ChampagneAccent,
                RequestAdvance,
                out _wandererText, out _wandererContinueBtn, out _wandererContinueLbl, out _, bottomOffsetY: 26f);
            HideBox(_wandererGroup);

            // 6. Brief Chapter 1 Banner (Sleek Rounded Black Plaque)
            GameObject chapObj = new GameObject("Chapter1Banner", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            chapObj.transform.SetParent(transform, false);
            RectTransform chRt = chapObj.GetComponent<RectTransform>();
            chRt.anchorMin = new Vector2(0.5f, 0.5f);
            chRt.anchorMax = new Vector2(0.5f, 0.5f);
            chRt.anchoredPosition = new Vector2(0f, 120f);
            chRt.sizeDelta = new Vector2(640f, 104f);
            WildDriftDialogTheme.ApplyRoundedBlackBubble(chapObj.GetComponent<Image>());
            chapObj.GetComponent<Image>().raycastTarget = false;
            _chapterBannerGroup = chapObj.GetComponent<CanvasGroup>();
            _chapterBannerGroup.alpha = 0f;
            _chapterBannerGroup.interactable = false;
            _chapterBannerGroup.blocksRaycasts = false;

            TMP_Text c1 = CreateTmp(chapObj.transform, "ChapLabel",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(580f, 26f),
                "CHAPTER 1", 14, TextAlignmentOptions.Center);
            c1.fontStyle = FontStyles.Bold;
            c1.color = WildDriftDialogTheme.GoldAccent;

            TMP_Text c2 = CreateTmp(chapObj.transform, "ChapSub",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(580f, 40f),
                "STRANDED AT THE LAKE", 28, TextAlignmentOptions.Center);
            c2.fontStyle = FontStyles.Bold;
            c2.color = WildDriftDialogTheme.IvoryText;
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
