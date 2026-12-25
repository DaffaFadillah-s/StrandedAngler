using System;
using System.Collections.Generic;
using UnityEngine;
using StrandedAngler.Customization;
using StrandedAngler.Data;
using StrandedAngler.Fishing;

namespace StrandedAngler.Player
{
    /// <summary>
    /// Visual companion for the Rod Upgrade / Cosmetic Rod Skin / Fish Inventory system:
    ///   - Dynamically recolors & shimmers ONLY the exact fishing rod pixels inside the angler's hand
    ///     across all animations (Idle, Walk, Run, Jump, Crouch, Cast, Wait, Bent Reeling) using
    ///     pixel-perfect RodMask textures + WildDrift/URP2D_PlayerRodSwap shader (zero duplicate rods,
    ///     zero modifications to Daffa's character PNGs!).
    ///   - Syncs the dynamic fishing line color in FishingBobberView2D to match the active rod tier or skin.
    ///   - Serves rod & cosmetic skin icons to BottomHotbarUI / FishInventoryUI and displays held fish ([4]-[7]).
    /// </summary>
    public class PlayerInventoryVisual2D : MonoBehaviour
    {
        [Serializable]
        public struct RodSkinSpriteEntry
        {
            public string skinId;
            public Sprite sprite;
        }

        [Serializable]
        public struct RodMaskTextureEntry
        {
            public Texture2D sourceSheet;
            public Texture2D rodMask;
        }

        private struct RodVisualPalette
        {
            public bool active;
            public Color shaftDark;
            public Color shaftLight;
            public Color reelColor;
            public Color tipColor;
            public float shimmer;
            public Color lineSlack;
            public Color lineTaut;
        }

        private static readonly int RodMaskTexId    = Shader.PropertyToID("_RodMaskTex");
        private static readonly int RodStyleActId   = Shader.PropertyToID("_RodStyleActive");
        private static readonly int RodShaftDarkId  = Shader.PropertyToID("_RodShaftDark");
        private static readonly int RodShaftLightId = Shader.PropertyToID("_RodShaftLight");
        private static readonly int RodReelColorId  = Shader.PropertyToID("_RodReelColor");
        private static readonly int RodTipColorId   = Shader.PropertyToID("_RodTipColor");
        private static readonly int RodShimmerId    = Shader.PropertyToID("_RodShimmer");

        [Header("References")]
        [SerializeField] private PlayerController2D playerController;
        [SerializeField] private SpriteRenderer playerSpriteRenderer;
        [SerializeField] private FishingMinigameController fishingController;
        [SerializeField] private FishingBobberView2D fishingBobberView;
        [SerializeField] private CustomizationManager customizationManager;
        [SerializeField] private FishDatabase fishDatabase;

        [Header("In-Hand Rod Swap Shader & Pixel Masks")]
        [SerializeField] private Material playerRodSwapMaterial;
        [SerializeField] private RodMaskTextureEntry[] rodMaskEntries;

        [Header("Rod Tier & Cosmetic Skin UI Sprites (Handle Pivot 0.143, 0.50 @ 46 PPU)")]
        [SerializeField] private Sprite[] tierRodSprites;
        [SerializeField] private RodSkinSpriteEntry[] rodSkinSprites;

        private readonly Dictionary<Texture2D, Texture2D> _maskLookup = new Dictionary<Texture2D, Texture2D>();
        private Material _runtimePlayerMat;
        private Texture2D _emptyMaskTex;
        private Texture2D _lastBoundSourceTex;

        private SpriteRenderer _heldFishRenderer;
        private bool _isRodEquipped = true;
        private float _heldFishScale = 1f;
        private float _time;
        private int _lastAppliedRodIndex = -999;
        private string _lastAppliedSkinId = "__uninitialized__";

        private void Awake()
        {
            ResolveReferences();
            BuildMaskLookup();
            EnsurePlayerRodMaterial();
            EnsureRenderers();
        }

        private void OnEnable()
        {
            ResolveReferences();
            if (customizationManager != null)
            {
                customizationManager.onSaveStateUpdated.AddListener(HandleSaveUpdated);
            }
        }

        private void OnDisable()
        {
            if (customizationManager != null)
            {
                customizationManager.onSaveStateUpdated.RemoveListener(HandleSaveUpdated);
            }
        }

        private void Start()
        {
            RefreshActiveRodAppearance(force: true);
        }

        private void OnDestroy()
        {
            if (_runtimePlayerMat != null) Destroy(_runtimePlayerMat);
            if (_emptyMaskTex != null) Destroy(_emptyMaskTex);
        }

        private void ResolveReferences()
        {
            if (playerController == null) playerController = FindAnyObjectByType<PlayerController2D>();
            if (playerSpriteRenderer == null && playerController != null)
                playerSpriteRenderer = playerController.GetComponentInChildren<SpriteRenderer>();
            if (fishingController == null) fishingController = FindAnyObjectByType<FishingMinigameController>();
            if (fishingBobberView == null) fishingBobberView = FindAnyObjectByType<FishingBobberView2D>();
            if (customizationManager == null) customizationManager = FindAnyObjectByType<CustomizationManager>();
            if (fishDatabase == null) fishDatabase = FindAnyObjectByType<FishDatabase>();
        }

        private void BuildMaskLookup()
        {
            _maskLookup.Clear();
            if (rodMaskEntries != null)
            {
                for (int i = 0; i < rodMaskEntries.Length; i++)
                {
                    if (rodMaskEntries[i].sourceSheet != null && rodMaskEntries[i].rodMask != null)
                    {
                        _maskLookup[rodMaskEntries[i].sourceSheet] = rodMaskEntries[i].rodMask;
                    }
                }
            }

            if (_emptyMaskTex == null)
            {
                _emptyMaskTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _emptyMaskTex.SetPixel(0, 0, Color.clear);
                _emptyMaskTex.Apply();
            }
        }

        private void EnsurePlayerRodMaterial()
        {
            if (_runtimePlayerMat != null || playerSpriteRenderer == null) return;

            if (playerRodSwapMaterial != null)
            {
                _runtimePlayerMat = new Material(playerRodSwapMaterial) { name = "PlayerRodSwap_RuntimeMat" };
            }
            else
            {
                Shader sh = Shader.Find("WildDrift/URP2D_PlayerRodSwap");
                if (sh != null)
                {
                    _runtimePlayerMat = new Material(sh) { name = "PlayerRodSwap_RuntimeMat" };
                }
            }

            if (_runtimePlayerMat != null)
            {
                _runtimePlayerMat.SetTexture(RodMaskTexId, _emptyMaskTex);
                playerSpriteRenderer.material = _runtimePlayerMat;
            }
        }

        private void EnsureRenderers()
        {
            if (_heldFishRenderer == null)
            {
                GameObject fishGo = new GameObject("InventoryHeldFish_Visual");
                fishGo.transform.SetParent(transform, false);
                _heldFishRenderer = fishGo.AddComponent<SpriteRenderer>();
                _heldFishRenderer.sortingOrder = 5;
                fishGo.SetActive(false);
            }
        }

        private void HandleSaveUpdated(SaveData _)
        {
            RefreshActiveRodAppearance(force: false);
        }

        public void RefreshActiveRodAppearance(bool force = false)
        {
            ResolveReferences();
            EnsurePlayerRodMaterial();

            int rodIdx = customizationManager != null ? customizationManager.ActiveRodIndex : 0;
            string skinId = customizationManager != null ? customizationManager.EquippedRodSkinId : string.Empty;

            if (!force && rodIdx == _lastAppliedRodIndex && string.Equals(skinId, _lastAppliedSkinId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _lastAppliedRodIndex = rodIdx;
            _lastAppliedSkinId = skinId ?? string.Empty;

            RodVisualPalette palette = GetPaletteForRod(rodIdx, _lastAppliedSkinId);

            if (_runtimePlayerMat != null)
            {
                _runtimePlayerMat.SetFloat(RodStyleActId, palette.active ? 1f : 0f);
                _runtimePlayerMat.SetColor(RodShaftDarkId, palette.shaftDark);
                _runtimePlayerMat.SetColor(RodShaftLightId, palette.shaftLight);
                _runtimePlayerMat.SetColor(RodReelColorId, palette.reelColor);
                _runtimePlayerMat.SetColor(RodTipColorId, palette.tipColor);
                _runtimePlayerMat.SetFloat(RodShimmerId, palette.shimmer);
            }

            if (fishingBobberView != null)
            {
                fishingBobberView.SetLinePalette(palette.lineSlack, palette.lineTaut);
            }
        }

        private static RodVisualPalette GetPaletteForRod(int rodIndex, string skinId)
        {
            // Priority 1: Attached Cosmetic Rod Skin (overrides visual look on any rod tier)
            if (!string.IsNullOrEmpty(skinId))
            {
                switch (skinId.ToLowerInvariant())
                {
                    case "skin_autumn_maple":
                        return new RodVisualPalette
                        {
                            active = true,
                            shaftDark  = new Color(0.50f, 0.09f, 0.10f, 1f),
                            shaftLight = new Color(0.96f, 0.31f, 0.24f, 1f),
                            reelColor  = new Color(1.00f, 0.84f, 0.38f, 1f),
                            tipColor   = new Color(1.00f, 0.72f, 0.26f, 1f),
                            shimmer    = 0.55f,
                            lineSlack  = new Color(1.00f, 0.76f, 0.42f, 0.90f),
                            lineTaut   = new Color(1.00f, 0.92f, 0.68f, 1.00f)
                        };
                    case "skin_frost_crystal":
                        return new RodVisualPalette
                        {
                            active = true,
                            shaftDark  = new Color(0.19f, 0.52f, 0.78f, 1f),
                            shaftLight = new Color(0.77f, 0.96f, 1.00f, 1f),
                            reelColor  = new Color(0.38f, 0.70f, 1.00f, 1f),
                            tipColor   = new Color(0.88f, 0.99f, 1.00f, 1f),
                            shimmer    = 0.72f,
                            lineSlack  = new Color(0.60f, 0.92f, 1.00f, 0.92f),
                            lineTaut   = new Color(0.92f, 0.99f, 1.00f, 1.00f)
                        };
                    case "skin_moonlit_spirit":
                        return new RodVisualPalette
                        {
                            active = true,
                            shaftDark  = new Color(0.32f, 0.29f, 0.52f, 1f),
                            shaftLight = new Color(0.86f, 0.82f, 1.00f, 1f),
                            reelColor  = new Color(1.00f, 0.91f, 0.56f, 1f),
                            tipColor   = new Color(0.96f, 0.92f, 1.00f, 1f),
                            shimmer    = 0.80f,
                            lineSlack  = new Color(0.80f, 0.72f, 1.00f, 0.92f),
                            lineTaut   = new Color(0.97f, 0.95f, 1.00f, 1.00f)
                        };
                    case "skin_bloodmoon_charm":
                        return new RodVisualPalette
                        {
                            active = true,
                            shaftDark  = new Color(0.16f, 0.05f, 0.10f, 1f),
                            shaftLight = new Color(0.86f, 0.14f, 0.24f, 1f),
                            reelColor  = new Color(0.96f, 0.72f, 0.28f, 1f),
                            tipColor   = new Color(1.00f, 0.24f, 0.30f, 1f),
                            shimmer    = 0.85f,
                            lineSlack  = new Color(1.00f, 0.42f, 0.48f, 0.92f),
                            lineTaut   = new Color(1.00f, 0.78f, 0.80f, 1.00f)
                        };
                }
            }

            // Priority 2: Progressive Rod Upgrade Tier (Driftwood -> Willow -> Ironwood -> Abyssal)
            switch (rodIndex)
            {
                case 0: // Tier 1: Driftwood Rod (authentic original wooden rod)
                    return new RodVisualPalette
                    {
                        active = false,
                        shaftDark  = new Color(0.41f, 0.20f, 0.08f, 1f),
                        shaftLight = new Color(0.73f, 0.40f, 0.15f, 1f),
                        reelColor  = new Color(1.00f, 0.71f, 0.18f, 1f),
                        tipColor   = new Color(0.49f, 0.78f, 1.00f, 1f),
                        shimmer    = 0.0f,
                        lineSlack  = new Color(0.58f, 0.84f, 1.00f, 0.88f),
                        lineTaut   = new Color(0.88f, 0.97f, 1.00f, 0.98f)
                    };
                case 1: // Tier 2: Willow Flex Rod (vibrant emerald-bamboo + golden silk reel)
                    return new RodVisualPalette
                    {
                        active = true,
                        shaftDark  = new Color(0.15f, 0.46f, 0.21f, 1f),
                        shaftLight = new Color(0.50f, 0.88f, 0.46f, 1f),
                        reelColor  = new Color(0.97f, 0.84f, 0.28f, 1f),
                        tipColor   = new Color(0.47f, 1.00f, 0.69f, 1f),
                        shimmer    = 0.28f,
                        lineSlack  = new Color(0.54f, 0.94f, 0.68f, 0.90f),
                        lineTaut   = new Color(0.86f, 1.00f, 0.88f, 1.00f)
                    };
                case 2: // Tier 3: Ironwood Rod (forged steel-blue metallic shaft + brass reel + cyan glint)
                    return new RodVisualPalette
                    {
                        active = true,
                        shaftDark  = new Color(0.22f, 0.32f, 0.46f, 1f),
                        shaftLight = new Color(0.74f, 0.88f, 0.99f, 1f),
                        reelColor  = new Color(0.94f, 0.76f, 0.34f, 1f),
                        tipColor   = new Color(0.43f, 0.94f, 1.00f, 1f),
                        shimmer    = 0.62f,
                        lineSlack  = new Color(0.56f, 0.92f, 1.00f, 0.92f),
                        lineTaut   = new Color(0.94f, 0.99f, 1.00f, 1.00f)
                    };
                default: // Tier 4+: Abyssal Relic Rod (arcane obsidian-violet + glowing emerald-cyan lantern tip)
                    return new RodVisualPalette
                    {
                        active = true,
                        shaftDark  = new Color(0.16f, 0.09f, 0.31f, 1f),
                        shaftLight = new Color(0.58f, 0.35f, 0.93f, 1f),
                        reelColor  = new Color(1.00f, 0.83f, 0.31f, 1f),
                        tipColor   = new Color(0.28f, 1.00f, 0.78f, 1f),
                        shimmer    = 0.92f,
                        lineSlack  = new Color(0.58f, 0.96f, 0.84f, 0.94f),
                        lineTaut   = new Color(0.84f, 0.72f, 1.00f, 1.00f)
                    };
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
            ResolveReferences();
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

        public Sprite GetFishIcon(string speciesId)
        {
            ResolveReferences();
            return fishDatabase != null ? fishDatabase.GetRepresentativeIcon(speciesId) : null;
        }

        public void SetRodEquipped(bool equipped)
        {
            _isRodEquipped = equipped;
            RefreshActiveRodAppearance(force: false);
        }

        public void SetHeldFish(string speciesId, float weightKg)
        {
            EnsureRenderers();
            Sprite sp = GetFishIcon(speciesId);
            if (_heldFishRenderer == null) return;
            if (sp == null)
            {
                _heldFishRenderer.gameObject.SetActive(false);
                return;
            }

            _heldFishRenderer.sprite = sp;
            _heldFishScale = Mathf.Clamp(0.70f + Mathf.Sqrt(Mathf.Max(0.2f, weightKg)) * 0.14f, 0.75f, 1.30f);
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

        private void LateUpdate()
        {
            _time += Time.deltaTime;
            ResolveReferences();
            if (playerController == null) return;

            // 1. Keep the pixel-perfect RodMask synced to whichever animation sheet is currently playing!
            SyncCurrentRodMaskTexture();
            RefreshActiveRodAppearance(force: false);

            // 2. Held Fish in hand while exploring
            bool isFishing = fishingController != null && fishingController.IsBusy;
            Vector3 pPos = playerController.transform.position;
            float dir = playerController.FacingRight ? 1f : -1f;

            if (_heldFishRenderer != null && _heldFishRenderer.gameObject.activeSelf)
            {
                _heldFishRenderer.enabled = !isFishing;
                if (_heldFishRenderer.enabled)
                {
                    float bob = Mathf.Sin(_time * 4.5f) * 0.05f;
                    float tilt = Mathf.Sin(_time * 3.6f) * 8f;
                    _heldFishRenderer.transform.position = new Vector3(pPos.x + dir * 0.56f, pPos.y + 1.12f + bob, -0.34f);
                    _heldFishRenderer.flipX = dir < 0f;
                    _heldFishRenderer.transform.rotation = Quaternion.Euler(0f, 0f, (dir > 0f ? 14f : -14f) + tilt);
                    _heldFishRenderer.transform.localScale = Vector3.one * _heldFishScale;
                }
            }
        }

        private void SyncCurrentRodMaskTexture()
        {
            if (_runtimePlayerMat == null || playerSpriteRenderer == null || playerSpriteRenderer.sprite == null)
                return;

            Texture2D curTex = playerSpriteRenderer.sprite.texture;
            if (curTex == _lastBoundSourceTex) return;

            _lastBoundSourceTex = curTex;
            if (curTex != null && _maskLookup.TryGetValue(curTex, out Texture2D maskTex) && maskTex != null)
            {
                _runtimePlayerMat.SetTexture(RodMaskTexId, maskTex);
            }
            else
            {
                _runtimePlayerMat.SetTexture(RodMaskTexId, _emptyMaskTex);
            }
        }
    }
}
