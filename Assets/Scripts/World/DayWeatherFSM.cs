using System;
using UnityEngine;
using UnityEngine.Events;
using StrandedAngler.Data;

namespace StrandedAngler.World
{
    /// <summary>
    /// Finite State Machine managing natural Day Counter transitions and 3 atmospheric
    /// weather states (Autumn, Snow, Rainstorm) with wind strength for shaders.
    /// Zero harsh survival penalties or forced daily failures.
    /// </summary>
    public class DayWeatherFSM : MonoBehaviour
    {
        [Header("Cycle Settings")]
        [SerializeField] private float secondsPerInGameDay = 420f; // 7 minutes full Day + Dusk + Night!
        [SerializeField] private bool autoAdvanceDays = true;
        [Range(0.4f, 0.9f)]
        [SerializeField] private float nightStartProgress = 0.62f;

        [Header("Night & Pre-Dawn Stamina Drain (Sleep in Camper Van to Restore)")]
        [SerializeField] private float maxStamina = 100f;
        [SerializeField] private float nightDrainPerSecond = 0.85f;
        [SerializeField] private float lateNightTransitionDrainPerSecond = 3.8f;

        [Header("Weather Wind Strength (Driven into WindSway2D Shader)")]
        [SerializeField] private float normalWindStrength = 0.22f;
        [SerializeField] private float autumnWindStrength = 0.35f;
        [SerializeField] private float snowWindStrength = 0.25f;
        [SerializeField] private float rainstormWindStrength = 0.90f;

        [Header("Events")]
        public UnityEvent<int> onDayChanged;
        public UnityEvent<WeatherType> onWeatherChanged;
        public UnityEvent<bool> onTimeOfDayChanged = new UnityEvent<bool>();
        public UnityEvent<float, float> onStaminaChanged = new UnityEvent<float, float>(); // current, max

        private static readonly int GlobalWindStrengthId = Shader.PropertyToID("_WildDriftWindStrength");

        private int _dayCount = 1;
        private WeatherType _currentWeather = WeatherType.Normal;
        private float _dayTimer;
        private float _stamina = 100f;
        private float _lastBroadcastStamina = -1f;
        private bool _wasNight;
        private bool _sleepPauseClock;
        private string _lastTimeLabel = "Day";

        public int DayCount => _dayCount;
        public WeatherType CurrentWeather => _currentWeather;
        public float NormalizedDayProgress => Mathf.Clamp01(_dayTimer / Mathf.Max(1f, secondsPerInGameDay));
        public bool IsNight => NormalizedDayProgress >= nightStartProgress;
        public bool IsLateNight => NormalizedDayProgress >= 0.88f;
        public float Stamina => _stamina;
        public float MaxStamina => maxStamina;
        public float Stamina01 => Mathf.Clamp01(_stamina / Mathf.Max(1f, maxStamina));
        public bool IsTired => Stamina01 <= 0.28f;
        public bool IsExhausted => _stamina <= 0.5f;
        public bool ClockPausedForSleep
        {
            get => _sleepPauseClock;
            set => _sleepPauseClock = value;
        }

        /// <summary>
        /// Continuous 0..1 Day -> Dusk -> Night -> Dawn curve so lighting & sky never snap abruptly!
        ///   0.00..0.48 = Daytime (0)
        ///   0.48..0.76 = Smooth Sunset / Dusk fade (0 -> 1)
        ///   0.76..0.93 = Full Moonlit Night (1)
        ///   0.93..1.00 = Gentle Pre-Dawn lighten (1 -> 0.25)
        /// </summary>
        public float NightFactor
        {
            get
            {
                float p = NormalizedDayProgress;
                float duskStart = Mathf.Clamp(nightStartProgress - 0.14f, 0.25f, 0.75f);
                float nightFull = Mathf.Clamp(nightStartProgress + 0.14f, duskStart + 0.08f, 0.90f);

                if (p <= duskStart) return 0f;
                if (p < nightFull)
                {
                    float t = (p - duskStart) / Mathf.Max(0.01f, nightFull - duskStart);
                    return Mathf.SmoothStep(0f, 1f, t);
                }
                if (p < 0.93f) return 1f;

                float dawnT = (p - 0.93f) / 0.07f;
                return Mathf.Lerp(1f, 0.22f, Mathf.SmoothStep(0f, 1f, dawnT));
            }
        }

        public string TimeOfDayLabel
        {
            get
            {
                float p = NormalizedDayProgress;
                if (p >= 0.92f) return "Late Night";
                float nf = NightFactor;
                if (nf < 0.18f) return "Day";
                if (nf < 0.78f) return "Dusk";
                return "Night";
            }
        }

        public WeatherType PeekNextDayWeather()
        {
            int nextDay = _dayCount + 1;
            int mod = (nextDay - 1) % 4;
            return mod switch
            {
                0 => WeatherType.Normal,
                1 => WeatherType.Autumn,
                2 => WeatherType.Snow,
                _ => WeatherType.Rainstorm
            };
        }

        public bool AutoAdvanceDays
        {
            get => autoAdvanceDays;
            set => autoAdvanceDays = value;
        }

        private void Start()
        {
            _stamina = maxStamina;
            _wasNight = IsNight;
            ApplyWeatherShaderStrength(_currentWeather);
            onDayChanged?.Invoke(_dayCount);
            onWeatherChanged?.Invoke(_currentWeather);
            onTimeOfDayChanged?.Invoke(_wasNight);
            BroadcastStamina(force: true);
        }

        private void Update()
        {
            if (_sleepPauseClock) return;

            float dt = Time.deltaTime;
            if (autoAdvanceDays)
            {
                // Advance time smoothly up to Late Night (96%) and hold there so the player must sleep in the Camper Van!
                float maxAwakeTime = secondsPerInGameDay * 0.96f;
                if (_dayTimer < maxAwakeTime)
                {
                    _dayTimer = Mathf.Min(maxAwakeTime, _dayTimer + dt);
                }
            }

            // Drain stamina as night deepens & accelerates sharply during the night -> next-day transition!
            float nf = NightFactor;
            if (IsLateNight)
            {
                ConsumeStamina(lateNightTransitionDrainPerSecond * dt);
            }
            else if (nf > 0.35f)
            {
                float nightFactorScaled = (nf - 0.35f) / 0.65f;
                ConsumeStamina(nightDrainPerSecond * nightFactorScaled * dt);
            }

            bool nowNight = IsNight;
            string nowLabel = TimeOfDayLabel;
            if (nowNight != _wasNight || nowLabel != _lastTimeLabel)
            {
                _wasNight = nowNight;
                _lastTimeLabel = nowLabel;
                onTimeOfDayChanged?.Invoke(nowNight);
            }
        }

        public void ConsumeStamina(float amount)
        {
            if (amount <= 0f) return;
            _stamina = Mathf.Clamp(_stamina - amount, 0f, maxStamina);
            BroadcastStamina(force: false);
        }

        public void RestoreFullStamina()
        {
            _stamina = maxStamina;
            BroadcastStamina(force: true);
        }

        private void BroadcastStamina(bool force)
        {
            if (!force && Mathf.Abs(_stamina - _lastBroadcastStamina) < 0.25f) return;
            _lastBroadcastStamina = _stamina;
            onStaminaChanged?.Invoke(_stamina, maxStamina);
        }

        public void LoadState(int day, WeatherType weather)
        {
            _dayCount = Mathf.Max(1, day);
            _currentWeather = weather;
            _dayTimer = 0f;
            _wasNight = false;
            _lastTimeLabel = "Day";
            _stamina = maxStamina;
            ApplyWeatherShaderStrength(_currentWeather);
            onDayChanged?.Invoke(_dayCount);
            onWeatherChanged?.Invoke(_currentWeather);
            onTimeOfDayChanged?.Invoke(false);
            BroadcastStamina(force: true);
        }

        public void AdvanceToNextDay()
        {
            _dayCount++;
            _dayTimer = 0f;
            _wasNight = false;
            _lastTimeLabel = "Day";
            _stamina = maxStamina;
            RotateWeatherNaturally();
            onDayChanged?.Invoke(_dayCount);
            onTimeOfDayChanged?.Invoke(false);
            BroadcastStamina(force: true);
        }

        public void SetWeather(WeatherType next)
        {
            if (_currentWeather == next) return;
            _currentWeather = next;
            ApplyWeatherShaderStrength(_currentWeather);
            onWeatherChanged?.Invoke(_currentWeather);
        }

        public void SetNight(bool night)
        {
            _dayTimer = night
                ? secondsPerInGameDay * Mathf.Clamp(nightStartProgress + 0.18f, 0.76f, 0.88f)
                : secondsPerInGameDay * 0.15f;
            _wasNight = IsNight;
            _lastTimeLabel = TimeOfDayLabel;
            onTimeOfDayChanged?.Invoke(_wasNight);
        }

        public void ToggleNight()
        {
            SetNight(!IsNight);
        }

        private void RotateWeatherNaturally()
        {
            // Cycles smoothly across Normal Day -> Autumn (Fall) -> Snow -> Rainstorm!
            int mod = (_dayCount - 1) % 4;
            WeatherType next = mod switch
            {
                0 => WeatherType.Normal,
                1 => WeatherType.Autumn,
                2 => WeatherType.Snow,
                _ => WeatherType.Rainstorm
            };
            SetWeather(next);
        }

        private void ApplyWeatherShaderStrength(WeatherType weather)
        {
            float strength = weather switch
            {
                WeatherType.Normal => normalWindStrength,
                WeatherType.Autumn => autumnWindStrength,
                WeatherType.Snow => snowWindStrength,
                WeatherType.Rainstorm => rainstormWindStrength,
                _ => normalWindStrength
            };
            Shader.SetGlobalFloat(GlobalWindStrengthId, strength);
        }
    }
}
