using System;
using System.Collections.Generic;
using UnityEngine;
using StrandedAngler.Customization;
using StrandedAngler.Data;
using StrandedAngler.Player;

namespace StrandedAngler.Fishing
{
    /// <summary>
    /// Renders the live fishing line from the angler's moving rod tip, a floating pixel bobber,
    /// lake surface splashes, and the full hooked-fish rod-pull animation:
    ///   - WaitingForBite: line arcs from rod tip to bobbing red-white bobber on the water
    ///   - ReelingFocusBar: taut vibrating line tracking the fighting fish + splashes
    ///   - PullingCatch: as the player pulls the rod upward (Player_FishPull_4f), the caught fish
    ///     bursts out of the lake attached by its mouth to the hook/line, arcs up with the rod,
    ///     and dangles/flops in front of the angler!
    ///   - Keep / Release finish: fish zips into the angler's hands (Keep) or arcs back into the lake (Release).
    /// </summary>
    public class FishingCatchVisual2D : MonoBehaviour
    {
        [Serializable]
        public struct FishSpriteEntry
        {
            public string speciesId;
            public Sprite sprite;
        }

        [Serializable]
        public struct RodSkinSpriteEntry
        {
            public string skinId;
            public Sprite sprite;
        }

        [Header("References")]
        [SerializeField] private PlayerController2D playerController;
        [SerializeField] private FishingMinigameController fishingController;
        [SerializeField] private CustomizationManager customizationManager;

        [Header("Sprites")]
        [SerializeField] private Sprite bobberSprite;
        [SerializeField] private FishSpriteEntry[] fishSprites;
        [SerializeField] private Sprite[] tierRodSprites;          // 0=Driftwood, 1=Willow, 2=Ironwood, 3=Abyssal
        [SerializeField] private RodSkinSpriteEntry[] rodSkinSprites; // Cosmetic attachable skins

        [Header("World Geometry")]
        [SerializeField] private float waterSurfaceY = -2.25f;
        [SerializeField] private float castDistanceX = 3.6f;
        [SerializeField] private float rodTipDistance = 1.92f; // Handle pivot -> tip length (112x36 @ 46 PPU)

        private const int LineSegments = 14;

        private LineRenderer _lineRenderer;
        private SpriteRenderer _bobberRenderer;
        private SpriteRenderer _hookedFishRenderer;
        private SpriteRenderer _heldFishRenderer;
        private SpriteRenderer _activeRodRenderer;
        private Sprite _dropletSprite;
        private float _heldFishScale = 1f;
        private float _castElapsed;
        private bool _isRodEquipped = true;

        private FishingMinigameController.FishingState _state = FishingMinigameController.FishingState.Idle;
        private float _fishBarPos01 = 0.5f;
        private float _pullProgress01;
        private float _splashCooldown;
        private float _time;

        private FishSpeciesData _activeSpecies;
        private float _fishScale = 1f;
        private Vector3 _pullStartWaterPos;
        private Vector3 _lastFishWorldPos;

        // Finish-out animation (Keep = zip to angler, Release = splash back into lake)
        private bool _isPlayingExitAnim;
        private bool _exitIsRelease;
        private float _exitTimer;
        private const float ExitDuration = 0.48f;
        private Vector3 _exitStartPos;
        private Vector3 _exitEndPos;

        private class WaterDroplet
        {
            public GameObject go;
            public SpriteRenderer sr;
            public Vector3 vel;
            public float life;
            public float maxLife;
        }

        private readonly List<WaterDroplet> _droplets = new List<WaterDroplet>();

        // Exact pixel-matched local rod-tip offsets (128x128 @ 44 PPU, BottomCenter pivot)
        private static readonly Vector2 WaitRodTipLocal = new Vector2(1.23f, 1.55f);
        private static readonly Vector2 ReelRodTipLocal = new Vector2(1.23f, 1.32f);
        private static readonly Vector2[] PullRodTipLocal =
        {
            new Vector2(1.18f, 1.68f), // Frame 0: bracing low starting yank
            new Vector2(1.00f, 2.23f), // Frame 1: pulling rod up 45 deg
            new Vector2(0.64f, 2.59f), // Frame 2: rod yanked high overhead
            new Vector2(0.86f, 2.41f)  // Frame 3: holding rod high displaying catch
        };

        private void Awake()
        {
            if (playerController == null) playerController = FindAnyObjectByType<PlayerController2D>();
            if (fishingController == null) fishingController = FindAnyObjectByType<FishingMinigameController>();
            if (customizationManager == null) customizationManager = FindAnyObjectByType<CustomizationManager>();

            EnsureVisualObjects();
        }

        private void OnEnable()
        {
            if (fishingController != null)
            {
                fishingController.onStateChanged.AddListener(HandleFishingStateChanged);
                fishingController.onBarUpdated.AddListener(HandleBarUpdated);
                fishingController.onFishPullStarted.AddListener(HandleFishPullStarted);
            }
        }

        private void OnDisable()
        {
            if (fishingController != null)
            {
                fishingController.onStateChanged.RemoveListener(HandleFishingStateChanged);
                fishingController.onBarUpdated.RemoveListener(HandleBarUpdated);
                fishingController.onFishPullStarted.RemoveListener(HandleFishPullStarted);
            }
        }

        public Sprite GetTierRodSprite(int tierIndex)
        {
            if (tierRodSprites == null || tierRodSprites.Length == 0) return null;
            return tierRodSprites[Mathf.Clamp(tierIndex, 0, tierRodSprites.Length - 1)];
        }

        public Sprite GetCosmeticRodSkinSprite(string skinId)
        {
            if (rodSkinSprites == null || string.IsNullOrEmpty(skinId)) return null;
            for (int i = 0; i < rodSkinSprites.Length; i++)
            {
                if (string.Equals(rodSkinSprites[i].skinId, skinId, StringComparison.OrdinalIgnoreCase) &&
                    rodSkinSprites[i].sprite != null)
                {
                    return rodSkinSprites[i].sprite;
                }
            }
            return null;
        }

        public Sprite GetActiveRodVisualSprite()
        {
            if (customizationManager == null) customizationManager = FindAnyObjectByType<CustomizationManager>();
            if (customizationManager != null)
            {
                string skinId = customizationManager.EquippedRodSkinId;
                if (!string.IsNullOrEmpty(skinId))
                {
                    Sprite skinSp = GetCosmeticRodSkinSprite(skinId);
                    if (skinSp != null) return skinSp;
                }
                return GetTierRodSprite(customizationManager.ActiveRodIndex);
            }
            return GetTierRodSprite(0);
        }

        private Color GetActiveFishingLineColor()
        {
            if (customizationManager == null) return new Color(0.76f, 0.92f, 1.0f, 0.95f);

            RodSkinDefinition skin = customizationManager.EquippedRodSkin;
            if (skin != null && !string.IsNullOrEmpty(skin.lineColorHex) &&
                ColorUtility.TryParseHtmlString(skin.lineColorHex, out Color skinCol))
            {
                skinCol.a = 0.95f;
                return skinCol;
            }

            switch (customizationManager.ActiveRodIndex)
            {
                case 0:  return new Color(0.86f, 0.82f, 0.72f, 0.90f); // Driftwood natural twine
                case 1:  return new Color(0.86f, 0.96f, 0.88f, 0.94f); // Willow silky line
                case 2:  return new Color(0.72f, 0.88f, 1.00f, 0.95f); // Ironwood braided line
                default: return new Color(0.46f, 1.00f, 0.78f, 0.98f); // Abyssal glowing emerald line
            }
        }

        public Sprite GetSpriteForSpecies(string speciesId)
        {
            if (fishSprites == null || string.IsNullOrEmpty(speciesId)) return null;
            for (int i = 0; i < fishSprites.Length; i++)
            {
                if (string.Equals(fishSprites[i].speciesId, speciesId, StringComparison.OrdinalIgnoreCase) &&
                    fishSprites[i].sprite != null)
                {
                    return fishSprites[i].sprite;
                }
            }
            return fishSprites.Length > 0 ? fishSprites[0].sprite : null;
        }

        /// <summary>
        /// Called when the player chooses Keep or Release on the Catch Decision Card.
        /// </summary>
        public void PlayCatchResolutionVisual(bool releasedToLake)
        {
            if (_hookedFishRenderer == null || !_hookedFishRenderer.gameObject.activeSelf) return;

            _isPlayingExitAnim = true;
            _exitIsRelease = releasedToLake;
            _exitTimer = 0f;
            _exitStartPos = _hookedFishRenderer.transform.position;

            Vector3 pPos = playerController != null ? playerController.transform.position : transform.position;
            float dir = (playerController == null || playerController.FacingRight) ? 1f : -1f;

            if (releasedToLake)
            {
                _exitEndPos = new Vector3(pPos.x + dir * (castDistanceX + 0.6f), waterSurfaceY - 0.35f, -0.35f);
            }
            else
            {
                _exitEndPos = new Vector3(pPos.x + dir * 0.25f, pPos.y + 0.95f, -0.35f);
            }

            if (_lineRenderer != null) _lineRenderer.enabled = false;
        }

        public void SetRodEquipped(bool equipped)
        {
            _isRodEquipped = equipped;
            if (!_isRodEquipped && _state == FishingMinigameController.FishingState.Idle && _activeRodRenderer != null)
            {
                _activeRodRenderer.enabled = false;
            }
        }

        public void SetHeldFish(string speciesId, float weightKg)
        {
            EnsureVisualObjects();
            if (_heldFishRenderer == null) return;

            Sprite sp = GetSpriteForSpecies(speciesId);
            if (sp == null)
            {
                _heldFishRenderer.gameObject.SetActive(false);
                return;
            }

            _heldFishRenderer.sprite = sp;
            _heldFishScale = Mathf.Clamp(0.68f + Mathf.Sqrt(Mathf.Max(0.2f, weightKg)) * 0.13f, 0.72f, 1.25f);
            _heldFishRenderer.transform.localScale = Vector3.one * _heldFishScale;
            _heldFishRenderer.color = Color.white;
            _heldFishRenderer.gameObject.SetActive(true);
        }

        public void ClearHeldFish()
        {
            if (_heldFishRenderer != null)
            {
                _heldFishRenderer.gameObject.SetActive(false);
            }
        }

        private void EnsureVisualObjects()
        {
            if (_dropletSprite == null)
            {
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.filterMode = FilterMode.Point;
                Color[] cols = { Color.white, Color.white, Color.white, Color.white };
                tex.SetPixels(cols);
                tex.Apply();
                _dropletSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 28f);
            }

            if (_lineRenderer == null)
            {
                GameObject lineGo = new GameObject("FishingLine_Live");
                lineGo.transform.SetParent(transform, false);
                _lineRenderer = lineGo.AddComponent<LineRenderer>();
                _lineRenderer.positionCount = LineSegments;
                _lineRenderer.startWidth = 0.042f;
                _lineRenderer.endWidth = 0.032f;
                _lineRenderer.useWorldSpace = true;
                _lineRenderer.numCapVertices = 2;
                _lineRenderer.sortingOrder = 5;
                Shader sh = Shader.Find("Sprites/Default");
                if (sh != null) _lineRenderer.material = new Material(sh);
                _lineRenderer.startColor = new Color(0.84f, 0.95f, 1.0f, 0.92f);
                _lineRenderer.endColor = new Color(0.62f, 0.88f, 1.0f, 0.95f);
                _lineRenderer.enabled = false;
            }

            if (_bobberRenderer == null)
            {
                GameObject bobGo = new GameObject("FishingBobber_Live");
                bobGo.transform.SetParent(transform, false);
                _bobberRenderer = bobGo.AddComponent<SpriteRenderer>();
                _bobberRenderer.sprite = bobberSprite;
                _bobberRenderer.sortingOrder = 6;
                bobGo.SetActive(false);
            }

            if (_hookedFishRenderer == null)
            {
                GameObject fishGo = new GameObject("HookedFish_Live");
                fishGo.transform.SetParent(transform, false);
                _hookedFishRenderer = fishGo.AddComponent<SpriteRenderer>();
                _hookedFishRenderer.sortingOrder = 7;
                fishGo.SetActive(false);
            }

            if (_heldFishRenderer == null)
            {
                GameObject heldGo = new GameObject("HeldFish_Live");
                heldGo.transform.SetParent(transform, false);
                _heldFishRenderer = heldGo.AddComponent<SpriteRenderer>();
                _heldFishRenderer.sortingOrder = 6;
                heldGo.SetActive(false);
            }

            if (_activeRodRenderer == null)
            {
                GameObject rodGo = new GameObject("EquippedRod_Live");
                rodGo.transform.SetParent(transform, false);
                _activeRodRenderer = rodGo.AddComponent<SpriteRenderer>();
                _activeRodRenderer.sortingOrder = 4;
                rodGo.SetActive(true);
            }
        }

        private void HandleFishingStateChanged(FishingMinigameController.FishingState next)
        {
            EnsureVisualObjects();
            _state = next;

            if (next == FishingMinigameController.FishingState.WaitingForBite)
            {
                _isPlayingExitAnim = false;
                _activeSpecies = null;
                _castElapsed = 0f;
                if (_hookedFishRenderer != null) _hookedFishRenderer.gameObject.SetActive(false);
                if (_bobberRenderer != null)
                {
                    if (_bobberRenderer.sprite == null) _bobberRenderer.sprite = bobberSprite;
                    _bobberRenderer.gameObject.SetActive(true);
                }
                if (_lineRenderer != null) _lineRenderer.enabled = true;

                // Small plop splash where the bobber lands
                Vector3 plopPos = GetWaterHookWorldPos(0.5f);
                SpawnSplashBurst(plopPos, 5, 1.8f);
            }
            else if (next == FishingMinigameController.FishingState.ReelingFocusBar)
            {
                _isPlayingExitAnim = false;
                if (_bobberRenderer != null) _bobberRenderer.gameObject.SetActive(true);
                if (_lineRenderer != null) _lineRenderer.enabled = true;
                SpawnSplashBurst(GetWaterHookWorldPos(_fishBarPos01), 8, 2.8f);
            }
            else if (next == FishingMinigameController.FishingState.Idle)
            {
                if (_lineRenderer != null) _lineRenderer.enabled = false;
                if (_bobberRenderer != null) _bobberRenderer.gameObject.SetActive(false);
                if (!_isPlayingExitAnim && _hookedFishRenderer != null)
                {
                    _hookedFishRenderer.gameObject.SetActive(false);
                }
            }
        }

        private void HandleBarUpdated(float barCenter, float barWidth, float fishPos, float catchProgress)
        {
            _fishBarPos01 = fishPos;
        }

        private void HandleFishPullStarted(FishSpeciesData species, CaughtFishRecord record)
        {
            EnsureVisualObjects();
            _activeSpecies = species;
            _pullProgress01 = 0f;
            _isPlayingExitAnim = false;

            if (_bobberRenderer != null) _bobberRenderer.gameObject.SetActive(false);
            if (_lineRenderer != null) _lineRenderer.enabled = true;

            Sprite sp = species != null ? GetSpriteForSpecies(species.id) : null;
            if (_hookedFishRenderer != null && sp != null)
            {
                _hookedFishRenderer.sprite = sp;
                float weight = record != null ? record.weightKg : 1.5f;
                _fishScale = Mathf.Clamp(0.82f + Mathf.Sqrt(Mathf.Max(0.2f, weight)) * 0.16f, 0.85f, 1.48f);
                _hookedFishRenderer.transform.localScale = Vector3.one * _fishScale;
                _hookedFishRenderer.color = Color.white;
                _hookedFishRenderer.gameObject.SetActive(true);
            }

            _pullStartWaterPos = GetWaterHookWorldPos(_fishBarPos01) + new Vector3(0f, -0.32f, 0f);
            _lastFishWorldPos = _pullStartWaterPos;

            // Big dramatic splash as the fish breaks out of the lake!
            SpawnSplashBurst(new Vector3(_pullStartWaterPos.x, waterSurfaceY, -0.35f), 14, 4.1f);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            _time += dt;

            UpdateDroplets(dt);
            UpdateHeldFishVisual();

            // Show equipped fishing rod in hand during idle/walk ONLY when equipped; hide cleanly when unequipped!
            if (_state == FishingMinigameController.FishingState.Idle)
            {
                UpdateIdleEquippedRodVisual();
            }

            if (_isPlayingExitAnim)
            {
                UpdateExitAnimation(dt);
                return;
            }

            if (playerController == null) return;

            if (_state == FishingMinigameController.FishingState.WaitingForBite)
            {
                _castElapsed += dt;
                float castT = Mathf.Clamp01(_castElapsed / 0.34f);
                float rodAngle = castT < 0.45f
                    ? Mathf.Lerp(122f, 64f, castT / 0.45f)
                    : Mathf.Lerp(64f, 18f, (castT - 0.45f) / 0.55f);
                Vector3 tip = PositionActiveRodInHand(new Vector2(0.32f, 1.06f), rodAngle);

                Vector3 waterPos = GetWaterHookWorldPos(0.5f);
                float bobY = Mathf.Sin(_time * 3.4f) * 0.06f;
                Vector3 bobPos = new Vector3(waterPos.x, waterSurfaceY + bobY, -0.32f);

                if (_bobberRenderer != null)
                {
                    _bobberRenderer.transform.position = bobPos;
                    _bobberRenderer.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_time * 2.5f) * 8f);
                }

                UpdateFishingLine(tip, bobPos + new Vector3(0f, 0.12f, 0f), sagAmount: 0.34f, vibrateAmp: 0f);
            }
            else if (_state == FishingMinigameController.FishingState.ReelingFocusBar)
            {
                // Rod flexes & tugs dynamically as the fish fights!
                float tugDeg = Mathf.Sin(_time * 22f) * 7.5f;
                Vector3 tip = PositionActiveRodInHand(new Vector2(0.28f, 1.04f), 14f + tugDeg);

                Vector3 waterPos = GetWaterHookWorldPos(_fishBarPos01);
                float plungeY = -0.08f + Mathf.Sin(_time * 18f) * 0.07f;
                Vector3 hookPos = new Vector3(waterPos.x, waterSurfaceY + plungeY, -0.32f);

                if (_bobberRenderer != null)
                {
                    _bobberRenderer.transform.position = hookPos;
                    _bobberRenderer.transform.rotation = Quaternion.Euler(0f, 0f, -22f + Mathf.Sin(_time * 24f) * 16f);
                }

                UpdateFishingLine(tip, hookPos, sagAmount: 0.04f, vibrateAmp: 0.032f);

                _splashCooldown -= dt;
                if (_splashCooldown <= 0f)
                {
                    _splashCooldown = 0.22f;
                    SpawnSplashBurst(new Vector3(hookPos.x, waterSurfaceY, -0.35f), 3, 2.2f);
                }
            }
            else if (_state == FishingMinigameController.FishingState.PullingCatch)
            {
                _pullProgress01 = fishingController != null
                    ? fishingController.PullAnimationProgress01
                    : Mathf.Clamp01(_pullProgress01 + dt * 0.85f);

                // Drive player's rod-pull frame 0 -> 1 -> 2 -> 3 in exact sync!
                int pullFrame = GetPullFrameForProgress(_pullProgress01);
                playerController.SetFishPullFrame(pullFrame);

                // Swing the actual equipped rod sprite smoothly HIGH UP as she pulls the fish out!
                float pullAngle = EvaluatePullRodAngle(_pullProgress01);
                Vector2 handLocal = Vector2.Lerp(new Vector2(0.24f, 1.08f), new Vector2(0.06f, 1.32f), Mathf.Clamp01(_pullProgress01 / 0.78f));
                Vector3 tip = PositionActiveRodInHand(handLocal, pullAngle);

                // Target hanging point directly below the raised rod tip!
                float dir = playerController.FacingRight ? 1f : -1f;
                Vector3 hangPos = tip + new Vector3(dir * 0.08f, -0.82f, -0.05f);

                // Smooth sweeping arc from underwater up onto the raised rod line!
                float arcT = EaseOutCubic(Mathf.Clamp01(_pullProgress01 / 0.78f));
                Vector3 fishPos = Vector3.Lerp(_pullStartWaterPos, hangPos, arcT);
                fishPos.y += Mathf.Sin(arcT * Mathf.PI) * 1.15f;

                float dangleWeight = Mathf.Clamp01((_pullProgress01 - 0.55f) / 0.45f);
                float swayX = Mathf.Sin(_time * 8.5f) * 0.14f * dangleWeight;
                fishPos.x += swayX;
                fishPos.z = -0.35f;

                PositionAndWiggleFish(fishPos, tip, arcT, intenseWiggle: true);
                UpdateFishingLine(tip, fishPos, sagAmount: 0.02f, vibrateAmp: (1f - dangleWeight) * 0.025f);

                _splashCooldown -= dt;
                if (_splashCooldown <= 0f && _pullProgress01 < 0.82f)
                {
                    _splashCooldown = 0.09f;
                    SpawnSplashBurst(fishPos + new Vector3(0f, -0.25f, 0f), 2, 1.3f);
                }
            }
            else if (_state == FishingMinigameController.FishingState.DecisionPrompt)
            {
                // Keep holding the rod high with the caught fish still hooked & flopping on the line!
                playerController.SetFishPullFrame(3);
                Vector3 tip = PositionActiveRodInHand(new Vector2(0.14f, 1.24f), 62f);
                float dir = playerController.FacingRight ? 1f : -1f;

                float sway = Mathf.Sin(_time * 5.2f) * 0.12f;
                Vector3 fishPos = tip + new Vector3(dir * 0.06f + sway, -0.86f + Mathf.Abs(sway) * 0.15f, -0.05f);
                fishPos.z = -0.35f;

                PositionAndWiggleFish(fishPos, tip, arcT: 1f, intenseWiggle: false);
                UpdateFishingLine(tip, fishPos, sagAmount: 0.01f, vibrateAmp: 0f);
            }
        }

        private void UpdateIdleEquippedRodVisual()
        {
            if (_activeRodRenderer == null || playerController == null) return;

            if (!_isRodEquipped)
            {
                _activeRodRenderer.enabled = false;
                return;
            }

            Sprite sp = GetActiveRodVisualSprite();
            if (sp == null)
            {
                _activeRodRenderer.enabled = false;
                return;
            }

            _activeRodRenderer.enabled = true;
            _activeRodRenderer.sprite = sp;
            _activeRodRenderer.sortingOrder = 4; // visibly held out in her hands while equipped!

            Vector3 pPos = playerController.transform.position;
            float dir = playerController.FacingRight ? 1f : -1f;
            float bob = Mathf.Sin(_time * 3.8f) * 0.03f;
            float sway = Mathf.Sin(_time * 2.6f) * 3.5f;

            _activeRodRenderer.transform.position = new Vector3(pPos.x + dir * 0.24f, pPos.y + 1.00f + bob, -0.26f);
            _activeRodRenderer.flipY = dir < 0f;
            float holdAngle = dir > 0f ? (26f + sway) : (154f - sway);
            _activeRodRenderer.transform.rotation = Quaternion.Euler(0f, 0f, holdAngle);
            _activeRodRenderer.transform.localScale = Vector3.one * 0.92f;
        }

        private Vector3 PositionActiveRodInHand(Vector2 localHand, float elevationDeg)
        {
            Vector3 pPos = playerController != null ? playerController.transform.position : transform.position;
            float dir = (playerController == null || playerController.FacingRight) ? 1f : -1f;
            Vector3 handWorld = new Vector3(pPos.x + localHand.x * dir, pPos.y + localHand.y, -0.28f);

            float worldAngle = dir > 0f ? elevationDeg : (180f - elevationDeg);

            if (_activeRodRenderer != null)
            {
                Sprite sp = GetActiveRodVisualSprite();
                _activeRodRenderer.sprite = sp;
                _activeRodRenderer.enabled = sp != null;
                _activeRodRenderer.sortingOrder = 4; // clearly visible gripped in front of her body!
                _activeRodRenderer.transform.position = handWorld;
                _activeRodRenderer.flipY = dir < 0f;
                _activeRodRenderer.transform.rotation = Quaternion.Euler(0f, 0f, worldAngle);
                _activeRodRenderer.transform.localScale = Vector3.one;
            }

            float rad = worldAngle * Mathf.Deg2Rad;
            return handWorld + new Vector3(Mathf.Cos(rad) * rodTipDistance, Mathf.Sin(rad) * rodTipDistance, -0.02f);
        }

        private static float EvaluatePullRodAngle(float p)
        {
            if (p < 0.22f) return Mathf.Lerp(16f, 44f, p / 0.22f);
            if (p < 0.65f) return Mathf.Lerp(44f, 76f, (p - 0.22f) / 0.43f);
            return Mathf.Lerp(76f, 62f, (p - 0.65f) / 0.35f);
        }

        private void UpdateHeldFishVisual()
        {
            if (_heldFishRenderer == null || !_heldFishRenderer.gameObject.activeSelf || playerController == null)
                return;

            // Hide temporarily while actively fishing
            if (_state != FishingMinigameController.FishingState.Idle)
            {
                _heldFishRenderer.enabled = false;
                return;
            }

            _heldFishRenderer.enabled = true;
            Vector3 pPos = playerController.transform.position;
            float dir = playerController.FacingRight ? 1f : -1f;

            // Carried gently in front of the angler's hands, bobbing slightly with her timid stride!
            float bob = Mathf.Sin(_time * 4.5f) * 0.05f;
            float tilt = Mathf.Sin(_time * 3.6f) * 8f;
            _heldFishRenderer.transform.position = new Vector3(pPos.x + dir * 0.56f, pPos.y + 1.12f + bob, -0.34f);
            _heldFishRenderer.flipY = dir < 0f;
            _heldFishRenderer.transform.rotation = Quaternion.Euler(0f, 0f, (dir > 0f ? 28f : 152f) + tilt);
            _heldFishRenderer.transform.localScale = Vector3.one * _heldFishScale;
        }

        private void PositionAndWiggleFish(Vector3 fishMouthPos, Vector3 rodTipPos, float arcT, bool intenseWiggle)
        {
            if (_hookedFishRenderer == null) return;

            _lastFishWorldPos = fishMouthPos;
            _hookedFishRenderer.transform.position = fishMouthPos;

            // Fish sprites face RIGHT with pivot at mouth (0.90, 0.47):
            // Rotating by +90 deg ALWAYS points the mouth UP toward the fishing line so the body hangs straight DOWN!
            float dir = (playerController == null || playerController.FacingRight) ? 1f : -1f;
            float baseHangAngle = 90f;
            float launchAngle = dir > 0f ? 132f : 48f; // mouth leads up toward the angler as it bursts out of water!
            float arcAngle = Mathf.Lerp(launchAngle, baseHangAngle, arcT);

            float wiggleFreq = intenseWiggle ? 24f : 13f;
            float wiggleAmp = intenseWiggle ? 22f : 12f;
            float flop = Mathf.Sin(_time * wiggleFreq) * wiggleAmp;

            _hookedFishRenderer.flipY = dir < 0f;
            _hookedFishRenderer.transform.rotation = Quaternion.Euler(0f, 0f, arcAngle + flop);

            // Lively squash-and-stretch flop!
            float flopSquash = 1f + Mathf.Sin(_time * wiggleFreq * 1.1f) * (intenseWiggle ? 0.09f : 0.045f);
            _hookedFishRenderer.transform.localScale = new Vector3(_fishScale * flopSquash, _fishScale / flopSquash, 1f);
        }

        private void UpdateExitAnimation(float dt)
        {
            _exitTimer += dt;
            float t = Mathf.Clamp01(_exitTimer / ExitDuration);
            float ease = EaseOutCubic(t);

            if (_hookedFishRenderer != null)
            {
                Vector3 pos = Vector3.Lerp(_exitStartPos, _exitEndPos, ease);
                pos.y += Mathf.Sin(t * Mathf.PI) * (_exitIsRelease ? 1.45f : 0.65f);
                _hookedFishRenderer.transform.position = pos;

                float spin = _exitIsRelease ? Mathf.Lerp(90f, -55f, ease) : Mathf.Lerp(90f, 180f, ease);
                _hookedFishRenderer.transform.rotation = Quaternion.Euler(0f, 0f, spin);

                float scaleMult = _exitIsRelease ? 1f : Mathf.Lerp(1f, 0.15f, ease);
                _hookedFishRenderer.transform.localScale = Vector3.one * (_fishScale * scaleMult);
            }

            if (t >= 1f)
            {
                if (_exitIsRelease)
                {
                    SpawnSplashBurst(new Vector3(_exitEndPos.x, waterSurfaceY, -0.35f), 10, 3.0f);
                }
                _isPlayingExitAnim = false;
                if (_hookedFishRenderer != null) _hookedFishRenderer.gameObject.SetActive(false);
            }
        }

        private static int GetPullFrameForProgress(float p)
        {
            if (p < 0.16f) return 0;
            if (p < 0.44f) return 1;
            if (p < 0.76f) return 2;
            return 3;
        }

        private static Vector2 GetSmoothedPullRodTipLocal(float p)
        {
            float scaled = Mathf.Clamp01(p / 0.85f) * (PullRodTipLocal.Length - 1);
            int i0 = Mathf.FloorToInt(scaled);
            int i1 = Mathf.Min(PullRodTipLocal.Length - 1, i0 + 1);
            float frac = scaled - i0;
            return Vector2.Lerp(PullRodTipLocal[i0], PullRodTipLocal[i1], frac);
        }

        private Vector3 GetRodTipWorldPos(Vector2 localTip)
        {
            Vector3 pPos = playerController != null ? playerController.transform.position : transform.position;
            float dir = (playerController == null || playerController.FacingRight) ? 1f : -1f;
            return new Vector3(pPos.x + localTip.x * dir, pPos.y + localTip.y, -0.30f);
        }

        private Vector3 GetWaterHookWorldPos(float fishPos01)
        {
            Vector3 pPos = playerController != null ? playerController.transform.position : transform.position;
            float dir = (playerController == null || playerController.FacingRight) ? 1f : -1f;
            float spread = (fishPos01 - 0.5f) * 2.1f;
            return new Vector3(pPos.x + dir * (castDistanceX + spread), waterSurfaceY, -0.32f);
        }

        private void UpdateFishingLine(Vector3 start, Vector3 end, float sagAmount, float vibrateAmp)
        {
            if (_lineRenderer == null) return;
            _lineRenderer.enabled = true;
            Color lineCol = GetActiveFishingLineColor();
            _lineRenderer.startColor = Color.Lerp(lineCol, Color.white, 0.25f);
            _lineRenderer.endColor = lineCol;
            for (int i = 0; i < LineSegments; i++)
            {
                float t = i / (float)(LineSegments - 1);
                Vector3 pt = Vector3.Lerp(start, end, t);
                float parabola = 4f * t * (1f - t);
                pt.y -= sagAmount * parabola;
                if (vibrateAmp > 0f)
                {
                    pt.x += Mathf.Sin(_time * 42f + t * 9f) * vibrateAmp * parabola;
                }
                pt.z = -0.31f;
                _lineRenderer.SetPosition(i, pt);
            }
        }

        private void SpawnSplashBurst(Vector3 origin, int count, float speed)
        {
            EnsureVisualObjects();
            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject("SplashDrop");
                go.transform.SetParent(transform, false);
                go.transform.position = origin + new Vector3(UnityEngine.Random.Range(-0.22f, 0.22f), 0f, 0f);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _dropletSprite;
                sr.color = new Color(0.76f, 0.94f, 1f, 0.95f);
                sr.sortingOrder = 8;
                float s = UnityEngine.Random.Range(0.7f, 1.45f);
                go.transform.localScale = Vector3.one * s;

                float angle = UnityEngine.Random.Range(38f, 142f) * Mathf.Deg2Rad;
                float spd = speed * UnityEngine.Random.Range(0.65f, 1.25f);
                _droplets.Add(new WaterDroplet
                {
                    go = go,
                    sr = sr,
                    vel = new Vector3(Mathf.Cos(angle) * spd * 0.7f, Mathf.Sin(angle) * spd, 0f),
                    life = 0f,
                    maxLife = UnityEngine.Random.Range(0.32f, 0.56f)
                });
            }
        }

        private void UpdateDroplets(float dt)
        {
            for (int i = _droplets.Count - 1; i >= 0; i--)
            {
                WaterDroplet d = _droplets[i];
                d.life += dt;
                if (d.life >= d.maxLife || d.go == null)
                {
                    if (d.go != null) Destroy(d.go);
                    _droplets.RemoveAt(i);
                    continue;
                }

                d.vel.y -= 11.5f * dt;
                d.go.transform.position += d.vel * dt;
                float alpha = 1f - (d.life / d.maxLife);
                Color c = d.sr.color;
                c.a = alpha;
                d.sr.color = c;
            }
        }

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - Mathf.Clamp01(t);
            return 1f - inv * inv * inv;
        }
    }
}
