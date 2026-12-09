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
        [SerializeField] private float secondsPerInGameDay = 180f;
        [SerializeField] private bool autoAdvanceDays = true;

        [Header("Weather Wind Strength (Driven into WindSway2D Shader)")]
        [SerializeField] private float autumnWindStrength = 0.35f;
        [SerializeField] private float snowWindStrength = 0.25f;
        [SerializeField] private float rainstormWindStrength = 0.90f;

        [Header("Events")]
        public UnityEvent<int> onDayChanged;
        public UnityEvent<WeatherType> onWeatherChanged;

        private static readonly int GlobalWindStrengthId = Shader.PropertyToID("_WildDriftWindStrength");

        private int _dayCount = 1;
        private WeatherType _currentWeather = WeatherType.Autumn;
        private float _dayTimer;

        public int DayCount => _dayCount;
        public WeatherType CurrentWeather => _currentWeather;
        public float NormalizedDayProgress => Mathf.Clamp01(_dayTimer / Mathf.Max(1f, secondsPerInGameDay));
        public bool AutoAdvanceDays
        {
            get => autoAdvanceDays;
            set => autoAdvanceDays = value;
        }

        private void Start()
        {
            ApplyWeatherShaderStrength(_currentWeather);
            onDayChanged?.Invoke(_dayCount);
            onWeatherChanged?.Invoke(_currentWeather);
        }

        private void Update()
        {
            if (!autoAdvanceDays) return;
            _dayTimer += Time.deltaTime;
            if (_dayTimer >= secondsPerInGameDay)
            {
                _dayTimer -= secondsPerInGameDay;
                AdvanceToNextDay();
            }
        }

        public void LoadState(int day, WeatherType weather)
        {
            _dayCount = Mathf.Max(1, day);
            _currentWeather = weather;
            _dayTimer = 0f;
            ApplyWeatherShaderStrength(_currentWeather);
            onDayChanged?.Invoke(_dayCount);
            onWeatherChanged?.Invoke(_currentWeather);
        }

        public void AdvanceToNextDay()
        {
            _dayCount++;
            _dayTimer = 0f;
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
