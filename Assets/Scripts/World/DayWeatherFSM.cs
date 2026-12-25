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
        [SerializeField] private float secondsPerInGameDay = 600f;
        [SerializeField] private bool autoAdvanceDays = true;
        [SerializeField] private bool requireSleepForNextDay = true;

        [Header("Weather Wind Strength (Driven into WindSway2D Shader)")]
        [SerializeField] private float autumnWindStrength = 0.35f;
        [SerializeField] private float snowWindStrength = 0.25f;
        [SerializeField] private float rainstormWindStrength = 0.90f;

        [Header("Events")]
        public UnityEvent<int> onDayChanged;
        public UnityEvent<WeatherType> onWeatherChanged;
        public UnityEvent onNightFallen = new UnityEvent();

        private static readonly int GlobalWindStrengthId = Shader.PropertyToID("_WildDriftWindStrength");

        private int _dayCount = 1;
        private WeatherType _currentWeather = WeatherType.Autumn;
        private float _dayTimer;
        private bool _timePaused;
        private bool _nightEventFiredForDay;

        public int DayCount => _dayCount;
        public WeatherType CurrentWeather => _currentWeather;
        public float NormalizedDayProgress => Mathf.Clamp01(_dayTimer / Mathf.Max(1f, secondsPerInGameDay));
        public bool IsNight => NormalizedDayProgress >= 0.82f;
        public bool RequireSleepForNextDay => requireSleepForNextDay;
        public string CurrentTimeOfDayLabel
        {
            get
            {
                float p = NormalizedDayProgress;
                if (p < 0.30f) return "Morning";
                if (p < 0.60f) return "Day";
                if (p < 0.82f) return "Dusk";
                return "Night";
            }
        }
        public bool AutoAdvanceDays
        {
            get => autoAdvanceDays;
            set => autoAdvanceDays = value;
        }

        public void SetTimePaused(bool paused)
        {
            _timePaused = paused;
        }

        private void Start()
        {
            ApplyWeatherShaderStrength(_currentWeather);
            onDayChanged?.Invoke(_dayCount);
            onWeatherChanged?.Invoke(_currentWeather);
        }

        private void Update()
        {
            if (!autoAdvanceDays || _timePaused) return;

            if (_dayTimer < secondsPerInGameDay)
            {
                _dayTimer = Mathf.Min(secondsPerInGameDay, _dayTimer + Time.deltaTime);
            }

            if (_dayTimer >= secondsPerInGameDay)
            {
                if (requireSleepForNextDay)
                {
                    // Stay cleanly at Night until the player sleeps in the Camper Van!
                    if (!_nightEventFiredForDay)
                    {
                        _nightEventFiredForDay = true;
                        onNightFallen?.Invoke();
                    }
                }
                else
                {
                    _dayTimer -= secondsPerInGameDay;
                    AdvanceToNextDay();
                }
            }
        }

        public void LoadState(int day, WeatherType weather)
        {
            _dayCount = Mathf.Max(1, day);
            _currentWeather = weather;
            _dayTimer = 0f;
            _nightEventFiredForDay = false;
            ApplyWeatherShaderStrength(_currentWeather);
            onDayChanged?.Invoke(_dayCount);
            onWeatherChanged?.Invoke(_currentWeather);
        }

        public void AdvanceToNextDay()
        {
            _dayCount++;
            _dayTimer = 0f;
            _nightEventFiredForDay = false;
            RotateWeatherNaturally();
            onDayChanged?.Invoke(_dayCount);
        }

        public void SetWeather(WeatherType next)
        {
            if (_currentWeather == next) return;
            _currentWeather = next;
            ApplyWeatherShaderStrength(_currentWeather);
            onWeatherChanged?.Invoke(_currentWeather);
        }

        private void RotateWeatherNaturally()
        {
            // Gentle deterministic + weighted shift across the 3 iconic atmospheres
            int mod = (_dayCount - 1) % 3;
            WeatherType next = mod switch
            {
                0 => WeatherType.Autumn,
                1 => WeatherType.Snow,
                _ => WeatherType.Rainstorm
            };
            SetWeather(next);
        }

        private void ApplyWeatherShaderStrength(WeatherType weather)
        {
            float strength = weather switch
            {
                WeatherType.Autumn => autumnWindStrength,
                WeatherType.Snow => snowWindStrength,
                WeatherType.Rainstorm => rainstormWindStrength,
                _ => autumnWindStrength
            };
            Shader.SetGlobalFloat(GlobalWindStrengthId, strength);
        }
    }
}
