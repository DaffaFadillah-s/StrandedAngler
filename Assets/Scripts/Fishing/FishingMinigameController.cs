using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using StrandedAngler.Data;

namespace StrandedAngler.Fishing
{
    /// <summary>
    /// Cozy 4-phase fishing minigame controller:
    ///   1. CastingArc     — parabolic bobber launch from rod tip into the lake water
    ///   2. WaitingForBite — gentle floating + 1-2 subtle nibble dips to train player focus
    ///   3. BiteAlert      — "!" strike window (~1.15s): press Space/Click for Perfect Hook (+35% start),
    ///                       or gently auto-hook at standard 20% progress if missed (cozy, non-punishing)
    ///   4. ReelingFocusBar — Fisch-inspired horizontal Focus Bar struggle
    /// </summary>
    public class FishingMinigameController : MonoBehaviour
    {
        public enum FishingState
        {
            Idle = 0,
            CastingArc = 1,
            WaitingForBite = 2,
            BiteAlert = 3,
            ReelingFocusBar = 4,
            DecisionPrompt = 5
        }

        [Header("Focus Bar Physics")]
        [SerializeField] private float pushAcceleration = 2.6f;
        [SerializeField] private float driftGravity = 1.9f;
        [SerializeField] private float maxBarVelocity = 1.65f;
        [SerializeField] private float catchFillRate = 0.24f;
        [SerializeField] private float cozyDrainRate = 0.09f;

        [Header("4-Phase Cast, Nibble & Bite Hook Timing")]
        [SerializeField] private float castArcDuration = 0.38f;
        [SerializeField] private float minBiteWait = 1.8f;
        [SerializeField] private float maxBiteWait = 3.5f;
        [SerializeField] private float biteHookWindow = 1.15f;
        [SerializeField] private float perfectHookStartProgress = 0.35f;
        [SerializeField] private float cozyFallbackStartProgress = 0.20f;

        [Header("State & VFX Events")]
        public UnityEvent<FishingState> onStateChanged;
        public UnityEvent<float, float, float, float> onBarUpdated; // barCenter, barWidth, fishPos, catchProgress
        public UnityEvent<FishSpeciesData, CaughtFishRecord> onFishHookedCompleted;
        public UnityEvent<string> onStatusMessage;
        public UnityEvent onBobberNibble;
        public UnityEvent<bool> onBiteHookResolved; // true = Perfect Hook, false = Cozy Auto-Hook

        private FishingState _state = FishingState.Idle;
        private FishSpeciesData _activeSpecies;
        private CaughtFishRecord _pendingCatch;

        private float _barCenter = 0.5f;
        private float _barWidth = 0.18f;
        private float _barVelocity;
        private float _fishPos = 0.5f;
        private float _fishTargetPos = 0.5f;
        private float _fishRetargetTimer;
        private float _catchProgress;
        private int _rodTier = 1;

        private float _biteWindowTimer;
        private float _biteInputGraceTimer;
        private Coroutine _fishingSequenceRoutine;

        public FishingState CurrentState => _state;
        public bool IsBusy => _state != FishingState.Idle;
        public float CastArcDuration => castArcDuration;
        public float CurrentFishPos01 => _fishPos;

        /// <param name="barWidth01">Total focus bar width as 0-1 fraction (rod width + angler focus bonus).</param>
        public void ConfigureStats(float barWidth01, int rodTier)
        {
            _rodTier = Mathf.Max(1, rodTier);
            _barWidth = Mathf.Clamp(barWidth01, 0.10f, 0.60f);
        }

        public void BeginCast(FishSpeciesData rolledSpecies, CaughtFishRecord generatedRecord)
        {
            if (_state != FishingState.Idle || rolledSpecies == null) return;

            _activeSpecies = rolledSpecies;
            _pendingCatch = generatedRecord;
            SetState(FishingState.CastingArc);
            onStatusMessage?.Invoke("Casting line out into the lake...");

            if (_fishingSequenceRoutine != null) StopCoroutine(_fishingSequenceRoutine);
            _fishingSequenceRoutine = StartCoroutine(CastAndWaitForBiteCoroutine());
        }

        public void CancelFishing()
        {
            if (_fishingSequenceRoutine != null)
            {
                StopCoroutine(_fishingSequenceRoutine);
                _fishingSequenceRoutine = null;
            }
            _activeSpecies = null;
            _pendingCatch = null;
            SetState(FishingState.Idle);
            onStatusMessage?.Invoke("Reeled line back in.");
        }

        /// <summary>
        /// Called when the player reacts to the "!" Bite Alert with Space, Left Click, or [E].
        /// Grants the +35% Perfect Hook starting progress bonus!
        /// </summary>
        public bool ConfirmBiteHook()
        {
            if (_state != FishingState.BiteAlert || _activeSpecies == null) return false;
            BeginReelingMinigame(perfectHook: true);
            return true;
        }

        public void ResolveCatchDecision()
        {
            if (_state != FishingState.DecisionPrompt) return;
            _activeSpecies = null;
            _pendingCatch = null;
            SetState(FishingState.Idle);
        }

        private IEnumerator CastAndWaitForBiteCoroutine()
        {
            // Phase 1: Parabolic Bobber Flight into the Lake
            yield return new WaitForSeconds(Mathf.Max(0.15f, castArcDuration));

            // Phase 2: Floating on ripples with 1-2 subtle focus-training nibbles
            SetState(FishingState.WaitingForBite);
            onStatusMessage?.Invoke("Bobber floating... watch closely for the '!' strike!");

            float totalWait = Random.Range(minBiteWait, maxBiteWait);
            int nibbleCount = totalWait >= 2.5f ? Random.Range(1, 3) : 1;
            float segment = totalWait / (nibbleCount + 1);

            for (int i = 0; i < nibbleCount; i++)
            {
                yield return new WaitForSeconds(segment * Random.Range(0.82f, 1.12f));
                if (_state != FishingState.WaitingForBite) yield break;

                onBobberNibble?.Invoke();
                onStatusMessage?.Invoke("A faint nibble ripples the bobber... stay ready!");
            }

            yield return new WaitForSeconds(Mathf.Max(0.45f, segment * 0.95f));
            if (_state != FishingState.WaitingForBite) yield break;

            // Phase 3: Bite Strike & "!" Cozy Hook Reaction Window
            _biteWindowTimer = Mathf.Max(0.5f, biteHookWindow);
            _biteInputGraceTimer = 0.06f;
            SetState(FishingState.BiteAlert);
            onStatusMessage?.Invoke("BITE [!] — Press SPACE or CLICK now for a Perfect Hook (+35%)!");
            _fishingSequenceRoutine = null;
        }

        private void BeginReelingMinigame(bool perfectHook)
        {
            if (_fishingSequenceRoutine != null)
            {
                StopCoroutine(_fishingSequenceRoutine);
                _fishingSequenceRoutine = null;
            }

            _barCenter = 0.5f;
            _barVelocity = 0f;
            _fishPos = Random.Range(0.32f, 0.68f);
            _fishTargetPos = Random.Range(0.15f, 0.85f);
            _fishRetargetTimer = 0.4f;
            _catchProgress = perfectHook ? perfectHookStartProgress : cozyFallbackStartProgress;

            onBiteHookResolved?.Invoke(perfectHook);
            SetState(FishingState.ReelingFocusBar);
            onBarUpdated?.Invoke(_barCenter, _barWidth, _fishPos, _catchProgress);

            string hookPrefix = perfectHook ? "PERFECT HOOK (+35%)!" : "Hooked!";
            onStatusMessage?.Invoke($"{hookPrefix} Hold SPACE or Click to stay focused on {_activeSpecies.commonName}!");
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // Phase 3: Cozy Bite Alert Window
            if (_state == FishingState.BiteAlert && _activeSpecies != null)
            {
                if (_biteInputGraceTimer > 0f)
                {
                    _biteInputGraceTimer -= dt;
                }
                else if (WasHookStrikeTriggeredThisFrame())
                {
                    BeginReelingMinigame(perfectHook: true);
                    return;
                }

                _biteWindowTimer -= dt;
                if (_biteWindowTimer <= 0f)
                {
                    // Cozy non-punishing transition if player didn't react in time
                    BeginReelingMinigame(perfectHook: false);
                }
                return;
            }

            // Phase 4: Reeling Focus Bar Minigame
            if (_state != FishingState.ReelingFocusBar || _activeSpecies == null) return;

            bool holdingInput = IsFocusInputHeld();

            _barVelocity += (holdingInput ? pushAcceleration : -driftGravity) * dt;
            _barVelocity = Mathf.Clamp(_barVelocity, -maxBarVelocity, maxBarVelocity);
            _barCenter += _barVelocity * dt;

            float halfW = _barWidth * 0.5f;
            if (_barCenter - halfW < 0f)
            {
                _barCenter = halfW;
                _barVelocity = Mathf.Abs(_barVelocity) * 0.25f;
            }
            else if (_barCenter + halfW > 1f)
            {
                _barCenter = 1f - halfW;
                _barVelocity = -Mathf.Abs(_barVelocity) * 0.25f;
            }

            float damp = Mathf.Max(0.45f, 1f - (_rodTier - 1) * 0.1f);
            float effectiveDiff = Mathf.Clamp01(_activeSpecies.difficulty * damp);
            _fishRetargetTimer -= dt;
            if (_fishRetargetTimer <= 0f)
            {
                _fishTargetPos = Random.Range(0.08f, 0.92f);
                _fishRetargetTimer = Mathf.Lerp(1.6f, 0.42f, effectiveDiff);
            }

            float fishSpeed = Mathf.Lerp(0.28f, 0.92f, effectiveDiff);
            _fishPos = Mathf.MoveTowards(_fishPos, _fishTargetPos, fishSpeed * dt);

            bool insideFocus = Mathf.Abs(_fishPos - _barCenter) <= halfW;
            _catchProgress += (insideFocus ? catchFillRate : -cozyDrainRate) * dt;
            _catchProgress = Mathf.Clamp01(_catchProgress);

            onBarUpdated?.Invoke(_barCenter, _barWidth, _fishPos, _catchProgress);

            if (_catchProgress >= 1f)
            {
                SetState(FishingState.DecisionPrompt);
                onFishHookedCompleted?.Invoke(_activeSpecies, _pendingCatch);
            }
            else if (_catchProgress <= 0f)
            {
                onStatusMessage?.Invoke("The fish slipped off gently—cast again anytime!");
                CancelFishing();
            }
        }

        private static bool WasHookStrikeTriggeredThisFrame()
        {
            bool key = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
            bool mouse = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            return key || mouse;
        }

        private static bool IsFocusInputHeld()
        {
            bool key = Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
            bool mouse = Mouse.current != null && Mouse.current.leftButton.isPressed;
            return key || mouse;
        }

        private void SetState(FishingState next)
        {
            _state = next;
            onStateChanged?.Invoke(next);
        }
    }
}
