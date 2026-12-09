using UnityEngine;
using StrandedAngler.Visuals;

namespace StrandedAngler.World
{
    /// <summary>
    /// Makes the campfire feel alive: flame tongues stretch with smooth noise and a soft glow pulses.
    /// Flame transforms are plain child sprites for now (art is swapped in during the polish phase).
    /// </summary>
    public class CampfireFlicker : MonoBehaviour
    {
        [SerializeField] private Transform[] flames;
        [SerializeField] private float flickerSpeed = 7f;
        [SerializeField] private float flickerAmount = 0.28f;
        [SerializeField] private Color glowColor = new Color(1f, 0.55f, 0.18f, 0.34f);
        [SerializeField] private float glowScale = 3.4f;
        [SerializeField] private Vector3 glowLocalOffset = new Vector3(0f, 0.6f, 0f);

        private SpriteRenderer _glow;
        private Vector3[] _baseScale;
        private float[] _bottomY;
        private float _seed;

        private void Awake()
        {
            _seed = Random.value * 100f;

            var glowObj = new GameObject("Campfire_Glow");
            glowObj.transform.SetParent(transform, false);
            glowObj.transform.localPosition = glowLocalOffset;
            glowObj.transform.localScale = Vector3.one * glowScale;
            _glow = glowObj.AddComponent<SpriteRenderer>();
            _glow.sprite = SoftGlowSprite.Get();
            _glow.color = glowColor;
            _glow.sortingOrder = -2;

            int count = flames != null ? flames.Length : 0;
            _baseScale = new Vector3[count];
            _bottomY = new float[count];
            for (int i = 0; i < count; i++)
            {
                if (flames[i] == null) continue;
                _baseScale[i] = flames[i].localScale;
                _bottomY[i] = flames[i].localPosition.y - _baseScale[i].y * 0.5f;
            }
        }

        private void Update()
        {
            float t = Time.time * flickerSpeed + _seed;

            for (int i = 0; i < _baseScale.Length; i++)
            {
                Transform flame = flames[i];
                if (flame == null) continue;

                float n = Mathf.PerlinNoise(t + i * 3.1f, i * 7.7f);
                float n2 = Mathf.PerlinNoise(t * 0.7f + 11f, i * 2.3f);
                float stretch = 1f + (n - 0.5f) * 2f * flickerAmount;
                float sway = 1f + (n2 - 0.5f) * 0.2f;

                Vector3 s = new Vector3(_baseScale[i].x * sway, _baseScale[i].y * stretch, 1f);
                flame.localScale = s;
                Vector3 p = flame.localPosition;
                p.y = _bottomY[i] + s.y * 0.5f;
                flame.localPosition = p;
            }

            float glowNoise = Mathf.PerlinNoise(t * 0.6f, 5.5f);
            Color c = glowColor;
            c.a = glowColor.a * (0.75f + glowNoise * 0.5f);
            _glow.color = c;
            _glow.transform.localScale = Vector3.one * glowScale * (0.96f + glowNoise * 0.08f);
        }
    }
}
