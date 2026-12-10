using System.Collections.Generic;
using UnityEngine;
using StrandedAngler.Data;

namespace StrandedAngler.World
{
    /// <summary>
    /// Adds crisp live 2D pixel-art weather overlays synchronized with WeatherPanoramaController / DayWeatherFSM:
    ///   - Rainstorm: slanted falling rain streaks, shimmering wet ground puddles, and animated raindrop ground splashes!
    ///   - Snow: thick snowy drift patches along the shore & dock + gentle drifting pixel snowflakes!
    ///   - Autumn (Fall): scattered fallen amber leaves on the ground + occasional drifting autumn leaves!
    /// </summary>
    public class WeatherEnvironmentFX2D : MonoBehaviour
    {
        [SerializeField] private WeatherPanoramaController panoramaController;
        [SerializeField] private DayWeatherFSM dayWeatherFsm;

        private const int RainDropCount = 54;
        private const int SnowFlakeCount = 46;
        private const int FallLeafCount = 14;
        private const int SplashRingCount = 12;

        private Camera _cam;
        private Sprite _pixelSprite;
        private PanoramaThemeMode _activeMode = (PanoramaThemeMode)(-1);

        private GameObject _rainRoot;
        private GameObject _snowRoot;
        private GameObject _autumnRoot;

        private class MovingParticle
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float speedX;
            public float speedY;
            public float phase;
            public float amp;
        }

        private class RainSplash
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float timer;
            public float duration;
        }

        private readonly List<MovingParticle> _rainDrops = new List<MovingParticle>();
        private readonly List<RainSplash> _rainSplashes = new List<RainSplash>();
        private readonly List<MovingParticle> _snowFlakes = new List<MovingParticle>();
        private readonly List<MovingParticle> _fallLeaves = new List<MovingParticle>();

        private void Awake()
        {
            if (panoramaController == null) panoramaController = FindAnyObjectByType<WeatherPanoramaController>();
            if (dayWeatherFsm == null) dayWeatherFsm = FindAnyObjectByType<DayWeatherFSM>();
            _cam = Camera.main;

            EnsurePixelSprite();
            BuildWeatherLayers();
        }

        private void OnEnable()
        {
            if (dayWeatherFsm != null)
            {
                dayWeatherFsm.onWeatherChanged.AddListener(HandleWeatherChanged);
            }
            SyncActiveWeather(force: true);
        }

        private void OnDisable()
        {
            if (dayWeatherFsm != null)
            {
                dayWeatherFsm.onWeatherChanged.RemoveListener(HandleWeatherChanged);
            }
        }

        private void HandleWeatherChanged(WeatherType _)
        {
            SyncActiveWeather(force: true);
        }

        private void Update()
        {
            if (_cam == null) _cam = Camera.main;
            SyncActiveWeather(force: false);

            float dt = Time.deltaTime;
            float camX = _cam != null ? _cam.transform.position.x : 0f;
            float camY = _cam != null ? _cam.transform.position.y : 1f;
            float halfW = _cam != null ? (_cam.orthographicSize * _cam.aspect + 2.5f) : 13f;
            float topY = camY + (_cam != null ? _cam.orthographicSize + 1.5f : 7f);
            float groundY = -1.50f;

            if (_activeMode == PanoramaThemeMode.Rainstorm)
            {
                UpdateParticles(_rainDrops, dt, camX, halfW, topY, groundY - 0.1f, sway: false);
                UpdateRainSplashes(_rainSplashes, dt, camX, halfW, groundY);
            }
            else if (_activeMode == PanoramaThemeMode.Snow)
            {
                UpdateParticles(_snowFlakes, dt, camX, halfW, topY, groundY, sway: true);
            }
            else if (_activeMode == PanoramaThemeMode.Autumn)
            {
                UpdateParticles(_fallLeaves, dt, camX, halfW, topY, groundY, sway: true);
            }
        }

        private void SyncActiveWeather(bool force)
        {
            PanoramaThemeMode target;
            if (panoramaController != null)
            {
                target = panoramaController.ActiveVegetationWeather;
            }
            else if (dayWeatherFsm != null)
            {
                target = dayWeatherFsm.CurrentWeather switch
                {
                    WeatherType.Snow => PanoramaThemeMode.Snow,
                    WeatherType.Rainstorm => PanoramaThemeMode.Rainstorm,
                    _ => PanoramaThemeMode.Autumn
                };
            }
            else
            {
                target = PanoramaThemeMode.DayNormal;
            }

            if (!force && target == _activeMode) return;
            _activeMode = target;

            if (_rainRoot != null) _rainRoot.SetActive(_activeMode == PanoramaThemeMode.Rainstorm);
            if (_snowRoot != null) _snowRoot.SetActive(_activeMode == PanoramaThemeMode.Snow);
            if (_autumnRoot != null) _autumnRoot.SetActive(_activeMode == PanoramaThemeMode.Autumn);
        }

        private void EnsurePixelSprite()
        {
            if (_pixelSprite != null) return;
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            _pixelSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
        }

        private void BuildWeatherLayers()
        {
            // ---- 1. RAINSTORM LAYER (Wet ground puddles + slanted rain streaks + splash ticks!) ----
            _rainRoot = new GameObject("FX_Rainstorm");
            _rainRoot.transform.SetParent(transform, false);

            // Shimmering wet puddles resting along shore ground & wooden dock!
            float[] puddleXs = { -26.5f, -21.0f, -15.8f, -10.4f, -6.2f, -1.8f, 3.6f, 8.8f, 12.6f, 18.5f, 24.0f, 27.6f };
            for (int i = 0; i < puddleXs.Length; i++)
            {
                float w = (i % 3 == 0) ? 2.6f : ((i % 2 == 0) ? 1.9f : 1.35f);
                CreateGroundPatch(_rainRoot.transform, $"WetPuddle_{i}", puddleXs[i], -1.51f, w, 0.09f,
                    new Color(0.28f, 0.48f, 0.66f, 0.62f), sortOrder: -2);
                CreateGroundPatch(_rainRoot.transform, $"WetGlint_{i}", puddleXs[i] - w * 0.15f, -1.49f, w * 0.42f, 0.04f,
                    new Color(0.70f, 0.88f, 0.98f, 0.52f), sortOrder: -1);
            }

            // Falling slanted rain streaks
            for (int i = 0; i < RainDropCount; i++)
            {
                GameObject drop = new GameObject($"Rain_{i}");
                drop.transform.SetParent(_rainRoot.transform, false);
                drop.transform.position = new Vector3(Random.Range(-15f, 15f), Random.Range(-1.5f, 8.5f), -0.4f);
                drop.transform.localScale = new Vector3(0.035f, Random.Range(0.45f, 0.78f), 1f);
                drop.transform.localRotation = Quaternion.Euler(0f, 0f, -13f);
                SpriteRenderer sr = drop.AddComponent<SpriteRenderer>();
                sr.sprite = _pixelSprite;
                sr.color = new Color(0.72f, 0.88f, 0.98f, Random.Range(0.32f, 0.62f));
                sr.sortingOrder = 12;

                _rainDrops.Add(new MovingParticle
                {
                    tr = drop.transform,
                    sr = sr,
                    speedX = -2.4f,
                    speedY = -Random.Range(12.5f, 16.5f)
                });
            }

            // Animated raindrop ground splashes!
            for (int i = 0; i < SplashRingCount; i++)
            {
                GameObject sp = new GameObject($"RainSplash_{i}");
                sp.transform.SetParent(_rainRoot.transform, false);
                SpriteRenderer sr = sp.AddComponent<SpriteRenderer>();
                sr.sprite = _pixelSprite;
                sr.color = new Color(0.78f, 0.93f, 1f, 0.75f);
                sr.sortingOrder = 5;
                _rainSplashes.Add(new RainSplash
                {
                    tr = sp.transform,
                    sr = sr,
                    timer = Random.Range(0f, 0.4f),
                    duration = Random.Range(0.24f, 0.42f)
                });
            }

            // ---- 2. SNOW LAYER (Thick snowy drift patches along ground & pier + drifting snowflakes!) ----
            _snowRoot = new GameObject("FX_Snow");
            _snowRoot.transform.SetParent(transform, false);

            // Fluffy snowdrift pillows along the shore and dock planks!
            for (float x = -34f; x <= 29.5f; x += 2.3f)
            {
                float w = 1.6f + ((Mathf.Abs(x) * 3.1f) % 1.4f);
                float h = x > 14.5f ? 0.11f : 0.18f; // thinner snow dusting on pier, deeper on ground!
                CreateGroundPatch(_snowRoot.transform, $"SnowDrift_{x:0}", x, -1.49f + h * 0.25f, w, h,
                    new Color(0.94f, 0.98f, 1f, 0.96f), sortOrder: -2);
                CreateGroundPatch(_snowRoot.transform, $"SnowShade_{x:0}", x, -1.52f, w * 0.92f, h * 0.45f,
                    new Color(0.74f, 0.86f, 0.96f, 0.85f), sortOrder: -3);
            }

            // Drifting pixel snowflakes
            for (int i = 0; i < SnowFlakeCount; i++)
            {
                GameObject flake = new GameObject($"Snow_{i}");
                flake.transform.SetParent(_snowRoot.transform, false);
                flake.transform.position = new Vector3(Random.Range(-15f, 15f), Random.Range(-1.4f, 8.5f), -0.4f);
                float sz = Random.Range(0.06f, 0.12f);
                flake.transform.localScale = new Vector3(sz, sz, 1f);
                SpriteRenderer sr = flake.AddComponent<SpriteRenderer>();
                sr.sprite = _pixelSprite;
                sr.color = new Color(0.95f, 0.98f, 1f, Random.Range(0.55f, 0.95f));
                sr.sortingOrder = 12;

                _snowFlakes.Add(new MovingParticle
                {
                    tr = flake.transform,
                    sr = sr,
                    speedX = Random.Range(-0.45f, -0.15f),
                    speedY = -Random.Range(1.0f, 2.2f),
                    phase = Random.Range(0f, 6.28f),
                    amp = Random.Range(0.45f, 1.15f)
                });
            }

            // ---- 3. AUTUMN / FALL LAYER (Fallen crunchy leaves on ground + stray drifting leaves!) ----
            _autumnRoot = new GameObject("FX_Autumn");
            _autumnRoot.transform.SetParent(transform, false);

            Color[] leafCols =
            {
                new Color(0.88f, 0.46f, 0.18f, 0.92f),
                new Color(0.72f, 0.28f, 0.16f, 0.92f),
                new Color(0.94f, 0.70f, 0.26f, 0.92f)
            };

            for (float x = -32f; x <= 14.2f; x += 1.35f)
            {
                int idx = Mathf.Abs(Mathf.RoundToInt(x * 7f)) % leafCols.Length;
                CreateGroundPatch(_autumnRoot.transform, $"FallenLeaf_{x:0}", x, -1.51f + (idx * 0.015f),
                    0.22f + (idx * 0.05f), 0.07f, leafCols[idx], sortOrder: -2);
            }

            for (int i = 0; i < FallLeafCount; i++)
            {
                GameObject lf = new GameObject($"DriftLeaf_{i}");
                lf.transform.SetParent(_autumnRoot.transform, false);
                lf.transform.position = new Vector3(Random.Range(-14f, 14f), Random.Range(-1.2f, 8.2f), -0.4f);
                lf.transform.localScale = new Vector3(0.14f, 0.08f, 1f);
                SpriteRenderer sr = lf.AddComponent<SpriteRenderer>();
                sr.sprite = _pixelSprite;
                sr.color = leafCols[i % leafCols.Length];
                sr.sortingOrder = 11;

                _fallLeaves.Add(new MovingParticle
                {
                    tr = lf.transform,
                    sr = sr,
                    speedX = Random.Range(-0.9f, -0.35f),
                    speedY = -Random.Range(0.75f, 1.45f),
                    phase = Random.Range(0f, 6.28f),
                    amp = Random.Range(0.8f, 1.6f)
                });
            }
        }

        private void CreateGroundPatch(Transform parent, string name, float x, float y, float w, float h, Color col, int sortOrder)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, y, -0.05f);
            go.transform.localScale = new Vector3(w, h, 1f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _pixelSprite;
            sr.color = col;
            sr.sortingOrder = sortOrder;
        }

        private static void UpdateParticles(List<MovingParticle> list, float dt, float camX, float halfW, float topY, float bottomY, bool sway)
        {
            float t = Time.time;
            for (int i = 0; i < list.Count; i++)
            {
                MovingParticle p = list[i];
                if (p.tr == null) continue;
                Vector3 pos = p.tr.position;
                float vx = p.speedX + (sway ? Mathf.Sin(t * 2.2f + p.phase) * p.amp : 0f);
                pos.x += vx * dt;
                pos.y += p.speedY * dt;

                if (pos.y < bottomY)
                {
                    pos.y = topY + Random.Range(0f, 1.5f);
                    pos.x = camX + Random.Range(-halfW, halfW);
                }
                else if (pos.x < camX - halfW - 1f) pos.x += halfW * 2f;
                else if (pos.x > camX + halfW + 1f) pos.x -= halfW * 2f;

                p.tr.position = pos;
                if (sway)
                {
                    p.tr.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3.1f + p.phase) * 28f);
                }
            }
        }

        private static void UpdateRainSplashes(List<RainSplash> splashes, float dt, float camX, float halfW, float groundY)
        {
            for (int i = 0; i < splashes.Count; i++)
            {
                RainSplash s = splashes[i];
                if (s.tr == null) continue;
                s.timer += dt;
                if (s.timer >= s.duration)
                {
                    s.timer = 0f;
                    s.duration = Random.Range(0.22f, 0.38f);
                    float rx = camX + Random.Range(-halfW * 0.9f, halfW * 0.9f);
                    s.tr.position = new Vector3(rx, groundY + 0.02f, -0.15f);
                }

                float k = s.timer / Mathf.Max(0.05f, s.duration);
                s.tr.localScale = new Vector3(Mathf.Lerp(0.08f, 0.36f, k), Mathf.Lerp(0.14f, 0.04f, k), 1f);
                Color c = s.sr.color;
                c.a = (1f - k) * 0.72f;
                s.sr.color = c;
            }
        }
    }
}
