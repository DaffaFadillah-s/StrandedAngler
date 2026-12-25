using UnityEngine;
using UnityEngine.UI;
using StrandedAngler.NPC;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Dynamic atmospheric fog overlay that visibly thickens and shifts toward an eerie emerald-grey
    /// haze across the screen as Lake Haze (EcoHorrorManager.EcosystemCorruption 0..100%) climbs.
    /// Zero changes to DayWeatherFSM or WeatherPanoramaController; sits cleanly behind interactive modals.
    /// </summary>
    public class LakeHazeFogOverlayUI : MonoBehaviour
    {
        [SerializeField] private EcoHorrorManager ecoHorrorManager;

        private bool _built;
        private float _currentIntensity;
        private float _targetIntensity;
        private float _driftTime;

        private Image _vignetteImg;
        private RawImage _lowMistLayer;
        private RawImage _highMistLayer;
        private Texture2D _mistTex;

        private void Awake()
        {
            if (ecoHorrorManager == null) ecoHorrorManager = FindAnyObjectByType<EcoHorrorManager>();
            EnsureBuilt();
        }

        private void OnEnable()
        {
            if (ecoHorrorManager == null) ecoHorrorManager = FindAnyObjectByType<EcoHorrorManager>();
            if (ecoHorrorManager != null)
            {
                ecoHorrorManager.onFogIntensityUpdated.AddListener(HandleFogIntensityUpdated);
                _targetIntensity = ecoHorrorManager.NormalizedHorrorFactor;
                _currentIntensity = _targetIntensity;
                ApplyFogVisuals();
            }
        }

        private void OnDisable()
        {
            if (ecoHorrorManager != null)
            {
                ecoHorrorManager.onFogIntensityUpdated.RemoveListener(HandleFogIntensityUpdated);
            }
        }

        private void OnDestroy()
        {
            if (_mistTex != null) Destroy(_mistTex);
        }

        private void HandleFogIntensityUpdated(float normalized)
        {
            _targetIntensity = Mathf.Clamp01(normalized);
        }

        private void Update()
        {
            if (ecoHorrorManager != null)
            {
                _targetIntensity = ecoHorrorManager.NormalizedHorrorFactor;
            }

            _currentIntensity = Mathf.MoveTowards(_currentIntensity, _targetIntensity, Time.unscaledDeltaTime * 0.45f);
            _driftTime += Time.unscaledDeltaTime * Mathf.Lerp(0.015f, 0.055f, _currentIntensity);
            ApplyFogVisuals();
        }

        private void ApplyFogVisuals()
        {
            if (!_built) return;

            float k = _currentIntensity;
            // Below 5% lake haze stays completely clear; ramps steadily from creeping mist to suffocating horror fog!
            float shaped = Mathf.Clamp01((k - 0.04f) / 0.96f);
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 1.4f) * 0.08f * shaped;

            if (_lowMistLayer != null)
            {
                _lowMistLayer.uvRect = new Rect(_driftTime, 0f, 1.4f, 1f);
                Color lowCol = Color.Lerp(
                    new Color(0.55f, 0.74f, 0.72f, 0f),
                    new Color(0.24f, 0.56f, 0.48f, 0.62f * pulse),
                    shaped);
                _lowMistLayer.color = lowCol;
            }

            if (_highMistLayer != null)
            {
                _highMistLayer.uvRect = new Rect(-_driftTime * 0.65f + 0.3f, 0f, 1.2f, 1f);
                Color highCol = Color.Lerp(
                    new Color(0.32f, 0.48f, 0.52f, 0f),
                    new Color(0.14f, 0.34f, 0.32f, 0.48f * pulse),
                    shaped * shaped);
                _highMistLayer.color = highCol;
            }

            if (_vignetteImg != null)
            {
                float vigAlpha = Mathf.Lerp(0f, 0.72f, shaped * shaped) * pulse;
                _vignetteImg.color = new Color(0.02f, 0.09f, 0.08f, vigAlpha);
            }
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            RectTransform rt = GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            _mistTex = BuildSeamlessMistTexture(128, 64);

            // 1. Lower creeping shoreline mist ribbon
            GameObject lowObj = new GameObject("HazeMist_Low", typeof(RectTransform), typeof(RawImage));
            lowObj.transform.SetParent(transform, false);
            RectTransform lRt = lowObj.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0f, 0f);
            lRt.anchorMax = new Vector2(1f, 0.58f);
            lRt.offsetMin = Vector2.zero;
            lRt.offsetMax = Vector2.zero;
            _lowMistLayer = lowObj.GetComponent<RawImage>();
            _lowMistLayer.texture = _mistTex;
            _lowMistLayer.color = Color.clear;
            _lowMistLayer.raycastTarget = false;

            // 2. Full-height eerie billowing fog curtain
            GameObject highObj = new GameObject("HazeMist_Full", typeof(RectTransform), typeof(RawImage));
            highObj.transform.SetParent(transform, false);
            RectTransform hRt = highObj.GetComponent<RectTransform>();
            hRt.anchorMin = Vector2.zero;
            hRt.anchorMax = Vector2.one;
            hRt.offsetMin = Vector2.zero;
            hRt.offsetMax = Vector2.zero;
            _highMistLayer = highObj.GetComponent<RawImage>();
            _highMistLayer.texture = _mistTex;
            _highMistLayer.color = Color.clear;
            _highMistLayer.raycastTarget = false;

            // 3. Creeping corner vignette closing in at high Lake Haze
            GameObject vigObj = new GameObject("HazeVignette", typeof(RectTransform), typeof(Image));
            vigObj.transform.SetParent(transform, false);
            RectTransform vRt = vigObj.GetComponent<RectTransform>();
            vRt.anchorMin = Vector2.zero;
            vRt.anchorMax = Vector2.one;
            vRt.offsetMin = Vector2.zero;
            vRt.offsetMax = Vector2.zero;
            _vignetteImg = vigObj.GetComponent<Image>();
            _vignetteImg.sprite = BuildInverseVignetteSprite(96);
            _vignetteImg.color = Color.clear;
            _vignetteImg.raycastTarget = false;
        }

        private static Texture2D BuildSeamlessMistTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp
            };

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                // Thickest along bottom & mid, softly fading at top edge
                float verticalFade = Mathf.Sin(Mathf.Clamp01(v) * Mathf.PI) * (1f - v * 0.45f);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w * Mathf.PI * 2f;
                    float wave1 = 0.5f + 0.5f * Mathf.Sin(u * 2f + v * 3.2f);
                    float wave2 = 0.5f + 0.5f * Mathf.Sin(u * 5f - v * 4.5f + 1.3f);
                    float wave3 = 0.5f + 0.5f * Mathf.Cos(u * 3f + v * 6.0f);
                    float density = (wave1 * 0.5f + wave2 * 0.3f + wave3 * 0.2f) * verticalFade;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(density)));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Sprite BuildInverseVignetteSprite(int sz)
        {
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = Mathf.Clamp01((dist - 0.35f) / 0.85f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, edge * edge));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), sz);
        }
    }
}
