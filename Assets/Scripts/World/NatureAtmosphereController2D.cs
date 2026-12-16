using UnityEngine;
using StrandedAngler.Data;

namespace StrandedAngler.World
{
    /// <summary>
    /// Lightweight, zero-GC 2D living nature & dynamic weather controller:
    /// - Drives global shader properties for WildDrift_WindSway2D.shader (Rigid-Trunk Wind,
    ///   Snow Accumulation on leaves/grass/rocks/pier above waterline, Warm Sunlight Rim-Light,
    ///   and Rainstorm Wet Darkening).
    /// - Renders camera-following atmospheric vertical weather gradients, 2D Dappled Sunbeams
    ///   (God-Rays), Underwater Sun Caustic Shafts, Water Surface Golden Shimmer Glints,
    ///   Floating Golden Dust Motes, Swaying Falling Forest Leaves, Slanted Pixel Rain Streaks
    ///   with Surface Micro-Splashes, and Drifting Pixel Snowflakes.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(130)]
    public class NatureAtmosphereController2D : MonoBehaviour
    {
        private static readonly int GlobalWindStrengthId   = Shader.PropertyToID("_WildDriftWindStrength");
        private static readonly int GlobalSnowAmountId     = Shader.PropertyToID("_WildDriftSnowAmount");
        private static readonly int GlobalSunRimIntId      = Shader.PropertyToID("_WildDriftSunRimIntensity");
        private static readonly int GlobalSunRimColorId    = Shader.PropertyToID("_WildDriftSunRimColor");
        private static readonly int GlobalWetDarkenId      = Shader.PropertyToID("_WildDriftWetDarken");
        private static readonly int GlobalWaterlineYId     = Shader.PropertyToID("_WildDriftWaterlineY");

        private const int LeafPoolCount      = 24;
        private const int MotePoolCount      = 26;
        private const int SunbeamCount       = 5;
        private const int UnderwaterRayCount = 4;
        private const int WaterGlintCount    = 10;
        private const int RainPoolCount      = 68;
        private const int SplashPoolCount    = 22;
        private const int SnowPoolCount      = 58;

        [Header("Scene Links")]
        [SerializeField] private DayWeatherFSM dayWeatherFsm;
        [SerializeField] private WeatherPanoramaController panoramaController;
        [SerializeField] private SpriteRenderer shoreWaterRenderer;
        [SerializeField] private SpriteRenderer deepWaterRenderer;

        [Header("World Geometry")]
        [SerializeField] private float groundSurfaceY = -1.50f;
        [SerializeField] private float waterlineX = 14.86f;
        [SerializeField] private float waterSurfaceY = -2.25f;
        [SerializeField] private float pierStartX = 14.0f;
        [SerializeField] private float pierEndX = 30.0f;

        private struct LeafParticle
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float x;
            public float y;
            public float fallSpeed;
            public float swayAmp;
            public float swayFreq;
            public float phase;
            public float spinPhase;
        }

        private struct MoteParticle
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector2 offset;
            public float phase;
            public float speed;
        }

        private struct RainParticle
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float x;
            public float y;
            public float speed;
            public bool isForeground;
        }

        private struct SplashParticle
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float timer;
            public float duration;
        }

        private struct SnowParticle
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float x;
            public float y;
            public float fallSpeed;
            public float driftAmp;
            public float phase;
        }

        private Camera _cam;
        private Transform _runtimeRoot;

        // Generated crisp pixel-art procedural sprites (Point-filtered, zero external bloat)
        private Texture2D _gradTex;
        private Sprite _gradSprite;
        private Texture2D _beamTex;
        private Sprite _beamSprite;
        private Texture2D _pixelTex;
        private Sprite _pixelSprite;
        private Texture2D _leafTex;
        private Sprite _leafSprite;
        private Texture2D _splashTex;
        private Sprite _splashSprite;

        private SpriteRenderer _weatherGradientSr;
        private SpriteRenderer[] _sunbeams;
        private SpriteRenderer[] _underwaterRays;
        private SpriteRenderer[] _waterGlints;

        private LeafParticle[] _leaves;
        private MoteParticle[] _motes;
        private RainParticle[] _rain;
        private SplashParticle[] _splashes;
        private int _splashCursor;
        private SnowParticle[] _snow;

        // Smoothed shader & atmosphere channels
        private float _curWind = 0.35f;
        private float _curSnow;
        private float _curSunRim = 0.85f;
        private float _curWet;
        private float _curSunVfx = 1f;
        private float _curRainVfx;
        private float _curSnowVfx;
        private float _curLeafVfx = 1f;
        private Color _curSunRimCol = new Color(1.00f, 0.89f, 0.52f, 1f);

        private void OnEnable()
        {
            ResolveReferences();
            SnapAtmosphereToCurrentTheme();
            PushShaderGlobals();

            if (Application.isPlaying)
            {
                EnsureRuntimePools();
            }
        }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(GlobalSnowAmountId, 0f);
            Shader.SetGlobalFloat(GlobalWetDarkenId, 0f);
        }

        private void OnDestroy()
        {
            if (_gradSprite != null) DestroyImmediate(_gradSprite);
            if (_gradTex != null) DestroyImmediate(_gradTex);
            if (_beamSprite != null) DestroyImmediate(_beamSprite);
            if (_beamTex != null) DestroyImmediate(_beamTex);
            if (_pixelSprite != null) DestroyImmediate(_pixelSprite);
            if (_pixelTex != null) DestroyImmediate(_pixelTex);
            if (_leafSprite != null) DestroyImmediate(_leafSprite);
            if (_leafTex != null) DestroyImmediate(_leafTex);
            if (_splashSprite != null) DestroyImmediate(_splashSprite);
            if (_splashTex != null) DestroyImmediate(_splashTex);
        }

        private void LateUpdate()
        {
            ResolveReferences();
            PanoramaThemeMode theme = DetermineActiveTheme();

            ComputeTargetsForTheme(
                theme,
                out float targetWind,
                out float targetSnow,
                out float targetSunRim,
                out float targetWet,
                out float targetSunVfx,
                out float targetRainVfx,
                out float targetSnowVfx,
                out float targetLeafVfx,
                out Color targetRimCol,
                out Color targetGradCol,
                out Color targetWaterTint);

            if (!Application.isPlaying)
            {
                _curWind = targetWind;
                _curSnow = targetSnow;
                _curSunRim = targetSunRim;
                _curWet = targetWet;
                _curSunRimCol = targetRimCol;
                PushShaderGlobals();
                ApplyWaterTint(targetWaterTint);
                return;
            }

            float dt = Mathf.Min(0.05f, Time.deltaTime);
            float blend = 1f - Mathf.Exp(-2.4f * dt);

            _curWind      = Mathf.Lerp(_curWind, targetWind, blend);
            _curSnow      = Mathf.Lerp(_curSnow, targetSnow, blend);
            _curSunRim    = Mathf.Lerp(_curSunRim, targetSunRim, blend);
            _curWet       = Mathf.Lerp(_curWet, targetWet, blend);
            _curSunVfx    = Mathf.Lerp(_curSunVfx, targetSunVfx, blend);
            _curRainVfx   = Mathf.Lerp(_curRainVfx, targetRainVfx, blend);
            _curSnowVfx   = Mathf.Lerp(_curSnowVfx, targetSnowVfx, blend);
            _curLeafVfx   = Mathf.Lerp(_curLeafVfx, targetLeafVfx, blend);
            _curSunRimCol = Color.Lerp(_curSunRimCol, targetRimCol, blend);

            PushShaderGlobals();
            ApplyWaterTint(targetWaterTint);

            EnsureRuntimePools();
            UpdateRuntimeVfx(dt, targetGradCol);
        }

        private void ResolveReferences()
        {
            if (_cam == null) _cam = Camera.main;
            if (dayWeatherFsm == null) dayWeatherFsm = FindAnyObjectByType<DayWeatherFSM>();
            if (panoramaController == null) panoramaController = FindAnyObjectByType<WeatherPanoramaController>();
            if (shoreWaterRenderer == null || deepWaterRenderer == null)
            {
                Transform root = transform.parent != null ? transform.parent : transform;
                if (shoreWaterRenderer == null)
                {
                    Transform sw = root.Find("Water_ShoreTransition");
                    if (sw != null) shoreWaterRenderer = sw.GetComponent<SpriteRenderer>();
                }
                if (deepWaterRenderer == null)
                {
                    Transform dw = root.Find("Lake_Water");
                    if (dw != null) deepWaterRenderer = dw.GetComponent<SpriteRenderer>();
                }
            }
        }

        private PanoramaThemeMode DetermineActiveTheme()
        {
            if (panoramaController != null && (int)panoramaController.CurrentAppliedTheme >= 1)
            {
                return panoramaController.CurrentAppliedTheme;
            }
            if (dayWeatherFsm != null)
            {
                return dayWeatherFsm.CurrentWeather switch
                {
                    WeatherType.Snow => PanoramaThemeMode.Snow,
                    WeatherType.Rainstorm => PanoramaThemeMode.Rainstorm,
                    _ => PanoramaThemeMode.Autumn
                };
            }
            return PanoramaThemeMode.DayNormal;
        }

        private static void ComputeTargetsForTheme(
            PanoramaThemeMode theme,
            out float wind,
            out float snow,
            out float sunRim,
            out float wet,
            out float sunVfx,
            out float rainVfx,
            out float snowVfx,
            out float leafVfx,
            out Color rimCol,
            out Color gradCol,
            out Color waterTint)
        {
            switch (theme)
            {
                case PanoramaThemeMode.Snow:
                    wind = 0.28f;
                    snow = 1.00f;
                    sunRim = 0.00f;
                    wet = 0.00f;
                    sunVfx = 0.00f;
                    rainVfx = 0.00f;
                    snowVfx = 1.00f;
                    leafVfx = 0.00f;
                    rimCol = new Color(0.88f, 0.95f, 1.00f, 1f);
                    gradCol = new Color(0.80f, 0.91f, 1.00f, 0.20f);
                    waterTint = new Color(0.92f, 0.97f, 1.00f, 0.96f);
                    break;

                case PanoramaThemeMode.Rainstorm:
                    wind = 0.92f;
                    snow = 0.00f;
                    sunRim = 0.00f;
                    wet = 0.95f;
                    sunVfx = 0.00f;
                    rainVfx = 1.00f;
                    snowVfx = 0.00f;
                    leafVfx = 0.22f;
                    rimCol = new Color(0.68f, 0.80f, 0.94f, 1f);
                    gradCol = new Color(0.18f, 0.26f, 0.38f, 0.28f);
                    waterTint = new Color(0.76f, 0.84f, 0.94f, 1.00f);
                    break;

                case PanoramaThemeMode.CreepyMoonlit:
                    wind = 0.32f;
                    snow = 0.00f;
                    sunRim = 0.32f;
                    wet = 0.25f;
                    sunVfx = 0.18f;
                    rainVfx = 0.00f;
                    snowVfx = 0.00f;
                    leafVfx = 0.35f;
                    rimCol = new Color(0.46f, 0.86f, 0.78f, 1f); // cool moonlit-emerald rim
                    gradCol = new Color(0.08f, 0.12f, 0.26f, 0.26f);
                    waterTint = new Color(0.64f, 0.78f, 0.92f, 0.96f);
                    break;

                case PanoramaThemeMode.Autumn:
                    wind = 0.38f;
                    snow = 0.00f;
                    sunRim = 0.92f;
                    wet = 0.00f;
                    sunVfx = 1.00f;
                    rainVfx = 0.00f;
                    snowVfx = 0.00f;
                    leafVfx = 1.00f;
                    rimCol = new Color(1.00f, 0.87f, 0.48f, 1f);
                    gradCol = new Color(1.00f, 0.82f, 0.46f, 0.16f);
                    waterTint = Color.white;
                    break;

                default: // DayNormal (Clear Sunny Woodland)
                    wind = 0.34f;
                    snow = 0.00f;
                    sunRim = 0.88f;
                    wet = 0.00f;
                    sunVfx = 1.00f;
                    rainVfx = 0.00f;
                    snowVfx = 0.00f;
                    leafVfx = 0.65f;
                    rimCol = new Color(1.00f, 0.91f, 0.56f, 1f);
                    gradCol = new Color(1.00f, 0.90f, 0.58f, 0.14f);
                    waterTint = Color.white;
                    break;
            }
        }

        private void SnapAtmosphereToCurrentTheme()
        {
            ComputeTargetsForTheme(
                DetermineActiveTheme(),
                out _curWind,
                out _curSnow,
                out _curSunRim,
                out _curWet,
                out _curSunVfx,
                out _curRainVfx,
                out _curSnowVfx,
                out _curLeafVfx,
                out _curSunRimCol,
                out _,
                out Color waterTint);
            ApplyWaterTint(waterTint);
        }

        private void PushShaderGlobals()
        {
            // Subtle breathing gust modulation so tree canopies feel organically alive in the breeze!
            float t = Application.isPlaying ? Time.time : 0f;
            float gustMod = 1f + 0.22f * Mathf.Sin(t * 0.47f) + 0.12f * Mathf.Sin(t * 1.13f);
            Shader.SetGlobalFloat(GlobalWindStrengthId, _curWind * gustMod);
            Shader.SetGlobalFloat(GlobalSnowAmountId, _curSnow);
            Shader.SetGlobalFloat(GlobalSunRimIntId, _curSunRim);
            Shader.SetGlobalColor(GlobalSunRimColorId, _curSunRimCol);
            Shader.SetGlobalFloat(GlobalWetDarkenId, _curWet);
            Shader.SetGlobalFloat(GlobalWaterlineYId, waterSurfaceY + 0.03f);
        }

        private void ApplyWaterTint(Color targetTint)
        {
            if (shoreWaterRenderer != null) shoreWaterRenderer.color = targetTint;
            if (deepWaterRenderer != null) deepWaterRenderer.color = targetTint;
        }

        private void EnsureProceduralSprites()
        {
            if (_pixelSprite == null)
            {
                _pixelTex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                _pixelTex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                _pixelTex.Apply();
                _pixelSprite = Sprite.Create(_pixelTex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 44f);
            }

            if (_leafSprite == null)
            {
                // Crisp 6x4 pixel-art leaf silhouette with selective dark tip
                _leafTex = new Texture2D(6, 4, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                Color c0 = Color.clear;
                Color c1 = Color.white;
                Color c2 = new Color(0.82f, 0.72f, 0.65f, 1f);
                _leafTex.SetPixels(new[]
                {
                    c0, c0, c1, c1, c2, c0,
                    c0, c1, c1, c1, c1, c2,
                    c2, c1, c1, c1, c0, c0,
                    c0, c2, c1, c0, c0, c0
                });
                _leafTex.Apply();
                _leafSprite = Sprite.Create(_leafTex, new Rect(0, 0, 6, 4), new Vector2(0.5f, 0.5f), 44f);
            }

            if (_splashSprite == null)
            {
                // Crisp 6x3 pixel rain-splash crown
                _splashTex = new Texture2D(6, 3, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                Color c0 = Color.clear;
                Color c1 = Color.white;
                _splashTex.SetPixels(new[]
                {
                    c0, c1, c1, c1, c1, c0,
                    c1, c0, c0, c0, c0, c1,
                    c1, c0, c0, c0, c0, c1
                });
                _splashTex.Apply();
                _splashSprite = Sprite.Create(_splashTex, new Rect(0, 0, 6, 3), new Vector2(0.5f, 0f), 44f);
            }

            if (_gradSprite == null)
            {
                _gradTex = new Texture2D(4, 32, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                for (int y = 0; y < 32; y++)
                {
                    float v = y / 31f; // 1 at top sky, 0 at ground
                    float a = Mathf.Lerp(0.18f, 1.0f, v * v);
                    Color row = new Color(1f, 1f, 1f, a);
                    for (int x = 0; x < 4; x++) _gradTex.SetPixel(x, y, row);
                }
                _gradTex.Apply();
                _gradSprite = Sprite.Create(_gradTex, new Rect(0, 0, 4, 32), new Vector2(0.5f, 0.5f), 16f);
            }

            if (_beamSprite == null)
            {
                _beamTex = new Texture2D(16, 32, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                for (int y = 0; y < 32; y++)
                {
                    float vy = y / 31f; // fades gently toward ground
                    float vFade = Mathf.Sin(Mathf.Clamp01(vy) * Mathf.PI * 0.88f);
                    for (int x = 0; x < 16; x++)
                    {
                        float ux = Mathf.Abs((x / 15f) * 2f - 1f);
                        float hFade = Mathf.SmoothStep(1f, 0f, ux);
                        _beamTex.SetPixel(x, y, new Color(1f, 1f, 1f, hFade * vFade));
                    }
                }
                _beamTex.Apply();
                _beamSprite = Sprite.Create(_beamTex, new Rect(0, 0, 16, 32), new Vector2(0.5f, 0.5f), 16f);
            }
        }

        private void EnsureRuntimePools()
        {
            if (!Application.isPlaying || _runtimeRoot != null) return;
            EnsureProceduralSprites();

            GameObject rootGo = new GameObject("_RuntimeAtmosphereVFX");
            rootGo.hideFlags = HideFlags.DontSave;
            rootGo.transform.SetParent(transform, false);
            _runtimeRoot = rootGo.transform;

            float camX = _cam != null ? _cam.transform.position.x : 0f;

            // 1. Vertical Atmospheric Weather Gradient Overlay
            GameObject gradGo = new GameObject("WeatherGradientOverlay");
            gradGo.transform.SetParent(_runtimeRoot, false);
            _weatherGradientSr = gradGo.AddComponent<SpriteRenderer>();
            _weatherGradientSr.sprite = _gradSprite;
            _weatherGradientSr.sortingOrder = 14;

            // 2. Diagonal Dappled Forest Sunbeams (2D God-Rays)
            _sunbeams = new SpriteRenderer[SunbeamCount];
            for (int i = 0; i < SunbeamCount; i++)
            {
                GameObject bGo = new GameObject("Sunbeam_" + i);
                bGo.transform.SetParent(_runtimeRoot, false);
                bGo.transform.localRotation = Quaternion.Euler(0f, 0f, -26f);
                bGo.transform.localScale = new Vector3(9.5f + (i % 2) * 3.5f, 7.8f, 1f);
                SpriteRenderer sr = bGo.AddComponent<SpriteRenderer>();
                sr.sprite = _beamSprite;
                sr.sortingOrder = 11;
                _sunbeams[i] = sr;
            }

            // 3. Underwater Sun Caustic Shafts & Water Surface Shimmer Glints
            _underwaterRays = new SpriteRenderer[UnderwaterRayCount];
            for (int i = 0; i < UnderwaterRayCount; i++)
            {
                GameObject urGo = new GameObject("UnderwaterSunShaft_" + i);
                urGo.transform.SetParent(_runtimeRoot, false);
                urGo.transform.localRotation = Quaternion.Euler(0f, 0f, -22f);
                urGo.transform.localScale = new Vector3(4.2f, 1.05f, 1f);
                SpriteRenderer sr = urGo.AddComponent<SpriteRenderer>();
                sr.sprite = _beamSprite;
                sr.sortingOrder = -1;
                _underwaterRays[i] = sr;
            }

            _waterGlints = new SpriteRenderer[WaterGlintCount];
            for (int i = 0; i < WaterGlintCount; i++)
            {
                GameObject wgGo = new GameObject("WaterSunGlint_" + i);
                wgGo.transform.SetParent(_runtimeRoot, false);
                wgGo.transform.localScale = new Vector3(4f + (i % 3) * 2f, 1f, 1f);
                SpriteRenderer sr = wgGo.AddComponent<SpriteRenderer>();
                sr.sprite = _pixelSprite;
                sr.sortingOrder = -1;
                _waterGlints[i] = sr;
            }

            // 4. Golden Floating Dust Motes
            _motes = new MoteParticle[MotePoolCount];
            for (int i = 0; i < MotePoolCount; i++)
            {
                GameObject mGo = new GameObject("SunMote_" + i);
                mGo.transform.SetParent(_runtimeRoot, false);
                SpriteRenderer sr = mGo.AddComponent<SpriteRenderer>();
                sr.sprite = _pixelSprite;
                sr.sortingOrder = 12;
                _motes[i] = new MoteParticle
                {
                    tr = mGo.transform,
                    sr = sr,
                    offset = new Vector2(Random.Range(-13f, 13f), Random.Range(-1.2f, 4.8f)),
                    phase = Random.Range(0f, Mathf.PI * 2f),
                    speed = Random.Range(0.7f, 1.5f)
                };
            }

            // 5. Swaying Falling Forest Leaves
            Color[] leafPalette =
            {
                new Color(0.93f, 0.52f, 0.19f, 1f),
                new Color(0.84f, 0.33f, 0.15f, 1f),
                new Color(0.96f, 0.73f, 0.25f, 1f),
                new Color(0.58f, 0.68f, 0.26f, 1f)
            };
            _leaves = new LeafParticle[LeafPoolCount];
            for (int i = 0; i < LeafPoolCount; i++)
            {
                GameObject lGo = new GameObject("FallingLeaf_" + i);
                lGo.transform.SetParent(_runtimeRoot, false);
                SpriteRenderer sr = lGo.AddComponent<SpriteRenderer>();
                sr.sprite = _leafSprite;
                sr.color = leafPalette[i % leafPalette.Length];
                sr.sortingOrder = (i % 3 == 0) ? 12 : -1;
                _leaves[i] = new LeafParticle
                {
                    tr = lGo.transform,
                    sr = sr,
                    x = camX + Random.Range(-14f, 10f),
                    y = Random.Range(-1.4f, 6.2f),
                    fallSpeed = Random.Range(0.45f, 0.88f),
                    swayAmp = Random.Range(0.55f, 1.25f),
                    swayFreq = Random.Range(1.3f, 2.3f),
                    phase = Random.Range(0f, Mathf.PI * 2f),
                    spinPhase = Random.Range(0f, Mathf.PI * 2f)
                };
            }

            // 6. Slanted Pixel Rain Streaks & Micro Rain-Splashes
            _rain = new RainParticle[RainPoolCount];
            for (int i = 0; i < RainPoolCount; i++)
            {
                bool fg = (i % 3 == 0);
                GameObject rGo = new GameObject("RainStreak_" + i);
                rGo.transform.SetParent(_runtimeRoot, false);
                rGo.transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
                rGo.transform.localScale = fg ? new Vector3(1.1f, 9.5f, 1f) : new Vector3(0.85f, 6.5f, 1f);
                SpriteRenderer sr = rGo.AddComponent<SpriteRenderer>();
                sr.sprite = _pixelSprite;
                sr.sortingOrder = fg ? 13 : -1;
                _rain[i] = new RainParticle
                {
                    tr = rGo.transform,
                    sr = sr,
                    x = camX + Random.Range(-15f, 15f),
                    y = Random.Range(-2.0f, 7.5f),
                    speed = fg ? Random.Range(13.5f, 17.5f) : Random.Range(9.5f, 13.0f),
                    isForeground = fg
                };
            }

            _splashes = new SplashParticle[SplashPoolCount];
            for (int i = 0; i < SplashPoolCount; i++)
            {
                GameObject spGo = new GameObject("RainSplash_" + i);
                spGo.transform.SetParent(_runtimeRoot, false);
                SpriteRenderer sr = spGo.AddComponent<SpriteRenderer>();
                sr.sprite = _splashSprite;
                sr.sortingOrder = 12;
                sr.enabled = false;
                _splashes[i] = new SplashParticle
                {
                    tr = spGo.transform,
                    sr = sr,
                    timer = 99f,
                    duration = 0.18f
                };
            }

            // 7. Drifting Pixel Snowflakes
            _snow = new SnowParticle[SnowPoolCount];
            for (int i = 0; i < SnowPoolCount; i++)
            {
                GameObject sGo = new GameObject("Snowflake_" + i);
                sGo.transform.SetParent(_runtimeRoot, false);
                float sz = (i % 4 == 0) ? 1.6f : 1.0f;
                sGo.transform.localScale = new Vector3(sz, sz, 1f);
                SpriteRenderer sr = sGo.AddComponent<SpriteRenderer>();
                sr.sprite = _pixelSprite;
                sr.sortingOrder = (i % 3 == 0) ? 13 : -1;
                _snow[i] = new SnowParticle
                {
                    tr = sGo.transform,
                    sr = sr,
                    x = camX + Random.Range(-15f, 15f),
                    y = Random.Range(-2.2f, 7.2f),
                    fallSpeed = Random.Range(0.75f, 1.55f),
                    driftAmp = Random.Range(0.35f, 0.95f),
                    phase = Random.Range(0f, Mathf.PI * 2f)
                };
            }
        }

        private void UpdateRuntimeVfx(float dt, Color targetGradCol)
        {
            if (_runtimeRoot == null) return;

            float camX = _cam != null ? _cam.transform.position.x : 0f;
            float camY = _cam != null ? _cam.transform.position.y : 1.2f;
            float halfH = _cam != null ? _cam.orthographicSize : 5.4f;
            float halfW = halfH * (_cam != null ? _cam.aspect : 1.78f);
            float t = Time.time;

            // 1. Camera-fitted atmospheric vertical weather gradient
            if (_weatherGradientSr != null)
            {
                _weatherGradientSr.transform.position = new Vector3(camX, camY, 0f);
                _weatherGradientSr.transform.localScale = new Vector3((halfW * 2.2f) / 0.25f, (halfH * 2.2f) / 2.0f, 1f);
                _weatherGradientSr.color = Color.Lerp(_weatherGradientSr.color, targetGradCol, 1f - Mathf.Exp(-3f * dt));
            }

            // 2. Diagonal Dappled Sunbeams + Underwater Caustic Shafts + Water Shimmer Glints + Dust Motes
            bool showSun = _curSunVfx > 0.02f;
            for (int i = 0; i < _sunbeams.Length; i++)
            {
                SpriteRenderer sr = _sunbeams[i];
                sr.enabled = showSun;
                if (!showSun) continue;

                float anchorX = -26f + i * 11.5f;
                float pulse = 0.72f + 0.28f * Mathf.Sin(t * 0.65f + i * 1.4f);
                sr.transform.position = new Vector3(anchorX + camX * 0.18f, 2.35f, 0f);
                sr.color = new Color(_curSunRimCol.r, _curSunRimCol.g, _curSunRimCol.b, 0.13f * _curSunVfx * pulse);
            }

            for (int i = 0; i < _underwaterRays.Length; i++)
            {
                SpriteRenderer sr = _underwaterRays[i];
                sr.enabled = showSun;
                if (!showSun) continue;

                float rx = 18.0f + i * 5.8f + Mathf.Sin(t * 0.55f + i) * 0.35f;
                float pulse = 0.65f + 0.35f * Mathf.Sin(t * 0.9f + i * 1.7f);
                sr.transform.position = new Vector3(rx, -3.18f, 0f);
                sr.color = new Color(0.76f, 0.96f, 1.00f, 0.16f * _curSunVfx * pulse);
            }

            for (int i = 0; i < _waterGlints.Length; i++)
            {
                SpriteRenderer sr = _waterGlints[i];
                sr.enabled = showSun;
                if (!showSun) continue;

                float gx = 15.6f + i * 2.7f + Mathf.Sin(t * 1.4f + i * 2.1f) * 0.45f;
                float gy = waterSurfaceY - 0.02f - (i % 3) * 0.04f;
                float twinkle = Mathf.Max(0f, Mathf.Sin(t * 2.6f + i * 1.9f));
                sr.transform.position = new Vector3(gx, gy, 0f);
                sr.color = new Color(1.00f, 0.94f, 0.64f, 0.78f * _curSunVfx * twinkle);
            }

            for (int i = 0; i < _motes.Length; i++)
            {
                ref MoteParticle m = ref _motes[i];
                m.sr.enabled = showSun;
                if (!showSun) continue;

                float mx = camX + m.offset.x + Mathf.Sin(t * 0.45f * m.speed + m.phase) * 0.85f;
                float my = m.offset.y + Mathf.Cos(t * 0.38f * m.speed + m.phase) * 0.45f;
                float glow = 0.45f + 0.55f * Mathf.Sin(t * 1.8f + m.phase);
                m.tr.position = new Vector3(mx, my, 0f);
                m.sr.color = new Color(1.00f, 0.93f, 0.66f, 0.72f * _curSunVfx * glow);
            }

            // 3. Swaying Falling Forest Leaves (only fall from forested left/shore side x < 14.5f)
            bool showLeaves = _curLeafVfx > 0.03f;
            for (int i = 0; i < _leaves.Length; i++)
            {
                ref LeafParticle lf = ref _leaves[i];
                lf.sr.enabled = showLeaves;
                if (!showLeaves) continue;

                lf.y -= lf.fallSpeed * dt;
                lf.x += (_curWind * 0.95f + Mathf.Sin(t * lf.swayFreq + lf.phase) * lf.swayAmp) * dt;
                float floorY = (lf.x > waterlineX) ? waterSurfaceY : groundSurfaceY;

                if (lf.y < floorY || lf.x > camX + halfW + 4f || lf.x < camX - halfW - 4f)
                {
                    float minSpawnX = Mathf.Max(-44f, camX - halfW - 1f);
                    float maxSpawnX = Mathf.Min(13.8f, camX + halfW + 1f);
                    if (maxSpawnX <= minSpawnX)
                    {
                        lf.sr.enabled = false;
                        continue;
                    }
                    lf.x = Random.Range(minSpawnX, maxSpawnX);
                    lf.y = camY + halfH + Random.Range(0.2f, 2.2f);
                }

                lf.tr.position = new Vector3(lf.x, lf.y, 0f);
                lf.tr.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 2.4f + lf.spinPhase) * 28f);
                Color c = lf.sr.color;
                c.a = _curLeafVfx * 0.92f;
                lf.sr.color = c;
            }

            // 4. Rainstorm Slanted Streaks & Surface Micro-Splashes
            bool showRain = _curRainVfx > 0.03f;
            for (int i = 0; i < _rain.Length; i++)
            {
                ref RainParticle rn = ref _rain[i];
                rn.sr.enabled = showRain;
                if (!showRain) continue;

                rn.y -= rn.speed * dt;
                rn.x -= rn.speed * 0.32f * dt;

                float impactY = (rn.x >= pierStartX && rn.x <= pierEndX)
                    ? groundSurfaceY
                    : ((rn.x > waterlineX) ? waterSurfaceY : groundSurfaceY);

                if (rn.y <= impactY)
                {
                    if (_curRainVfx > 0.35f && (i % 2 == 0))
                    {
                        SpawnRainSplash(rn.x, impactY);
                    }
                    rn.x = camX + Random.Range(-halfW - 2f, halfW + 5f);
                    rn.y = camY + halfH + Random.Range(0.4f, 3.5f);
                }

                rn.tr.position = new Vector3(rn.x, rn.y, 0f);
                float baseAlpha = rn.isForeground ? 0.62f : 0.38f;
                rn.sr.color = new Color(0.74f, 0.86f, 0.98f, baseAlpha * _curRainVfx);
            }

            for (int i = 0; i < _splashes.Length; i++)
            {
                ref SplashParticle sp = ref _splashes[i];
                if (!sp.sr.enabled) continue;
                sp.timer += dt;
                if (sp.timer >= sp.duration)
                {
                    sp.sr.enabled = false;
                }
                else
                {
                    float u = sp.timer / sp.duration;
                    sp.tr.localScale = new Vector3(0.8f + u * 0.6f, 1.1f - u * 0.4f, 1f);
                    sp.sr.color = new Color(0.84f, 0.93f, 1.00f, (1f - u) * 0.82f * _curRainVfx);
                }
            }

            // 5. Drifting Pixel Snowflakes
            bool showSnow = _curSnowVfx > 0.03f;
            for (int i = 0; i < _snow.Length; i++)
            {
                ref SnowParticle sn = ref _snow[i];
                sn.sr.enabled = showSnow;
                if (!showSnow) continue;

                sn.y -= sn.fallSpeed * dt;
                sn.x += (Mathf.Sin(t * 1.15f + sn.phase) * sn.driftAmp + _curWind * 0.35f) * dt;

                float floorY = (sn.x > waterlineX && (sn.x < pierStartX || sn.x > pierEndX)) ? waterSurfaceY : groundSurfaceY;
                if (sn.y <= floorY || sn.x < camX - halfW - 3f || sn.x > camX + halfW + 3f)
                {
                    sn.x = camX + Random.Range(-halfW - 2f, halfW + 2f);
                    sn.y = camY + halfH + Random.Range(0.2f, 2.8f);
                }

                sn.tr.position = new Vector3(sn.x, sn.y, 0f);
                sn.sr.color = new Color(0.96f, 0.98f, 1.00f, 0.88f * _curSnowVfx);
            }
        }

        private void SpawnRainSplash(float worldX, float worldY)
        {
            if (_splashes == null || _splashes.Length == 0) return;
            ref SplashParticle sp = ref _splashes[_splashCursor];
            _splashCursor = (_splashCursor + 1) % _splashes.Length;

            sp.timer = 0f;
            sp.tr.position = new Vector3(worldX, worldY, 0f);
            sp.tr.localScale = Vector3.one;
            sp.sr.enabled = true;
            sp.sr.color = new Color(0.84f, 0.93f, 1.00f, 0.82f * _curRainVfx);
        }
    }
}
