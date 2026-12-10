using UnityEngine;
using StrandedAngler.Data;
using StrandedAngler.Visuals;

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

        [Header("Weather-Reactive Trees (6f 192x256) & Bushes")]
        [SerializeField] private Sprite[] normalTreeFrames;
        [SerializeField] private Sprite[] fallBareTreeFrames;
        [SerializeField] private Sprite[] snowTreeFrames;
        [SerializeField] private Sprite[] wetRainTreeFrames;

        [SerializeField] private Sprite normalBushSprite;
        [SerializeField] private Sprite normalBushWideSprite;
        [SerializeField] private Sprite fallBareBushSprite;
        [SerializeField] private Sprite fallBareBushWideSprite;
        [SerializeField] private Sprite snowBushSprite;
        [SerializeField] private Sprite snowBushWideSprite;
        [SerializeField] private Sprite wetRainBushSprite;
        [SerializeField] private Sprite wetRainBushWideSprite;

        [Header("Theme Selection")]
        [SerializeField] private PanoramaThemeMode themeMode = PanoramaThemeMode.AutoFromWeather;
        [SerializeField] private PanoramaThemeMode editorDefaultPreview = PanoramaThemeMode.DayNormal;
        [SerializeField] private bool switchToMoonlitAtNight = true;
        [Range(0.5f, 0.95f)]
        [SerializeField] private float nightStartProgress = 0.72f;
        [Tooltip("Seconds to smoothly crossfade when manually toggling Day <-> Night.")]
        [SerializeField] private float manualTransitionSeconds = 2.6f;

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
        private PanoramaThemeMode _lastAppliedVegMode = (PanoramaThemeMode)(-1);
        private float _currentNightBlend = -1f;
        private float _lastPaintedNightBlend = -1f;

        public PanoramaThemeMode ActiveVegetationWeather => ResolvePhysicalWeather();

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
            if (Application.isPlaying)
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
            dayWeatherFsm.onTimeOfDayChanged.RemoveListener(OnTimeOfDayChanged);
            dayWeatherFsm.onTimeOfDayChanged.AddListener(OnTimeOfDayChanged);
        }

        private void UnsubscribeWeather()
        {
            if (dayWeatherFsm == null) return;
            dayWeatherFsm.onWeatherChanged.RemoveListener(OnWeatherChanged);
            dayWeatherFsm.onTimeOfDayChanged.RemoveListener(OnTimeOfDayChanged);
        }

        private void EnsureNightOverlay()
        {
            if (_nightOverlaySr != null) return;
            Transform existing = transform.Find("BG_Night_Moonlit_Overlay");
            if (existing != null)
            {
                _nightOverlaySr = existing.GetComponent<SpriteRenderer>();
            }
            if (_nightOverlaySr == null && Application.isPlaying)
            {
                GameObject overlayGo = new GameObject("BG_Night_Moonlit_Overlay");
                overlayGo.transform.SetParent(transform, false);
                overlayGo.transform.localPosition = Vector3.zero;
                overlayGo.transform.localRotation = Quaternion.identity;
                overlayGo.transform.localScale = Vector3.one;
                _nightOverlaySr = overlayGo.AddComponent<SpriteRenderer>();
            }
            if (_nightOverlaySr != null)
            {
                _nightOverlaySr.sprite = creepyMoonlitSprite;
                _nightOverlaySr.sortingOrder = -49; // smoothly fades right over base daytime panorama (-50)!
            }
        }

        private float ResolveTargetNightBlend()
        {
            if (themeMode == PanoramaThemeMode.CreepyMoonlit) return 1f;
            if (themeMode != PanoramaThemeMode.AutoFromWeather) return 0f;
            if (!Application.isPlaying) return editorDefaultPreview == PanoramaThemeMode.CreepyMoonlit ? 1f : 0f;
            if (!switchToMoonlitAtNight || dayWeatherFsm == null) return 0f;

            return Mathf.Clamp01(dayWeatherFsm.NightFactor);
        }

        private void OnWeatherChanged(WeatherType _)
        {
            ApplyTheme(force: true);
        }

        private void OnTimeOfDayChanged(bool _)
        {
            // Smoothly let _currentNightBlend glide toward the new NightFactor (never snap!)
            ApplyTheme(force: false);
        }

        private PanoramaThemeMode ResolveDayWeatherTheme()
        {
            if (themeMode != PanoramaThemeMode.AutoFromWeather && themeMode != PanoramaThemeMode.CreepyMoonlit)
                return themeMode;

            if (!Application.isPlaying)
                return editorDefaultPreview == PanoramaThemeMode.CreepyMoonlit ? PanoramaThemeMode.DayNormal : editorDefaultPreview;

            if (dayWeatherFsm == null)
                return editorDefaultPreview;

            return dayWeatherFsm.CurrentWeather switch
            {
                WeatherType.Autumn => PanoramaThemeMode.Autumn,
                WeatherType.Snow => PanoramaThemeMode.Snow,
                WeatherType.Rainstorm => PanoramaThemeMode.Rainstorm,
                _ => PanoramaThemeMode.DayNormal
            };
        }

        private PanoramaThemeMode ResolvePhysicalWeather()
        {
            return ResolveDayWeatherTheme();
        }

        private void ApplyTheme(bool force)
        {
            if (_sr == null) return;

            PanoramaThemeMode dayTheme = ResolveDayWeatherTheme();
            PanoramaThemeMode vegMode = ResolvePhysicalWeather();
            float targetNight = ResolveTargetNightBlend();

            if (_currentNightBlend < 0f || !Application.isPlaying)
            {
                _currentNightBlend = targetNight;
            }
            else
            {
                float maxStep = Time.deltaTime / Mathf.Max(0.35f, manualTransitionSeconds);
                _currentNightBlend = Mathf.MoveTowards(_currentNightBlend, targetNight, maxStep);
            }

            bool weatherChanged = force || dayTheme != _lastAppliedTheme || vegMode != _lastAppliedVegMode;
            bool nightBlendChanged = force || Mathf.Abs(_currentNightBlend - _lastPaintedNightBlend) > 0.002f;
            if (!weatherChanged && !nightBlendChanged) return;

            _lastAppliedTheme = dayTheme;
            _lastAppliedVegMode = vegMode;
            _lastPaintedNightBlend = _currentNightBlend;

            // Base layer always holds the daytime weather panorama!
            Sprite dayChosen = dayTheme switch
            {
                PanoramaThemeMode.DayNormal => dayNormalSprite,
                PanoramaThemeMode.Autumn => autumnSprite,
                PanoramaThemeMode.Snow => snowSprite,
                PanoramaThemeMode.Rainstorm => rainstormSprite,
                _ => dayNormalSprite
            };

            if (!Application.isPlaying && targetNight >= 0.99f && creepyMoonlitSprite != null)
            {
                _sr.sprite = creepyMoonlitSprite;
                _sr.color = Color.white;
            }
            else
            {
                if (dayChosen != null) _sr.sprite = dayChosen;
                // Subtle warm sunset/dusk blush right in the middle of the Day -> Night transition!
                float duskPeak = Mathf.Sin(_currentNightBlend * Mathf.PI);
                _sr.color = Color.Lerp(Color.white, new Color(1.00f, 0.72f, 0.56f, 1f), duskPeak * 0.50f);
            }
            _sr.sortingOrder = -50;

            // Smooth alpha crossfade of the Creepy Moonlit Night panorama right over the daytime sky!
            EnsureNightOverlay();
            if (_nightOverlaySr != null && creepyMoonlitSprite != null)
            {
                _nightOverlaySr.sprite = creepyMoonlitSprite;
                _nightOverlaySr.sortingOrder = -49;
                float smoothAlpha = Mathf.SmoothStep(0f, 1f, _currentNightBlend);
                _nightOverlaySr.color = new Color(1f, 1f, 1f, smoothAlpha);
                _nightOverlaySr.enabled = smoothAlpha > 0.005f;
            }

            if (weatherChanged)
            {
                ApplyWeatherVegetationAndGround(vegMode);
            }
            ApplyAtmosphericPalette(dayTheme, vegMode, _currentNightBlend);
        }

        private void ApplyWeatherVegetationAndGround(PanoramaThemeMode vegMode)
        {
            if (worldRoot == null) return;

            Sprite[] chosenTree;
            Sprite chosenBush, chosenBushWide;
            float treeFps;

            switch (vegMode)
            {
                case PanoramaThemeMode.Autumn:
                    chosenTree = (fallBareTreeFrames != null && fallBareTreeFrames.Length > 0) ? fallBareTreeFrames : normalTreeFrames;
                    chosenBush = fallBareBushSprite != null ? fallBareBushSprite : normalBushSprite;
                    chosenBushWide = fallBareBushWideSprite != null ? fallBareBushWideSprite : normalBushWideSprite;
                    treeFps = 4.6f;
                    break;

                case PanoramaThemeMode.Snow:
                    chosenTree = (snowTreeFrames != null && snowTreeFrames.Length > 0) ? snowTreeFrames : normalTreeFrames;
                    chosenBush = snowBushSprite != null ? snowBushSprite : normalBushSprite;
                    chosenBushWide = snowBushWideSprite != null ? snowBushWideSprite : normalBushWideSprite;
                    treeFps = 3.8f;
                    break;

                case PanoramaThemeMode.Rainstorm:
                    chosenTree = (wetRainTreeFrames != null && wetRainTreeFrames.Length > 0) ? wetRainTreeFrames : normalTreeFrames;
                    chosenBush = wetRainBushSprite != null ? wetRainBushSprite : normalBushSprite;
                    chosenBushWide = wetRainBushWideSprite != null ? wetRainBushWideSprite : normalBushWideSprite;
                    treeFps = 7.8f; // faster wind sway + animated dripping rain droplets!
                    break;

                default:
                    chosenTree = normalTreeFrames;
                    chosenBush = normalBushSprite;
                    chosenBushWide = normalBushWideSprite;
                    treeFps = 5.0f;
                    break;
            }

            SwapLayerVegetation(worldRoot.Find("Parallax_Far_Forest"), chosenTree, chosenBush, chosenBushWide, treeFps);
            SwapLayerVegetation(worldRoot.Find("Parallax_Mid_Forest"), chosenTree, chosenBush, chosenBushWide, treeFps);
            SwapLayerVegetation(worldRoot.Find("Near_Forest"), chosenTree, chosenBush, chosenBushWide, treeFps);
            SwapLayerVegetation(worldRoot.Find("Parallax_Foreground"), chosenTree, chosenBush, chosenBushWide, treeFps);
        }

        private static void SwapLayerVegetation(Transform layer, Sprite[] treeFrames, Sprite bushReg, Sprite bushWide, float treeFps)
        {
            if (layer == null) return;
            for (int i = 0; i < layer.childCount; i++)
            {
                Transform child = layer.GetChild(i);
                SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
                if (sr == null) continue;

                PixelSpriteAnimator anim = child.GetComponent<PixelSpriteAnimator>();
                bool isBush = anim == null && (child.name.IndexOf("Bush", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                               (sr.sprite != null && sr.sprite.name.IndexOf("Bush", System.StringComparison.OrdinalIgnoreCase) >= 0));

                if (isBush)
                {
                    bool useWide = (child.name.IndexOf("Wide", System.StringComparison.OrdinalIgnoreCase) >= 0) ||
                                   (sr.sprite != null && sr.sprite.name.IndexOf("Wide", System.StringComparison.OrdinalIgnoreCase) >= 0) ||
                                   (i % 2 == 1);
                    Sprite targetBush = useWide ? (bushWide != null ? bushWide : bushReg) : (bushReg != null ? bushReg : bushWide);
                    if (targetBush != null) sr.sprite = targetBush;
                }
                else if (treeFrames != null && treeFrames.Length > 0)
                {
                    if (anim != null)
                    {
                        anim.SwapClipPreservePhase(treeFrames);
                        anim.SetSpeed(treeFps + (i % 3) * 0.6f);
                    }
                    else
                    {
                        sr.sprite = treeFrames[i % treeFrames.Length];
                    }
                }
            }
        }

        private void ApplyAtmosphericPalette(PanoramaThemeMode dayTheme, PanoramaThemeMode vegMode, float nightBlend)
        {
            Color camBg;
            Color farA, farB, midA, midB, nearA, nearB, foreA, foreB, fogColor;

            switch (dayTheme)
            {
                case PanoramaThemeMode.Autumn:
                    camBg = new Color(0.56f, 0.56f, 0.68f, 1f);
                    farA = new Color(0.68f, 0.58f, 0.54f, 1f);  farB = new Color(0.80f, 0.68f, 0.58f, 1f);
                    midA = new Color(0.82f, 0.72f, 0.62f, 1f);  midB = new Color(0.95f, 0.84f, 0.72f, 1f);
                    nearA = new Color(0.95f, 0.88f, 0.80f, 1f); nearB = new Color(1.00f, 0.95f, 0.88f, 1f);
                    foreA = new Color(0.24f, 0.18f, 0.16f, 1f); foreB = new Color(0.32f, 0.24f, 0.20f, 1f);
                    fogColor = new Color(0.96f, 0.84f, 0.68f, 0.10f);
                    break;

                case PanoramaThemeMode.Snow:
                    camBg = new Color(0.75f, 0.82f, 0.87f, 1f);
                    farA = new Color(0.74f, 0.82f, 0.88f, 1f);  farB = new Color(0.84f, 0.90f, 0.94f, 1f);
                    midA = new Color(0.84f, 0.90f, 0.94f, 1f);  midB = new Color(0.94f, 0.97f, 1.00f, 1f);
                    nearA = new Color(0.92f, 0.96f, 1.00f, 1f); nearB = new Color(1.00f, 1.00f, 1.00f, 1f);
                    foreA = new Color(0.32f, 0.40f, 0.48f, 1f); foreB = new Color(0.42f, 0.50f, 0.58f, 1f);
                    fogColor = new Color(0.90f, 0.95f, 0.99f, 0.14f);
                    break;

                case PanoramaThemeMode.Rainstorm:
                    camBg = new Color(0.24f, 0.29f, 0.34f, 1f);
                    farA = new Color(0.36f, 0.44f, 0.50f, 1f);  farB = new Color(0.46f, 0.54f, 0.60f, 1f);
                    midA = new Color(0.52f, 0.60f, 0.64f, 1f);  midB = new Color(0.64f, 0.72f, 0.76f, 1f);
                    nearA = new Color(0.74f, 0.80f, 0.84f, 1f); nearB = new Color(0.84f, 0.88f, 0.90f, 1f);
                    foreA = new Color(0.14f, 0.18f, 0.22f, 1f); foreB = new Color(0.20f, 0.24f, 0.28f, 1f);
                    fogColor = new Color(0.66f, 0.74f, 0.80f, 0.14f);
                    break;

                default: // DayNormal
                    camBg = new Color(0.66f, 0.78f, 0.85f, 1f);
                    farA = new Color(0.58f, 0.72f, 0.76f, 1f);  farB = new Color(0.70f, 0.82f, 0.84f, 1f);
                    midA = new Color(0.78f, 0.86f, 0.84f, 1f);  midB = new Color(0.90f, 0.95f, 0.92f, 1f);
                    nearA = new Color(0.92f, 0.96f, 0.94f, 1f); nearB = new Color(1.00f, 1.00f, 1.00f, 1f);
                    foreA = new Color(0.22f, 0.28f, 0.26f, 1f); foreB = new Color(0.30f, 0.36f, 0.34f, 1f);
                    fogColor = new Color(0.86f, 0.93f, 0.96f, 0.09f);
                    break;
            }

            // Smoothly blend through warm Dusk twilight into deep Creepy Moonlit Night!
            if (nightBlend > 0.001f)
            {
                float nb = Mathf.SmoothStep(0f, 1f, nightBlend);
                float dusk = Mathf.Sin(nightBlend * Mathf.PI);

                Color nCamBg = new Color(0.05f, 0.06f, 0.11f, 1f);
                Color nFarA  = new Color(0.17f, 0.23f, 0.36f, 1f);  Color nFarB  = new Color(0.24f, 0.31f, 0.44f, 1f);
                Color nMidA  = new Color(0.34f, 0.40f, 0.52f, 1f);  Color nMidB  = new Color(0.46f, 0.52f, 0.64f, 1f);
                Color nNearA = new Color(0.64f, 0.70f, 0.80f, 1f);  Color nNearB = new Color(0.76f, 0.82f, 0.90f, 1f);
                Color nForeA = new Color(0.06f, 0.08f, 0.15f, 1f);  Color nForeB = new Color(0.10f, 0.13f, 0.22f, 1f);
                Color nFog   = new Color(0.58f, 0.70f, 0.84f, 0.13f);

                Color duskGlow = new Color(0.92f, 0.52f, 0.44f, 1f);
                Color duskFog  = new Color(0.96f, 0.62f, 0.54f, 0.13f);

                camBg = Color.Lerp(Color.Lerp(camBg, nCamBg, nb), new Color(0.36f, 0.22f, 0.34f, 1f), dusk * 0.45f);
                farA  = Color.Lerp(Color.Lerp(farA,  nFarA,  nb), duskGlow * 0.65f, dusk * 0.32f);
                farB  = Color.Lerp(Color.Lerp(farB,  nFarB,  nb), duskGlow * 0.75f, dusk * 0.32f);
                midA  = Color.Lerp(Color.Lerp(midA,  nMidA,  nb), duskGlow * 0.82f, dusk * 0.26f);
                midB  = Color.Lerp(Color.Lerp(midB,  nMidB,  nb), duskGlow * 0.90f, dusk * 0.26f);
                nearA = Color.Lerp(Color.Lerp(nearA, nNearA, nb), duskGlow, dusk * 0.22f);
                nearB = Color.Lerp(Color.Lerp(nearB, nNearB, nb), duskGlow, dusk * 0.22f);
                foreA = Color.Lerp(foreA, nForeA, nb);
                foreB = Color.Lerp(foreB, nForeB, nb);
                fogColor = Color.Lerp(Color.Lerp(fogColor, nFog, nb), duskFog, dusk * 0.45f);
            }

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

            // Update Ground (Shore Dirt + Ground Top Surface) and Wooden Pier wetness/snow + smooth dusk/night fade!
            Color shoreCol, topCol, pierCol;
            switch (vegMode)
            {
                case PanoramaThemeMode.Snow:
                    shoreCol = new Color(0.28f, 0.31f, 0.38f, 1f);
                    topCol   = new Color(0.92f, 0.96f, 1.00f, 1f);
                    pierCol  = new Color(0.86f, 0.92f, 0.99f, 1f);
                    break;

                case PanoramaThemeMode.Rainstorm:
                    shoreCol = new Color(0.16f, 0.13f, 0.12f, 1f);
                    topCol   = new Color(0.16f, 0.25f, 0.22f, 1f);
                    pierCol  = new Color(0.56f, 0.62f, 0.70f, 1f);
                    break;

                case PanoramaThemeMode.Autumn:
                    shoreCol = new Color(0.36f, 0.24f, 0.18f, 1f);
                    topCol   = new Color(0.76f, 0.42f, 0.18f, 1f);
                    pierCol  = Color.white;
                    break;

                default:
                    shoreCol = new Color(0.34f, 0.25f, 0.18f, 1f);
                    topCol   = new Color(0.28f, 0.48f, 0.26f, 1f);
                    pierCol  = Color.white;
                    break;
            }

            if (nightBlend > 0.001f)
            {
                float nb = Mathf.SmoothStep(0f, 1f, nightBlend);
                shoreCol = Color.Lerp(shoreCol, new Color(0.08f, 0.10f, 0.18f, 1f), 0.45f * nb);
                topCol   = Color.Lerp(topCol,   new Color(0.22f, 0.28f, 0.42f, 1f), 0.38f * nb);
                pierCol  = Color.Lerp(pierCol,  new Color(0.55f, 0.65f, 0.85f, 1f), 0.35f * nb);
            }

            Transform shoreT = worldRoot.Find("Ground_AutumnShore");
            if (shoreT != null)
            {
                SpriteRenderer sr = shoreT.GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = shoreCol;
            }
            Transform topMossT = worldRoot.Find("Ground_TopMoss");
            if (topMossT != null)
            {
                SpriteRenderer sr = topMossT.GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = topCol;
            }
            Transform pierT = worldRoot.Find("Pier_Wood");
            if (pierT != null)
            {
                SpriteRenderer sr = pierT.GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = pierCol;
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
