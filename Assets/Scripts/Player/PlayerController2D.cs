using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using StrandedAngler.Visuals;

namespace StrandedAngler.Player
{
    /// <summary>
    /// Motion-first 2D side-scrolling controller for the Original Protagonist (Merakintsugi-inspired).
    /// Supports 7 crisp pixel-art secondary-motion states:
    ///   1. Idle (breathing + hair/coat lake breeze)
    ///   2. Walk (relaxed stride + rhythmic bounce)
    ///   3. Run (forward lean + horizontal streaming hair/coat + dust puffs & smooth brake/turn)
    ///   4. Crouch ([S] / [Down Arrow] cozy rest & water inspection)
    ///   5. Jump / Light Hop ([Space] outside fishing/UI modals)
    ///   6. Upgrade Heal Aura (one-shot luminous emerald-gold channeling triggered on stat/rod upgrades)
    ///   7. Fishing Cast (4f whip swing) -> Fishing Reel Loop (4f braced struggle)
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController2D : MonoBehaviour
    {
        [Header("Movement & Platformer Feel")]
        [SerializeField] private float walkSpeed = 2.75f;
        [SerializeField] private float runSpeed = 5.8f;
        [SerializeField] private float acceleration = 40f;
        [SerializeField] private float deceleration = 34f;
        [SerializeField] private float turnBrakeAcceleration = 56f;
        [SerializeField] private float minWorldX = -34f;
        [SerializeField] private float maxWorldX = 28f;

        [Header("Light Hop Physics (Shoreline Baseline Preserved)")]
        [SerializeField] private float hopInitialVelocity = 5.4f;
        [SerializeField] private float hopGravity = 19.5f;

        [Header("References")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Animator animator;
        [SerializeField] private PixelSpriteAnimator pixelAnimator;
        [SerializeField] private PlayerMotionVfx2D motionVfx;
        [SerializeField] private Transform rodAttachmentPoint;

        [Header("7-Clip Secondary-Motion Sprite Suite")]
        [SerializeField] private Sprite[] idleFrames;
        [SerializeField] private Sprite[] walkFrames;
        [SerializeField] private Sprite[] runFrames;
        [SerializeField] private Sprite[] crouchFrames;
        [SerializeField] private Sprite[] jumpFrames;
        [SerializeField] private Sprite[] upgradeHealFrames;
        [SerializeField] private Sprite[] fishCastReelFrames;
        [SerializeField] private Sprite[] fishPullFrames;

        [Header("Interaction Events")]
        public UnityEvent onInteractTriggered;
        public UnityEvent onJournalToggleTriggered;
        public UnityEvent onInventoryToggleTriggered = new UnityEvent();

        private Rigidbody2D _rb;
        private Func<bool> _uiInputBlockChecker;

        private Sprite[] _castWhipSubClip;
        private Sprite[] _reelStruggleSubClip;

        private float _groundBaselineY = -1.5f;
        private float _moveInputX;
        private float _smoothedVelX;
        private bool _isRunning;
        private bool _wasRunning;
        private bool _isCrouching;
        private bool _movementLocked;
        private bool _isFishingPose;
        private bool _isFishingReeling;
        private bool _isFishingPulling;
        private float _fishingCastTimer;
        private bool _facingRight = true;

        // Hop state
        private bool _isHopping;
        private float _hopLiftY;
        private float _hopVelocityY;

        // Upgrade Heal Aura state
        private float _upgradeAuraTimer;
        private float _footstepDustTimer;
        private float _fatigueSpeedMultiplier = 1f;

        public void SetFatigueSpeedMultiplier(float multiplier)
        {
            _fatigueSpeedMultiplier = Mathf.Clamp(multiplier, 0.45f, 1f);
        }

        public bool FacingRight => _facingRight;
        public Transform RodAttachmentPoint => rodAttachmentPoint;

        public void SetUiBlockChecker(Func<bool> checker)
        {
            _uiInputBlockChecker = checker;
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.freezeRotation = true;
            _groundBaselineY = transform.position.y;

            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (pixelAnimator == null) pixelAnimator = GetComponentInChildren<PixelSpriteAnimator>();
            if (motionVfx == null) motionVfx = GetComponent<PlayerMotionVfx2D>();
            if (motionVfx == null) motionVfx = gameObject.AddComponent<PlayerMotionVfx2D>();
            motionVfx.Initialize(spriteRenderer, _groundBaselineY);

            BuildFishingSubClips();
        }

        private void BuildFishingSubClips()
        {
            if (fishCastReelFrames == null || fishCastReelFrames.Length == 0) return;

            if (fishCastReelFrames.Length >= 8)
            {
                _castWhipSubClip = new Sprite[4];
                _reelStruggleSubClip = new Sprite[4];
                Array.Copy(fishCastReelFrames, 0, _castWhipSubClip, 0, 4);
                Array.Copy(fishCastReelFrames, 4, _reelStruggleSubClip, 0, 4);
            }
            else
            {
                _castWhipSubClip = fishCastReelFrames;
                _reelStruggleSubClip = fishCastReelFrames;
            }
        }

        /// <summary>
        /// Plays the Merakintsugi-inspired Heal/Upgrade aura channeling animation + emerald-gold glow!
        /// </summary>
        public void PlayUpgradeHealAura()
        {
            if (_isFishingPose) return;

            const float duration = 0.82f;
            _upgradeAuraTimer = duration;
            motionVfx?.TriggerUpgradeAura(duration);

            if (pixelAnimator != null && upgradeHealFrames != null && upgradeHealFrames.Length > 0)
            {
                pixelAnimator.Play(upgradeHealFrames, 10f, false, true);
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            float dt = Time.deltaTime;
            bool uiBlocked = _uiInputBlockChecker != null && _uiInputBlockChecker.Invoke();

            if (kb.jKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)
            {
                onJournalToggleTriggered?.Invoke();
            }

            if (kb.iKey.wasPressedThisFrame || kb.bKey.wasPressedThisFrame)
            {
                onInventoryToggleTriggered?.Invoke();
            }

            if (!uiBlocked && kb.eKey.wasPressedThisFrame)
            {
                onInteractTriggered?.Invoke();
            }

            if (_upgradeAuraTimer > 0f)
            {
                _upgradeAuraTimer -= dt;
            }

            // Fishing Cast -> Reeling Loop state
            if (_movementLocked)
            {
                _moveInputX = 0f;
                _isRunning = false;
                _isCrouching = false;

                if (_isFishingPose)
                {
                    if (_fishingCastTimer > 0f)
                    {
                        _fishingCastTimer -= dt;
                        if (_fishingCastTimer <= 0f && !_isFishingPulling)
                        {
                            if (_isFishingReeling && _reelStruggleSubClip != null && _reelStruggleSubClip.Length > 0)
                            {
                                pixelAnimator?.Play(_reelStruggleSubClip, 10f, true);
                            }
                            else if (_castWhipSubClip != null && _castWhipSubClip.Length > 0)
                            {
                                // Hold cast-ready rod pose while waiting for a bite
                                pixelAnimator?.SetManualFrame(_castWhipSubClip, _castWhipSubClip.Length - 1);
                            }
                        }
                    }
                }
                else
                {
                    UpdateLocomotionAnimation(0f, false, false);
                }
                UpdateHopArc(dt);
                return;
            }

            if (uiBlocked)
            {
                _moveInputX = 0f;
                _isRunning = false;
                _isCrouching = false;
                UpdateHopArc(dt);
                UpdateLocomotionAnimation(Mathf.Abs(_smoothedVelX), false, false);
                return;
            }

            // Horizontal input
            float input = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input += 1f;

            // Cozy Crouch ([S] or [Down Arrow] when grounded)
            bool crouchHeld = !_isHopping && (kb.sKey.isPressed || kb.downArrowKey.isPressed);
            if (crouchHeld)
            {
                input = 0f;
            }

            // Expressive Light Hop ([Space] when grounded & not fishing)
            if (!_isHopping && kb.spaceKey.wasPressedThisFrame)
            {
                _isHopping = true;
                _isCrouching = false;
                _upgradeAuraTimer = 0f;
                _hopVelocityY = hopInitialVelocity;
                motionVfx?.SpawnDustBurst(new Vector3(transform.position.x, _groundBaselineY, 0f), _facingRight ? -0.6f : 0.6f, 3);
            }

            // Interrupt one-shot Upgrade Heal animation cleanly if the player starts running/walking
            if (Mathf.Abs(input) > 0.01f && _upgradeAuraTimer > 0f && _upgradeAuraTimer < 0.55f)
            {
                _upgradeAuraTimer = 0f;
            }

            _moveInputX = _upgradeAuraTimer > 0f ? 0f : input;
            _isCrouching = _upgradeAuraTimer <= 0f && crouchHeld;
            _isRunning = Mathf.Abs(_moveInputX) > 0.01f && kb.leftShiftKey.isPressed;

            // Sprint start & sharp turn dust puffs
            if (_isRunning && !_wasRunning && !_isHopping)
            {
                motionVfx?.SpawnDustBurst(new Vector3(transform.position.x, _groundBaselineY, 0f), -_moveInputX, 3);
            }
            else if (_isRunning && !_isHopping && Mathf.Abs(_smoothedVelX) > 3.2f && Mathf.Sign(_moveInputX) != Mathf.Sign(_smoothedVelX))
            {
                motionVfx?.SpawnDustBurst(new Vector3(transform.position.x, _groundBaselineY, 0f), Mathf.Sign(_smoothedVelX), 4);
            }

            if (_isRunning && !_isHopping)
            {
                _footstepDustTimer -= dt;
                if (_footstepDustTimer <= 0f)
                {
                    _footstepDustTimer = 0.24f;
                    motionVfx?.SpawnDustBurst(new Vector3(transform.position.x, _groundBaselineY, 0f), -_moveInputX * 0.5f, 1);
                }
            }
            _wasRunning = _isRunning;

            if (_moveInputX > 0.01f) SetFacing(true);
            else if (_moveInputX < -0.01f) SetFacing(false);

            UpdateHopArc(dt);
            UpdateLocomotionAnimation(Mathf.Abs(_moveInputX), _isRunning, _isCrouching);
        }

        private void UpdateHopArc(float dt)
        {
            if (!_isHopping)
            {
                motionVfx?.SetGroundAndLift(_groundBaselineY, 0f);
                return;
            }

            _hopLiftY += _hopVelocityY * dt;
            _hopVelocityY -= hopGravity * dt;

            if (_hopLiftY <= 0f)
            {
                _hopLiftY = 0f;
                _hopVelocityY = 0f;
                _isHopping = false;
                Vector3 landed = transform.position;
                landed.y = _groundBaselineY;
                transform.position = landed;
                motionVfx?.SetGroundAndLift(_groundBaselineY, 0f);
                motionVfx?.SpawnDustBurst(new Vector3(landed.x, _groundBaselineY, 0f), 0f, 3);
                return;
            }

            Vector3 p = transform.position;
            p.y = _groundBaselineY + _hopLiftY;
            transform.position = p;
            motionVfx?.SetGroundAndLift(_groundBaselineY, _hopLiftY);
        }

        private void FixedUpdate()
        {
            float maxSpd = (_movementLocked || _isCrouching || _upgradeAuraTimer > 0f)
                ? 0f
                : (_isRunning ? runSpeed : walkSpeed) * _fatigueSpeedMultiplier;
            float desiredVelX = _moveInputX * maxSpd;

            float rate;
            if (Mathf.Abs(desiredVelX) < 0.01f)
            {
                rate = deceleration;
            }
            else if (Mathf.Abs(_smoothedVelX) > 0.5f && Mathf.Sign(desiredVelX) != Mathf.Sign(_smoothedVelX))
            {
                rate = turnBrakeAcceleration;
            }
            else
            {
                rate = acceleration;
            }

            _smoothedVelX = Mathf.MoveTowards(_smoothedVelX, desiredVelX, rate * Time.fixedDeltaTime);

            Vector2 vel = _rb.linearVelocity;
            vel.x = _smoothedVelX;
            vel.y = 0f;
            _rb.linearVelocity = vel;

            Vector3 pos = transform.position;
            pos.y = _groundBaselineY + _hopLiftY;
            if (pos.x < minWorldX || pos.x > maxWorldX)
            {
                pos.x = Mathf.Clamp(pos.x, minWorldX, maxWorldX);
                _smoothedVelX = 0f;
                _rb.linearVelocity = Vector2.zero;
            }
            transform.position = pos;
        }

        public void SetFishingLock(bool locked, bool facePierRight = true)
        {
            _movementLocked = locked;
            _isFishingPose = locked;
            _isFishingReeling = false;
            _isFishingPulling = false;
            _smoothedVelX = 0f;
            _isCrouching = false;
            _upgradeAuraTimer = 0f;

            if (_isHopping)
            {
                _isHopping = false;
                _hopLiftY = 0f;
                _hopVelocityY = 0f;
                Vector3 p = transform.position;
                p.y = _groundBaselineY;
                transform.position = p;
                motionVfx?.SetGroundAndLift(_groundBaselineY, 0f);
            }

            if (locked)
            {
                SetFacing(facePierRight);
                if (_castWhipSubClip == null) BuildFishingSubClips();
                if (pixelAnimator != null && _castWhipSubClip != null && _castWhipSubClip.Length > 0)
                {
                    _fishingCastTimer = 0.34f; // 4 frames @ ~12 FPS -> holds ready rod pose until bite!
                    pixelAnimator.Play(_castWhipSubClip, 12f, false, true);
                }
            }
            else
            {
                _fishingCastTimer = 0f;
                UpdateLocomotionAnimation(0f, false, false);
            }
        }

        public void SetFishingReeling(bool reeling)
        {
            _isFishingReeling = reeling;
            if (!reeling) return;
            _isFishingPulling = false;
            if (_reelStruggleSubClip == null) BuildFishingSubClips();
            if (pixelAnimator != null && _reelStruggleSubClip != null && _reelStruggleSubClip.Length > 0)
            {
                _fishingCastTimer = 0f;
                pixelAnimator.Play(_reelStruggleSubClip, 10f, true);
            }
        }

        public void SetFishPullFrame(int frameIndex)
        {
            _isFishingPulling = true;
            _fishingCastTimer = 0f;
            if (pixelAnimator != null && fishPullFrames != null && fishPullFrames.Length > 0)
            {
                int clamped = Mathf.Clamp(frameIndex, 0, fishPullFrames.Length - 1);
                pixelAnimator.SetManualFrame(fishPullFrames, clamped);
            }
        }

        public void SetFacing(bool right)
        {
            _facingRight = right;
            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = !right;
            }
        }

        private void UpdateLocomotionAnimation(float inputMag, bool running, bool crouching)
        {
            if (pixelAnimator == null) return;

            // Priority 1: Upgrade Heal Aura one-shot
            if (_upgradeAuraTimer > 0f && upgradeHealFrames != null && upgradeHealFrames.Length > 0)
            {
                return;
            }

            // Priority 2: Light Hop airborne phases mapped across 6 frames
            if (_isHopping && jumpFrames != null && jumpFrames.Length > 0)
            {
                int frameIdx;
                if (_hopVelocityY > hopInitialVelocity * 0.65f) frameIdx = 0;
                else if (_hopVelocityY > hopInitialVelocity * 0.20f) frameIdx = 1;
                else if (_hopVelocityY > -hopInitialVelocity * 0.20f) frameIdx = Mathf.Min(3, jumpFrames.Length - 1);
                else if (_hopVelocityY > -hopInitialVelocity * 0.70f) frameIdx = Mathf.Min(4, jumpFrames.Length - 1);
                else frameIdx = jumpFrames.Length - 1;

                pixelAnimator.SetManualFrame(jumpFrames, frameIdx);
                return;
            }

            // Priority 3: Cozy Crouch
            if (crouching && crouchFrames != null && crouchFrames.Length > 0)
            {
                pixelAnimator.Play(crouchFrames, 7f, true);
                return;
            }

            // Priority 4: Panicked Run / Timid Walk / Scared Idle
            bool moving = inputMag > 0.01f || Mathf.Abs(_smoothedVelX) > 0.35f;
            if (moving && running && runFrames != null && runFrames.Length > 0)
            {
                pixelAnimator.Play(runFrames, 15f, true);
            }
            else if (moving && walkFrames != null && walkFrames.Length > 0)
            {
                pixelAnimator.Play(walkFrames, 8.5f, true);
            }
            else if (idleFrames != null && idleFrames.Length > 0)
            {
                pixelAnimator.Play(idleFrames, 7.0f, true);
            }
        }
    }
}
