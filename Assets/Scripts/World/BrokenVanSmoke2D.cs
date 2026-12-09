using UnityEngine;

namespace StrandedAngler.World
{
    /// <summary>
    /// Spawns lightweight rising pixel-art steam/smoke puffs from the broken camper van's open engine hood.
    /// </summary>
    public class BrokenVanSmoke2D : MonoBehaviour
    {
        [SerializeField] private Vector3 emitLocalOffset = new Vector3(2.38f, 1.62f, 0f);
        [SerializeField] private float spawnInterval = 0.55f;
        [SerializeField] private Color puffColor = new Color(0.84f, 0.88f, 0.92f, 0.65f);

        private static Sprite _pixelPuffSprite;
        private float _timer;

        private struct Puff
        {
            public Transform Tr;
            public SpriteRenderer Sr;
            public float Age;
            public float Life;
            public float DriftX;
            public float RiseSpeed;
            public float BaseScale;
        }

        private readonly Puff[] _pool = new Puff[8];

        private void Awake()
        {
            Sprite spr = GetOrCreatePuffSprite();
            for (int i = 0; i < _pool.Length; i++)
            {
                GameObject go = new GameObject("EngineSmoke_" + i);
                go.transform.SetParent(transform, false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = spr;
                sr.sortingOrder = 1;
                sr.color = new Color(puffColor.r, puffColor.g, puffColor.b, 0f);
                go.SetActive(false);

                _pool[i] = new Puff
                {
                    Tr = go.transform,
                    Sr = sr,
                    Age = 99f,
                    Life = 1.8f
                };
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _timer -= dt;
            if (_timer <= 0f)
            {
                _timer = spawnInterval * Random.Range(0.75f, 1.25f);
                SpawnPuff();
            }

            for (int i = 0; i < _pool.Length; i++)
            {
                if (_pool[i].Tr == null || !_pool[i].Tr.gameObject.activeSelf) continue;

                _pool[i].Age += dt;
                float t = _pool[i].Age / _pool[i].Life;
                if (t >= 1f)
                {
                    _pool[i].Tr.gameObject.SetActive(false);
                    continue;
                }

                Vector3 p = _pool[i].Tr.localPosition;
                p.y += _pool[i].RiseSpeed * dt;
                p.x += (_pool[i].DriftX + Mathf.Sin(t * 5f + i) * 0.12f) * dt;
                _pool[i].Tr.localPosition = p;

                float sc = _pool[i].BaseScale * Mathf.Lerp(0.65f, 1.55f, t);
                _pool[i].Tr.localScale = new Vector3(sc, sc, 1f);

                float alpha = puffColor.a * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                _pool[i].Sr.color = new Color(puffColor.r, puffColor.g, puffColor.b, alpha);
            }
        }

        private void SpawnPuff()
        {
            for (int i = 0; i < _pool.Length; i++)
            {
                if (_pool[i].Tr != null && !_pool[i].Tr.gameObject.activeSelf)
                {
                    _pool[i].Age = 0f;
                    _pool[i].Life = Random.Range(1.7f, 2.5f);
                    _pool[i].DriftX = Random.Range(-0.18f, 0.28f);
                    _pool[i].RiseSpeed = Random.Range(0.55f, 0.85f);
                    _pool[i].BaseScale = Random.Range(0.32f, 0.48f);
                    _pool[i].Tr.localPosition = emitLocalOffset + new Vector3(Random.Range(-0.12f, 0.12f), 0f, 0f);
                    _pool[i].Tr.localScale = Vector3.one * _pool[i].BaseScale * 0.65f;
                    _pool[i].Tr.gameObject.SetActive(true);
                    return;
                }
            }
        }

        private static Sprite GetOrCreatePuffSprite()
        {
            if (_pixelPuffSprite != null) return _pixelPuffSprite;
            const int size = 12;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color light = new Color(0.95f, 0.97f, 1.0f, 1f);
            Color mid   = new Color(0.76f, 0.82f, 0.88f, 0.9f);

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - 5.5f) / 4.8f;
                float dy = (y - 5.5f) / 4.2f;
                float d = dx * dx + dy * dy;
                if (d <= 0.65f) tex.SetPixel(x, y, light);
                else if (d <= 1.0f) tex.SetPixel(x, y, mid);
                else tex.SetPixel(x, y, clear);
            }
            tex.Apply();
            _pixelPuffSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
            return _pixelPuffSprite;
        }
    }
}