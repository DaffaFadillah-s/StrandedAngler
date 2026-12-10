using TMPro;
using UnityEngine;
using UnityEngine.UI;
using StrandedAngler.Core;
using StrandedAngler.Data;
using StrandedAngler.World;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Standalone Settings window controller accessible from the 3-line Hamburger dropdown.
    /// Provides Master Volume slider, Atmosphere/Fog FX toggle, Auto Day-Cycle toggle,
    /// and a two-step safe Reset Save Data button for clean playtesting.
    /// </summary>
    public class SettingsPanelUI : MonoBehaviour
    {
        private const string PrefMasterVol = "WildDrift_MasterVolume";
        private const string PrefAtmosphereFx = "WildDrift_AtmosphereFx";
        private const string PrefAutoDay = "WildDrift_AutoDayCycle";

        [Header("References")]
        [SerializeField] private GameController gameController;
        [SerializeField] private DayWeatherFSM dayWeatherFsm;
        [SerializeField] private GameObject fogParallaxRoot;

        [Header("UI Controls")]
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private TMP_Text volumeValueText;
        [SerializeField] private TMP_Text atmosphereBtnLabel;
        [SerializeField] private TMP_Text autoDayBtnLabel;
        [SerializeField] private Image resetSaveButtonBg;
        [SerializeField] private TMP_Text resetSaveBtnLabel;
        [SerializeField] private TMP_Text settingsStatusText;

        private bool _atmosphereOn = true;
        private bool _autoDayOn = true;
        private bool _resetArmed;
        private float _resetArmTimer;
        private bool _weatherUiBuilt;
        private TMP_Text _dayNightBtnLabel;

        private static readonly Color ResetNormalColor = new Color(0.58f, 0.28f, 0.24f, 1f);
        private static readonly Color ResetArmedColor = new Color(0.92f, 0.24f, 0.24f, 1f);

        private void Start()
        {
            float vol = PlayerPrefs.GetFloat(PrefMasterVol, 0.85f);
            _atmosphereOn = PlayerPrefs.GetInt(PrefAtmosphereFx, 1) == 1;
            _autoDayOn = PlayerPrefs.GetInt(PrefAutoDay, 1) == 1;

            if (volumeSlider != null)
            {
                volumeSlider.SetValueWithoutNotify(vol);
                volumeSlider.onValueChanged.AddListener(OnVolumeSliderChanged);
            }

            ApplyVolume(vol);
            ApplyAtmosphere(_atmosphereOn);
            ApplyAutoDay(_autoDayOn);
            EnsureWeatherControlsBuilt();
            DisarmReset();
        }

        private void Update()
        {
            if (!_resetArmed) return;
            _resetArmTimer -= Time.unscaledDeltaTime;
            if (_resetArmTimer <= 0f)
            {
                DisarmReset();
            }
        }

        public void OnPanelOpened()
        {
            EnsureWeatherControlsBuilt();
            RefreshDayNightButtonLabel();
            DisarmReset();
            if (settingsStatusText != null)
                settingsStatusText.text = "Adjust audio, switch weather/night, or reset test progress safely.";
        }

        public void OnClickSetWeather(WeatherType weather)
        {
            if (dayWeatherFsm == null) dayWeatherFsm = FindAnyObjectByType<DayWeatherFSM>();
            if (dayWeatherFsm == null) return;

            dayWeatherFsm.SetWeather(weather);
            if (settingsStatusText != null)
            {
                string label = weather == WeatherType.Autumn ? "Fall (Bare Trees)" : weather.ToString();
                settingsStatusText.text = $"<color=#49E29A>Weather switched to {label}!</color>";
            }
            RefreshDayNightButtonLabel();
        }

        public void OnClickToggleDayNight()
        {
            if (dayWeatherFsm == null) dayWeatherFsm = FindAnyObjectByType<DayWeatherFSM>();
            if (dayWeatherFsm == null) return;

            dayWeatherFsm.ToggleNight();
            RefreshDayNightButtonLabel();
            if (settingsStatusText != null)
            {
                settingsStatusText.text = dayWeatherFsm.IsNight
                    ? "<color=#8AB4FF>Switched to Creepy Moonlit Night!</color>"
                    : "<color=#FFE082>Switched to Daytime!</color>";
            }
        }

        private void RefreshDayNightButtonLabel()
        {
            if (_dayNightBtnLabel == null) return;
            if (dayWeatherFsm == null) dayWeatherFsm = FindAnyObjectByType<DayWeatherFSM>();
            bool night = dayWeatherFsm != null && dayWeatherFsm.IsNight;
            _dayNightBtnLabel.text = night ? "Night" : "Day";
        }

        private void EnsureWeatherControlsBuilt()
        {
            if (_weatherUiBuilt) return;
            _weatherUiBuilt = true;

            RectTransform panelRt = GetComponent<RectTransform>();
            if (panelRt != null && panelRt.sizeDelta.y < 560f)
            {
                panelRt.sizeDelta = new Vector2(Mathf.Max(panelRt.sizeDelta.x, 700f), 570f);
            }

            // Nudge existing lower buttons gently downward to make crisp space for the Weather & Time row
            ShiftChildY("VolumeValueText", 174f);
            ShiftChildY("MasterVolumeSlider", 136f);
            ShiftChildY("AtmosphereToggleBtn", 76f);
            ShiftChildY("AutoDayToggleBtn", 20f);
            ShiftChildY("ResetSaveBtn", -122f);
            ShiftChildY("SettingsStatusText", -178f);
            ShiftChildY("CloseSettingsBtn", -236f);

            // Section Label
            GameObject lblObj = new GameObject("WeatherRowLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblObj.transform.SetParent(transform, false);
            RectTransform lRt = lblObj.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0.5f, 0.5f);
            lRt.anchorMax = new Vector2(0.5f, 0.5f);
            lRt.anchoredPosition = new Vector2(0f, -24f);
            lRt.sizeDelta = new Vector2(560f, 24f);
            TMP_Text rowLbl = lblObj.GetComponent<TextMeshProUGUI>();
            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null) rowLbl.font = TMP_Settings.defaultFontAsset;
            rowLbl.text = "WEATHER & TIME OF DAY";
            rowLbl.fontSize = 15;
            rowLbl.fontStyle = FontStyles.Bold;
            rowLbl.alignment = TextAlignmentOptions.Center;
            rowLbl.color = new Color(0.76f, 0.86f, 0.98f, 1f);

            // 5 Quick Buttons: Normal | Fall | Snow | Rain | Day/Night
            CreateWeatherBtn("WeatherNormalBtn", -220f, -62f, 102f, "Normal", new Color(0.42f, 0.82f, 0.56f, 1f),
                () => OnClickSetWeather(WeatherType.Normal), out _);
            CreateWeatherBtn("WeatherFallBtn", -110f, -62f, 102f, "Fall", new Color(0.92f, 0.56f, 0.28f, 1f),
                () => OnClickSetWeather(WeatherType.Autumn), out _);
            CreateWeatherBtn("WeatherSnowBtn", 0f, -62f, 102f, "Snow", new Color(0.74f, 0.90f, 1.00f, 1f),
                () => OnClickSetWeather(WeatherType.Snow), out _);
            CreateWeatherBtn("WeatherRainBtn", 110f, -62f, 102f, "Rain", new Color(0.45f, 0.66f, 0.88f, 1f),
                () => OnClickSetWeather(WeatherType.Rainstorm), out _);
            CreateWeatherBtn("ToggleNightBtn", 220f, -62f, 106f, "Day", new Color(0.56f, 0.52f, 0.94f, 1f),
                OnClickToggleDayNight, out _dayNightBtnLabel);

            RefreshDayNightButtonLabel();
        }

        private void ShiftChildY(string childName, float newY)
        {
            Transform t = transform.Find(childName);
            if (t == null) return;
            RectTransform rt = t.GetComponent<RectTransform>();
            if (rt != null) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, newY);
        }

        private void CreateWeatherBtn(string name, float x, float y, float w, string label, Color bg,
            UnityEngine.Events.UnityAction onClick, out TMP_Text lblOut)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, 40f);
            go.GetComponent<Image>().color = bg;

            GameObject lo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lo.transform.SetParent(go.transform, false);
            RectTransform lrt = lo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;
            lblOut = lo.GetComponent<TextMeshProUGUI>();
            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null) lblOut.font = TMP_Settings.defaultFontAsset;
            lblOut.text = label;
            lblOut.fontSize = 15;
            lblOut.fontStyle = FontStyles.Bold;
            lblOut.alignment = TextAlignmentOptions.Center;
            lblOut.color = new Color(0.05f, 0.06f, 0.14f, 1f);
            lblOut.raycastTarget = false;

            go.GetComponent<Button>().onClick.AddListener(onClick);
        }

        public void OnVolumeSliderChanged(float value)
        {
            ApplyVolume(value);
            PlayerPrefs.SetFloat(PrefMasterVol, value);
            PlayerPrefs.Save();
        }

        public void OnClickToggleAtmosphere()
        {
            _atmosphereOn = !_atmosphereOn;
            ApplyAtmosphere(_atmosphereOn);
            PlayerPrefs.SetInt(PrefAtmosphereFx, _atmosphereOn ? 1 : 0);
            PlayerPrefs.Save();
            if (settingsStatusText != null)
                settingsStatusText.text = _atmosphereOn ? "Lake fog & atmosphere effects enabled." : "Lake fog overlay hidden for clearer visibility.";
        }

        public void OnClickToggleAutoDay()
        {
            _autoDayOn = !_autoDayOn;
            ApplyAutoDay(_autoDayOn);
            PlayerPrefs.SetInt(PrefAutoDay, _autoDayOn ? 1 : 0);
            PlayerPrefs.Save();
            if (settingsStatusText != null)
                settingsStatusText.text = _autoDayOn ? "Longer 7-minute Day & Night cycle active. Sleep in Van when tired!" : "Time clock paused — sleep in Camper Van anytime to advance day.";
        }

        public void OnClickResetSaveData()
        {
            if (!_resetArmed)
            {
                _resetArmed = true;
                _resetArmTimer = 4f;
                if (resetSaveButtonBg != null) resetSaveButtonBg.color = ResetArmedColor;
                if (resetSaveBtnLabel != null) resetSaveBtnLabel.text = "Confirm Reset? (Click Again)";
                if (settingsStatusText != null)
                    settingsStatusText.text = "<color=#FF9E80>Click Reset again within 4s to wipe coins, rods, and journal back to Day 1.</color>";
                return;
            }

            DisarmReset();
            if (gameController != null)
            {
                gameController.ResetAllSaveData();
            }
            if (settingsStatusText != null)
            {
                settingsStatusText.text = "<color=#49E29A>Save data reset! Back to Day 1 with Starter Driftwood Rod (10% Luck, 18% Bar).</color>";
            }
        }

        private void ApplyVolume(float value)
        {
            float clamped = Mathf.Clamp01(value);
            AudioListener.volume = clamped;
            if (volumeValueText != null)
                volumeValueText.text = $"Master Volume: {Mathf.RoundToInt(clamped * 100f)}%";
        }

        private void ApplyAtmosphere(bool enabled)
        {
            if (fogParallaxRoot != null) fogParallaxRoot.SetActive(enabled);
            if (atmosphereBtnLabel != null)
                atmosphereBtnLabel.text = enabled ? "Atmosphere & Fog FX: ON" : "Atmosphere & Fog FX: OFF";
        }

        private void ApplyAutoDay(bool enabled)
        {
            if (dayWeatherFsm != null) dayWeatherFsm.AutoAdvanceDays = enabled;
            if (autoDayBtnLabel != null)
                autoDayBtnLabel.text = enabled ? "Auto Day-Cycle: ON" : "Auto Day-Cycle: OFF (Campfire)";
        }

        private void DisarmReset()
        {
            _resetArmed = false;
            _resetArmTimer = 0f;
            if (resetSaveButtonBg != null) resetSaveButtonBg.color = ResetNormalColor;
            if (resetSaveBtnLabel != null) resetSaveBtnLabel.text = "Reset Save Data";
        }
    }
}
