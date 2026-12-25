using System.Collections.Generic;
using UnityEngine;
using StrandedAngler.Data;
using StrandedAngler.Fishing;
using StrandedAngler.NPC;

namespace StrandedAngler.World
{
    /// <summary>
    /// Object-pooled 2D underwater ecosystem manager for the Terraria-style lake cutaway.
    /// Populates shallow, mid, and deep water beneath the wooden pier and open lake with
    /// authentic Indonesian & weather-matched pixel-art fish, subtle rising pixel air bubbles,
    /// and curious bobber inspection during fishing.
    /// </summary>
    public class UnderwaterFishSpawner2D : MonoBehaviour
    {
        private const int BubblePoolSize = 14;

        [Header("System References")]
        [SerializeField] private FishDatabase fishDatabase;
        [SerializeField] private DayWeatherFSM dayWeatherFsm;
        [SerializeField] private EcoHorrorManager ecoHorrorManager;
        [SerializeField] private FishingMinigameController fishingController;
        [SerializeField] private FishingBobberView2D bobberView;

        [Header("Underwater Cutaway Bounds")]
        [SerializeField] private int activeFishCount = 13;
        [SerializeField] private float minSwimX = 18.2f;
        [SerializeField] private float maxSwimX = 43.8f;
        [SerializeField] private float waterSurfaceY = -2.25f;
        [SerializeField] private float shallowMinY = -2.58f;
        [SerializeField] private float deepMaxY = -4.08f;

        private readonly List<AmbientSwimmingFish2D> _fishPool = new List<AmbientSwimmingFish2D>();
        private readonly List<AmbientSwimmingFish2D> _curiousFish = new List<AmbientSwimmingFish2D>(2);

        private struct BubbleParticle
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float life;
            public float maxLife;
            public float riseSpeed;
            public float wobbleSeed;
        }

        private BubbleParticle[] _bubbles;
        private int _bubbleCursor;
        private Texture2D _bubbleTex;
        private Sprite _bubbleSprite;

        private void Awake()
        {
            ResolveReferences();
            EnsureBubblePool();
        }

        private void OnEnable()
        {
            ResolveReferences();
            if (dayWeatherFsm != null)
            {
                dayWeatherFsm.onWeatherChanged.AddListener(HandleWeatherChanged);
            }
            if (fishingController != null)
            {
                fishingController.onStateChanged.AddListener(HandleFishingStateChanged);
            }
        }

        private void OnDisable()
        {
            if (dayWeatherFsm != null)
            {
                dayWeatherFsm.onWeatherChanged.RemoveListener(HandleWeatherChanged);
            }
            if (fishingController != null)
            {
                fishingController.onStateChanged.RemoveListener(HandleFishingStateChanged);
            }
        }

        private void Start()
        {
            BuildOrRefreshEcosystem();
        }

        private void OnDestroy()
        {
            if (_bubbleSprite != null) Destroy(_bubbleSprite);
            if (_bubbleTex != null) Destroy(_bubbleTex);
        }

        private void ResolveReferences()
        {
            if (fishDatabase == null) fishDatabase = FindAnyObjectByType<FishDatabase>();
            if (dayWeatherFsm == null) dayWeatherFsm = FindAnyObjectByType<DayWeatherFSM>();
            if (ecoHorrorManager == null) ecoHorrorManager = FindAnyObjectByType<EcoHorrorManager>();
            if (fishingController == null) fishingController = FindAnyObjectByType<FishingMinigameController>();
            if (bobberView == null) bobberView = FindAnyObjectByType<FishingBobberView2D>();
        }

        private void HandleWeatherChanged(WeatherType _)
        {
            BuildOrRefreshEcosystem();
        }

        private void HandleFishingStateChanged(FishingMinigameController.FishingState next)
        {
            if (next == FishingMinigameController.FishingState.WaitingForBite)
            {
                AssignCuriousSwimmers();
            }
            else if (next == FishingMinigameController.FishingState.BiteAlert)
            {
                float bx = bobberView != null ? bobberView.CurrentBobberWorldX : 32f;
                for (int i = 0; i < _curiousFish.Count; i++)
                {
                    if (_curiousFish[i] != null) _curiousFish[i].TriggerStrikeScatter(bx);
                }
                _curiousFish.Clear();
            }
            else
            {
                ClearCuriousSwimmers();
            }
        }

        public void BuildOrRefreshEcosystem()
        {
            ResolveReferences();
            if (fishDatabase == null) return;
            if (fishDatabase.AllSpecies.Count == 0) fishDatabase.LoadDatabase();
            fishDatabase.RebuildSpriteLookup();

            EnsureFishPoolSize(Mathf.Max(4, activeFishCount));

            WeatherType weather = dayWeatherFsm != null ? dayWeatherFsm.CurrentWeather : WeatherType.Autumn;
            int corruption = ecoHorrorManager != null ? ecoHorrorManager.EcosystemCorruption : 0;

            List<string> roster = BuildBalancedWeatherRoster(weather, corruption, _fishPool.Count);
            for (int i = 0; i < _fishPool.Count; i++)
            {
                string speciesId = roster[i % roster.Count];
                ConfigureSwimmerBySpecies(_fishPool[i], speciesId, i);
            }
        }

        private List<string> BuildBalancedWeatherRoster(WeatherType weather, int corruption, int count)
        {
            // Rich, lively multi-species mix tailored to each weather & corruption tier across all 20 species!
            var list = new List<string>(count);

            if (weather == WeatherType.Snow)
            {
                list.Add("fish_salju_smelt");
                list.Add("fish_salju_smelt");
                list.Add("fish_mas_koi");
                list.Add("fish_nila_merah");
                list.Add("fish_frost_char");
                list.Add("fish_kristal_trout");
                list.Add("fish_gurame_batik");
                list.Add("fish_belida_sumatera");
                list.Add("fish_jelawat_emas");
                list.Add("fish_frost_sturgeon");
                list.Add("fish_pelangi_papua");
                list.Add(corruption >= 30 ? "fish_pari_kabut" : "fish_arwana_super_red");
                list.Add("fish_raja_laut_coelacanth");
            }
            else if (weather == WeatherType.Rainstorm)
            {
                list.Add("fish_lele_hitam");
                list.Add("fish_nila_merah");
                list.Add("fish_gabus_haruan");
                list.Add("fish_mas_koi");
                list.Add("fish_patin_sungai");
                list.Add("fish_baung_sungai");
                list.Add("fish_cupang_raksasa");
                list.Add("fish_toman_raja");
                list.Add("fish_belida_sumatera");
                list.Add("fish_sidat_raksasa");
                list.Add("fish_pelangi_papua");
                list.Add("fish_pari_kabut");
                list.Add("fish_raja_laut_coelacanth");
            }
            else // Autumn / Normal
            {
                list.Add("fish_nila_merah");
                list.Add("fish_mas_koi");
                list.Add("fish_gurame_batik");
                list.Add("fish_gabus_haruan");
                list.Add("fish_lele_hitam");
                list.Add("fish_cupang_raksasa");
                list.Add("fish_baung_sungai");
                list.Add("fish_jelawat_emas");
                list.Add("fish_belida_sumatera");
                list.Add("fish_toman_raja");
                list.Add("fish_pelangi_papua");
                list.Add("fish_arwana_super_red");
                list.Add(corruption >= 25 ? "fish_pari_kabut" : "fish_raja_laut_coelacanth");
            }

            return list;
        }

        private void ConfigureSwimmerBySpecies(AmbientSwimmingFish2D swimmer, string speciesId, int slotIndex)
        {
            Sprite[] frames = fishDatabase.GetSwimFrames(speciesId);
            if (frames == null || frames.Length == 0)
            {
                frames = fishDatabase.GetSwimFrames("fish_nila_merah");
            }
            if (frames == null || frames.Length == 0)
            {
                swimmer.gameObject.SetActive(false);
                return;
            }

            swimmer.gameObject.SetActive(true);

            // Depth band, swim range, speed, scale, & underwater depth tint tailored per species!
            Vector2 xRange = new Vector2(minSwimX, maxSwimX);
            float depthY;
            float speed;
            float scale;
            float tint;
            int sortOrder = -4; // Above Lake_Water (-6) and behind Pier_Wood pilings (-3)!

            switch (speciesId)
            {
                case "fish_nila_merah":
                case "fish_mas_koi":
                case "fish_salju_smelt":
                    xRange = new Vector2(18.0f, 39.5f);
                    depthY = Random.Range(shallowMinY, -3.15f);
                    speed = Random.Range(0.78f, 1.18f);
                    scale = Random.Range(0.86f, 1.04f);
                    tint = Random.Range(0.10f, 0.20f);
                    break;

                case "fish_cupang_raksasa":
                case "fish_gurame_batik":
                    xRange = new Vector2(17.5f, 35.5f);
                    depthY = Random.Range(shallowMinY, -3.28f);
                    speed = Random.Range(0.55f, 0.85f);
                    scale = Random.Range(0.90f, 1.04f);
                    tint = Random.Range(0.10f, 0.22f);
                    break;

                case "fish_gabus_haruan":
                case "fish_lele_hitam":
                    // Loves lurking around submerged wooden pier pilings!
                    xRange = slotIndex % 2 == 0 ? new Vector2(16.2f, 31.5f) : new Vector2(22.0f, 39.0f);
                    depthY = Random.Range(-2.95f, -3.72f);
                    speed = Random.Range(0.62f, 0.92f);
                    scale = Random.Range(0.94f, 1.06f);
                    tint = Random.Range(0.18f, 0.28f);
                    break;

                case "fish_patin_sungai":
                case "fish_baung_sungai":
                case "fish_frost_char":
                case "fish_kristal_trout":
                    depthY = Random.Range(-3.12f, -3.92f);
                    speed = Random.Range(0.92f, 1.28f);
                    scale = Random.Range(0.92f, 1.06f);
                    tint = Random.Range(0.20f, 0.30f);
                    break;

                case "fish_belida_sumatera":
                case "fish_toman_raja":
                case "fish_jelawat_emas":
                    xRange = new Vector2(21.0f, 42.5f);
                    depthY = Random.Range(-3.25f, -4.05f);
                    speed = Random.Range(0.74f, 1.02f);
                    scale = Random.Range(0.96f, 1.08f);
                    tint = Random.Range(0.18f, 0.28f);
                    break;

                case "fish_arwana_super_red":
                case "fish_pelangi_papua":
                    xRange = new Vector2(23.5f, 43.5f);
                    depthY = Random.Range(-3.35f, -4.15f);
                    speed = Random.Range(0.68f, 0.92f);
                    scale = 1.06f;
                    tint = 0.14f; // Keep vibrant crimson/rainbow scales glowing underwater!
                    break;

                case "fish_frost_sturgeon":
                case "fish_sidat_raksasa":
                    xRange = new Vector2(20.0f, 43.5f);
                    depthY = Random.Range(-3.95f, deepMaxY);
                    speed = Random.Range(0.55f, 0.80f);
                    scale = 1.06f;
                    tint = 0.30f;
                    sortOrder = -5;
                    break;

                case "fish_pari_kabut":
                case "fish_raja_laut_coelacanth":
                default:
                    xRange = new Vector2(19.5f, 43.0f);
                    depthY = Random.Range(-4.05f, deepMaxY);
                    speed = Random.Range(0.44f, 0.64f);
                    scale = speciesId == "fish_pari_kabut" ? 1.12f : 1.06f;
                    tint = 0.26f;
                    sortOrder = -5;
                    break;
            }

            swimmer.Configure(speciesId, frames, xRange, depthY, speed, scale, tint, sortOrder);
        }

        private void AssignCuriousSwimmers()
        {
            ClearCuriousSwimmers();
            float bx = bobberView != null ? bobberView.CurrentBobberWorldX : 32.0f;

            // Pick up to 2 closest active fish to inspect beneath the floating bobber
            AmbientSwimmingFish2D bestA = null;
            AmbientSwimmingFish2D bestB = null;
            float distA = float.MaxValue;
            float distB = float.MaxValue;

            for (int i = 0; i < _fishPool.Count; i++)
            {
                var f = _fishPool[i];
                if (f == null || !f.gameObject.activeInHierarchy) continue;
                float d = Mathf.Abs(f.transform.position.x - bx);
                if (d < distA)
                {
                    bestB = bestA;
                    distB = distA;
                    bestA = f;
                    distA = d;
                }
                else if (d < distB)
                {
                    bestB = f;
                    distB = d;
                }
            }

            if (bestA != null)
            {
                bestA.SetCuriosityTarget(true, new Vector2(bx - 0.35f, waterSurfaceY - 0.52f));
                _curiousFish.Add(bestA);
            }
            if (bestB != null)
            {
                bestB.SetCuriosityTarget(true, new Vector2(bx + 0.55f, waterSurfaceY - 0.82f));
                _curiousFish.Add(bestB);
            }
        }

        private void ClearCuriousSwimmers()
        {
            for (int i = 0; i < _curiousFish.Count; i++)
            {
                if (_curiousFish[i] != null) _curiousFish[i].SetCuriosityTarget(false, Vector2.zero);
            }
            _curiousFish.Clear();
        }

        private void EnsureFishPoolSize(int targetCount)
        {
            while (_fishPool.Count < targetCount)
            {
                int idx = _fishPool.Count;
                GameObject go = new GameObject($"UnderwaterFish_{idx:00}");
                go.transform.SetParent(transform, false);
                go.AddComponent<SpriteRenderer>();
                AmbientSwimmingFish2D fish = go.AddComponent<AmbientSwimmingFish2D>();
                _fishPool.Add(fish);
            }
        }

        private void EnsureBubblePool()
        {
            if (_bubbles != null) return;

            // Crisp 4x4 pixel-art bubble ring texture (Point filtered)
            _bubbleTex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            Color clear = new Color(0, 0, 0, 0);
            Color rim = new Color(0.62f, 0.88f, 1.0f, 0.85f);
            Color glint = new Color(1f, 1f, 1f, 0.95f);
            for (int y = 0; y < 4; y++)
            {
                for (int x = 0; x < 4; x++)
                {
                    bool corner = (x == 0 || x == 3) && (y == 0 || y == 3);
                    bool edge = x == 0 || x == 3 || y == 0 || y == 3;
                    _bubbleTex.SetPixel(x, y, corner ? clear : (x == 1 && y == 2 ? glint : (edge ? rim : clear)));
                }
            }
            _bubbleTex.Apply();
            _bubbleSprite = Sprite.Create(_bubbleTex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 44f);

            _bubbles = new BubbleParticle[BubblePoolSize];
            for (int i = 0; i < BubblePoolSize; i++)
            {
                GameObject bgo = new GameObject($"WaterBubble_{i:00}");
                bgo.transform.SetParent(transform, false);
                SpriteRenderer sr = bgo.AddComponent<SpriteRenderer>();
                sr.sprite = _bubbleSprite;
                sr.sortingOrder = -3;
                sr.enabled = false;
                _bubbles[i] = new BubbleParticle { tr = bgo.transform, sr = sr, life = 0f };
            }
        }

        private void SpawnBubble(Vector3 worldPos)
        {
            if (_bubbles == null || worldPos.y >= waterSurfaceY - 0.15f) return;
            ref BubbleParticle b = ref _bubbles[_bubbleCursor];
            _bubbleCursor = (_bubbleCursor + 1) % _bubbles.Length;

            b.tr.position = worldPos;
            b.tr.localScale = Vector3.one * Random.Range(0.85f, 1.25f);
            b.maxLife = Random.Range(1.2f, 2.4f);
            b.life = b.maxLife;
            b.riseSpeed = Random.Range(0.38f, 0.65f);
            b.wobbleSeed = Random.Range(0f, Mathf.PI * 2f);
            b.sr.color = new Color(1f, 1f, 1f, 0.85f);
            b.sr.enabled = true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Keep curious target locked underneath live bobber X while WaitingForBite
            if (_curiousFish.Count > 0 && bobberView != null &&
                fishingController != null &&
                fishingController.CurrentState == FishingMinigameController.FishingState.WaitingForBite)
            {
                float bx = bobberView.CurrentBobberWorldX;
                if (_curiousFish[0] != null)
                    _curiousFish[0].SetCuriosityTarget(true, new Vector2(bx - 0.35f, waterSurfaceY - 0.52f));
                if (_curiousFish.Count > 1 && _curiousFish[1] != null)
                    _curiousFish[1].SetCuriosityTarget(true, new Vector2(bx + 0.55f, waterSurfaceY - 0.82f));
            }

            for (int i = 0; i < _fishPool.Count; i++)
            {
                AmbientSwimmingFish2D f = _fishPool[i];
                if (f != null && f.gameObject.activeInHierarchy)
                {
                    if (f.StepFish(dt, waterSurfaceY, out Vector3 bubblePos))
                    {
                        SpawnBubble(bubblePos);
                    }
                }
            }

            if (_bubbles == null) return;
            for (int i = 0; i < _bubbles.Length; i++)
            {
                ref BubbleParticle b = ref _bubbles[i];
                if (b.life <= 0f) continue;

                b.life -= dt;
                Vector3 p = b.tr.position;
                p.y += b.riseSpeed * dt;
                p.x += Mathf.Sin(Time.time * 4.5f + b.wobbleSeed) * 0.14f * dt;
                b.tr.position = p;

                if (b.life <= 0f || p.y >= waterSurfaceY - 0.06f)
                {
                    b.life = 0f;
                    b.sr.enabled = false;
                }
                else
                {
                    float alpha = Mathf.Clamp01(b.life / b.maxLife) * 0.82f;
                    b.sr.color = new Color(1f, 1f, 1f, alpha);
                }
            }
        }
    }
}
