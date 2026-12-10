using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using StrandedAngler.Data;

namespace StrandedAngler.Fishing
{
    /// <summary>
    /// Cozy Fisch-inspired horizontal Focus Bar minigame controller.
    /// Hold Space or Left Mouse Button to push the focus slider right; release to drift left.
    /// Designed to train focus without stressful stamina bars or harsh equipment loss.
    /// </summary>
    public class FishingMinigameController : MonoBehaviour
    {
        public enum FishingState
        {
            Idle,
            WaitingForBite,
            ReelingFocusBar,
            PullingCatch,
            DecisionPrompt
        }

        [Header("Focus Bar Physics")]
        [SerializeField] private float pushAcceleration = 2.6f;
        [SerializeField] private float driftGravity = 1.9f;
        [SerializeField] private float maxBarVelocity = 1.65f;
        [SerializeField] private float catchFillRate = 0.24f;
        [SerializeField] private float cozyDrainRate = 0.09f;

        [Header("Bite & Pull Timing")]
        [SerializeField] private float minBiteWait = 1.4f;
        [SerializeField] private float maxBiteWait = 3.2f;
        [SerializeField] private float pullCatchDuration = 1.25f;

        [Header("State Events")]
        public UnityEvent<FishingState> onStateChanged;
        public UnityEvent<float, float, float, float> onBarUpdated; // barCenter, barWidth, fishPos, catchProgress
        public UnityEvent<FishSpeciesData, CaughtFishRecord> onFishPullStarted = new UnityEvent<FishSpeciesData, CaughtFishRecord>();
        public UnityEvent<FishSpeciesData, CaughtFishRecord> onFishHookedCompleted;
        public UnityEvent<string> onStatusMessage;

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
        private float _pullProgress01;
        private int _rodTier = 1;

        private Coroutine _waitBiteRoutine;
        private Coroutine _pullCatchRoutine;

        public FishingState CurrentState => _state;
        public bool IsBusy => _state != FishingState.Idle;
        public float PullAnimationProgress01 => _pullProgress01;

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
            SetState(FishingState.WaitingForBite);
            onStatusMessage?.Invoke("Line cast... watch the ripples.");

            if (_waitBiteRoutine != null) StopCoroutine(_waitBiteRoutine);
            _waitBiteRoutine = StartCoroutine(WaitForBiteCoroutine());
        }

        public void CancelFishing()
        {
            if (_waitBiteRoutine != null) StopCoroutine(_waitBiteRoutine);
            if (_pullCatchRoutine != null) StopCoroutine(_pullCatchRoutine);
            _pullProgress01 = 0f;
            _activeSpecies = null;
            _pendingCatch = null;
            SetState(FishingState.Idle);
            onStatusMessage?.Invoke("Reeled line back in.");
        }

        public void ResolveCatchDecision()
        {
            if (_state != FishingState.DecisionPrompt) return;
            _activeSpecies = null;
            _pendingCatch = null;
            SetState(FishingState.Idle);
        }

        private IEnumerator WaitForBiteCoroutine()
        {
            float wait = Random.Range(minBiteWait, maxBiteWait);
            yield return new WaitForSeconds(wait);

            _barCenter = 0.5f;
            _barVelocity = 0f;
            _fishPos = Random.Range(0.3f, 0.7f);
            _fishTargetPos = Random.Range(0.15f, 0.85f);
            _fishRetargetTimer = 0.4f;
            _catchProgress = 0.25f;

            SetState(FishingState.ReelingFocusBar);
            onStatusMessage?.Invoke($"Bite! Hold SPACE or Click to stay focused on {_activeSpecies.commonName}!");
        }

        private void Update()
        {
            if (_state != FishingState.ReelingFocusBar || _activeSpecies == null) return;

            float dt = Time.deltaTime;
            bool holdingInput = IsFocusInputHeld();

            // Horizontal slider momentum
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

            // Fish target horizontal darting tailored by rarity difficulty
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

            // Cozy progressive capture meter
            bool insideFocus = Mathf.Abs(_fishPos - _barCenter) <= halfW;
            _catchProgress += (insideFocus ? catchFillRate : -cozyDrainRate) * dt;
            _catchProgress = Mathf.Clamp01(_catchProgress);

            onBarUpdated?.Invoke(_barCenter, _barWidth, _fishPos, _catchProgress);

            if (_catchProgress >= 1f)
            {
                if (_pullCatchRoutine != null) StopCoroutine(_pullCatchRoutine);
                _pullCatchRoutine = StartCoroutine(PullCatchCoroutine());
            }
            else if (_catchProgress <= 0f)
            {
                onStatusMessage?.Invoke("The fish slipped off gently—cast again anytime!");
                CancelFishing();
            }
        }

        private IEnumerator PullCatchCoroutine()
        {
            _pullProgress01 = 0f;
            SetState(FishingState.PullingCatch);
            onStatusMessage?.Invoke($"Pulling up {_activeSpecies.commonName}!");
            onFishPullStarted?.Invoke(_activeSpecies, _pendingCatch);

            float duration = Mathf.Max(0.45f, pullCatchDuration);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                _pullProgress01 = Mathf.Clamp01(elapsed / duration);
                yield return null;
            }

            _pullProgress01 = 1f;
            SetState(FishingState.DecisionPrompt);
            onFishHookedCompleted?.Invoke(_activeSpecies, _pendingCatch);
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
