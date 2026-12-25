using UnityEngine;
using StrandedAngler.Player;

namespace StrandedAngler.Fishing
{
    /// <summary>
    /// 4-Phase 2D Pixel-Art Visual Presenter for the Fishing Bobber, Dynamic Catenary Fishing Line,
    /// Water Splash & Ripple animations, and Spring-Bounce "!" Bite Alert Badge.
    /// Connects seamlessly to FishingMinigameController events without touching core stat formulas.
    /// </summary>
    public class FishingBobberView2D : MonoBehaviour
    {
        private const int LineVertexCount = 16;

        [Header("References")]
        [SerializeField] private FishingMinigameController fishingController;
        [SerializeField] private PlayerController2D playerController;
        [SerializeField] private SpriteRenderer playerSpriteRenderer;

        [Header("Approved Pixel-Art Sprites (44 PPU, Point Filter)")]
        [SerializeField] private Sprite bobberSprite;
        [SerializeField] private Sprite[] splashFrames; // Frames 0..2 of FX_WaterSplashRipple_6f
        [SerializeField] private Sprite[] rippleFrames; // Frames 3..5 of FX_WaterSplashRipple_6f
        [SerializeField] private Sprite biteAlertSprite;

        [Header("Lake Geometry & Line Tuning")]
        [SerializeField] private float waterSurfaceY = -2.25f;
        [SerializeField] private float minLandingWorldX = 31.3f;
        [SerializeField] private float castForwardDistance = 4.9f;
        [SerializeField] private float castArcPeakHeight = 1.65f;
        [SerializeField] private float bobberEyeletOffsetY = 0.385f;
        [SerializeField] private float linePixelWidth = 0.036f;
        [SerializeField] private Color lineSlackColor = new Color(0.58f, 0.84f, 1.0f, 0.88f);
        [SerializeField] private Color lineTautColor = new Color(0.88f, 0.97f, 1.0f, 0.98f);

        private Transform _bobberTr;
        private SpriteRenderer _bobberSr;
        private Transform _waterFxTr;
        private SpriteRenderer _waterFxSr;
        private Transform _alertTr;
        private SpriteRenderer _alertSr;
        private LineRenderer _lineRenderer;
        private Material _lineMaterial;

        private FishingMinigameController.FishingState _visualState = FishingMinigameController.FishingState.Idle;
        private Vector3 _castOriginWorld;
        private float _baseLandingX = 31.6f;
        private float _currentBobberX = 31.6f;
        private float _stateTimer;

        public float CurrentBobberWorldX => _currentBobberX;

        /// <summary>Updates the dynamic fishing line colors to match the active rod tier or cosmetic rod skin.</summary>
        public void SetLinePalette(Color slackColor, Color tautColor)
        {
            lineSlackColor = slackColor;
            lineTautColor = tautColor;
        }
        private float _dipOffset;
        private float _dipVelocity;

        // Splash & Ripple sub-animator
        private float _splashBurstTimer;
        private int _splashFrameIdx;
        private float _rippleAnimTimer;
        private int _rippleFrameIdx;

        // "!" Bite Alert bounce
        private float _alertAnimProgress;

        // Reeling struggle motion
        private float _targetFishNormalized = 0.5f;
        private float _lastFishNormalized = 0.5f;
        private float _reelingSplashCooldown;

        // Exact per-frame ceramic rod-tip offsets measured on Player_FishCastReel_12f_128x128.png @ 44 PPU
        private static readonly Vector2[] CastReelRodTipOffsets =
        {
            new Vector2(-0.795f, 2.432f), // Frame 00: Cast Wind-Up (cocked back over head)
            new Vector2( 0.795f, 2.523f), // Frame 01: Overhead Whip Swing
            new Vector2( 1.386f, 1.477f), // Frame 02: Forward Whip Extension
            new Vector2( 1.295f, 1.614f), // Frame 03: Cast Settle
            new Vector2( 1.250f, 1.705f), // Frame 04: Calm Waiting Hold 1
            new Vector2( 1.250f, 1.705f), // Frame 05: Calm Waiting Hold 2
            new Vector2( 1.250f, 1.659f), // Frame 06: Calm Waiting Hold 3
            new Vector2( 1.250f, 1.705f), // Frame 07: Calm Waiting Hold 4
            new Vector2( 1.386f, 1.705f), // Frame 08: Active Reeling 1 (bent rod pump)
            new Vector2( 1.386f, 1.614f), // Frame 09: Active Reeling 2 (bent rod tension)
            new Vector2( 1.386f, 1.523f), // Frame 10: Active Reeling 3 (deep elastic bend)
            new Vector2( 1.386f, 1.614f)  // Frame 11: Active Reeling 4 (rebound crank)
        };

        private void Awake()
        {
            ResolveReferences();
            BuildVisualHierarchy();
            HideAllVisualsImmediate();
        }

        private void OnEnable()
        {
            ResolveReferences();
            if (fishingController != null)
            {
                fishingController.onStateChanged.AddListener(HandleFishingStateChanged);
                fishingController.onBobberNibble.AddListener(HandleBobberNibble);
                fishingController.onBiteHookResolved.AddListener(HandleBiteHookResolved);
                fishingController.onBarUpdated.AddListener(HandleFocusBarUpdated);
            }
        }

        private void OnDisable()
        {
            if (fishingController != null)
            {
                fishingController.onStateChanged.RemoveListener(HandleFishingStateChanged);
                fishingController.onBobberNibble.RemoveListener(HandleBobberNibble);
                fishingController.onBiteHookResolved.RemoveListener(HandleBiteHookResolved);
                fishingController.onBarUpdated.RemoveListener(HandleFocusBarUpdated);
            }
        }

        private void OnDestroy()
        {
            if (_lineMaterial != null)
            {
                Destroy(_lineMaterial);
            }
        }

        private void ResolveReferences()
        {
            if (fishingController == null) fishingController = FindAnyObjectByType<FishingMinigameController>();
            if (playerController == null) playerController = FindAnyObjectByType<PlayerController2D>();
            if (playerSpriteRenderer == null && playerController != null)
                playerSpriteRenderer = playerController.GetComponentInChildren<SpriteRenderer>();
        }

        private void BuildVisualHierarchy()
        {
            if (_bobberTr != null) return;

            // 1. Water Splash / Surface Ripple renderer (sits flat on Lake_Surface waterline)
            var fxGo = new GameObject("Bobber_WaterSplashRipple");
            fxGo.transform.SetParent(transform, false);
            _waterFxTr = fxGo.transform;
            _waterFxSr = fxGo.AddComponent<SpriteRenderer>();
            _waterFxSr.sortingOrder = 2;

            // 2. Floating Fishing Bobber renderer
            var bobGo = new GameObject("Bobber_FloatSprite");
            bobGo.transform.SetParent(transform, false);
            _bobberTr = bobGo.transform;
            _bobberSr = bobGo.AddComponent<SpriteRenderer>();
            _bobberSr.sprite = bobberSprite;
            _bobberSr.sortingOrder = 3;

            // 3. Bite Alert "!" Badge renderer above bobber
            var alertGo = new GameObject("Bobber_BiteAlertBadge");
            alertGo.transform.SetParent(transform, false);
            _alertTr = alertGo.transform;
            _alertSr = alertGo.AddComponent<SpriteRenderer>();
            _alertSr.sprite = biteAlertSprite;
            _alertSr.sortingOrder = 6;

            // 4. Multi-segment dynamic Catenary Fishing Line
            var lineGo = new GameObject("FishingLine_Dynamic2D");
            lineGo.transform.SetParent(transform, false);
            _lineRenderer = lineGo.AddComponent<LineRenderer>();
            _lineRenderer.useWorldSpace = true;
            _lineRenderer.positionCount = LineVertexCount;
            _lineRenderer.startWidth = linePixelWidth;
            _lineRenderer.endWidth = linePixelWidth * 0.85f;
            _lineRenderer.numCapVertices = 0;
            _lineRenderer.numCornerVertices = 0;
            _lineRenderer.textureMode = LineTextureMode.Stretch;
            _lineRenderer.sortingOrder = 4;

            Shader sprShader = Shader.Find("Sprites/Default");
            if (sprShader != null)
            {
                _lineMaterial = new Material(sprShader) { name = "FishingLine_RuntimeMat" };
                _lineRenderer.sharedMaterial = _lineMaterial;
            }
        }

        private void HandleFishingStateChanged(FishingMinigameController.FishingState next)
        {
            _visualState = next;
            _stateTimer = 0f;

            switch (next)
            {
                case FishingMinigameController.FishingState.Idle:
                    HideAllVisualsImmediate();
                    break;

                case FishingMinigameController.FishingState.CastingArc:
                    BeginCastLaunch();
                    break;

                case FishingMinigameController.FishingState.WaitingForBite:
                    // Impact splash upon touching the lake surface!
                    _bobberSr.enabled = true;
                    _currentBobberX = _baseLandingX;
                    _dipVelocity = -1.65f;
                    TriggerSplashBurst();
                    _alertSr.enabled = false;
                    break;

                case FishingMinigameController.FishingState.BiteAlert:
                    // Sharp downward bite plunge + water splash + "!" spring pop-up!
                    _dipOffset = -0.18f;
                    _dipVelocity = -1.9f;
                    _alertAnimProgress = 0f;
                    _alertSr.sprite = biteAlertSprite;
                    _alertSr.enabled = biteAlertSprite != null;
                    TriggerSplashBurst();
                    break;

                case FishingMinigameController.FishingState.ReelingFocusBar:
                    _alertSr.enabled = false;
                    _targetFishNormalized = fishingController != null ? fishingController.CurrentFishPos01 : 0.5f;
                    _lastFishNormalized = _targetFishNormalized;
                    TriggerSplashBurst();
                    break;

                case FishingMinigameController.FishingState.DecisionPrompt:
                    // Fish landed! Hide world line & bobber cleanly while Catch Decision Card is displayed
                    HideAllVisualsImmediate();
                    break;
            }
        }

        private void BeginCastLaunch()
        {
            BuildVisualHierarchy();
            _bobberSr.sprite = bobberSprite;
            _bobberSr.enabled = bobberSprite != null;
            _waterFxSr.enabled = false;
            _alertSr.enabled = false;
            _lineRenderer.enabled = true;

            _castOriginWorld = GetCurrentRodTipWorldPos();
            float px = playerController != null ? playerController.transform.position.x : 26.5f;
            float facingDir = (playerController == null || playerController.FacingRight) ? 1f : -1f;
            _baseLandingX = facingDir > 0f
                ? Mathf.Max(minLandingWorldX, px + castForwardDistance)
                : px - castForwardDistance;
            _currentBobberX = _castOriginWorld.x;
            _dipOffset = 0f;
            _dipVelocity = 0f;
            _bobberTr.position = _castOriginWorld;
        }

        private void HandleBobberNibble()
        {
            if (_visualState != FishingMinigameController.FishingState.WaitingForBite) return;
            _dipVelocity = -1.35f;
            // Quick lively ripple restart on nibble
            _rippleFrameIdx = 0;
            _rippleAnimTimer = 0f;
        }

        private void HandleBiteHookResolved(bool perfectHook)
        {
            if (perfectHook)
            {
                _dipVelocity = 1.4f;
                TriggerSplashBurst();
            }
        }

        private void HandleFocusBarUpdated(float _barCenter, float _barWidth, float fishPos, float _progress)
        {
            _targetFishNormalized = fishPos;
        }

        private void TriggerSplashBurst()
        {
            if (splashFrames == null || splashFrames.Length == 0) return;
            _splashFrameIdx = 0;
            _splashBurstTimer = 0.001f;
            _waterFxSr.sprite = splashFrames[0];
            _waterFxSr.enabled = true;
        }

        private void HideAllVisualsImmediate()
        {
            if (_bobberSr != null) _bobberSr.enabled = false;
            if (_waterFxSr != null) _waterFxSr.enabled = false;
            if (_alertSr != null) _alertSr.enabled = false;
            if (_lineRenderer != null) _lineRenderer.enabled = false;
        }

        private void LateUpdate()
        {
            if (_visualState == FishingMinigameController.FishingState.Idle ||
                _visualState == FishingMinigameController.FishingState.DecisionPrompt)
            {
                return;
            }

            float dt = Time.deltaTime;
            _stateTimer += dt;
            Vector3 rodTip = GetCurrentRodTipWorldPos();

            if (_visualState == FishingMinigameController.FishingState.CastingArc)
            {
                float dur = fishingController != null ? Mathf.Max(0.15f, fishingController.CastArcDuration) : 0.38f;
                float t = Mathf.Clamp01(_stateTimer / dur);
                Vector3 endWorld = new Vector3(_baseLandingX, waterSurfaceY, 0f);
                Vector3 pos = Vector3.Lerp(_castOriginWorld, endWorld, t);
                pos.y += Mathf.Sin(t * Mathf.PI) * castArcPeakHeight;
                _bobberTr.position = pos;
                _bobberTr.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(28f, 0f, t));

                UpdateFishingLine(rodTip, pos + new Vector3(0f, bobberEyeletOffsetY, 0f), sag: Mathf.Lerp(0.05f, 0.24f, t), taut: false);
                return;
            }

            // Buoyant spring physics on water surface (WaitingForBite, BiteAlert, ReelingFocusBar)
            _dipOffset += _dipVelocity * dt;
            _dipVelocity += (-_dipOffset * 34f - _dipVelocity * 7.5f) * dt;
            _dipOffset = Mathf.Clamp(_dipOffset, -0.28f, 0.16f);

            float waveBob = Mathf.Sin(Time.time * 2.8f) * 0.032f;
            float targetX = _baseLandingX;
            float tiltDeg = Mathf.Sin(Time.time * 2.1f) * 3.5f;
            bool lineIsTaut = false;
            float lineSag = 0.26f + Mathf.Sin(Time.time * 1.9f) * 0.025f;

            if (_visualState == FishingMinigameController.FishingState.BiteAlert)
            {
                // Submerged jitter + pop-up "!" badge above bobber
                waveBob = -0.10f + Mathf.Sin(Time.time * 28f) * 0.022f;
                tiltDeg = Mathf.Sin(Time.time * 32f) * 9f;
                lineIsTaut = true;
                lineSag = 0.035f;

                if (_alertSr != null && _alertSr.enabled)
                {
                    _alertAnimProgress = Mathf.MoveTowards(_alertAnimProgress, 1f, dt * 7.5f);
                    float popScale = EvaluateOutBack(_alertAnimProgress);
                    float shakeX = Mathf.Sin(Time.time * 38f) * 0.025f * (1f - _alertAnimProgress * 0.5f);
                    _alertTr.position = new Vector3(_currentBobberX + shakeX, waterSurfaceY + 1.02f, 0f);
                    _alertTr.localScale = new Vector3(popScale, popScale, 1f);
                }
            }
            else if (_visualState == FishingMinigameController.FishingState.ReelingFocusBar)
            {
                // Active fish struggle sliding left-right across the lake surface
                targetX = _baseLandingX + (_targetFishNormalized - 0.5f) * 2.8f;
                float pullDelta = _targetFishNormalized - _lastFishNormalized;
                _lastFishNormalized = Mathf.Lerp(_lastFishNormalized, _targetFishNormalized, dt * 8f);

                waveBob = -0.05f + Mathf.Sin(Time.time * 16f) * 0.028f;
                tiltDeg = Mathf.Clamp(-pullDelta * 360f, -22f, 22f) - 10f;
                lineIsTaut = true;
                lineSag = 0.012f;

                _reelingSplashCooldown -= dt;
                if (_reelingSplashCooldown <= 0f && (Mathf.Abs(pullDelta) > 0.008f || Random.value < dt * 1.4f))
                {
                    _reelingSplashCooldown = 0.42f;
                    _dipVelocity = -1.1f;
                    TriggerSplashBurst();
                }
            }

            _currentBobberX = Mathf.Lerp(_currentBobberX, targetX, dt * 7.5f);
            Vector3 bobberWorld = new Vector3(_currentBobberX, waterSurfaceY + waveBob + _dipOffset, 0f);
            _bobberTr.position = bobberWorld;
            _bobberTr.localRotation = Quaternion.Euler(0f, 0f, tiltDeg);

            // Water Splash & Ripple animation on exact waterline Y
            UpdateWaterSurfaceFx(dt, _currentBobberX);

            // Connect dynamic pixel line from rod tip to rotated bobber top eyelet
            Vector3 eyeletWorld = bobberWorld + _bobberTr.rotation * new Vector3(0f, bobberEyeletOffsetY, 0f);
            UpdateFishingLine(rodTip, eyeletWorld, lineSag, lineIsTaut);
        }

        private void UpdateWaterSurfaceFx(float dt, float worldX)
        {
            if (_waterFxSr == null) return;
            _waterFxTr.position = new Vector3(worldX, waterSurfaceY - 0.02f, 0f);

            // Priority 1: 3-frame Water Splash burst (frames 0..2 @ 14 FPS)
            if (_splashBurstTimer > 0f && splashFrames != null && splashFrames.Length > 0)
            {
                _splashBurstTimer += dt;
                int idx = Mathf.FloorToInt(_splashBurstTimer * 14f);
                if (idx < splashFrames.Length)
                {
                    if (idx != _splashFrameIdx)
                    {
                        _splashFrameIdx = idx;
                        _waterFxSr.sprite = splashFrames[idx];
                    }
                    _waterFxSr.enabled = true;
                    return;
                }
                _splashBurstTimer = 0f;
            }

            // Priority 2: 3-frame looping Surface Ripple rings (frames 3..5 @ 5.5 FPS)
            if (rippleFrames != null && rippleFrames.Length > 0)
            {
                _rippleAnimTimer += dt;
                if (_rippleAnimTimer >= 1f / 5.5f)
                {
                    _rippleAnimTimer -= 1f / 5.5f;
                    _rippleFrameIdx = (_rippleFrameIdx + 1) % rippleFrames.Length;
                }
                _waterFxSr.sprite = rippleFrames[_rippleFrameIdx];
                _waterFxSr.enabled = true;
            }
            else
            {
                _waterFxSr.enabled = false;
            }
        }

        private void UpdateFishingLine(Vector3 startWorld, Vector3 endWorld, float sag, bool taut)
        {
            if (_lineRenderer == null) return;
            if (!_lineRenderer.enabled) _lineRenderer.enabled = true;

            Color c = taut ? lineTautColor : lineSlackColor;
            _lineRenderer.startColor = c;
            _lineRenderer.endColor = c;

            float vibration = taut ? Mathf.Sin(Time.time * 48f) * 0.012f : 0f;
            for (int i = 0; i < LineVertexCount; i++)
            {
                float t = i / (float)(LineVertexCount - 1);
                Vector3 pt = Vector3.Lerp(startWorld, endWorld, t);
                float parabola = 4f * t * (1f - t);
                pt.y -= parabola * sag;
                pt.y += parabola * vibration;
                _lineRenderer.SetPosition(i, pt);
            }
        }

        private Vector3 GetCurrentRodTipWorldPos()
        {
            if (playerController == null) return new Vector3(28f, 0f, 0f);

            Vector2 localTip = CastReelRodTipOffsets[4];
            if (playerSpriteRenderer != null && playerSpriteRenderer.sprite != null)
            {
                string sName = playerSpriteRenderer.sprite.name;
                int lastUnderscore = sName.LastIndexOf('_');
                if (lastUnderscore >= 0 &&
                    sName.StartsWith("Player_FishCastReel") &&
                    int.TryParse(sName.Substring(lastUnderscore + 1), out int frameIdx) &&
                    frameIdx >= 0 && frameIdx < CastReelRodTipOffsets.Length)
                {
                    localTip = CastReelRodTipOffsets[frameIdx];
                }
            }

            float dir = playerController.FacingRight ? 1f : -1f;
            Vector3 p = playerController.transform.position;
            return new Vector3(p.x + localTip.x * dir, p.y + localTip.y, 0f);
        }

        private static float EvaluateOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.75f;
            const float c3 = c1 + 1f;
            float p = t - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }
    }
}
