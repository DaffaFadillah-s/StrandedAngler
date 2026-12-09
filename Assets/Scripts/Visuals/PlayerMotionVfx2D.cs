using UnityEngine;

namespace StrandedAngler.Visuals
{
    /// <summary>
    /// Indie visual polish companion for the Protagonist (inspired by Merakintsugi's showcase):
    ///   1. Soft grounding contact shadow beneath the boots (scales with jump height)
    ///   2. Live inverted water reflection when walking out onto the wooden lake pier
    ///   3. Zero-GC pooled pixel dust puffs on sprint start, turn-brake, and hop landing
    ///   4. Luminous emerald-gold SoftGlow aura pulse during the Upgrade/Heal animation
    /// </summary>
    public class PlayerMotionVfx2D : MonoBehaviour
    {
        [Header("Water Reflection Zone (Pier Over Lake)")]
        [SerializeField] private float waterStartWorldX = 12.2f;
        [SerializeField] private float waterFadeDistance = 2.0f;
        [SerializeField] private float waterSurfaceY = -1.72f;
        [SerializeField] private Color reflectionTint = new Color(0.58f, 0.80f, 1.0f, 0.28f);

        [Header("Contact Shadow")]
        [SerializeField] private Color shadowColor = new Color(0.03f, 0.04f, 0.12f, 0.42f);

        [Header("Upgrade Heal Aura")]
        [SerializeField] private Color auraEmerald = new Color(0.29f, 0.89f, 0.60f, 0.46f);
        [SerializeField] private float auraMaxScale = 3.1f;

        private const int DustPoolSize = 10;
        private static Sprite _pixelSquareSprite;

        private SpriteRenderer _playerSr;
        private SpriteRenderer _shadowSr;
        private SpriteRenderer _reflectionSr;
        private SpriteRenderer _upgradeAuraSr;

        private struct DustParticle
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector3 velocity;
            public float age;
            public float lifetime;
            public float startScale;
        }

        private DustParticle[] _dustPool;
        private int _dustCursor;
        private float _groundY = -1.5f;
        private float _currentJumpLift;
        private float _auraTimer;
        private float _auraDuration = 0.85f;

        public void Initialize(SpriteRenderer playerRenderer, float groundBaselineY)
        {
            _playerSr = playerRenderer;
            _groundY = groundBaselineY;
        }

        private void Awake()
        {
            if (_playerSr == null) _playerSr = GetComponent<SpriteRenderer>();
            _groundY = transform.position.y;

            // 1. Contact shadow beneath boots
            var shadowObj = new GameObject("Player_ContactShadow");
            shadowObj.transform.SetParent(transform, false);
            _shadowSr = shadowObj.AddComponent<SpriteRenderer>();
            _shadowSr.sprite = SoftGlowSprite.Get();
            _shadowSr.color = shadowColor;
            _shadowSr.sortingOrder = (_playerSr != null ? _playerSr.sortingOrder : 3) - 1;

            // 2. Inverted lake water reflection (Merakintsugi showcase homage)
            var reflObj = new GameObject("Player_LakeReflection");
            reflObj.transform.SetParent(transform, false);
            _reflectionSr = reflObj.AddComponent<SpriteRenderer>();
            _reflectionSr.flipY = true;
            _reflectionSr.color = Color.clear;
            _reflectionSr.sortingOrder = -5;

            // 3. Emerald-Gold Upgrade Heal Aura
            var auraObj = new GameObject("Player_UpgradeAuraGlow");
            auraObj.transform.SetParent(transform, false);
            auraObj.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            _upgradeAuraSr = auraObj.AddComponent<SpriteRenderer>();
            _upgradeAuraSr.sprite = SoftGlowSprite.Get();
            _upgradeAuraSr.color = Color.clear;
            _upgradeAuraSr.sortingOrder = (_playerSr != null ? _playerSr.sortingOrder : 3) - 1;

            // 4. Pooled world-space pixel dust puffs (detached container so puffs stay where spawned)
            var dustContainer = new GameObject("Player_FootstepDustPool");
            Sprite pxSpr = GetPixelSquare();
            _dustPool = new DustParticle[DustPoolSize];
            for (int i = 0; i < DustPoolSize; i++)
            {
                var dGo = new GameObject($"Dust_{i:00}");
                dGo.transform.SetParent(dustContainer.transform, false);
                var dSr = dGo.AddComponent<SpriteRenderer>();
                dSr.sprite = pxSpr;
                dSr.color = Color.clear;
                dSr.sortingOrder = (_playerSr != null ? _playerSr.sortingOrder : 3) + 1;
                _dustPool[i] = new DustParticle
                {
                    tr = dGo.transform,
                    sr = dSr,
                    age = 99f,
                    lifetime = 0.35f,
                    startScale = 0.1f
                };
            }
        }

        public void SetGroundAndLift(float groundY, float jumpLift)
        {
            _groundY = groundY;
            _currentJumpLift = Mathf.Max(0f, jumpLift);
        }

        public void TriggerUpgradeAura(float duration = 0.85f)
        {
            _auraDuration = Mathf.Max(0.25f, duration);
            _auraTimer = _auraDuration;
        }

        public void SpawnDustBurst(Vector3 footWorldPos, float horizontalDir, int count = 3)
        {
            if (_dustPool == null) return;
            for (int i = 0; i < count; i++)
            {
                ref DustParticle p = ref _dustPool[_dustCursor];
                _dustCursor = (_dustCursor + 1) % _dustPool.Length;

                p.age = 0f;
                p.lifetime = Random.Range(0.24f, 0.38f);
                p.startScale = Random.Range(0.08f, 0.14f);
                p.tr.position = footWorldPos + new Vector3(Random.Range(-0.14f, 0.14f), Random.Range(0.02f, 0.10f), 0f);
                p.tr.localScale = Vector3.one * p.startScale;
                p.velocity = new Vector3(
                    horizontalDir * Random.Range(0.35f, 1.05f) + Random.Range(-0.25f, 0.25f),
                    Random.Range(0.45f, 1.05f),
                    0f);
                p.sr.color = new Color(0.92f, 0.88f, 0.80f, 0.72f);
            }
        }

        private void LateUpdate()
        {
            if (_playerSr == null) return;

            // 1. Keep contact shadow pinned to shoreline ground even while hopping
            if (_shadowSr != null)
            {
                float shrink = Mathf.Clamp(1f - _currentJumpLift * 0.45f, 0.45f, 1f);
                _shadowSr.transform.position = new Vector3(transform.position.x, _groundY + 0.03f, transform.position.z);
                _shadowSr.transform.localScale = new Vector3(1.15f * shrink, 0.28f * shrink, 1f);
                Color sc = shadowColor;
                sc.a = shadowColor.a * shrink;
                _shadowSr.color = sc;
            }

            // 2. Live shimmering water reflection along the pier & lake
            if (_reflectionSr != null)
            {
                float waterFactor = Mathf.Clamp01((transform.position.x - waterStartWorldX) / Mathf.Max(0.1f, waterFadeDistance));
                if (waterFactor <= 0.001f)
                {
                    _reflectionSr.color = Color.clear;
                }
                else
                {
                    _reflectionSr.sprite = _playerSr.sprite;
                    _reflectionSr.flipX = _playerSr.flipX;
                    // Pivot is Bottom-Center, and flipY mirrors inside the 128x128 rect (4.0 units high at PPU 32)
                    float rippleX = Mathf.Sin(Time.time * 3.4f) * 0.03f;
                    float reflectedY = waterSurfaceY - 3.92f - _currentJumpLift * 0.65f;
                    _reflectionSr.transform.position = new Vector3(transform.position.x + rippleX, reflectedY, 0.5f);
                    _reflectionSr.transform.localScale = new Vector3(1.02f, 0.86f, 1f);
                    Color rc = reflectionTint;
                    rc.a = reflectionTint.a * waterFactor * Mathf.Clamp01(1f - _currentJumpLift * 0.35f);
                    _reflectionSr.color = rc;
                }
            }

            // 3. Upgrade Heal Aura glow pulse
            if (_upgradeAuraSr != null)
            {
                if (_auraTimer > 0f)
                {
                    _auraTimer -= Time.deltaTime;
                    float norm = 1f - Mathf.Clamp01(_auraTimer / _auraDuration);
                    float bell = Mathf.Sin(norm * Mathf.PI);
                    Color ac = auraEmerald;
                    ac.a = auraEmerald.a * bell;
                    _upgradeAuraSr.color = ac;
                    _upgradeAuraSr.transform.localScale = Vector3.one * Mathf.Lerp(1.4f, auraMaxScale, bell);
                }
                else if (_upgradeAuraSr.color.a > 0f)
                {
                    _upgradeAuraSr.color = Color.clear;
                }
            }

            // 4. Update pooled pixel dust puffs
            if (_dustPool != null)
            {
                float dt = Time.deltaTime;
                for (int i = 0; i < _dustPool.Length; i++)
                {
                    ref DustParticle p = ref _dustPool[i];
                    if (p.age >= p.lifetime) continue;

                    p.age += dt;
                    float t = Mathf.Clamp01(p.age / p.lifetime);
                    p.tr.position += p.velocity * dt;
                    p.velocity *= Mathf.Max(0f, 1f - dt * 3.5f);
                    float s = Mathf.Lerp(p.startScale, p.startScale * 0.35f, t);
                    p.tr.localScale = Vector3.one * s;
                    p.sr.color = new Color(0.92f, 0.88f, 0.80f, (1f - t) * 0.72f);
                }
            }
        }

        private static Sprite GetPixelSquare()
        {
            if (_pixelSquareSprite != null) return _pixelSquareSprite;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var cols = new Color[16];
            for (int i = 0; i < 16; i++) cols[i] = Color.white;
            tex.SetPixels(cols);
            tex.Apply();
            _pixelSquareSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            return _pixelSquareSprite;
        }
    }
}
