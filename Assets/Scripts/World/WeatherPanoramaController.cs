using UnityEngine;
using StrandedAngler.Data;

namespace StrandedAngler.World
{
    public enum PanoramaThemeMode
    {
        AutoFromWeather = 0,
        DayNormal = 1,
        Autumn = 2,
        Snow = 3,
        Rainstorm = 4,
        CreepyMoonlit = 5
    }

    /// <summary>
    /// Attaches the 5 wide (2568x756) dock-free forest & lake panoramas behind the 2D camera,
    /// follows the camera smoothly with depth parallax, and switches sprites + atmospheric
    /// colors automatically with DayWeatherFSM (or lets you preview any weather in Edit Mode).
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(120)]
    [RequireComponent(typeof(SpriteRenderer))]
    public class WeatherPanoramaController : MonoBehaviour
    {
        [Header("Wide Dock-Free Panorama Sprites (2568x756)")]
        [SerializeField] private Sprite dayNormalSprite;
        [SerializeField] private Sprite autumnSprite;
        [SerializeField] private Sprite snowSprite;
        [SerializeField] private Sprite rainstormSprite;
        [SerializeField] private Sprite creepyMoonlitSprite;

        [Header("Theme Selection")]
        [SerializeField] private PanoramaThemeMode themeMode = PanoramaThemeMode.AutoFromWeather;
        [SerializeField] private PanoramaThemeMode editorDefaultPreview = PanoramaThemeMode.DayNormal;
        [SerializeField] private bool switchToMoonlitAtNight = true;
        [Range(0.45f, 0.85f)]
        [SerializeField] private float duskStartProgress = 0.60f;
        [Range(0.65f, 0.98f)]
        [SerializeField] private float nightStartProgress = 0.84f;

        [Header("Scene References (Auto-Found If Empty)")]
        [SerializeField] private DayWeatherFSM dayWeatherFsm;
        [SerializeField] private Transform worldRoot;

        [Header("Camera Alignment & Parallax")]
        [SerializeField] private float parallaxFactor = 0.68f;
        [SerializeField] private float fixedY = 1.05f;
        [SerializeField] private float fixedZ = 5f;

        private SpriteRenderer _sr;
        private SpriteRenderer _nightOverlaySr;
        private Transform _camTransform;
        private Camera _cam;
        private PanoramaThemeMode _lastAppliedTheme = (PanoramaThemeMode)(-1);
        private float _lastNightBlend = -1f;

        public PanoramaThemeMode CurrentAppliedTheme => _lastAppliedTheme;

        private void Awake()
        {
            CacheReferences();
        }

        private void OnEnable()
        {
            CacheReferences();
            SubscribeWeather();
            ApplyTheme(force: true);
            UpdatePosition();
        }

        private void OnDisable()
        {
            UnsubscribeWeather();
        }

        private void OnValidate()
        {
            CacheReferences();
            ApplyTheme(force: true);
            UpdatePosition();
        }

        private void LateUpdate()
        {
            CacheReferences();
            if (Application.isPlaying && themeMode == PanoramaThemeMode.AutoFromWeather)
            {
                ApplyTheme(force: false);
            }
            UpdatePosition();
        }

        public void SetSprites(Sprite dayNormal, Sprite autumn, Sprite snow, Sprite rainstorm, Sprite creepyMoonlit)
        {
            dayNormalSprite = dayNormal;
            autumnSprite = autumn;
            snowSprite = snow;
            rainstormSprite = rainstorm;
            creepyMoonlitSprite = creepyMoonlit;
            ApplyTheme(force: true);
        }

        public void SetSceneLinks(DayWeatherFSM fsm, Transform world)
        {
            UnsubscribeWeather();
            dayWeatherFsm = fsm;
            worldRoot = world;
            SubscribeWeather();
            ApplyTheme(force: true);
        }

        public void SetThemeMode(PanoramaThemeMode mode)
        {
            themeMode = mode;
            ApplyTheme(force: true);
        }

        private void CacheReferences()
        {
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_cam == null) _cam = Camera.main;
            if (_cam != null) _camTransform = _cam.transform;
            if (dayWeatherFsm == null) dayWeatherFsm = FindAnyObjectByType<DayWeatherFSM>();
            if (worldRoot == null && transform.parent != null) worldRoot = transform.parent;
        }

        private void SubscribeWeather()
        {
            if (dayWeatherFsm == null || !Application.isPlaying) return;
            dayWeatherFsm.onWeatherChanged.RemoveListener(OnWeatherChanged);
            dayWeatherFsm.onWeatherChanged.AddListener(OnWeatherChanged);
        }

        private void UnsubscribeWeather()
        {
            if (dayWeatherFsm == null) return;
            dayWeatherFsm.onWeatherChanged.RemoveListener(OnWeatherChanged);
        }

        private void OnWeatherChanged(WeatherType _)
        {
            ApplyTheme(force: true);
        }

        private PanoramaThemeMode ResolveDayTheme()
        {
            if (themeMode != PanoramaThemeMode.AutoFromWeather)
                return themeMode;

            if (!Application.isPlaying || dayWeatherFsm == null)
                return editorDefaultPreview;

            return dayWeatherFsm.CurrentWeather switch
            {
                WeatherType.Autumn => PanoramaThemeMode.Autumn,
                WeatherType.Snow => PanoramaThemeMode.Snow,
                WeatherType.Rainstorm => PanoramaThemeMode.Rainstorm,
                _ => PanoramaThemeMode.DayNormal
            };
        }

        private float ComputeNightBlend()
        {
            if (themeMode == PanoramaThemeMode.CreepyMoonlit) return 1f;
            if (themeMode != PanoramaThemeMode.AutoFromWeather) return 0f;
            if (!Application.isPlaying || !switchToMoonlitAtNight || dayWeatherFsm == null) return 0f;

            float start = Mathf.Min(duskStartProgress, nightStartProgress - 0.05f);
            float end = Mathf.Max(start + 0.05f, nightStartProgress);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, dayWeatherFsm.NormalizedDayProgress));
        }

        private void EnsureNightOverlay()
        {
            if (!Application.isPlaying) return;
            if (_nightOverlaySr == null)
            {
                Transform existing = transform.Find("NightOverlay_Crossfade");
                GameObject go = existing != null ? existing.gameObject : new GameObject("NightOverlay_Crossfade");
                if (existing == null) go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localScale = Vector3.one;
                _nightOverlaySr = go.GetComponent<SpriteRenderer>() ?? go.AddComponent<SpriteRenderer>();
            }
            if (_nightOverlaySr != null)
            {
                _nightOverlaySr.sprite = creepyMoonlitSprite;
                _nightOverlaySr.sortingOrder = -49;
            }
        }

        private void ApplyTheme(bool force)
        {
            if (_sr == null) return;

            PanoramaThemeMode dayTheme = ResolveDayTheme();
            float nightBlend = ComputeNightBlend();
            if (!force && dayTheme == _lastAppliedTheme && Mathf.Abs(nightBlend - _lastNightBlend) < 0.004f)
                return;

            _lastAppliedTheme = dayTheme;
            _lastNightBlend = nightBlend;

            Sprite chosen = dayTheme switch
            {
                PanoramaThemeMode.DayNormal => dayNormalSprite,
                PanoramaThemeMode.Autumn => autumnSprite,
                PanoramaThemeMode.Snow => snowSprite,
                PanoramaThemeMode.Rainstorm => rainstormSprite,
                PanoramaThemeMode.CreepyMoonlit => creepyMoonlitSprite,
                _ => dayNormalSprite
            };

            if (chosen != null)
            {
                _sr.sprite = chosen;
            }
            _sr.color = Color.white;
            _sr.sortingOrder = -50;

            if (Application.isPlaying)
            {
                EnsureNightOverlay();
                if (_nightOverlaySr != null)
                {
                    bool showOverlay = creepyMoonlitSprite != null && dayTheme != PanoramaThemeMode.CreepyMoonlit && nightBlend > 0.002f;
                    _nightOverlaySr.enabled = showOverlay;
                    if (showOverlay)
                    {
                        _nightOverlaySr.color = new Color(1f, 1f, 1f, nightBlend);
                    }
                }
            }

            ApplyBlendedAtmosphericPalette(dayTheme, nightBlend);
        }

        private struct AtmosphericPalette
        {
            public Color camBg, farA, farB, midA, midB, nearA, nearB, foreA, foreB, fogColor;
        }

        private static AtmosphericPalette GetPaletteForTheme(PanoramaThemeMode theme)
        {
            switch (theme)
            {
                case PanoramaThemeMode.Autumn:
                    return new AtmosphericPalette
                    {
                        camBg = new Color(0.56f, 0.56f, 0.68f, 1f),
                        farA = new Color(0.68f, 0.58f, 0.54f, 1f),  farB = new Color(0.80f, 0.68f, 0.58f, 1f),
                        midA = new Color(0.82f, 0.72f, 0.62f, 1f),  midB = new Color(0.95f, 0.84f, 0.72f, 1f),
                        nearA = new Color(0.96f, 0.90f, 0.84f, 1f), nearB = new Color(1.00f, 0.97f, 0.92f, 1f),
                        foreA = new Color(0.82f, 0.78f, 0.72f, 1f), foreB = new Color(0.92f, 0.88f, 0.82f, 1f),
                        fogColor = new Color(0.96f, 0.84f, 0.68f, 0.10f)
                    };
                case PanoramaThemeMode.Snow:
                    return new AtmosphericPalette
                    {
                        camBg = new Color(0.75f, 0.82f, 0.87f, 1f),
                        farA = new Color(0.74f, 0.82f, 0.88f, 1f),  farB = new Color(0.84f, 0.90f, 0.94f, 1f),
                        midA = new Color(0.84f, 0.90f, 0.94f, 1f),  midB = new Color(0.94f, 0.97f, 1.00f, 1f),
                        nearA = new Color(0.92f, 0.96f, 1.00f, 1f), nearB = new Color(1.00f, 1.00f, 1.00f, 1f),
                        foreA = new Color(0.82f, 0.88f, 0.95f, 1f), foreB = new Color(0.92f, 0.96f, 1.00f, 1f),
                        fogColor = new Color(0.90f, 0.95f, 0.99f, 0.14f)
                    };
                case PanoramaThemeMode.Rainstorm:
                    return new AtmosphericPalette
                    {
                        camBg = new Color(0.24f, 0.29f, 0.34f, 1f),
                        farA = new Color(0.36f, 0.44f, 0.50f, 1f),  farB = new Color(0.46f, 0.54f, 0.60f, 1f),
                        midA = new Color(0.54f, 0.62f, 0.68f, 1f),  midB = new Color(0.66f, 0.74f, 0.80f, 1f),
                        nearA = new Color(0.76f, 0.82f, 0.88f, 1f), nearB = new Color(0.86f, 0.90f, 0.94f, 1f),
                        foreA = new Color(0.64f, 0.72f, 0.80f, 1f), foreB = new Color(0.74f, 0.82f, 0.88f, 1f),
                        fogColor = new Color(0.66f, 0.74f, 0.80f, 0.14f)
                    };
                case PanoramaThemeMode.CreepyMoonlit:
                    return new AtmosphericPalette
                    {
                        camBg = new Color(0.05f, 0.06f, 0.11f, 1f),
                        farA = new Color(0.20f, 0.26f, 0.40f, 1f),  farB = new Color(0.28f, 0.35f, 0.48f, 1f),
                        midA = new Color(0.38f, 0.44f, 0.58f, 1f),  midB = new Color(0.50f, 0.56f, 0.70f, 1f),
                        nearA = new Color(0.66f, 0.72f, 0.84f, 1f), nearB = new Color(0.78f, 0.84f, 0.92f, 1f),
                        foreA = new Color(0.52f, 0.58f, 0.72f, 1f), foreB = new Color(0.62f, 0.68f, 0.82f, 1f),
                        fogColor = new Color(0.58f, 0.70f, 0.84f, 0.13f)
                    };
                default:
                    return new AtmosphericPalette
                    {
                        camBg = new Color(0.66f, 0.78f, 0.85f, 1f),
                        farA = new Color(0.58f, 0.72f, 0.76f, 1f),  farB = new Color(0.70f, 0.82f, 0.84f, 1f),
                        midA = new Color(0.78f, 0.86f, 0.84f, 1f),  midB = new Color(0.90f, 0.95f, 0.92f, 1f),
                        nearA = new Color(0.94f, 0.98f, 0.96f, 1f), nearB = new Color(1.00f, 1.00f, 1.00f, 1f),
                        foreA = new Color(0.82f, 0.90f, 0.86f, 1f), foreB = new Color(0.92f, 0.97f, 0.94f, 1f),
                        fogColor = new Color(0.86f, 0.93f, 0.96f, 0.09f)
                    };
            }
        }

        private void ApplyBlendedAtmosphericPalette(PanoramaThemeMode dayTheme, float nightBlend)
        {
            AtmosphericPalette dayP = GetPaletteForTheme(dayTheme);
            AtmosphericPalette nightP = GetPaletteForTheme(PanoramaThemeMode.CreepyMoonlit);

            // Subtle warm sunset blush right in the middle of Dusk (peaks at nightBlend = 0.45)!
            float duskGlow = Mathf.Sin(Mathf.Clamp01(nightBlend) * Mathf.PI) * 0.28f;
            Color duskTint = new Color(0.92f, 0.58f, 0.36f, 1f);

            Color camBg = Color.Lerp(Color.Lerp(dayP.camBg, nightP.camBg, nightBlend), duskTint * 0.55f, duskGlow);
            Color farA  = Color.Lerp(Color.Lerp(dayP.farA,  nightP.farA,  nightBlend), duskTint * 0.75f, duskGlow);
            Color farB  = Color.Lerp(Color.Lerp(dayP.farB,  nightP.farB,  nightBlend), duskTint * 0.85f, duskGlow);
            Color midA  = Color.Lerp(Color.Lerp(dayP.midA,  nightP.midA,  nightBlend), duskTint * 0.88f, duskGlow);
            Color midB  = Color.Lerp(Color.Lerp(dayP.midB,  nightP.midB,  nightBlend), duskTint * 0.95f, duskGlow);
            Color nearA = Color.Lerp(dayP.nearA, nightP.nearA, nightBlend);
            Color nearB = Color.Lerp(dayP.nearB, nightP.nearB, nightBlend);
            Color foreA = Color.Lerp(dayP.foreA, nightP.foreA, nightBlend);
            Color foreB = Color.Lerp(dayP.foreB, nightP.foreB, nightBlend);
            Color fogColor = Color.Lerp(dayP.fogColor, nightP.fogColor, nightBlend);

            if (_cam != null) _cam.backgroundColor = camBg;

            if (worldRoot == null) return;
            RetintChildren(worldRoot.Find("Parallax_Far_Forest"), farA, farB);
            RetintChildren(worldRoot.Find("Parallax_Mid_Forest"), midA, midB);
            RetintChildren(worldRoot.Find("Near_Forest"), nearA, nearB);
            RetintChildren(worldRoot.Find("Parallax_Foreground"), foreA, foreB);

            Transform fogLayer = worldRoot.Find("Parallax_Fog");
            if (fogLayer != null)
            {
                foreach (SpriteRenderer sr in fogLayer.GetComponentsInChildren<SpriteRenderer>())
                {
                    sr.color = fogColor;
                }
            }
        }

        private static void RetintChildren(Transform layer, Color a, Color b)
        {
            if (layer == null) return;
            SpriteRenderer[] renderers = layer.GetComponentsInChildren<SpriteRenderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].color = Color.Lerp(a, b, (i * 0.37f) % 1f);
            }
        }

        private void UpdatePosition()
        {
            if (_camTransform == null || _cam == null) return;

            float camX = _camTransform.position.x;
            float targetX = camX * parallaxFactor;

            // Dynamically clamp to the camera's live width (handles 16:9, 21:9, and Free Aspect)
            // so the panorama edge can never reveal a grey/solid bar on either side!
            if (_sr != null && _sr.sprite != null)
            {
                float camHalfW = _cam.orthographicSize * _cam.aspect;
                float spriteHalfW = _sr.sprite.bounds.extents.x * Mathf.Abs(transform.lossyScale.x);
                if (spriteHalfW > camHalfW)
                {
                    float minBgX = (camX + camHalfW) - spriteHalfW;
                    float maxBgX = (camX - camHalfW) + spriteHalfW;
                    targetX = Mathf.Clamp(targetX, minBgX, maxBgX);
                }
                else
                {
                    targetX = camX;
                }
            }

            transform.position = new Vector3(targetX, fixedY, fixedZ);
        }
    }
}
